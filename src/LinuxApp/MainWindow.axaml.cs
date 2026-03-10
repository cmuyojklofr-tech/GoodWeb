using Avalonia.Controls;
using Avalonia.Interactivity;
using GoodWeb.Core.Domain;
using GoodWeb.Core.Settings;
using GoodWeb.Linux.Services;
using GoodWeb.Linux.ViewModels;

namespace GoodWeb.Linux;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly LinuxSettingsStore _settingsStore;
    private readonly NavigationService _navigationService;
    private AppSettings _settings;

    public MainWindow()
    {
        InitializeComponent();

        _settingsStore = new LinuxSettingsStore();
        _navigationService = new NavigationService();
        _settings = _settingsStore.Load();
        _viewModel = new MainWindowViewModel();
        _viewModel.Load(_settings);
        DataContext = _viewModel;

        Closing += (_, _) => SaveSettings();
    }

    private void AddSiteButton_Click(object? sender, RoutedEventArgs e)
    {
        var resolved = _navigationService.ResolveAddressInput(_viewModel.DraftUrl);
        if (resolved.Uri is null)
        {
            _viewModel.StatusMessage = "URL 或搜尋字串不可為空。";
            return;
        }

        var displayName = string.IsNullOrWhiteSpace(_viewModel.DraftName)
            ? resolved.DisplayName
            : _viewModel.DraftName.Trim();

        var workspace = string.IsNullOrWhiteSpace(_viewModel.DraftWorkspace)
            ? "default"
            : _viewModel.DraftWorkspace.Trim();

        var site = new LinuxSiteViewModel(new SiteContainerRecord
        {
            SiteId = Guid.NewGuid(),
            WorkspaceId = workspace,
            DisplayName = displayName,
            Url = resolved.Uri,
            State = SiteLifecycleState.Unplugged,
            LastActiveUtc = DateTimeOffset.UtcNow,
            LastEventUtc = DateTimeOffset.UtcNow,
        });

        _viewModel.Sites.Add(site);
        _viewModel.SelectedSite = site;
        _viewModel.DraftName = string.Empty;
        _viewModel.DraftUrl = string.Empty;
        _viewModel.DraftWorkspace = workspace;
        _viewModel.StatusMessage = $"Added {site.DisplayName}";
        SaveSettings();
    }

    private void OpenSelectedButton_Click(object? sender, RoutedEventArgs e)
    {
        var site = _viewModel.SelectedSite;
        if (site is null)
        {
            _viewModel.StatusMessage = "先選一個站點。";
            return;
        }

        if (!BrowserLauncher.TryOpen(site.Url, out var reason))
        {
            site.LastError = reason;
            _viewModel.StatusMessage = $"無法開啟瀏覽器: {reason}";
            SaveSettings();
            return;
        }

        ApplyState(site, SiteLifecycleState.Active, "Opened in default browser.");
    }

    private void MarkActiveButton_Click(object? sender, RoutedEventArgs e) => ApplyStateFromSelection(SiteLifecycleState.Active, "Marked active.");

    private void LowMemoryButton_Click(object? sender, RoutedEventArgs e) => ApplyStateFromSelection(SiteLifecycleState.KeepAliveLowMem, "Linux shell marked site as low memory.");

    private void SuspendButton_Click(object? sender, RoutedEventArgs e) => ApplyStateFromSelection(SiteLifecycleState.Suspended, "Linux shell marked site as suspended.");

    private void UnplugButton_Click(object? sender, RoutedEventArgs e) => ApplyStateFromSelection(SiteLifecycleState.Unplugged, "Linux shell marked site as unplugged.");

    private void RemoveSiteButton_Click(object? sender, RoutedEventArgs e)
    {
        var site = _viewModel.SelectedSite;
        if (site is null)
        {
            _viewModel.StatusMessage = "先選一個站點。";
            return;
        }

        var removedName = site.DisplayName;
        var index = _viewModel.Sites.IndexOf(site);
        _viewModel.Sites.Remove(site);
        _viewModel.SelectedSite = _viewModel.Sites.Count == 0
            ? null
            : _viewModel.Sites[Math.Clamp(index, 0, _viewModel.Sites.Count - 1)];
        _viewModel.StatusMessage = $"Removed {removedName}";
        SaveSettings();
    }

    private void ApplyStateFromSelection(SiteLifecycleState targetState, string note)
    {
        var site = _viewModel.SelectedSite;
        if (site is null)
        {
            _viewModel.StatusMessage = "先選一個站點。";
            return;
        }

        ApplyState(site, targetState, note);
    }

    private void ApplyState(LinuxSiteViewModel site, SiteLifecycleState targetState, string note)
    {
        if (site.State != targetState)
        {
            var transition = SiteStateMachine.ValidateTransition(site.State, targetState);
            if (!transition.IsAllowed)
            {
                site.LastError = transition.Reason;
                _viewModel.StatusMessage = transition.Reason;
                SaveSettings();
                return;
            }
        }

        site.State = targetState;
        site.LastOpenedUtc = DateTimeOffset.UtcNow;
        site.LastError = note;
        _viewModel.StatusMessage = $"{site.DisplayName} -> {site.StateDisplay}";
        SaveSettings();
    }

    private void SaveSettings()
    {
        _settings = _viewModel.ToSettings(_settings);
        _settingsStore.Save(_settings);
    }
}
