namespace GoodWeb.Core.Domain;

public sealed class SiteContainerRecord
{
    public Guid SiteId { get; init; } = Guid.NewGuid();

    public required string WorkspaceId { get; init; }

    public required string DisplayName { get; init; }

    public required Uri Url { get; init; }

    public SiteLifecycleState State { get; set; } = SiteLifecycleState.Unplugged;

    public DateTimeOffset LastActiveUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset LastEventUtc { get; set; } = DateTimeOffset.UtcNow;

    public bool IsSuspended { get; set; }

    public MemoryTargetMode MemoryTarget { get; set; } = MemoryTargetMode.Unknown;

    public int? BrowserProcessId { get; set; }

    public string? LastError { get; set; }
}
