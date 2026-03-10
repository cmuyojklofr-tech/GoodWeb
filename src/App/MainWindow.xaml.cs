using GoodWeb.App.Models;
using GoodWeb.App.Services;
using GoodWeb.App.ViewModels;
using GoodWeb.Core.Domain;
using GoodWeb.Core.Policies;
using GoodWeb.Core.Settings;
using GoodWeb.Platform.Logging;
using GoodWeb.Platform.Process;
using GoodWeb.Platform.WebView;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GoodWeb.App;

public partial class MainWindow : Window
{
    private const string DragFormat = "goodweb/site-id";
    private const int SuspendSoftRetryMaxAttempts = 3;
    private const int SuspendSoftRetryDelayMs = 140;
    private const int MaxClosedProfileBindingCount = 512;
    private static readonly HttpClient FaviconHttpClient = CreateFaviconHttpClient();
    private static readonly Regex ChromeBookmarkLinkRegex = new(
        "<A\\s+[^>]*HREF\\s*=\\s*\"(?<url>[^\"]+)\"[^>]*>(?<title>.*?)</A>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex HtmlTagRegex = new("<.*?>", RegexOptions.Singleline | RegexOptions.Compiled);

    private readonly string _rootPath;
    private readonly string _settingsPath;
    private readonly string _faviconCachePath;
    private readonly MainWindowViewModel _viewModel;
    private readonly AppSettings _settings;
    private readonly WebViewEnvironmentPool _environmentPool;
    private readonly SiteTelemetryAppService _telemetryAppService;
    private readonly ProcessResourceSampler _resourceSampler = new();
    private readonly Dictionary<Guid, SiteWebViewHandle> _webViews = [];
    private readonly Dictionary<Guid, SemaphoreSlim> _siteLocks = [];
    private readonly HashSet<Guid> _recreatingSites = [];
    private readonly SiteGenerationTracker _generationTracker = new();
    private readonly SiteLifecycleAppService _lifecycleAppService = new();
    private readonly SiteNavigationAppService _navigationAppService = new();
    private readonly SiteRecoveryAppService _recoveryAppService = new();
    private readonly HashSet<string> _subscribedEnvironmentKeys = new(StringComparer.Ordinal);
    private readonly DispatcherTimer _sampleTimer = new();
    private readonly DispatcherTimer _autoScrollTimer = new();
    private readonly DispatcherTimer _tabDragPreviewTimer = new();
    private readonly JsonSerializerOptions _exchangeJsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private Point _dragStart;
    private Guid? _dragSourceSiteId;
    private bool _uiReady;
    private bool _isToolbarCollapsed;
    private bool _isSettingsOpen;
    private bool _isAutoScrollMode;
    private bool _autoScrollScriptBusy;
    private Point _autoScrollAnchor;
    private SiteViewModel? _autoScrollSite;
    private bool _isInitialPopupVisible;
    private bool _isWindowActive = true;
    private bool _isIsolationModeRollbackInProgress;

    private bool _isFullscreen;
    private GridLength _savedTopStripHeight = new(44);
    private GridLength _savedCommandHeight = new(52);

    private Storyboard? _selectedDotPulse;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint lpPoint);

    private sealed class SiteWebViewHandle
    {
        public required Guid SiteId { get; init; }
        public required Guid InstanceId { get; init; }
        public required int Generation { get; init; }
        public required string EnvironmentKey { get; init; }
        public required WebView2 Control { get; init; }
        public bool IsDisposed { get; set; }
        public EventHandler<CoreWebView2ProcessFailedEventArgs>? ProcessFailedHandler { get; set; }
        public EventHandler<object>? HistoryChangedHandler { get; set; }
        public EventHandler<CoreWebView2ContextMenuRequestedEventArgs>? ContextMenuRequestedHandler { get; set; }
        public EventHandler<CoreWebView2NavigationCompletedEventArgs>? NavigationCompletedHandler { get; set; }
        public EventHandler<object>? FaviconChangedHandler { get; set; }
    }

    public MainWindow()
    {
        InitializeComponent();

        _rootPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GoodWeb");
        _settingsPath = Path.Combine(_rootPath, "settings.json");
        _faviconCachePath = Path.Combine(_rootPath, "favicons");
        Directory.CreateDirectory(_faviconCachePath);
        _settings = AppSettingsSerializer.LoadOrCreate(_settingsPath);
        _environmentPool = new WebViewEnvironmentPool(Path.Combine(_rootPath, "webview"));
        var logger = new JsonlDiagnosticLogger(Path.Combine(_rootPath, "logs", "events.jsonl"));
        _telemetryAppService = new SiteTelemetryAppService(logger, SanitizeUrl, ResolveAttribution);

        _viewModel = new MainWindowViewModel(_settings);
        DataContext = _viewModel;
        _viewModel.Sites.CollectionChanged += Sites_CollectionChanged;

        _sampleTimer.Interval = TimeSpan.FromSeconds(Math.Max(2, _settings.ResourceSampleIntervalSeconds));
        _sampleTimer.Tick += SampleTimer_Tick;

        _autoScrollTimer.Interval = TimeSpan.FromMilliseconds(34);
        _autoScrollTimer.Tick += AutoScrollTimer_Tick;

        _tabDragPreviewTimer.Interval = TimeSpan.FromMilliseconds(16);
        _tabDragPreviewTimer.Tick += (_, _) => UpdateTabDragPreviewPosition();

        UrlInputTextBox.Text = string.Empty;
        ShowDiagnosticsCheckbox.IsChecked = false;

        ApplyTheme(_viewModel.IsDarkTheme);
        UpdateSettingsFlyoutVisualState();
        UpdateToolbarVisualState();
        UpdateSelectedStateIndicator();
        UpdateNavigationButtonsState();
        SelectedStatePopup.IsOpen = true;
        ToastPopup.IsOpen = true;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _uiReady = false;
        _sampleTimer.Start();
        await RestoreSitesFromSettingsAsync();
        _ = PrimeAllSiteFaviconsAsync();
        RecalculateTabWidth();
        UpdateOverlayPopupLayout();
        UpdateEmptyHintVisibility();
        _uiReady = true;
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        RecalculateTabWidth();
        UpdateOverlayPopupLayout();
    }

    private void Window_Activated(object sender, EventArgs e)
    {
        _isWindowActive = true;
        SelectedStatePopup.IsOpen = true;
        if (ToastHost.Children.Count > 0)
        {
            ToastPopup.IsOpen = true;
        }

        UpdateOverlayPopupLayout();
        UpdateEmptyHintVisibility();
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        _isWindowActive = false;
        InitialPagePopup.IsOpen = false;
        _isInitialPopupVisible = false;
        SelectedStatePopup.IsOpen = false;
        ToastPopup.IsOpen = false;
        StopTabDragPreview();
        ClearAllTabDropVisuals();
    }

    private void SitesListBox_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        RecalculateTabWidth();
    }

    private void Sites_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RecalculateTabWidth();
    }

    private void RecalculateTabWidth()
    {
        var tabCount = Math.Max(1, _viewModel.Sites.Count);
        var available = SitesListBox.ActualWidth - 8;
        if (available <= 0)
        {
            return;
        }

        var ideal = available / tabCount;
        var width = Math.Clamp(ideal, 18, 190);
        _viewModel.TabItemWidth = width;
    }

    private async Task RestoreSitesFromSettingsAsync()
    {
        if (_settings.PersistedSites.Count == 0)
        {
            return;
        }

        var restoreTargets = new List<(SiteViewModel Site, SiteLifecycleState TargetState)>();
        foreach (var item in _settings.PersistedSites)
        {
            var uri = _navigationAppService.TryBuildUri(item.Url);
            if (uri is null)
            {
                continue;
            }

            var existing = _viewModel.FindSite(item.SiteId);
            var site = existing ?? _viewModel.AddSite(new SiteContainerRecord
            {
                SiteId = item.SiteId,
                WorkspaceId = string.IsNullOrWhiteSpace(item.WorkspaceId) ? "default" : item.WorkspaceId,
                DisplayName = string.IsNullOrWhiteSpace(item.DisplayName) ? uri.Host : item.DisplayName,
                Url = uri,
                State = SiteLifecycleState.Unplugged,
                MemoryTarget = MemoryTargetMode.Unknown,
            });

            site.IsPinned = item.IsPinned;
            site.Url = uri;
            site.DisplayName = string.IsNullOrWhiteSpace(item.DisplayName) ? uri.Host : item.DisplayName;
            site.WorkspaceId = string.IsNullOrWhiteSpace(item.WorkspaceId) ? "default" : item.WorkspaceId;
            restoreTargets.Add((site, item.LastState));
        }

        SiteViewModel? selected = null;
        if (_settings.LastSelectedSiteId is Guid selectedId)
        {
            selected = _viewModel.FindSite(selectedId);
        }

        foreach (var target in restoreTargets)
        {
            if (target.TargetState == SiteLifecycleState.Unplugged)
            {
                continue;
            }

            await TransitionSiteAsync(target.Site, SiteLifecycleState.Active, "restore-open");
            if (target.TargetState != SiteLifecycleState.Active)
            {
                await TransitionSiteAsync(target.Site, target.TargetState, "restore-state");
            }
        }

        _viewModel.SelectedSite = selected ?? _viewModel.Sites.FirstOrDefault();
        SitesListBox.SelectedItem = _viewModel.SelectedSite;
        if (_viewModel.SelectedSite is not null)
        {
            ShowSelectedWebView(_viewModel.SelectedSite.SiteId);
            UrlInputTextBox.Text = _viewModel.SelectedSite.Url.AbsoluteUri;
        }

        _viewModel.RefreshSitesView();
        _ = PrimeAllSiteFaviconsAsync();
    }

    private async void AddSiteButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AddSiteDialog
        {
            Owner = this,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var uri = _navigationAppService.TryBuildUri(dialog.SiteUrl);
        if (uri is null)
        {
            ShowToast("網址格式不正確。", true);
            return;
        }

        var siteId = ResolveSiteIdForNewSite(uri, string.IsNullOrWhiteSpace(dialog.WorkspaceId) ? "default" : dialog.WorkspaceId.Trim());
        if (siteId is null)
        {
            return;
        }

        var site = _viewModel.AddSite(new SiteContainerRecord
        {
            SiteId = siteId.Value,
            WorkspaceId = string.IsNullOrWhiteSpace(dialog.WorkspaceId) ? "default" : dialog.WorkspaceId.Trim(),
            DisplayName = string.IsNullOrWhiteSpace(dialog.SiteName) ? uri.Host : dialog.SiteName.Trim(),
            Url = uri,
            State = SiteLifecycleState.Unplugged,
            MemoryTarget = MemoryTargetMode.Unknown,
        });

        _viewModel.SelectedSite = site;
        SitesListBox.SelectedItem = site;
        _ = PrimeSiteFaviconFromUrlAsync(site);
        var opened = await TransitionSiteAsync(site, SiteLifecycleState.Active, "add-site");
        PersistSettings();
        ShowToast(opened
            ? $"已新增並開啟：{site.DisplayName}"
            : $"已新增網站（啟用失敗，可稍後再試）：{site.DisplayName}");
        UpdateEmptyHintVisibility();
    }

    private async void AddInitialTabButton_Click(object sender, RoutedEventArgs e)
    {
        var uri = new Uri("about:blank");
        var site = _viewModel.AddSite(new SiteContainerRecord
        {
            SiteId = Guid.NewGuid(),
            WorkspaceId = "default",
            DisplayName = "初始頁",
            Url = uri,
            State = SiteLifecycleState.Unplugged,
            MemoryTarget = MemoryTargetMode.Unknown,
        });

        _viewModel.SelectedSite = site;
        SitesListBox.SelectedItem = site;
        _ = PrimeSiteFaviconFromUrlAsync(site);
        var opened = await TransitionSiteAsync(site, SiteLifecycleState.Active, "top-add-initial");
        PersistSettings();
        UrlInputTextBox.Text = string.Empty;
        ShowToast(opened
            ? "已新增初始頁分頁。"
            : "已新增初始頁分頁（啟用失敗，可稍後再試）。");
        UpdateEmptyHintVisibility();
    }

    private async void InitialOpenSiteButton_Click(object sender, RoutedEventArgs e)
    {
        await OpenSiteFromInitialPageAsync();
    }

    private async void InitialPageUrlTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        await OpenSiteFromInitialPageAsync();
        e.Handled = true;
    }

    private async Task OpenSiteFromInitialPageAsync()
    {
        var resolved = _navigationAppService.ResolveAddressInput(InitialPageUrlTextBox.Text);
        var uri = resolved.Uri;
        var displayName = resolved.DisplayName;
        if (uri is null)
        {
            ShowToast("請輸入網址或關鍵字。", true);
            return;
        }

        var workspaceId = "default";
        var siteId = ResolveSiteIdForNewSite(uri, workspaceId);
        if (siteId is null)
        {
            return;
        }

        var site = _viewModel.AddSite(new SiteContainerRecord
        {
            SiteId = siteId.Value,
            WorkspaceId = workspaceId,
            DisplayName = displayName,
            Url = uri,
            State = SiteLifecycleState.Unplugged,
            MemoryTarget = MemoryTargetMode.Unknown,
        });

        _viewModel.SelectedSite = site;
        SitesListBox.SelectedItem = site;
        _ = PrimeSiteFaviconFromUrlAsync(site);
        var opened = await TransitionSiteAsync(site, SiteLifecycleState.Active, "initial-page-open");
        PersistSettings();
        InitialPageUrlTextBox.Text = string.Empty;
        UrlInputTextBox.Text = uri.AbsoluteUri;
        ShowToast(opened
            ? $"已開啟網站：{site.DisplayName}"
            : $"已新增網站（啟用失敗，可稍後再試）：{site.DisplayName}");
        UpdateEmptyHintVisibility();
    }

    private async void SitesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_uiReady || _viewModel.SelectedSite is null)
        {
            return;
        }

        var site = _viewModel.SelectedSite;
        if (site.State == SiteLifecycleState.Unplugged)
        {
            await TransitionSiteAsync(site, SiteLifecycleState.Active, "select-unplugged");
        }
        else if (!TryGetActiveHandle(site.SiteId, out _))
        {
            try
            {
                await EnsureWebViewAsync(site);
            }
            catch (Exception ex)
            {
                ShowToast($"站點初始化失敗：{ex.Message}", true);
                return;
            }
        }

        ShowSelectedWebView(site.SiteId);
        UrlInputTextBox.Text = site.Url.AbsoluteUri;
        UpdateSelectedStateIndicator();
        UpdateNavigationButtonsState();
        UpdateEmptyHintVisibility();
    }

    private async void QuickFreezeSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        await ToggleFreezeSelectedAsync("quick-freeze");
    }

    private async Task ToggleFreezeSelectedAsync(string reason)
    {
        if (_viewModel.SelectedSite is null)
        {
            ShowToast("請先選擇網站。", true);
            return;
        }

        await ToggleFreezeSiteAsync(_viewModel.SelectedSite, reason);
    }

    private async Task ToggleFreezeSiteAsync(SiteViewModel site, string reason)
    {
        if (site.State == SiteLifecycleState.Suspended)
        {
            if (await TransitionSiteAsync(site, SiteLifecycleState.Active, reason + "-resume"))
            {
                ShowToast($"已解凍：{site.DisplayName}");
            }
            return;
        }

        if (site.State == SiteLifecycleState.Unplugged)
        {
            if (!await TransitionSiteAsync(site, SiteLifecycleState.Active, reason + "-bootstrap"))
            {
                return;
            }
        }

        if (await TransitionSiteAsync(site, SiteLifecycleState.Suspended, reason))
        {
            _ = FlashFreezeIndicatorAsync(site);
            ShowToast($"已凍結：{site.DisplayName}");
            return;
        }

        ShowToast($"凍結失敗：{site.DisplayName}，請稍後重試。", true);
    }

    private async void SetActiveSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedSite is null)
        {
            ShowToast("請先選擇網站。", true);
            return;
        }

        if (await TransitionSiteAsync(_viewModel.SelectedSite, SiteLifecycleState.Active, "toolbar-active"))
        {
            ShowToast("已切換前台模式。");
        }
    }

    private async void UnplugSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedSite is null)
        {
            ShowToast("請先選擇網站。", true);
            return;
        }

        if (await TransitionSiteAsync(_viewModel.SelectedSite, SiteLifecycleState.Unplugged, "toolbar-unplug"))
        {
            ShowToast("站點已卸載（暫態資料會遺失）。");
            UpdateEmptyHintVisibility();
        }
    }

    private async void RefreshSelectedSiteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedSite is null)
        {
            ShowToast("請先選擇網站。", true);
            return;
        }

        var site = _viewModel.SelectedSite;
        if (!await EnsureSiteReadyForNavigationAsync(site, "toolbar-refresh"))
        {
            return;
        }

        if (!TryGetActiveHandle(site.SiteId, out var handle) || handle.Control.CoreWebView2 is null)
        {
            ShowToast("無法取得可用的 WebView。", true);
            return;
        }

        handle.Control.CoreWebView2.Reload();
        ShowToast($"已重新整理：{site.DisplayName}");
        UpdateNavigationButtonsState();
    }

    private void BackNavButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedCore(out var core))
        {
            return;
        }

        if (core.CanGoBack)
        {
            core.GoBack();
        }

        UpdateNavigationButtonsState();
    }

    private void ForwardNavButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedCore(out var core))
        {
            return;
        }

        if (core.CanGoForward)
        {
            core.GoForward();
        }

        UpdateNavigationButtonsState();
    }

    private void OpenShooterButton_Click(object sender, RoutedEventArgs e)
    {
        var shooter = new PixelShooterWindow(BuildCombatSnapshots, ApplyCombatModeToSiteAsync)
        {
            Owner = this
        };
        shooter.Show();
    }

    private IReadOnlyList<SiteCombatSnapshot> BuildCombatSnapshots()
    {
        return _viewModel.Sites
            .Select(x => new SiteCombatSnapshot(
                x.SiteId,
                x.DisplayName,
                x.WorkspaceId,
                x.State,
                x.FaviconSource,
                x.Url.AbsoluteUri))
            .ToList();
    }

    private async Task<bool> ApplyCombatModeToSiteAsync(Guid siteId, SiteLifecycleState target)
    {
        var site = _viewModel.FindSite(siteId);
        if (site is null)
        {
            return false;
        }

        if (site.State == SiteLifecycleState.Unplugged && target != SiteLifecycleState.Active)
        {
            await TransitionSiteAsync(site, SiteLifecycleState.Active, "combat-bootstrap");
        }

        await TransitionSiteAsync(site, target, "combat-shot");
        return site.State == target;
    }

    private async void CloseSiteButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not SiteViewModel site)
        {
            return;
        }

        if (site.IsPinned)
        {
            ShowToast("固定網站不可直接關閉。", true);
            return;
        }

        await RemoveSiteAsync(site, "tab-close");
    }

    private async Task RemoveSiteAsync(SiteViewModel site, string reason)
    {
        if (!await TransitionSiteAsync(site, SiteLifecycleState.Unplugged, reason + "-unplug"))
        {
            return;
        }

        RememberClosedSiteProfileBinding(site);

        _viewModel.Sites.Remove(site);
        _viewModel.RefreshSitesView();

        if (_viewModel.SelectedSite == site)
        {
            _viewModel.SelectedSite = _viewModel.Sites.FirstOrDefault();
            SitesListBox.SelectedItem = _viewModel.SelectedSite;
            if (_viewModel.SelectedSite is not null)
            {
                ShowSelectedWebView(_viewModel.SelectedSite.SiteId);
            }
        }
        ReleaseSiteLock(site.SiteId);

        ShowToast($"已關閉：{site.DisplayName}");
        PersistSettings();
        UpdateSelectedStateIndicator();
        UpdateEmptyHintVisibility();
    }

    private async void NavigateSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        await NavigateSelectedSiteAsync();
    }

    private async void UrlInputTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            await NavigateSelectedSiteAsync();
            e.Handled = true;
        }
    }

    private async Task NavigateSelectedSiteAsync()
    {
        if (_viewModel.SelectedSite is null)
        {
            ShowToast("請先選擇網站。", true);
            return;
        }

        var uri = _navigationAppService.ResolveAddressInput(UrlInputTextBox.Text).Uri;
        if (uri is null)
        {
            ShowToast("網址格式不正確。", true);
            return;
        }

        var site = _viewModel.SelectedSite;
        site.Url = uri;
        _ = PrimeSiteFaviconFromUrlAsync(site);
        if (string.IsNullOrWhiteSpace(site.DisplayName))
        {
            site.DisplayName = uri.Host;
        }
        UpdateEmptyHintVisibility();

        if (!await EnsureSiteReadyForNavigationAsync(site, "navigate"))
        {
            return;
        }

        if (!TryGetActiveHandle(site.SiteId, out var handle) || handle.Control.CoreWebView2 is null)
        {
            ShowToast("無法取得可用的 WebView。", true);
            return;
        }

        handle.Control.CoreWebView2.Navigate(uri.AbsoluteUri);
        ShowToast("已導覽至新網址。");
        PersistSettings();
    }

    private async Task<bool> EnsureSiteReadyForNavigationAsync(SiteViewModel site, string reason)
    {
        if (site.State == SiteLifecycleState.Active)
        {
            return true;
        }

        return await TransitionSiteAsync(site, SiteLifecycleState.Active, reason + "-activate");
    }

    private async void TabContextActivate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: SiteViewModel site })
        {
            _viewModel.SelectedSite = site;
            SitesListBox.SelectedItem = site;
            if (await TransitionSiteAsync(site, SiteLifecycleState.Active, "context-active"))
            {
                ShowToast("已切到前台。");
            }
        }
    }

    private async void TabContextFreezeToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: SiteViewModel site })
        {
            _viewModel.SelectedSite = site;
            SitesListBox.SelectedItem = site;
            await ToggleFreezeSelectedAsync("context-toggle-freeze");
        }
    }

    private async void TabContextLowMem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: SiteViewModel site })
        {
            _viewModel.SelectedSite = site;
            SitesListBox.SelectedItem = site;
            if (site.State == SiteLifecycleState.Unplugged)
            {
                if (!await TransitionSiteAsync(site, SiteLifecycleState.Active, "context-lowmem-bootstrap"))
                {
                    return;
                }
            }

            if (await TransitionSiteAsync(site, SiteLifecycleState.KeepAliveLowMem, "context-lowmem"))
            {
                ShowToast("已切換到省記憶體模式。");
            }
        }
    }

    private async void TabContextClose_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SiteViewModel site })
        {
            return;
        }

        if (site.IsPinned)
        {
            ShowToast("固定網站不可直接關閉。", true);
            return;
        }

        await RemoveSiteAsync(site, "context-close");
    }

    private async void TabContextUnplug_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: SiteViewModel site })
        {
            _viewModel.SelectedSite = site;
            SitesListBox.SelectedItem = site;
            if (await TransitionSiteAsync(site, SiteLifecycleState.Unplugged, "context-unplug"))
            {
                ShowToast("已卸載站點。");
            }
            UpdateEmptyHintVisibility();
        }
    }

    private void TabContextPinToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SiteViewModel site })
        {
            return;
        }

        site.IsPinned = !site.IsPinned;
        _viewModel.RefreshSitesView();
        PersistSettings();
        ShowToast(site.IsPinned ? "已固定網站。" : "已取消固定網站。");
    }

    private void TabContextRename_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SiteViewModel site })
        {
            return;
        }

        var dialog = new TextPromptDialog("重新命名網站", "名稱", site.DisplayName) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(dialog.Value))
        {
            ShowToast("名稱不可為空。", true);
            return;
        }

        site.DisplayName = dialog.Value.Trim();
        _viewModel.RefreshSitesView();
        PersistSettings();
    }

    private void TabContextCopyUrl_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SiteViewModel site })
        {
            return;
        }

        try
        {
            Clipboard.SetText(site.Url.AbsoluteUri);
            ShowToast("已複製網址。");
        }
        catch (Exception ex)
        {
            ShowToast($"複製網址失敗：{ex.Message}", true);
        }
    }

    private async Task ToggleMiddleActiveSuspendAsync(string reason)
    {
        if (_viewModel.SelectedSite is null)
        {
            ShowToast("請先選擇網站。", true);
            return;
        }

        await ToggleMiddleActiveSuspendAsync(_viewModel.SelectedSite, reason);
    }

    private async Task ToggleMiddleActiveSuspendAsync(SiteViewModel site, string reason)
    {
        if (site.State == SiteLifecycleState.Suspended)
        {
            if (await TransitionSiteAsync(site, SiteLifecycleState.Active, reason + "-to-active"))
            {
                ShowToast($"已切回前台：{site.DisplayName}");
                return;
            }

            // If resume fails due transient WebView state, recreate once and return to active.
            if (await TransitionSiteAsync(site, SiteLifecycleState.Unplugged, reason + "-recover-unplug")
                && await TransitionSiteAsync(site, SiteLifecycleState.Active, reason + "-recover-active"))
            {
                ShowToast($"已切回前台（已自動復原）：{site.DisplayName}");
                return;
            }

            ShowToast($"切回前台失敗：{site.DisplayName}", true);
            return;
        }

        await ToggleFreezeSiteAsync(site, reason + "-to-suspended");
    }

    private async void TabContextDuplicateTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SiteViewModel source })
        {
            return;
        }

        var duplicated = _viewModel.AddSite(new SiteContainerRecord
        {
            SiteId = Guid.NewGuid(),
            WorkspaceId = source.WorkspaceId,
            DisplayName = source.DisplayName,
            Url = source.Url,
            State = SiteLifecycleState.Unplugged,
            MemoryTarget = MemoryTargetMode.Unknown,
        });
        duplicated.IsPinned = source.IsPinned;

        _viewModel.SelectedSite = duplicated;
        SitesListBox.SelectedItem = duplicated;
        await TransitionSiteAsync(duplicated, SiteLifecycleState.Active, "context-duplicate-tab");
        ShowToast($"已複製分頁：{source.DisplayName}");
        PersistSettings();
        RecalculateTabWidth();
    }

    private void TabContextCopyTitle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SiteViewModel site })
        {
            return;
        }

        try
        {
            Clipboard.SetText(site.DisplayName);
            ShowToast("已複製標題。");
        }
        catch (Exception ex)
        {
            ShowToast($"複製標題失敗：{ex.Message}", true);
        }
    }

    private async void TabContextOpenInNewGroup_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SiteViewModel source })
        {
            return;
        }

        var prompt = new TextPromptDialog("在新群組開啟", "請輸入新群組名稱", source.WorkspaceId)
        {
            Owner = this
        };
        if (prompt.ShowDialog() != true)
        {
            return;
        }

        var newGroup = prompt.Value.Trim();
        if (string.IsNullOrWhiteSpace(newGroup))
        {
            ShowToast("群組名稱不可為空。", true);
            return;
        }

        var duplicated = _viewModel.AddSite(new SiteContainerRecord
        {
            SiteId = Guid.NewGuid(),
            WorkspaceId = newGroup,
            DisplayName = source.DisplayName,
            Url = source.Url,
            State = SiteLifecycleState.Unplugged,
            MemoryTarget = MemoryTargetMode.Unknown,
        });
        duplicated.IsPinned = source.IsPinned;

        _viewModel.SelectedSite = duplicated;
        SitesListBox.SelectedItem = duplicated;
        await TransitionSiteAsync(duplicated, SiteLifecycleState.Active, "context-open-new-group");
        ShowToast($"已在群組「{newGroup}」開啟新分頁。");
        PersistSettings();
        RecalculateTabWidth();
    }

    private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.IsDarkTheme = !_viewModel.IsDarkTheme;
        ApplyTheme(_viewModel.IsDarkTheme);
        PersistSettings();
        ShowToast(_viewModel.IsDarkTheme ? "已切換深色主題。" : "已切換淺色主題。");
    }

    private async void GoogleSignInCenterButton_Click(object sender, RoutedEventArgs e)
    {
        const string googleSignInUrl = "https://accounts.google.com/";
        var uri = new Uri(googleSignInUrl, UriKind.Absolute);

        if (_viewModel.IsolationMode != IsolationMode.SharedProfile)
        {
            _viewModel.IsolationMode = IsolationMode.SharedProfile;
            _settings.IsolationMode = IsolationMode.SharedProfile;
            PersistSettings();
            ShowToast("已切換為 SharedProfile：Google 登入將可跨網站沿用。");
        }

        // Always open sign-in in a new tab to avoid overriding current site context.
        var site = _viewModel.AddSite(new SiteContainerRecord
        {
            SiteId = Guid.NewGuid(),
            WorkspaceId = "default",
            DisplayName = "Google 登入中心",
            Url = uri,
            State = SiteLifecycleState.Unplugged,
            MemoryTarget = MemoryTargetMode.Unknown,
        });

        _viewModel.SelectedSite = site;
        SitesListBox.SelectedItem = site;
        var opened = await TransitionSiteAsync(site, SiteLifecycleState.Active, "google-signin-center");
        if (!opened)
        {
            ShowToast("Google 登入中心啟用失敗，請稍後再試。", true);
            return;
        }

        var ready = await EnsureSiteReadyForNavigationAsync(site, "google-signin-center");
        if (!ready)
        {
            ShowToast("Google 登入中心載入失敗。", true);
            return;
        }

        if (TryGetActiveHandle(site.SiteId, out var handle) && handle.Control.CoreWebView2 is not null)
        {
            handle.Control.CoreWebView2.Navigate(uri.AbsoluteUri);
        }

        UrlInputTextBox.Text = uri.AbsoluteUri;
        PersistSettings();
        ShowToast("已開啟 Google 登入中心。");
    }

    private async void IsolationModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_uiReady || _isIsolationModeRollbackInProgress)
        {
            return;
        }

        var previous = _settings.IsolationMode;
        var selected = _viewModel.IsolationMode;
        if (selected == previous)
        {
            return;
        }

        if (_viewModel.Sites.Count > 0)
        {
            var answer = MessageBox.Show(
                this,
                "切換隔離模式僅會影響後續新建或重建的分頁，既有分頁需重開才會完整套用。\n是否繼續切換？",
                "隔離模式切換確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (answer != MessageBoxResult.Yes)
            {
                _isIsolationModeRollbackInProgress = true;
                try
                {
                    _viewModel.IsolationMode = previous;
                }
                finally
                {
                    _isIsolationModeRollbackInProgress = false;
                }

                ShowToast("已取消切換，維持原隔離模式。");
                return;
            }
        }

        _settings.IsolationMode = selected;
        PersistSettings();
        ShowToast(GetIsolationModeSwitchMessage(selected));

        await _telemetryAppService.WriteEnvironmentEventAsync(new EnvironmentTelemetryWriteRequest(
            EventType: "StateTransition",
            WorkspaceId: "settings",
            StateFrom: previous.ToString(),
            StateTo: selected.ToString(),
            ActionTaken: "isolation-mode-switched",
            Message: "mode switch committed",
            TransitionPhase: "committed",
            Attribution: "settings",
            EnvironmentKey: selected == IsolationMode.SharedProfile ? "shared" : "isolated"));
    }

    private void SettingsToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _isSettingsOpen = !_isSettingsOpen;
        UpdateSettingsFlyoutVisualState();
    }

    private void SettingsFlyout_Closed(object? sender, EventArgs e)
    {
        _isSettingsOpen = false;
    }

    private void ShowDiagnosticsCheckbox_Changed(object sender, RoutedEventArgs e)
    {
        _viewModel.IsDiagnosticsOpen = ShowDiagnosticsCheckbox.IsChecked == true;
        DiagnosticsPanel.Visibility = _viewModel.IsDiagnosticsOpen ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ToolbarCollapseButton_Click(object sender, RoutedEventArgs e)
    {
        _isToolbarCollapsed = !_isToolbarCollapsed;
        UpdateToolbarVisualState();
        if (_isToolbarCollapsed)
        {
            _isSettingsOpen = false;
            UpdateSettingsFlyoutVisualState();
        }
    }

    private void ToolbarBubbleButton_Click(object sender, RoutedEventArgs e)
    {
        _isToolbarCollapsed = false;
        UpdateToolbarVisualState();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeRestoreButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseWindowButton_Click(object sender, RoutedEventArgs e) => Close();

    private void TopStripDragZone_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        DragMove();
    }

    private void SitesListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        // Only drag the window when user clicks the blank area in tab strip.
        if (FindAncestor<ListBoxItem>(source) is not null)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            e.Handled = true;
            return;
        }

        try
        {
            DragMove();
            e.Handled = true;
        }
        catch
        {
            // DragMove can throw if mouse capture state is not ready; ignore safely.
        }
    }

    private void SitesListBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var scrollViewer = FindVisualChildren<ScrollViewer>(SitesListBox).FirstOrDefault();
        if (scrollViewer is null)
        {
            return;
        }

        // Keep hidden scrollbar but allow wheel-based horizontal tab scrolling.
        const double baseStep = 72d;
        var direction = e.Delta > 0 ? -1d : 1d;
        var target = scrollViewer.HorizontalOffset + (direction * baseStep);
        var clamped = Math.Clamp(target, 0d, scrollViewer.ScrollableWidth);
        scrollViewer.ScrollToHorizontalOffset(clamped);
        e.Handled = true;
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        var node = current;
        while (node is not null)
        {
            if (node is T match)
            {
                return match;
            }

            node = VisualTreeHelper.GetParent(node);
        }

        return null;
    }

    private async void SiteCard_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border border || border.DataContext is not SiteViewModel site)
        {
            return;
        }

        if (e.ChangedButton == MouseButton.Middle)
        {
            await ToggleMiddleActiveSuspendAsync(site, "middle-toggle-freeze");
            e.Handled = true;
            return;
        }

        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (!IsTabDragSource(e.OriginalSource))
        {
            _dragSourceSiteId = null;
            return;
        }

        _dragStart = e.GetPosition(null);
        _dragSourceSiteId = site.SiteId;
    }

    private void SiteCard_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || sender is not Border border || border.DataContext is not SiteViewModel site)
        {
            return;
        }

        if (_dragSourceSiteId is null)
        {
            return;
        }

        var delta = _dragStart - e.GetPosition(null);
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        StartTabDragPreview(site);
        try
        {
            DragDrop.DoDragDrop(border, new DataObject(DragFormat, _dragSourceSiteId.Value), DragDropEffects.Move);
        }
        finally
        {
            StopTabDragPreview();
            ClearAllTabDropVisuals();
            _dragSourceSiteId = null;
        }
    }

    private void TabBorder_DragEnter(object sender, DragEventArgs e)
    {
        if (sender is Border border)
        {
            ApplyTabDropVisual(border, e.GetPosition(border));
        }
    }

    private void TabBorder_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move : DragDropEffects.None;
        if (sender is Border border && e.Effects == DragDropEffects.Move)
        {
            ApplyTabDropVisual(border, e.GetPosition(border));
        }
        e.Handled = true;
    }

    private void TabBorder_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is Border border)
        {
            ResetTabDropVisual(border);
        }
    }

    private void TabBorder_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DragFormat) || e.Data.GetData(DragFormat) is not Guid sourceId)
        {
            return;
        }

        if (sender is not Border border || border.DataContext is not SiteViewModel targetSite)
        {
            return;
        }

        ResetTabDropVisual(border);
        var point = e.GetPosition(border);
        var insertAfter = point.X >= border.ActualWidth * 0.5;

        if (!_viewModel.MoveSite(sourceId, targetSite.SiteId, insertAfter, out var reason))
        {
            if (!string.IsNullOrWhiteSpace(reason))
            {
                ShowToast(reason, true);
            }
            _dragSourceSiteId = null;
            return;
        }

        var movedSite = _viewModel.FindSite(sourceId);
        if (movedSite is not null)
        {
            _viewModel.SelectedSite = movedSite;
            SitesListBox.SelectedItem = movedSite;
        }

        PersistSettings();
        RecalculateTabWidth();
        ClearAllTabDropVisuals();
        _dragSourceSiteId = null;
    }

    private static bool IsTabDragSource(object originalSource)
    {
        var node = originalSource as DependencyObject;
        while (node is not null)
        {
            if (node is Button)
            {
                return false;
            }

            node = VisualTreeHelper.GetParent(node);
        }

        return true;
    }

    private static void ApplyTabDropVisual(Border border, Point point)
    {
        var insertAfter = point.X >= border.ActualWidth * 0.5;
        border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#21466E"));
        border.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#78BEFF"));
        border.BorderThickness = insertAfter ? new Thickness(1, 1, 4, 1) : new Thickness(4, 1, 1, 1);
    }

    private static void ResetTabDropVisual(Border border)
    {
        border.ClearValue(Border.BackgroundProperty);
        border.ClearValue(Border.BorderBrushProperty);
        border.ClearValue(Border.BorderThicknessProperty);
    }

    private void ClearAllTabDropVisuals()
    {
        foreach (var border in FindVisualChildren<Border>(SitesListBox))
        {
            if (border.AllowDrop && border.DataContext is SiteViewModel)
            {
                ResetTabDropVisual(border);
            }
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is null)
        {
            yield break;
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed)
            {
                yield return typed;
            }

            foreach (var nested in FindVisualChildren<T>(child))
            {
                yield return nested;
            }
        }
    }

    private void StartTabDragPreview(SiteViewModel site)
    {
        _tabDragPreviewTimer.Stop();
        TabDragPreviewText.Text = site.DisplayName;
        TabDragPreviewIcon.Source = TryCreateFaviconImage(site.FaviconSource);
        UpdateTabDragPreviewPosition();
        TabDragPreviewPopup.IsOpen = true;
        _tabDragPreviewTimer.Start();
    }

    private void StopTabDragPreview()
    {
        _tabDragPreviewTimer.Stop();
        TabDragPreviewPopup.IsOpen = false;
        TabDragPreviewText.Text = string.Empty;
        TabDragPreviewIcon.Source = null;
    }

    private void UpdateTabDragPreviewPosition()
    {
        if (!TabDragPreviewPopup.IsOpen || !GetCursorPos(out var cursor))
        {
            return;
        }

        var point = PointFromScreen(new Point(cursor.X, cursor.Y));
        TabDragPreviewPopup.HorizontalOffset = point.X + 14;
        TabDragPreviewPopup.VerticalOffset = point.Y + 18;
    }

    private static ImageSource? TryCreateFaviconImage(string? source)
    {
        if (TryCreateImageFromUriString(source, out var image))
        {
            return image;
        }

        return TryCreateImageFromUriString(SiteViewModel.DefaultFaviconSource, out var fallback) ? fallback : null;
    }

    private static bool TryCreateImageFromUriString(string? source, out ImageSource? image)
    {
        image = null;
        if (string.IsNullOrWhiteSpace(source) || !Uri.TryCreate(source, UriKind.Absolute, out var uri))
        {
            return false;
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = uri;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.EndInit();
            bitmap.Freeze();
            image = bitmap;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async void WebViewHostGrid_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || _viewModel.SelectedSite is null)
        {
            return;
        }

        if (_viewModel.SelectedSite.State == SiteLifecycleState.Suspended)
        {
            await ToggleMiddleActiveSuspendAsync("middle-toggle-freeze-webview");
            e.Handled = true;
            return;
        }

        if (!TryGetActiveHandle(_viewModel.SelectedSite.SiteId, out var webView)
            || webView.Control.CoreWebView2 is null
            || !IsAutoScrollAllowed(_viewModel.SelectedSite.Url))
        {
            return;
        }

        _isAutoScrollMode = true;
        _autoScrollSite = _viewModel.SelectedSite;
        _autoScrollAnchor = e.GetPosition(WebViewHostGrid);
        WebViewHostGrid.CaptureMouse();
        _autoScrollTimer.Start();
        ShowAutoScrollIndicator(_autoScrollAnchor);
        ShowToast("已啟用中鍵自動捲動。");
        e.Handled = true;
    }

    private void WebViewHostGrid_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_isAutoScrollMode)
        {
            ShowAutoScrollIndicator(_autoScrollAnchor);
        }
    }

    private void WebViewHostGrid_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isAutoScrollMode && e.ChangedButton == MouseButton.Middle)
        {
            StopAutoScrollMode("已關閉中鍵自動捲動。");
            e.Handled = true;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_isAutoScrollMode && e.Key == Key.Escape)
        {
            StopAutoScrollMode("已關閉中鍵自動捲動。");
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F11)
        {
            ToggleFullscreen();
            e.Handled = true;
        }
    }

    private void ToggleFullscreen()
    {
        _isFullscreen = !_isFullscreen;
        if (_isFullscreen)
        {
            _savedTopStripHeight = TopStripRow.Height;
            _savedCommandHeight = CommandRow.Height;
            TopStripRow.Height = new GridLength(0);
            CommandRow.Height = new GridLength(0);
            WindowState = WindowState.Maximized;
            ShowToast("已進入全螢幕（F11 可切回）。");
            return;
        }

        TopStripRow.Height = _savedTopStripHeight;
        CommandRow.Height = _savedCommandHeight;
        if (!_isToolbarCollapsed)
        {
            CommandRow.Height = new GridLength(52);
        }

        ShowToast("已退出全螢幕。");
    }

    private async void SampleTimer_Tick(object? sender, EventArgs e)
    {
        foreach (var site in _viewModel.Sites.Where(x => x.BrowserProcessId is not null))
        {
            var sample = _resourceSampler.TrySample(site.BrowserProcessId!.Value, ResolveAttribution(site.BrowserProcessId));
            if (sample is null)
            {
                continue;
            }

            site.ResourceSummary = $"WS {sample.WorkingSetBytes / (1024 * 1024)}MB / CPU {sample.CpuPercent:F1}%";
            UpdateDiagnostics(site, sample.Attribution);

            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: "ResourceSample",
                ProcessId: sample.ProcessId,
                SuspendFlag: site.IsSuspended,
                MemoryTarget: site.MemoryTarget.ToString(),
                Attribution: sample.Attribution,
                Message: site.ResourceSummary,
                Timestamp: sample.Timestamp));
        }
    }

    private async Task<bool> TransitionSiteAsync(SiteViewModel site, SiteLifecycleState target, string reason, string? idempotencyKey = null)
    {
        var gate = GetSiteLock(site.SiteId);
        await gate.WaitAsync();
        try
        {
            var begin = _lifecycleAppService.BeginTransition(site.SiteId, site.State, target, idempotencyKey);
            var check = begin.Transition;
            if (!check.IsAllowed)
            {
                ShowToast(check.Reason ?? "狀態轉移被阻擋。", true);
                return false;
            }

            var operationId = begin.OperationId;
            var resolvedIdempotencyKey = begin.NormalizedIdempotencyKey;
            if (begin.IsDuplicate)
            {
                await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                    EventType: "Recovery",
                    StateFrom: check.From.ToString(),
                    StateTo: target.ToString(),
                    ActionTaken: "idempotency-duplicate-skip",
                    Message: $"duplicate transition request skipped. reason={reason}",
                    OperationId: operationId,
                    IdempotencyKey: resolvedIdempotencyKey,
                    TransitionPhase: "duplicate"));
                return site.State == target;
            }

            var now = DateTimeOffset.UtcNow;
            ApplySiteProjectionWrite(site, vm =>
            {
                vm.IntendedState = target;
                vm.LastTransitionIntentUtc = now;
                vm.LastTransitionOperationId = operationId;
                vm.LastTransitionIdempotencyKey = resolvedIdempotencyKey ?? string.Empty;
                vm.LastEventUtc = now;
            });
            UpdateDiagnostics(site, ResolveAttribution(site.BrowserProcessId));

            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: "StateTransition",
                StateFrom: check.From.ToString(),
                StateTo: target.ToString(),
                ActionTaken: "transition-intent",
                Message: reason,
                OperationId: operationId,
                IdempotencyKey: resolvedIdempotencyKey,
                TransitionPhase: "intent",
                Timestamp: now));

            if (target == SiteLifecycleState.Unplugged)
            {
                UnplugSite(site, "transition-unplug");
            }
            else
            {
                var retriedRecreate = false;
                var suspendSoftRetries = 0;
                while (true)
                {
                    SiteWebViewHandle handle;
                    try
                    {
                        handle = await EnsureWebViewAsync(site, lockAlreadyHeld: true);
                    }
                    catch (Exception ex)
                    {
                        ApplySiteProjectionWrite(site, vm =>
                        {
                            vm.IntendedState = null;
                            vm.LastError = $"ensure-webview-failed: {ex.Message}";
                        });
                        await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                            EventType: "Error",
                            StateTo: target.ToString(),
                            ErrorKind: "ensure-webview-failed",
                            ActionTaken: reason,
                            Message: ex.Message,
                            ExceptionKind: ex.GetType().Name));
                        return false;
                    }
                    var apply = await WebViewLifecycleService.ApplyAsync(handle.Control.CoreWebView2, target);
                    if (apply.Success)
                    {
                        ApplySiteProjectionWrite(site, vm =>
                        {
                            vm.IsSuspended = apply.IsSuspended;
                            vm.MemoryTarget = apply.MemoryTarget;
                            vm.BrowserProcessId = (int)handle.Control.CoreWebView2.BrowserProcessId;
                        });
                        break;
                    }

                    var exceptionKind = apply.ErrorKind.ToString();
                    var isDisposedLike = target == SiteLifecycleState.Suspended && IsDisposedLikeApplyError(apply.ErrorKind);
                    if (isDisposedLike && !retriedRecreate)
                    {
                        retriedRecreate = true;
                        _recreatingSites.Add(site.SiteId);
                        EvictWebView(site.SiteId, "stale-webview-evicted", apply.Error, exceptionKind);

                        await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                            EventType: "Recovery",
                            StateTo: target.ToString(),
                            ErrorKind: "state-apply-failed",
                            ActionTaken: "suspend-retry-recreate",
                            Message: apply.Error,
                            WebViewInstanceId: handle.InstanceId.ToString("N"),
                            ExceptionKind: exceptionKind,
                            OperationId: operationId,
                            IdempotencyKey: resolvedIdempotencyKey,
                            TransitionPhase: "apply-retry"));
                        continue;
                    }

                    var isSuspendReturnedFalse = target == SiteLifecycleState.Suspended
                        && apply.ErrorKind == WebViewApplyErrorKind.SuspendReturnedFalse;
                    if (isSuspendReturnedFalse && suspendSoftRetries < SuspendSoftRetryMaxAttempts - 1)
                    {
                        suspendSoftRetries++;
                        await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                            EventType: "Recovery",
                            StateTo: target.ToString(),
                            ErrorKind: "state-apply-failed",
                            ActionTaken: "suspend-retry-soft",
                            Message: $"TrySuspendAsync returned false. retry={suspendSoftRetries}/{SuspendSoftRetryMaxAttempts - 1}",
                            WebViewInstanceId: handle.InstanceId.ToString("N"),
                            ExceptionKind: apply.ErrorKind.ToString(),
                            OperationId: operationId,
                            IdempotencyKey: resolvedIdempotencyKey,
                            TransitionPhase: "apply-retry"));

                        await Task.Delay(SuspendSoftRetryDelayMs);
                        continue;
                    }

                    ApplySiteProjectionWrite(site, vm =>
                    {
                        vm.LastError = apply.Error ?? "state apply failed";
                        vm.IntendedState = null;
                    });
                    UpdateDiagnostics(site, ResolveAttribution(site.BrowserProcessId));
                    ShowToast($"狀態切換失敗：{site.LastError}", true);
                    await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                        EventType: "Error",
                        StateTo: target.ToString(),
                        ErrorKind: "state-apply-failed",
                        ActionTaken: reason,
                        Message: apply.Error,
                        WebViewInstanceId: handle.InstanceId.ToString("N"),
                        ExceptionKind: exceptionKind,
                        OperationId: operationId,
                        IdempotencyKey: resolvedIdempotencyKey,
                        TransitionPhase: "failed"));
                    return false;
                }
            }

            var shouldRevealInForeground = target == SiteLifecycleState.Active
                && !reason.StartsWith("combat-", StringComparison.OrdinalIgnoreCase);

            ApplySiteProjectionWrite(site, vm =>
            {
                vm.State = target;
                if (target == SiteLifecycleState.Active)
                {
                    vm.LastActiveUtc = DateTimeOffset.UtcNow;
                }

                vm.LastEventUtc = DateTimeOffset.UtcNow;
                vm.LastTransitionCommitUtc = vm.LastEventUtc;
                vm.LastTransitionOperationId = operationId;
                vm.LastTransitionIdempotencyKey = resolvedIdempotencyKey ?? string.Empty;
                vm.IntendedState = null;
                vm.LastError = string.Empty;
            });
            _lifecycleAppService.CommitTransition(site.SiteId, resolvedIdempotencyKey);

            if (target == SiteLifecycleState.Active && shouldRevealInForeground)
            {
                ShowSelectedWebView(site.SiteId);
            }

            UpdateDiagnostics(site, ResolveAttribution(site.BrowserProcessId));
            UpdateSelectedStateIndicator();
            UpdateEmptyHintVisibility();
            PersistSettings();

            var webViewInstanceId = TryGetActiveHandle(site.SiteId, out var liveHandle)
                ? liveHandle.InstanceId.ToString("N")
                : null;

            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: "StateTransition",
                StateFrom: check.From.ToString(),
                StateTo: target.ToString(),
                ActionTaken: reason,
                Message: "transition-committed",
                WebViewInstanceId: webViewInstanceId,
                OperationId: operationId,
                IdempotencyKey: resolvedIdempotencyKey,
                TransitionPhase: "committed"));
            return true;
        }
        finally
        {
            _recreatingSites.Remove(site.SiteId);
            gate.Release();
        }
    }

    private async Task<SiteWebViewHandle> EnsureWebViewAsync(SiteViewModel site, bool lockAlreadyHeld = false)
    {
        if (!lockAlreadyHeld)
        {
            var gate = GetSiteLock(site.SiteId);
            await gate.WaitAsync();
            try
            {
                return await EnsureWebViewAsync(site, lockAlreadyHeld: true);
            }
            finally
            {
                gate.Release();
            }
        }

        if (_webViews.TryGetValue(site.SiteId, out var existing) && IsWebViewValid(existing.Control))
        {
            return existing;
        }

        if (_webViews.ContainsKey(site.SiteId))
        {
            EvictWebView(site.SiteId, "stale-webview-evicted", "cached instance failed validation", "DisposedInvalidOperation");
        }

        var webView = new WebView2
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Visibility = Visibility.Collapsed,
            DefaultBackgroundColor = System.Drawing.Color.FromArgb(8, 20, 36),
        };
        WebViewHostGrid.Children.Insert(0, webView);

        try
        {
            var envLease = await _environmentPool.GetEnvironmentLeaseAsync(site.SiteId, _viewModel.IsolationMode, _settings.SharedProfileFolderName);
            await webView.EnsureCoreWebView2Async(envLease.Environment);
            EnsureEnvironmentSubscription(envLease);

            var handle = new SiteWebViewHandle
            {
                SiteId = site.SiteId,
                InstanceId = Guid.NewGuid(),
                Generation = _generationTracker.Next(site.SiteId),
                EnvironmentKey = envLease.EnvironmentKey,
                Control = webView
            };

        handle.ProcessFailedHandler = async (_, args) =>
        {
            if (!await ValidateCurrentInstanceOrDropAsync(site, handle.InstanceId, handle.Generation, "ProcessFailed"))
            {
                return;
            }

            await Dispatcher.InvokeAsync(async () =>
                await HandleProcessFailedAsync(site, args, handle.InstanceId, handle.Generation, handle.EnvironmentKey));
        };
        webView.CoreWebView2.ProcessFailed += handle.ProcessFailedHandler;

        handle.HistoryChangedHandler = async (_, _) =>
        {
            if (!await ValidateCurrentInstanceOrDropAsync(site, handle.InstanceId, handle.Generation, "HistoryChanged"))
            {
                return;
            }

            await Dispatcher.InvokeAsync(UpdateNavigationButtonsState);
        };
        webView.CoreWebView2.HistoryChanged += handle.HistoryChangedHandler;

        handle.FaviconChangedHandler = async (_, _) =>
        {
            if (!await ValidateCurrentInstanceOrDropAsync(site, handle.InstanceId, handle.Generation, "FaviconChanged"))
            {
                return;
            }

            await UpdateSiteFaviconAsync(site, webView.CoreWebView2, handle.InstanceId, handle.Generation);
        };
        webView.CoreWebView2.FaviconChanged += handle.FaviconChangedHandler;

        handle.ContextMenuRequestedHandler = (_, args) =>
        {
            if (!IsCurrentInstance(site.SiteId, handle.InstanceId, handle.Generation))
            {
                _ = LogStaleCallbackDroppedAsync(site, handle.InstanceId, handle.Generation, "ContextMenuRequested");
                return;
            }

            try
            {
                var translateItem = webView.CoreWebView2.Environment.CreateContextMenuItem(
                    "翻譯這一頁",
                    null,
                    CoreWebView2ContextMenuItemKind.Command);

                translateItem.CustomItemSelected += async (_, _) => await Dispatcher.InvokeAsync(async () => await TranslateCurrentPageAsync(site));
                args.MenuItems.Insert(0, translateItem);
            }
            catch
            {
                // Ignore menu injection errors; keep default browser behavior.
            }
        };
        webView.CoreWebView2.ContextMenuRequested += handle.ContextMenuRequestedHandler;

        handle.NavigationCompletedHandler = async (_, args) =>
        {
            if (!await ValidateCurrentInstanceOrDropAsync(site, handle.InstanceId, handle.Generation, "NavigationCompleted"))
            {
                return;
            }

            if (Uri.TryCreate(webView.CoreWebView2.Source, UriKind.Absolute, out var currentUri))
            {
                ApplySiteProjectionWrite(site, vm => vm.Url = currentUri);
            }

            await UpdateSiteFaviconAsync(site, webView.CoreWebView2, handle.InstanceId, handle.Generation);

            await Dispatcher.InvokeAsync(() =>
            {
                UpdateNavigationButtonsState();
                if (_viewModel.SelectedSite?.SiteId == site.SiteId)
                {
                    UrlInputTextBox.Text = site.Url.AbsoluteUri;
                    UpdateEmptyHintVisibility();
                }
            });
            var eventType = args.IsSuccess ? "Navigation" : "Error";
            var err = args.IsSuccess ? null : args.WebErrorStatus.ToString();
            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: eventType,
                ErrorKind: err,
                ActionTaken: "navigation-completed",
                Message: args.IsSuccess ? "ok" : "navigation-failed",
                WebViewInstanceId: handle.InstanceId.ToString("N"),
                ExceptionKind: err is null ? null : "NavigationFailed"));
        };
        webView.CoreWebView2.NavigationCompleted += handle.NavigationCompletedHandler;

            webView.CoreWebView2.Navigate(site.Url.AbsoluteUri);
            ApplySiteProjectionWrite(site, vm => vm.BrowserProcessId = (int)webView.CoreWebView2.BrowserProcessId);
            _webViews[site.SiteId] = handle;
            UpdateDiagnostics(site, ResolveAttribution(site.BrowserProcessId));
            return handle;
        }
        catch
        {
            WebViewHostGrid.Children.Remove(webView);
            try
            {
                webView.Dispose();
            }
            catch
            {
                // Ignore dispose race.
            }

            throw;
        }
    }

    private void EnsureEnvironmentSubscription(WebViewEnvironmentPool.EnvironmentLease lease)
    {
        if (_subscribedEnvironmentKeys.Contains(lease.EnvironmentKey))
        {
            return;
        }

        _subscribedEnvironmentKeys.Add(lease.EnvironmentKey);
        lease.Environment.BrowserProcessExited += async (_, args) =>
        {
            await Dispatcher.InvokeAsync(async () =>
                await HandleBrowserProcessExitedAsync(lease.EnvironmentKey, args.BrowserProcessId, args.BrowserProcessExitKind));
        };
    }

    private async Task HandleBrowserProcessExitedAsync(string environmentKey, uint browserProcessId, CoreWebView2BrowserProcessExitKind exitKind)
    {
        var pid = browserProcessId > int.MaxValue ? (int?)null : (int)browserProcessId;
        if (exitKind != CoreWebView2BrowserProcessExitKind.Failed)
        {
            await _telemetryAppService.WriteEnvironmentEventAsync(new EnvironmentTelemetryWriteRequest(
                EventType: "ProcessEvent",
                WorkspaceId: "environment",
                ErrorKind: exitKind.ToString(),
                ActionTaken: "browser-process-exited-normal-observe",
                Message: "browser-process-exited",
                ProcessId: pid,
                Attribution: "environment",
                EnvironmentKey: environmentKey));
            return;
        }

        var coordination = _recoveryAppService.BeginEnvironmentCoordination(environmentKey, DateTimeOffset.UtcNow);

        await _telemetryAppService.WriteEnvironmentEventAsync(new EnvironmentTelemetryWriteRequest(
            EventType: "ProcessEvent",
            WorkspaceId: "environment",
            ErrorKind: exitKind.ToString(),
            ActionTaken: coordination.ActionTaken,
            Message: "browser-process-exited",
            OperationId: coordination.OperationId,
            ProcessId: pid,
            Attribution: "environment",
            EnvironmentKey: environmentKey));

        if (!coordination.Accepted)
        {
            return;
        }

        await RecoverEnvironmentFailureAsync(
            environmentKey,
            coordination.OperationId,
            "browser-process-exited",
            pid,
            null,
            exitKind.ToString(),
            null);
    }

    private async Task RecoverEnvironmentFailureAsync(
        string environmentKey,
        string operationId,
        string source,
        int? browserProcessId,
        string? processFailedKind,
        string? browserExitKind,
        string? triggerInstanceId)
    {
        var guardAcquired = false;
        var recoverySucceeded = false;
        try
        {
            var guardResult = _recoveryAppService.TryAcquireEnvironmentRecreate(environmentKey, DateTimeOffset.UtcNow);
            if (!guardResult.Allowed)
            {
                await _telemetryAppService.WriteEnvironmentEventAsync(new EnvironmentTelemetryWriteRequest(
                    EventType: "Recovery",
                    WorkspaceId: "environment",
                    ErrorKind: processFailedKind ?? browserExitKind,
                    ActionTaken: guardResult.ActionTaken,
                    Message: $"source={source}; recentAttempts={guardResult.RecentAttempts}",
                    WebViewInstanceId: triggerInstanceId,
                    OperationId: operationId,
                    TransitionPhase: "suppressed",
                    ProcessId: browserProcessId,
                    Attribution: "environment",
                    EnvironmentKey: environmentKey));
                ShowToast("已抑制環境級重建（冷卻中）。");
                recoverySucceeded = true;
                return;
            }

            guardAcquired = true;
            if (guardResult.Delay > TimeSpan.Zero)
            {
                await Task.Delay(guardResult.Delay);
            }

            var affected = _webViews.Values
                .Where(x => string.Equals(x.EnvironmentKey, environmentKey, StringComparison.Ordinal))
                .Select(x => _viewModel.FindSite(x.SiteId))
                .Where(x => x is not null)
                .Cast<SiteViewModel>()
                .DistinctBy(x => x.SiteId)
                .Select(x => (Site: x, TargetState: x.State))
                .ToList();

            if (affected.Count == 0)
            {
                recoverySucceeded = true;
                return;
            }

            foreach (var entry in affected)
            {
                UnplugSite(entry.Site, $"{source}-evict");
            }

            var recovered = 0;
            foreach (var entry in affected)
            {
                if (entry.TargetState == SiteLifecycleState.Unplugged)
                {
                    continue;
                }

                var keyActive = $"k1:{operationId}:{entry.Site.SiteId:N}:active";
                var opened = await TransitionSiteAsync(entry.Site, SiteLifecycleState.Active, $"{source}-active", keyActive);
                if (!opened)
                {
                    continue;
                }

                if (entry.TargetState != SiteLifecycleState.Active)
                {
                    var keyState = $"k1:{operationId}:{entry.Site.SiteId:N}:{entry.TargetState}";
                    await TransitionSiteAsync(entry.Site, entry.TargetState, $"{source}-restore-state", keyState);
                }

                recovered++;
            }

            recoverySucceeded = recovered > 0;
            ShowToast($"已完成環境級復原：{recovered}/{affected.Count} 個站點。");
            await _telemetryAppService.WriteEnvironmentEventAsync(new EnvironmentTelemetryWriteRequest(
                EventType: "Recovery",
                WorkspaceId: "environment",
                ErrorKind: processFailedKind ?? browserExitKind,
                ActionTaken: "k1-env-recovery-committed",
                Message: $"source={source}; recovered={recovered}/{affected.Count}; triggerInstance={triggerInstanceId ?? "n/a"}",
                WebViewInstanceId: triggerInstanceId,
                OperationId: operationId,
                TransitionPhase: "committed",
                ProcessId: browserProcessId,
                Attribution: "environment",
                EnvironmentKey: environmentKey));
        }
        finally
        {
            if (guardAcquired)
            {
                _recoveryAppService.ReportEnvironmentRecreateResult(environmentKey, recoverySucceeded, DateTimeOffset.UtcNow);
            }
            _recoveryAppService.CompleteEnvironmentCoordination(environmentKey, DateTimeOffset.UtcNow);
        }
    }

    private async Task TranslateCurrentPageAsync(SiteViewModel site)
    {
        if (!TryGetActiveHandle(site.SiteId, out var handle) || handle.Control.CoreWebView2 is null)
        {
            ShowToast("翻譯失敗：找不到目前網站。", true);
            return;
        }

        var source = site.Url?.AbsoluteUri ?? handle.Control.CoreWebView2.Source;
        if (!Uri.TryCreate(source, UriKind.Absolute, out var sourceUri))
        {
            ShowToast("翻譯失敗：目前網址無效。", true);
            return;
        }

        var translateUri = _navigationAppService.BuildTranslateUri(sourceUri, "zh-TW");
        handle.Control.CoreWebView2.Navigate(translateUri.AbsoluteUri);
        site.Url = translateUri;
        await TransitionSiteAsync(site, SiteLifecycleState.Active, "context-translate-page");
        ShowToast("已啟用翻譯這一頁。");
    }

    private async Task HandleProcessFailedAsync(
        SiteViewModel site,
        CoreWebView2ProcessFailedEventArgs args,
        Guid instanceId,
        int generation,
        string environmentKey)
    {
        var kind = args.ProcessFailedKind;
        var shouldRecoverEnvironment = false;
        var shouldSiteRecreate = false;
        var shouldNotifyReload = false;
        var recentRenderFailures = 0;
        var recentUnresponsiveFailures = 0;
        var failedFrameCount = 0;
        var recreateTargetState = SiteLifecycleState.Active;
        var recreateFlowTag = "k2";
        var recentFailuresForEscalation = 0;
        var processActionTaken = "process-failed";
        var dispatchMessage = "recovery-dispatch";

        var gate = GetSiteLock(site.SiteId);
        await gate.WaitAsync();
        try
        {
            if (!IsCurrentInstance(site.SiteId, instanceId, generation))
            {
                await LogStaleCallbackDroppedAsync(site, instanceId, generation, "HandleProcessFailedAsync");
                return;
            }

            ApplySiteProjectionWrite(site, vm => vm.LastError = $"ProcessFailed: {kind}");
            UpdateDiagnostics(site, ResolveAttribution(site.BrowserProcessId));
            ShowToast($"網站進程異常：{site.DisplayName}（{kind}）", true);

            try
            {
                failedFrameCount = args.FrameInfosForFailedProcess?.Count ?? 0;
            }
            catch
            {
                failedFrameCount = 0;
            }

            if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                shouldRecoverEnvironment = true;
                processActionTaken = "k1-defer-env-coordinator";
                dispatchMessage = "browser-process-exited";
            }
            else if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited)
            {
                recentRenderFailures = _recoveryAppService.RecordRenderProcessExit(site.SiteId, DateTimeOffset.UtcNow);
                var shouldEscalateRecreate = recentRenderFailures >= 3;
                recreateTargetState = site.State == SiteLifecycleState.Unplugged ? SiteLifecycleState.Active : site.State;

                if (TryGetActiveHandle(site.SiteId, out var renderHandle) && renderHandle.Control.CoreWebView2 is not null)
                {
                    try
                    {
                        renderHandle.Control.CoreWebView2.Reload();
                        shouldNotifyReload = true;
                        processActionTaken = shouldEscalateRecreate ? "k2-reload-then-recreate" : "k2-reload";
                    }
                    catch (Exception ex)
                    {
                        shouldSiteRecreate = true;
                        processActionTaken = "k2-reload-threw-recreate";
                        dispatchMessage = $"reload-threw:{ex.GetType().Name}";
                    }
                }
                else
                {
                    shouldSiteRecreate = true;
                    processActionTaken = "k2-missing-handle-recreate";
                }

                if (shouldEscalateRecreate)
                {
                    shouldSiteRecreate = true;
                    recentFailuresForEscalation = recentRenderFailures;
                }

                dispatchMessage = $"{dispatchMessage}; recentFailures={recentRenderFailures}";
            }
            else if (kind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
            {
                recentUnresponsiveFailures = _recoveryAppService.RecordUnresponsive(site.SiteId, DateTimeOffset.UtcNow);
                var isStillActive = args.ExitCode == 259;
                recreateTargetState = site.State == SiteLifecycleState.Unplugged ? SiteLifecycleState.Active : site.State;
                recreateFlowTag = "k4";

                if (TryGetActiveHandle(site.SiteId, out var unresponsiveHandle) && unresponsiveHandle.Control.CoreWebView2 is not null)
                {
                    try
                    {
                        unresponsiveHandle.Control.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                        ApplySiteProjectionWrite(site, vm => vm.MemoryTarget = MemoryTargetMode.Low);
                        processActionTaken = "k4-unresponsive-degrade";
                    }
                    catch (Exception ex)
                    {
                        processActionTaken = "k4-unresponsive-degrade-failed";
                        dispatchMessage = $"{dispatchMessage}; degrade-threw:{ex.GetType().Name}";
                    }
                }
                else
                {
                    processActionTaken = "k4-unresponsive-no-handle";
                }

                if (recentUnresponsiveFailures >= 3)
                {
                    shouldSiteRecreate = true;
                    recentFailuresForEscalation = recentUnresponsiveFailures;
                    processActionTaken = "k4-unresponsive-escalate-recreate";
                }

                dispatchMessage = $"{dispatchMessage}; exitCode={args.ExitCode}; stillActive={isStillActive}; recentUnresponsive={recentUnresponsiveFailures}";
            }
            else if (kind == CoreWebView2ProcessFailedKind.GpuProcessExited)
            {
                processActionTaken = "k5-gpu-observe-degrade";
                dispatchMessage = "broadcast-gpu-exited; observe-only";
                if (TryGetActiveHandle(site.SiteId, out var gpuHandle) && gpuHandle.Control.CoreWebView2 is not null)
                {
                    try
                    {
                        gpuHandle.Control.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                        ApplySiteProjectionWrite(site, vm => vm.MemoryTarget = MemoryTargetMode.Low);
                        dispatchMessage = $"{dispatchMessage}; lowmem-applied=true";
                    }
                    catch (Exception ex)
                    {
                        dispatchMessage = $"{dispatchMessage}; lowmem-applied=false; degrade-threw:{ex.GetType().Name}";
                    }
                }
                else
                {
                    dispatchMessage = $"{dispatchMessage}; lowmem-applied=false; no-handle";
                }
            }
            else if (kind == CoreWebView2ProcessFailedKind.UtilityProcessExited)
            {
                processActionTaken = "k6-utility-observe-degrade";
                dispatchMessage = $"broadcast-utility-exited; observe-only; processDescription={args.ProcessDescription}";
            }
            else if (kind == CoreWebView2ProcessFailedKind.FrameRenderProcessExited)
            {
                dispatchMessage = $"frameCount={failedFrameCount}; topLevelState={site.State}";
                if (TryGetActiveHandle(site.SiteId, out var frameHandle) && frameHandle.Control.CoreWebView2 is not null)
                {
                    try
                    {
                        frameHandle.Control.CoreWebView2.Reload();
                        shouldNotifyReload = true;
                        processActionTaken = "k3-minimal-reload";
                    }
                    catch (Exception ex)
                    {
                        processActionTaken = "k3-minimal-reload-failed-observe";
                        dispatchMessage = $"{dispatchMessage}; reload-threw:{ex.GetType().Name}";
                    }
                }
                else
                {
                    processActionTaken = "k3-observe-no-handle";
                }
            }
            else if (TryGetActiveHandle(site.SiteId, out var handle) && handle.Control.CoreWebView2 is not null)
            {
                handle.Control.CoreWebView2.Reload();
                shouldNotifyReload = true;
                processActionTaken = "process-failed-reload";
            }
            else
            {
                processActionTaken = "process-failed-no-handle";
            }

            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: "ProcessEvent",
                ErrorKind: kind.ToString(),
                ActionTaken: processActionTaken,
                Message: dispatchMessage,
                WebViewInstanceId: instanceId.ToString("N"),
                ExceptionKind: "ProcessFailed",
                EnvironmentKey: environmentKey));
        }
        finally
        {
            gate.Release();
        }

        if (shouldRecoverEnvironment)
        {
            var coordination = _recoveryAppService.BeginEnvironmentCoordination(environmentKey, DateTimeOffset.UtcNow);

            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: "ProcessEvent",
                ErrorKind: kind.ToString(),
                ActionTaken: coordination.ActionTaken,
                Message: "process-failed-browser-exited",
                WebViewInstanceId: instanceId.ToString("N"),
                OperationId: coordination.OperationId,
                EnvironmentKey: environmentKey));

            if (coordination.Accepted)
            {
                await RecoverEnvironmentFailureAsync(
                    environmentKey,
                    coordination.OperationId,
                    "process-failed-browser-exited",
                    site.BrowserProcessId,
                    kind.ToString(),
                    null,
                    instanceId.ToString("N"));
            }
            else
            {
                ShowToast("已由另一條流程處理環境級復原。");
            }

            return;
        }

        if (shouldSiteRecreate)
        {
            var guardResult = _recoveryAppService.TryAcquireSiteRecreate(site.SiteId, DateTimeOffset.UtcNow);
            if (!guardResult.Allowed)
            {
                await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                    EventType: "Recovery",
                    StateTo: recreateTargetState.ToString(),
                    ErrorKind: kind.ToString(),
                    ActionTaken: guardResult.ActionTaken,
                    Message: $"flow={recreateFlowTag}; recentAttempts={guardResult.RecentAttempts}",
                    WebViewInstanceId: instanceId.ToString("N"),
                    TransitionPhase: "suppressed",
                    EnvironmentKey: environmentKey));
                ShowToast("已抑制重建（頻率過高，稍後自動恢復策略再試）。");
                return;
            }

            if (guardResult.Delay > TimeSpan.Zero)
            {
                await Task.Delay(guardResult.Delay);
            }

            var operationId = Guid.NewGuid().ToString("N");
            var baseKey = $"{recreateFlowTag}:{site.SiteId:N}:{instanceId:N}:{generation}:{recentFailuresForEscalation}";
            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: "Recovery",
                StateTo: recreateTargetState.ToString(),
                ErrorKind: kind.ToString(),
                ActionTaken: $"{recreateFlowTag}-site-recreate-dispatch",
                Message: $"recentFailures={recentFailuresForEscalation}",
                WebViewInstanceId: instanceId.ToString("N"),
                OperationId: operationId,
                TransitionPhase: "intent",
                EnvironmentKey: environmentKey));

            var recreateSucceeded = false;
            try
            {
                await TransitionSiteAsync(site, SiteLifecycleState.Unplugged, $"recover-{recreateFlowTag}-unplug", $"{baseKey}:unplug");
                var opened = await TransitionSiteAsync(site, SiteLifecycleState.Active, $"recover-{recreateFlowTag}-active", $"{baseKey}:active");
                if (opened && recreateTargetState != SiteLifecycleState.Active)
                {
                    await TransitionSiteAsync(site, recreateTargetState, $"recover-{recreateFlowTag}-restore", $"{baseKey}:restore:{recreateTargetState}");
                }

                if (opened)
                {
                    _recoveryAppService.ClearSite(site.SiteId);
                    ShowToast($"已完成復原：重建網站進程（{recreateFlowTag.ToUpperInvariant()}）。");
                    recreateSucceeded = true;
                }
                else
                {
                    ShowToast($"{kind} 復原失敗，請手動重新整理。", true);
                }
            }
            finally
            {
                _recoveryAppService.ReportSiteRecreateResult(site.SiteId, recreateSucceeded, DateTimeOffset.UtcNow);
            }

            return;
        }

        if (shouldNotifyReload)
        {
            if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited)
            {
                ShowToast($"已嘗試復原：重新載入（近期 {recentRenderFailures} 次渲染故障）。");
            }
            else if (kind == CoreWebView2ProcessFailedKind.FrameRenderProcessExited)
            {
                ShowToast($"已執行最小化復原：重載主頁（子框架 {failedFrameCount}）。");
            }
            else if (kind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
            {
                ShowToast($"已執行降級：LowMem（近期 unresponsive {recentUnresponsiveFailures} 次）。");
            }
            else
            {
                ShowToast("已嘗試復原：重新載入。");
            }
        }
    }

    private async Task OpenSitesFromItemsAsync(IReadOnlyList<SiteListExchangeItem> items, string reason)
    {
        var opened = 0;
        SiteViewModel? first = null;

        foreach (var item in items)
        {
            var uri = _navigationAppService.TryBuildUri(item.Url);
            if (uri is null)
            {
                continue;
            }

            var workspace = string.IsNullOrWhiteSpace(item.WorkspaceId) ? "default" : item.WorkspaceId.Trim();
            var site = _viewModel.Sites.FirstOrDefault(x => x.Url.AbsoluteUri.Equals(uri.AbsoluteUri, StringComparison.OrdinalIgnoreCase)
                                                             && x.WorkspaceId.Equals(workspace, StringComparison.OrdinalIgnoreCase))
                       ?? _viewModel.AddSite(new SiteContainerRecord
                       {
                           SiteId = Guid.NewGuid(),
                           WorkspaceId = workspace,
                           DisplayName = string.IsNullOrWhiteSpace(item.Name) ? uri.Host : item.Name.Trim(),
                           Url = uri,
                           State = SiteLifecycleState.Unplugged,
                           MemoryTarget = MemoryTargetMode.Unknown,
                       });

            site.IsPinned = item.IsPinned;
            _viewModel.RefreshSitesView();

            if (first is null)
            {
                first = site;
                _viewModel.SelectedSite = site;
                SitesListBox.SelectedItem = site;
                await TransitionSiteAsync(site, SiteLifecycleState.Active, reason);
            }
            else
            {
                await TransitionSiteAsync(site, SiteLifecycleState.KeepAliveLowMem, reason);
            }
            opened++;
        }

        ShowToast(opened == 0 ? "輸入內容沒有可用網址。" : $"已開啟 {opened} 個網站。");
        UpdateEmptyHintVisibility();
    }

    private async void ExportSiteListButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON (*.json)|*.json|All files (*.*)|*.*",
            FileName = $"goodweb-sites-{DateTime.Now:yyyyMMdd-HHmmss}.json",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var doc = new SiteListExchangeDocument
        {
            Sites = _viewModel.Sites.Select(x => new SiteListExchangeItem
            {
                Name = x.DisplayName,
                Url = x.Url.AbsoluteUri,
                WorkspaceId = x.WorkspaceId,
                IsPinned = x.IsPinned,
            }).ToList()
        };

        await File.WriteAllTextAsync(dialog.FileName, JsonSerializer.Serialize(doc, _exchangeJsonOptions));
        ShowToast($"Exported {_viewModel.Sites.Count} sites to local file.");
    }

    private async void ImportOpenAllSitesButton_Click(object sender, RoutedEventArgs e)
    {
        var chromeExportDir = ResolveChromeExportDirectory();
        var dialog = new OpenFileDialog
        {
            Filter = "可匯入站點檔 (*.json;*.html;*.htm)|*.json;*.html;*.htm|GoodWeb JSON (*.json)|*.json|Chrome 書籤 HTML (*.html;*.htm)|*.html;*.htm|All files (*.*)|*.*",
            InitialDirectory = chromeExportDir,
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var content = await File.ReadAllTextAsync(dialog.FileName);
            var importedSites = ParseImportSites(dialog.FileName, content);
            if (importedSites.Count == 0)
            {
                ShowToast("匯入檔案沒有站點資料。", true);
                return;
            }

            await OpenSitesFromItemsAsync(importedSites, "import-open-all");
        }
        catch (Exception ex)
        {
            ShowToast($"匯入失敗：{ex.Message}", true);
        }
    }

    private string ResolveChromeExportDirectory()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "ChromeBookExport"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "ChromeBookExport")),
            Path.Combine(Environment.CurrentDirectory, "ChromeBookExport"),
            Path.Combine(Directory.GetCurrentDirectory(), "ChromeBookExport"),
        };

        foreach (var path in candidates)
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                return path;
            }
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    private IReadOnlyList<SiteListExchangeItem> ParseImportSites(string fileName, string content)
    {
        var extension = Path.GetExtension(fileName);
        if (extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
        {
            var doc = JsonSerializer.Deserialize<SiteListExchangeDocument>(content, _exchangeJsonOptions);
            if (doc?.Sites is { Count: > 0 })
            {
                return doc.Sites;
            }

            return [];
        }

        if (extension.Equals(".html", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".htm", StringComparison.OrdinalIgnoreCase))
        {
            return ParseChromeBookmarkHtml(content);
        }

        if (content.IndexOf("NETSCAPE-Bookmark-file-1", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ParseChromeBookmarkHtml(content);
        }

        var fallback = JsonSerializer.Deserialize<SiteListExchangeDocument>(content, _exchangeJsonOptions);
        return fallback?.Sites ?? [];
    }

    private static IReadOnlyList<SiteListExchangeItem> ParseChromeBookmarkHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return [];
        }

        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = new List<SiteListExchangeItem>();
        foreach (Match match in ChromeBookmarkLinkRegex.Matches(html))
        {
            var rawUrl = WebUtility.HtmlDecode(match.Groups["url"].Value).Trim();
            if (string.IsNullOrWhiteSpace(rawUrl) || !seenUrls.Add(rawUrl))
            {
                continue;
            }

            var rawTitle = match.Groups["title"].Value;
            var title = WebUtility.HtmlDecode(HtmlTagRegex.Replace(rawTitle, string.Empty)).Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                title = rawUrl;
            }

            items.Add(new SiteListExchangeItem
            {
                Name = title,
                Url = rawUrl,
                WorkspaceId = "default",
                IsPinned = false,
            });
        }

        return items;
    }

    private async void QuickOpenInputSitesButton_Click(object sender, RoutedEventArgs e)
    {
        var items = (QuickOpenUrlsTextBox.Text ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(x => new SiteListExchangeItem { Name = x, Url = x, WorkspaceId = "default" })
            .ToList();

        if (items.Count == 0)
        {
            ShowToast("請至少輸入一個網址。", true);
            return;
        }

        await OpenSitesFromItemsAsync(items, "quick-input-open-all");
    }

    private async Task FlashFreezeIndicatorAsync(SiteViewModel site)
    {
        site.FreezeFlash = true;
        await Task.Delay(280);
        site.FreezeFlash = false;
    }

    private void UnplugSite(SiteViewModel site, string actionTaken)
    {
        EvictWebView(site.SiteId, actionTaken);

        ApplySiteProjectionWrite(site, vm =>
        {
            vm.BrowserProcessId = null;
            vm.IsSuspended = false;
            vm.MemoryTarget = MemoryTargetMode.Unknown;
            vm.IntendedState = null;
        });
        UpdateDiagnostics(site, ResolveAttribution(site.BrowserProcessId));

        if (_viewModel.SelectedSite?.SiteId == site.SiteId)
        {
            ShowSelectedWebView(Guid.Empty);
        }
    }

    private void ShowSelectedWebView(Guid selectedId)
    {
        foreach (var pair in _webViews)
        {
            pair.Value.Control.Visibility = pair.Key == selectedId ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateNavigationButtonsState();
    }

    private static bool IsAutoScrollAllowed(Uri uri) =>
        uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
        || uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    private void ShowAutoScrollIndicator(Point anchor)
    {
        AutoScrollIndicator.Visibility = Visibility.Visible;
        Canvas.SetLeft(AutoScrollIndicator, Math.Max(0, anchor.X - 13));
        Canvas.SetTop(AutoScrollIndicator, Math.Max(0, anchor.Y - 13));
    }

    private void StopAutoScrollMode(string statusMessage)
    {
        _isAutoScrollMode = false;
        _autoScrollSite = null;
        _autoScrollTimer.Stop();
        _autoScrollScriptBusy = false;
        WebViewHostGrid.ReleaseMouseCapture();
        AutoScrollIndicator.Visibility = Visibility.Collapsed;
        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            ShowToast(statusMessage);
        }
    }

    private async void AutoScrollTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isAutoScrollMode || _autoScrollScriptBusy || _autoScrollSite is null)
        {
            return;
        }

        if (!TryGetActiveHandle(_autoScrollSite.SiteId, out var webView) || webView.Control.CoreWebView2 is null)
        {
            StopAutoScrollMode("找不到 WebView，已停止自動捲動。");
            return;
        }

        var p = Mouse.GetPosition(WebViewHostGrid);
        var dx = p.X - _autoScrollAnchor.X;
        var dy = p.Y - _autoScrollAnchor.Y;
        var sx = ComputeAutoScrollStep(dx);
        var sy = ComputeAutoScrollStep(dy);
        if (Math.Abs(sx) < double.Epsilon && Math.Abs(sy) < double.Epsilon)
        {
            return;
        }

        _autoScrollScriptBusy = true;
        try
        {
            var script = $"window.scrollBy({sx.ToString("0.###", CultureInfo.InvariantCulture)}, {sy.ToString("0.###", CultureInfo.InvariantCulture)});";
            await webView.Control.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch
        {
            StopAutoScrollMode("自動捲動執行失敗。");
        }
        finally
        {
            _autoScrollScriptBusy = false;
        }
    }

    private static double ComputeAutoScrollStep(double delta)
    {
        const double deadZone = 14;
        if (Math.Abs(delta) <= deadZone)
        {
            return 0;
        }

        var scaled = (Math.Abs(delta) - deadZone) * 0.28;
        return Math.Sign(delta) * Math.Min(scaled, 72);
    }

    private void UpdateDiagnostics(SiteViewModel site, string attribution)
    {
        var item = _viewModel.Diagnostics.GetOrCreate(site.SiteId, site.WorkspaceId, site.DisplayName);
        item.State = site.State;
        item.IntendedState = site.IntendedState;
        item.UrlSanitized = SanitizeUrl(site.Url);
        item.IsSuspended = site.IsSuspended;
        item.MemoryTarget = site.MemoryTarget;
        item.Pid = site.BrowserProcessId;
        item.LastError = site.LastError;
        item.LastEventUtc = site.LastEventUtc;
        item.Attribution = attribution;
    }

    private void UpdateToolbarVisualState()
    {
        TopCommandBar.Visibility = _isToolbarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        CommandRow.Height = _isToolbarCollapsed ? new GridLength(0) : new GridLength(52);
        TopBarBubbleSlot.Visibility = _isToolbarCollapsed ? Visibility.Visible : Visibility.Collapsed;
        UpdateOverlayPopupLayout();
        UpdateSelectedStateIndicator();
    }

    private void UpdateSettingsFlyoutVisualState()
    {
        SettingsFlyout.IsOpen = _isSettingsOpen;
    }

    private void UpdateSelectedStateIndicator()
    {
        StopSelectedDotPulse();
        if (_viewModel.SelectedSite is null)
        {
            SelectedStateDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6E7F95"));
            return;
        }

        switch (_viewModel.SelectedSite.State)
        {
            case SiteLifecycleState.Active:
                SelectedStateDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#45E884"));
                break;
            case SiteLifecycleState.Suspended:
                SelectedStateDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#66E8FF"));
                break;
            case SiteLifecycleState.KeepAliveLowMem:
                SelectedStateDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFD86A"));
                StartSelectedDotPulse();
                break;
            default:
                SelectedStateDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6E7F95"));
                break;
        }
    }

    private bool TryGetSelectedCore(out CoreWebView2 core)
    {
        core = null!;
        if (_viewModel.SelectedSite is null)
        {
            return false;
        }

        if (!TryGetActiveHandle(_viewModel.SelectedSite.SiteId, out var webView) || webView.Control.CoreWebView2 is null)
        {
            return false;
        }

        core = webView.Control.CoreWebView2;
        return true;
    }

    private void UpdateNavigationButtonsState()
    {
        var canBack = false;
        var canForward = false;
        if (TryGetSelectedCore(out var core))
        {
            canBack = core.CanGoBack;
            canForward = core.CanGoForward;
        }

        BackNavButton.IsEnabled = canBack;
        ForwardNavButton.IsEnabled = canForward;
    }

    private void StartSelectedDotPulse()
    {
        var animation = new DoubleAnimation
        {
            From = 0.35,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(900),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        _selectedDotPulse = new Storyboard();
        Storyboard.SetTarget(animation, SelectedStateDot);
        Storyboard.SetTargetProperty(animation, new PropertyPath(UIElement.OpacityProperty));
        _selectedDotPulse.Children.Add(animation);
        _selectedDotPulse.Begin(this, true);
    }

    private void StopSelectedDotPulse()
    {
        _selectedDotPulse?.Stop(this);
        _selectedDotPulse = null;
        SelectedStateDot.Opacity = 1;
    }

    private void UpdateEmptyHintVisibility()
    {
        var selected = _viewModel.SelectedSite;
        var shouldShow = _viewModel.Sites.Count == 0
            || selected is null
            || selected.State == SiteLifecycleState.Unplugged
            || selected.Url.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase);
        shouldShow = shouldShow && _isWindowActive;

        if (_isInitialPopupVisible == shouldShow && InitialPagePopup.IsOpen == shouldShow)
        {
            return;
        }

        _isInitialPopupVisible = shouldShow;
        InitialPagePopup.IsOpen = shouldShow;
        if (!shouldShow)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            InitialPageUrlTextBox.Focus();
            InitialPageUrlTextBox.CaretIndex = InitialPageUrlTextBox.Text.Length;
        }, DispatcherPriority.Input);
    }

    private void ShowToast(string message, bool isError = false)
    {
        ToastPopup.IsOpen = _isWindowActive;
        UpdateOverlayPopupLayout();

        var border = new Border
        {
            Background = isError ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#842D3E")) : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#15335A")),
            BorderBrush = isError ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D97790")) : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6FB5FF")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 8),
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, 12),
            Child = new TextBlock
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 360,
            }
        };

        ToastHost.Children.Insert(0, border);
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140));
        var riseIn = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(160));
        border.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        ((TranslateTransform)border.RenderTransform).BeginAnimation(TranslateTransform.YProperty, riseIn);

        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromSeconds(2.2) };
        var riseOut = new DoubleAnimation(0, -14, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromSeconds(2.2) };
        fadeOut.Completed += (_, _) =>
        {
            ToastHost.Children.Remove(border);
            if (ToastHost.Children.Count == 0)
            {
                ToastPopup.IsOpen = false;
            }
        };
        border.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        ((TranslateTransform)border.RenderTransform).BeginAnimation(TranslateTransform.YProperty, riseOut);
    }

    private void UpdateOverlayPopupLayout()
    {
        var topOffset = TopStripRow.ActualHeight + CommandRow.ActualHeight + 8;
        var width = Math.Max(0, RootGrid.ActualWidth);

        if (!_isWindowActive)
        {
            return;
        }

        SelectedStatePopup.HorizontalOffset = Math.Max(0, width - 38);
        SelectedStatePopup.VerticalOffset = topOffset + 6;

        ToastPopup.HorizontalOffset = Math.Max(0, width - 390);
        ToastPopup.VerticalOffset = topOffset + 8;
    }

    private bool TryGetActiveHandle(Guid siteId, out SiteWebViewHandle handle)
    {
        if (_webViews.TryGetValue(siteId, out var existing)
            && !existing.IsDisposed
            && IsWebViewValid(existing.Control))
        {
            handle = existing;
            return true;
        }

        handle = null!;
        return false;
    }

    private bool IsCurrentInstance(Guid siteId, Guid instanceId)
    {
        return TryGetActiveHandle(siteId, out var handle)
            && handle.InstanceId == instanceId
            && _generationTracker.IsCurrent(siteId, handle.Generation);
    }

    private bool IsCurrentInstance(Guid siteId, Guid instanceId, int generation)
    {
        return TryGetActiveHandle(siteId, out var handle)
            && handle.InstanceId == instanceId
            && handle.Generation == generation
            && _generationTracker.IsCurrent(siteId, generation);
    }

    private async Task<bool> ValidateCurrentInstanceOrDropAsync(SiteViewModel site, Guid instanceId, int generation, string callbackSource)
    {
        if (IsCurrentInstance(site.SiteId, instanceId, generation))
        {
            return true;
        }

        await LogStaleCallbackDroppedAsync(site, instanceId, generation, callbackSource);
        return false;
    }

    private async Task LogStaleCallbackDroppedAsync(SiteViewModel site, Guid callbackInstanceId, int callbackGeneration, string callbackSource)
    {
        SiteWebViewHandle? activeHandle = null;
        if (TryGetActiveHandle(site.SiteId, out var live))
        {
            activeHandle = live;
        }

        var activeGeneration = activeHandle?.Generation;
        var activeInstanceId = activeHandle?.InstanceId.ToString("N");

        await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
            EventType: "Recovery",
            ErrorKind: "stale-callback",
            ActionTaken: "stale-callback-dropped",
            Message: $"callback={callbackSource}; callbackGeneration={callbackGeneration}; activeGeneration={activeGeneration?.ToString() ?? "none"}; activeInstance={activeInstanceId ?? "none"}",
            WebViewInstanceId: callbackInstanceId.ToString("N"),
            ExceptionKind: "GenerationMismatch"));
    }

    private void ApplySiteProjectionWrite(SiteViewModel site, Action<SiteViewModel> write)
    {
        if (Dispatcher.CheckAccess())
        {
            write(site);
            return;
        }

        Dispatcher.Invoke(() => write(site));
    }

    private static bool IsWebViewValid(WebView2? webView)
    {
        if (webView is null)
        {
            return false;
        }

        try
        {
            var core = webView.CoreWebView2;
            if (core is null)
            {
                return false;
            }

            _ = core.Environment;
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch (COMException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void EvictWebView(Guid siteId, string actionTaken, string? message = null, string? exceptionKind = null)
    {
        if (!_webViews.TryGetValue(siteId, out var handle))
        {
            return;
        }

        _webViews.Remove(siteId);
        SafeTeardownHandle(handle);

        var site = _viewModel.FindSite(siteId);
        if (site is null)
        {
            return;
        }

        _ = _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
            EventType: "Recovery",
            ActionTaken: actionTaken,
            Message: message ?? "evicted webview handle",
            WebViewInstanceId: handle.InstanceId.ToString("N"),
            ExceptionKind: exceptionKind,
            EnvironmentKey: handle.EnvironmentKey));
    }

    private void SafeTeardownHandle(SiteWebViewHandle handle)
    {
        if (handle.IsDisposed)
        {
            return;
        }

        handle.IsDisposed = true;
        try
        {
            var core = handle.Control.CoreWebView2;
            if (core is not null)
            {
                if (handle.ProcessFailedHandler is not null)
                {
                    core.ProcessFailed -= handle.ProcessFailedHandler;
                }

                if (handle.HistoryChangedHandler is not null)
                {
                    core.HistoryChanged -= handle.HistoryChangedHandler;
                }

                if (handle.ContextMenuRequestedHandler is not null)
                {
                    core.ContextMenuRequested -= handle.ContextMenuRequestedHandler;
                }

                if (handle.NavigationCompletedHandler is not null)
                {
                    core.NavigationCompleted -= handle.NavigationCompletedHandler;
                }

                if (handle.FaviconChangedHandler is not null)
                {
                    core.FaviconChanged -= handle.FaviconChangedHandler;
                }
            }
        }
        catch
        {
            // Ignore teardown exceptions from stale CoreWebView2 instances.
        }

        try
        {
            WebViewHostGrid.Children.Remove(handle.Control);
        }
        catch
        {
            // Best effort.
        }

        try
        {
            handle.Control.Dispose();
        }
        catch
        {
            // Ignore disposed races.
        }
    }

    private static bool IsDisposedLikeApplyError(WebViewApplyErrorKind kind)
    {
        return kind == WebViewApplyErrorKind.DisposedInvalidOperation
            || kind == WebViewApplyErrorKind.RpcDisconnectedCom
            || kind == WebViewApplyErrorKind.ComFailure;
    }

    private string ResolveAttribution(int? pid)
    {
        if (pid is null)
        {
            return "not-attributable";
        }

        if (_viewModel.IsolationMode == IsolationMode.SharedProfile && _viewModel.Sites.Count(x => x.BrowserProcessId == pid) > 1)
        {
            return "shared/not-attributable";
        }

        return "per-site";
    }

    private string SanitizeUrl(Uri uri) => UrlSanitizer.Sanitize(uri, _settings.IncludeUrlQueryInLogs, _settings.IncludeUrlFragmentInLogs);

    private static string GetIsolationModeSwitchMessage(IsolationMode mode)
    {
        return mode switch
        {
            IsolationMode.SharedProfile => "已切換為 SharedProfile：登入共享、資源歸因較粗。",
            IsolationMode.IsolatedPerSite => "已切換為 IsolatedPerSite：隔離更強、資源成本較高。",
            _ => $"隔離模式：{mode}"
        };
    }

    private SemaphoreSlim GetSiteLock(Guid siteId)
    {
        if (_siteLocks.TryGetValue(siteId, out var gate))
        {
            return gate;
        }

        gate = new SemaphoreSlim(1, 1);
        _siteLocks[siteId] = gate;
        return gate;
    }

    private void ReleaseSiteLock(Guid siteId)
    {
        if (_siteLocks.Remove(siteId, out var gate))
        {
            gate.Dispose();
        }

        _generationTracker.Remove(siteId);
        _lifecycleAppService.ClearScope(siteId);
        _recoveryAppService.ClearSite(siteId);
        _recreatingSites.Remove(siteId);
    }

    private async Task UpdateSiteFaviconAsync(SiteViewModel site, CoreWebView2 core, Guid instanceId, int generation)
    {
        var resolved = site.FaviconSource;
        if (string.IsNullOrWhiteSpace(resolved))
        {
            resolved = SiteViewModel.DefaultFaviconSource;
        }

        var exceptionKind = (string?)null;

        try
        {
            using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (stream is not null)
            {
                var filePath = BuildFaviconCachePath(site.Url);
                await using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    await stream.CopyToAsync(fs);
                }

                resolved = File.Exists(filePath) && new FileInfo(filePath).Length > 0
                    ? new Uri(filePath).AbsoluteUri
                    : resolved;
            }
        }
        catch (COMException)
        {
            exceptionKind = "FaviconComFailure";
        }
        catch
        {
            exceptionKind = "FaviconUnknownFailure";
        }

        if (string.Equals(resolved, SiteViewModel.DefaultFaviconSource, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(core.FaviconUri) && Uri.TryCreate(core.FaviconUri, UriKind.Absolute, out var fromCore))
            {
                resolved = fromCore.AbsoluteUri;
            }
        }

        if (!IsCurrentInstance(site.SiteId, instanceId, generation))
        {
            await LogStaleCallbackDroppedAsync(site, instanceId, generation, "UpdateSiteFaviconAsync");
            return;
        }

        ApplySiteProjectionWrite(site, vm => vm.FaviconSource = string.IsNullOrWhiteSpace(resolved) ? SiteViewModel.DefaultFaviconSource : resolved);

        if (exceptionKind is not null)
        {
            await _telemetryAppService.WriteSiteEventAsync(site, new SiteTelemetryWriteRequest(
                EventType: "Recovery",
                ErrorKind: "favicon-fallback",
                ActionTaken: "favicon-recover",
                Message: "GetFaviconAsync failed, fallback source applied",
                ExceptionKind: exceptionKind));
        }
    }

    private async Task PrimeAllSiteFaviconsAsync()
    {
        var targets = _viewModel.Sites.ToList();
        if (targets.Count == 0)
        {
            return;
        }

        using var throttle = new SemaphoreSlim(6, 6);
        var tasks = targets.Select(async site =>
        {
            await throttle.WaitAsync();
            try
            {
                await PrimeSiteFaviconFromUrlAsync(site);
            }
            finally
            {
                throttle.Release();
            }
        });

        await Task.WhenAll(tasks);
    }

    private async Task PrimeSiteFaviconFromUrlAsync(SiteViewModel site)
    {
        if (!IsHttpLike(site.Url))
        {
            await Dispatcher.InvokeAsync(() => site.FaviconSource = SiteViewModel.DefaultFaviconSource);
            return;
        }

        var cachedPath = BuildFaviconCachePath(site.Url);
        if (File.Exists(cachedPath) && new FileInfo(cachedPath).Length > 0)
        {
            var localUri = new Uri(cachedPath).AbsoluteUri;
            await Dispatcher.InvokeAsync(() => site.FaviconSource = localUri);
            return;
        }

        var fetched = await FetchFaviconToCacheAsync(site.Url, cachedPath);
        var resolved = fetched ? new Uri(cachedPath).AbsoluteUri : SiteViewModel.DefaultFaviconSource;
        await Dispatcher.InvokeAsync(() => site.FaviconSource = resolved);
    }

    private static bool IsHttpLike(Uri? uri)
    {
        return uri is not null
            && (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            && !string.IsNullOrWhiteSpace(uri.Host);
    }

    private string BuildFaviconCachePath(Uri uri)
    {
        var keyRaw = $"{uri.Host.ToLowerInvariant()}|{(uri.IsDefaultPort ? 0 : uri.Port)}";
        using var sha1 = SHA1.Create();
        var hash = Convert.ToHexString(sha1.ComputeHash(Encoding.UTF8.GetBytes(keyRaw)));
        return Path.Combine(_faviconCachePath, $"{hash}.png");
    }

    private async Task<bool> FetchFaviconToCacheAsync(Uri sourceUri, string cachePath)
    {
        var candidates = new List<Uri>
        {
            new($"https://www.google.com/s2/favicons?domain={Uri.EscapeDataString(sourceUri.Host)}&sz=64"),
            new UriBuilder(sourceUri.Scheme, sourceUri.Host, sourceUri.IsDefaultPort ? -1 : sourceUri.Port, "/favicon.ico").Uri,
        };

        foreach (var candidate in candidates)
        {
            if (await TryDownloadImageAsync(candidate, cachePath))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<bool> TryDownloadImageAsync(Uri uri, string destinationPath)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 GoodWeb/1.0");
            using var response = await FaviconHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            await using var input = await response.Content.ReadAsStreamAsync();
            await using var fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            await input.CopyToAsync(fs);
            await fs.FlushAsync();
            if (new FileInfo(destinationPath).Length <= 0 || !IsValidImageFile(destinationPath))
            {
                File.Delete(destinationPath);
                return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsValidImageFile(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            _ = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static HttpClient CreateFaviconHttpClient()
    {
        return new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(4),
        };
    }

    private Guid? ResolveSiteIdForNewSite(Uri uri, string workspaceId)
    {
        if (_viewModel.IsolationMode != IsolationMode.IsolatedPerSite)
        {
            return Guid.NewGuid();
        }

        if (!TryResolveClosedProfileSiteId(uri, workspaceId, out var reusedSiteId))
        {
            return Guid.NewGuid();
        }

        var answer = MessageBox.Show(
            this,
            "偵測到這個網站曾有已關閉分頁的登入資料。\n要沿用舊 Profile（Cookie/Session）嗎？\n\n是：沿用舊 Profile\n否：建立新 Profile\n取消：取消開啟",
            "沿用登入資料",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);

        return answer switch
        {
            MessageBoxResult.Yes => reusedSiteId,
            MessageBoxResult.No => Guid.NewGuid(),
            _ => null,
        };
    }

    private bool TryResolveClosedProfileSiteId(Uri uri, string workspaceId, out Guid siteId)
    {
        siteId = Guid.Empty;
        var key = BuildClosedProfileBindingKey(uri, workspaceId);
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (!_settings.ClosedSiteProfileBindings.TryGetValue(key, out var candidateSiteId))
        {
            return false;
        }

        // Already used by an opened tab: don't reuse this id.
        if (_viewModel.FindSite(candidateSiteId) is not null)
        {
            return false;
        }

        var profilePath = Path.Combine(_rootPath, "webview", "profiles", $"site-{candidateSiteId:N}");
        if (!Directory.Exists(profilePath))
        {
            _settings.ClosedSiteProfileBindings.Remove(key);
            return false;
        }

        siteId = candidateSiteId;
        return true;
    }

    private void RememberClosedSiteProfileBinding(SiteViewModel site)
    {
        if (_viewModel.IsolationMode != IsolationMode.IsolatedPerSite)
        {
            return;
        }

        if (!string.Equals(site.Url.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(site.Url.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var key = BuildClosedProfileBindingKey(site.Url, site.WorkspaceId);
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        _settings.ClosedSiteProfileBindings[key] = site.SiteId;

        // Keep the map bounded; drop oldest-looking entries (dictionary order best-effort).
        while (_settings.ClosedSiteProfileBindings.Count > MaxClosedProfileBindingCount)
        {
            var first = _settings.ClosedSiteProfileBindings.Keys.FirstOrDefault();
            if (first is null)
            {
                break;
            }

            _settings.ClosedSiteProfileBindings.Remove(first);
        }
    }

    private static string BuildClosedProfileBindingKey(Uri uri, string workspaceId)
    {
        var workspace = string.IsNullOrWhiteSpace(workspaceId) ? "default" : workspaceId.Trim().ToLowerInvariant();
        var host = uri.Host.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(host))
        {
            return string.Empty;
        }

        var origin = uri.IsDefaultPort
            ? $"{uri.Scheme.ToLowerInvariant()}://{host}"
            : $"{uri.Scheme.ToLowerInvariant()}://{host}:{uri.Port}";
        return $"{workspace}|{origin}";
    }

    private void PersistSettings()
    {
        _settings.DarkTheme = _viewModel.IsDarkTheme;
        _settings.IsolationMode = _viewModel.IsolationMode;
        _settings.ResourceSampleIntervalSeconds = Math.Max(2, _settings.ResourceSampleIntervalSeconds);
        _settings.LastSelectedSiteId = _viewModel.SelectedSite?.SiteId;
        _settings.SitePreferences = _viewModel.Sites.ToDictionary(
            x => x.SiteId,
            x => new SitePreference
            {
                WorkspaceId = x.WorkspaceId,
                PreferredBackgroundState = x.State == SiteLifecycleState.Unplugged ? SiteLifecycleState.KeepAliveLowMem : x.State,
                IsPinned = x.IsPinned,
            });
        _settings.PersistedSites = _viewModel.Sites.Select(x => new PersistedSite
        {
            SiteId = x.SiteId,
            WorkspaceId = x.WorkspaceId,
            DisplayName = x.DisplayName,
            Url = x.Url.AbsoluteUri,
            LastState = x.State,
            IsPinned = x.IsPinned,
        }).ToList();
        AppSettingsSerializer.Save(_settingsPath, _settings);
    }

    private void ApplyTheme(bool dark)
    {
        if (dark)
        {
            ApplyBrush("AppBackgroundBrush", "#0A1424");
            ApplyBrush("PanelBrush", "#102038");
            ApplyBrush("PanelAltBrush", "#173053");
            ApplyBrush("PanelChromeBrush", "#0E1C31");
            ApplyBrush("BorderBrush", "#2A446C");
            ApplyBrush("TextBrush", "#ECF4FF");
            ApplyBrush("MutedTextBrush", "#A2B6D4");
            ApplyBrush("AccentBrush", "#57A5FF");
            ApplyBrush("AccentSoftBrush", "#214C83");
            ApplyBrush("DropZoneBrush", "#132A47");
        }
        else
        {
            ApplyBrush("AppBackgroundBrush", "#EDF3FC");
            ApplyBrush("PanelBrush", "#F9FBFF");
            ApplyBrush("PanelAltBrush", "#E5EEFA");
            ApplyBrush("PanelChromeBrush", "#E0EAF8");
            ApplyBrush("BorderBrush", "#B7CAE4");
            ApplyBrush("TextBrush", "#10253F");
            ApplyBrush("MutedTextBrush", "#4E6683");
            ApplyBrush("AccentBrush", "#1D6ED8");
            ApplyBrush("AccentSoftBrush", "#D6E5FA");
            ApplyBrush("DropZoneBrush", "#CDDEF7");
        }
    }

    private static void ApplyBrush(string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        Application.Current.Resources[key] = new SolidColorBrush(color);
    }

    protected override void OnClosed(EventArgs e)
    {
        StopTabDragPreview();
        StopAutoScrollMode(string.Empty);
        _sampleTimer.Stop();
        foreach (var webView in _webViews.Values.ToList())
        {
            SafeTeardownHandle(webView);
        }
        _webViews.Clear();
        foreach (var gate in _siteLocks.Values)
        {
            gate.Dispose();
        }
        _siteLocks.Clear();
        _environmentPool.Dispose();

        InitialPagePopup.IsOpen = false;
        SelectedStatePopup.IsOpen = false;
        ToastPopup.IsOpen = false;

        PersistSettings();
        base.OnClosed(e);
    }
}












