using GoodWeb.Core.Domain;

namespace GoodWeb.App.Services;

public sealed class SiteRecoveryAppService
{
    private readonly FailureBurstCounter _renderProcessExitBurstCounter = new(TimeSpan.FromMinutes(2), 8);
    private readonly FailureBurstCounter _unresponsiveBurstCounter = new(TimeSpan.FromMinutes(3), 8);
    private readonly RecreateStormGuard _siteRecreateStormGuard = new(
        window: TimeSpan.FromMinutes(2),
        maxAttemptsPerWindow: 3,
        cooldownWindow: TimeSpan.FromSeconds(50),
        baseBackoff: TimeSpan.FromMilliseconds(180),
        maxBackoff: TimeSpan.FromSeconds(2));

    private readonly RecreateStormGuard _environmentRecreateStormGuard = new(
        window: TimeSpan.FromMinutes(2),
        maxAttemptsPerWindow: 2,
        cooldownWindow: TimeSpan.FromSeconds(60),
        baseBackoff: TimeSpan.FromMilliseconds(120),
        maxBackoff: TimeSpan.FromSeconds(1));

    private readonly EnvironmentRecoveryCoordinator _environmentRecoveryCoordinator = new(TimeSpan.FromSeconds(12));

    public EnvironmentCoordinationResult BeginEnvironmentCoordination(string environmentKey, DateTimeOffset nowUtc)
    {
        var accepted = _environmentRecoveryCoordinator.TryBegin(environmentKey, nowUtc, out var operationId, out var actionTaken);
        return new EnvironmentCoordinationResult(accepted, operationId, actionTaken);
    }

    public void CompleteEnvironmentCoordination(string environmentKey, DateTimeOffset nowUtc)
    {
        _environmentRecoveryCoordinator.Complete(environmentKey, nowUtc);
    }

    public RecreateStormGuard.AcquireResult TryAcquireEnvironmentRecreate(string environmentKey, DateTimeOffset nowUtc)
    {
        return _environmentRecreateStormGuard.TryAcquire(BuildEnvironmentRecreateGuardKey(environmentKey), nowUtc);
    }

    public void ReportEnvironmentRecreateResult(string environmentKey, bool succeeded, DateTimeOffset nowUtc)
    {
        _environmentRecreateStormGuard.ReportResult(BuildEnvironmentRecreateGuardKey(environmentKey), succeeded, nowUtc);
    }

    public RecreateStormGuard.AcquireResult TryAcquireSiteRecreate(Guid siteId, DateTimeOffset nowUtc)
    {
        return _siteRecreateStormGuard.TryAcquire(BuildSiteRecreateGuardKey(siteId), nowUtc);
    }

    public void ReportSiteRecreateResult(Guid siteId, bool succeeded, DateTimeOffset nowUtc)
    {
        _siteRecreateStormGuard.ReportResult(BuildSiteRecreateGuardKey(siteId), succeeded, nowUtc);
    }

    public void ClearSite(Guid siteId)
    {
        _renderProcessExitBurstCounter.Clear(siteId);
        _unresponsiveBurstCounter.Clear(siteId);
        _siteRecreateStormGuard.Clear(BuildSiteRecreateGuardKey(siteId));
    }

    public int RecordRenderProcessExit(Guid siteId, DateTimeOffset nowUtc)
    {
        return _renderProcessExitBurstCounter.Record(siteId, nowUtc);
    }

    public int RecordUnresponsive(Guid siteId, DateTimeOffset nowUtc)
    {
        return _unresponsiveBurstCounter.Record(siteId, nowUtc);
    }

    private static string BuildSiteRecreateGuardKey(Guid siteId) => $"site:{siteId:N}";

    private static string BuildEnvironmentRecreateGuardKey(string environmentKey) => $"env:{environmentKey}";
}

public sealed record EnvironmentCoordinationResult(
    bool Accepted,
    string OperationId,
    string ActionTaken);
