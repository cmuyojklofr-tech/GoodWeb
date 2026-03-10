using GoodWeb.Core.Domain;
using GoodWeb.Core.Settings;
using GoodWeb.Linux.ViewModels;

namespace GoodWeb.Linux.Services;

public sealed class LinuxSettingsStore
{
    private readonly string _settingsPath;

    public LinuxSettingsStore()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GoodWeb.Linux");
        _settingsPath = Path.Combine(root, "settings.json");
    }

    public string SettingsPath => _settingsPath;

    public AppSettings Load()
    {
        return AppSettingsSerializer.LoadOrCreate(_settingsPath);
    }

    public void Save(AppSettings settings)
    {
        AppSettingsSerializer.Save(_settingsPath, settings);
    }

    public static SiteContainerRecord ToModel(PersistedSite site)
    {
        return new SiteContainerRecord
        {
            SiteId = site.SiteId,
            WorkspaceId = string.IsNullOrWhiteSpace(site.WorkspaceId) ? "default" : site.WorkspaceId,
            DisplayName = string.IsNullOrWhiteSpace(site.DisplayName) ? site.Url : site.DisplayName,
            Url = new Uri(site.Url),
            State = site.LastState,
            LastActiveUtc = DateTimeOffset.UtcNow,
            LastEventUtc = DateTimeOffset.UtcNow,
            MemoryTarget = site.LastState == SiteLifecycleState.KeepAliveLowMem ? MemoryTargetMode.Low : MemoryTargetMode.Unknown,
        };
    }

    public static PersistedSite ToPersistedSite(LinuxSiteViewModel site)
    {
        return new PersistedSite
        {
            SiteId = site.SiteId,
            WorkspaceId = site.WorkspaceId,
            DisplayName = site.DisplayName,
            Url = site.Url.AbsoluteUri,
            LastState = site.State,
            IsPinned = false,
        };
    }
}
