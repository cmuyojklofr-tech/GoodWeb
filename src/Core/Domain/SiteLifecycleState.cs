namespace GoodWeb.Core.Domain;

public enum SiteLifecycleState
{
    Active = 0,
    KeepAliveLowMem = 1,
    Suspended = 2,
    Unplugged = 3,
}

public enum IsolationMode
{
    SharedProfile = 0,
    IsolatedPerSite = 1,
}

public enum MemoryTargetMode
{
    Normal = 0,
    Low = 1,
    Unknown = 2,
}
