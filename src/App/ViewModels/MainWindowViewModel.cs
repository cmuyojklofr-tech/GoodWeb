using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using GoodWeb.Core.Domain;
using GoodWeb.Core.Settings;
using GoodWeb.Diagnostics.ViewModels;

namespace GoodWeb.App.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private readonly ICollectionView _filteredSites;
    private SiteViewModel? _selectedSite;
    private string _searchText = string.Empty;
    private string _newSiteName = string.Empty;
    private string _newSiteUrl = string.Empty;
    private string _newSiteWorkspace = "default";
    private string _statusText = "Ready";
    private bool _isDiagnosticsOpen;
    private bool _isDarkTheme;
    private IsolationMode _isolationMode;
    private double _tabItemWidth = 220;

    public MainWindowViewModel(AppSettings settings)
    {
        _isDarkTheme = settings.DarkTheme;
        _isolationMode = settings.IsolationMode;

        Sites = [];
        Diagnostics = new DiagnosticsStore();
        _filteredSites = CollectionViewSource.GetDefaultView(Sites);
        _filteredSites.Filter = SiteFilter;
        // Tab strip follows explicit user ordering (Chrome-like drag reorder), so no sort/group is applied here.
    }

    public ObservableCollection<SiteViewModel> Sites { get; }

    public DiagnosticsStore Diagnostics { get; }

    public ICollectionView FilteredSites => _filteredSites;

    public SiteViewModel? SelectedSite
    {
        get => _selectedSite;
        set => SetProperty(ref _selectedSite, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                _filteredSites.Refresh();
            }
        }
    }

    public string NewSiteName
    {
        get => _newSiteName;
        set => SetProperty(ref _newSiteName, value);
    }

    public string NewSiteUrl
    {
        get => _newSiteUrl;
        set => SetProperty(ref _newSiteUrl, value);
    }

    public string NewSiteWorkspace
    {
        get => _newSiteWorkspace;
        set => SetProperty(ref _newSiteWorkspace, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public bool IsDiagnosticsOpen
    {
        get => _isDiagnosticsOpen;
        set => SetProperty(ref _isDiagnosticsOpen, value);
    }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set => SetProperty(ref _isDarkTheme, value);
    }

    public IsolationMode IsolationMode
    {
        get => _isolationMode;
        set => SetProperty(ref _isolationMode, value);
    }

    public IReadOnlyList<IsolationMode> IsolationModes { get; } = Enum.GetValues<IsolationMode>();

    public double TabItemWidth
    {
        get => _tabItemWidth;
        set => SetProperty(ref _tabItemWidth, value);
    }

    public SiteViewModel AddSite(SiteContainerRecord model)
    {
        var vm = new SiteViewModel(model);
        Sites.Add(vm);
        return vm;
    }

    public void RefreshSitesView() => _filteredSites.Refresh();

    public bool MoveSite(Guid sourceId, Guid targetId, bool insertAfter, out string reason)
    {
        reason = string.Empty;
        if (sourceId == targetId)
        {
            return false;
        }

        var sourceIndex = -1;
        var targetIndex = -1;
        for (var i = 0; i < Sites.Count; i++)
        {
            if (Sites[i].SiteId == sourceId)
            {
                sourceIndex = i;
            }
            if (Sites[i].SiteId == targetId)
            {
                targetIndex = i;
            }
        }

        if (sourceIndex < 0 || targetIndex < 0)
        {
            reason = "找不到分頁。";
            return false;
        }

        if (Sites[sourceIndex].IsPinned != Sites[targetIndex].IsPinned)
        {
            reason = "固定分頁只能和固定分頁互相重排。";
            return false;
        }

        if (sourceIndex < targetIndex && !insertAfter)
        {
            targetIndex--;
        }
        else if (sourceIndex > targetIndex && insertAfter)
        {
            targetIndex++;
        }

        targetIndex = Math.Clamp(targetIndex, 0, Sites.Count - 1);
        Sites.Move(sourceIndex, targetIndex);
        return true;
    }

    public SiteViewModel? FindSite(Guid siteId)
    {
        return Sites.FirstOrDefault(x => x.SiteId == siteId);
    }

    private bool SiteFilter(object obj)
    {
        if (obj is not SiteViewModel site)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var key = SearchText.Trim();
        return site.DisplayName.Contains(key, StringComparison.OrdinalIgnoreCase)
            || site.Url.AbsoluteUri.Contains(key, StringComparison.OrdinalIgnoreCase)
            || site.WorkspaceId.Contains(key, StringComparison.OrdinalIgnoreCase);
    }
}

