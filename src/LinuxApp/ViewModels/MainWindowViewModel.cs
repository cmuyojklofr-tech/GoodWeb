using GoodWeb.Core.Domain;
using GoodWeb.Core.Settings;
using GoodWeb.Linux.Services;
using System.Collections.ObjectModel;
using System.Linq;

namespace GoodWeb.Linux.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private LinuxSiteViewModel? _selectedSite;
    private string _draftName = string.Empty;
    private string _draftUrl = string.Empty;
    private string _draftWorkspace = "default";
    private string _statusMessage = "Linux shell ready";

    public ObservableCollection<LinuxSiteViewModel> Sites { get; } = [];

    public LinuxSiteViewModel? SelectedSite
    {
        get => _selectedSite;
        set => SetProperty(ref _selectedSite, value);
    }

    public string DraftName
    {
        get => _draftName;
        set => SetProperty(ref _draftName, value);
    }

    public string DraftUrl
    {
        get => _draftUrl;
        set => SetProperty(ref _draftUrl, value);
    }

    public string DraftWorkspace
    {
        get => _draftWorkspace;
        set => SetProperty(ref _draftWorkspace, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public IReadOnlyList<SiteLifecycleState> States { get; } =
    [
        SiteLifecycleState.Active,
        SiteLifecycleState.KeepAliveLowMem,
        SiteLifecycleState.Suspended,
        SiteLifecycleState.Unplugged,
    ];

    public void Load(AppSettings settings)
    {
        Sites.Clear();
        foreach (var site in settings.PersistedSites)
        {
            if (!Uri.TryCreate(site.Url, UriKind.Absolute, out _))
            {
                continue;
            }

            Sites.Add(new LinuxSiteViewModel(LinuxSettingsStore.ToModel(site)));
        }

        SelectedSite = settings.LastSelectedSiteId is Guid selectedId
            ? Sites.FirstOrDefault(site => site.SiteId == selectedId)
            : Sites.FirstOrDefault();
    }

    public AppSettings ToSettings(AppSettings baseSettings)
    {
        baseSettings.PersistedSites = Sites.Select(LinuxSettingsStore.ToPersistedSite).ToList();
        baseSettings.LastSelectedSiteId = SelectedSite?.SiteId;
        return baseSettings;
    }
}
