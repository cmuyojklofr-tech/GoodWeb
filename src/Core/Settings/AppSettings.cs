using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Settings;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    public IsolationMode IsolationMode { get; set; } = IsolationMode.SharedProfile;

    public bool DarkTheme { get; set; } = true;

    public bool IncludeUrlQueryInLogs { get; set; }

    public bool IncludeUrlFragmentInLogs { get; set; }

    public int ResourceSampleIntervalSeconds { get; set; } = 5;

    public string SharedProfileFolderName { get; set; } = "shared-profile";

    public Dictionary<Guid, SitePreference> SitePreferences { get; set; } = [];

    public List<PersistedSite> PersistedSites { get; set; } = [];

    // Stores "workspace|origin" -> last site id so user can optionally reuse
    // per-site profile/cookies when reopening the same site after closing tab.
    public Dictionary<string, Guid> ClosedSiteProfileBindings { get; set; } = [];

    public Guid? LastSelectedSiteId { get; set; }
}

public sealed class SitePreference
{
    public string WorkspaceId { get; set; } = "default";

    public SiteLifecycleState PreferredBackgroundState { get; set; } = SiteLifecycleState.KeepAliveLowMem;

    public bool IsPinned { get; set; }
}

public sealed class PersistedSite
{
    public Guid SiteId { get; set; } = Guid.NewGuid();

    public string WorkspaceId { get; set; } = "default";

    public string DisplayName { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public SiteLifecycleState LastState { get; set; } = SiteLifecycleState.Active;

    public bool IsPinned { get; set; }
}
