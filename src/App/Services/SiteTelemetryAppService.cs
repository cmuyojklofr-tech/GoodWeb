using GoodWeb.App.ViewModels;
using GoodWeb.Platform.Logging;

namespace GoodWeb.App.Services;

public sealed class SiteTelemetryAppService
{
    private readonly JsonlDiagnosticLogger _logger;
    private readonly Func<Uri, string> _sanitizeUrl;
    private readonly Func<int?, string> _resolveAttribution;

    public SiteTelemetryAppService(
        JsonlDiagnosticLogger logger,
        Func<Uri, string> sanitizeUrl,
        Func<int?, string> resolveAttribution)
    {
        _logger = logger;
        _sanitizeUrl = sanitizeUrl;
        _resolveAttribution = resolveAttribution;
    }

    public Task WriteSiteEventAsync(SiteViewModel site, SiteTelemetryWriteRequest request)
    {
        var pid = request.ProcessId ?? site.BrowserProcessId;
        var suspendFlag = request.SuspendFlag ?? site.IsSuspended;
        var memoryTarget = request.MemoryTarget ?? site.MemoryTarget.ToString();
        var attribution = request.Attribution ?? _resolveAttribution(pid);
        return _logger.WriteAsync(new DiagnosticEvent(
            request.Timestamp ?? DateTimeOffset.UtcNow,
            request.EventType,
            site.SiteId,
            site.WorkspaceId,
            request.CorrelationId ?? Guid.NewGuid().ToString("N"),
            _sanitizeUrl(site.Url),
            request.StateFrom ?? site.State.ToString(),
            request.StateTo ?? site.State.ToString(),
            pid,
            suspendFlag,
            memoryTarget,
            request.ErrorKind,
            request.ActionTaken,
            attribution,
            request.Message,
            request.WebViewInstanceId,
            request.ExceptionKind,
            request.OperationId,
            request.IdempotencyKey,
            request.TransitionPhase,
            request.EnvironmentKey));
    }

    public Task WriteEnvironmentEventAsync(EnvironmentTelemetryWriteRequest request)
    {
        var pid = request.ProcessId;
        return _logger.WriteAsync(new DiagnosticEvent(
            request.Timestamp ?? DateTimeOffset.UtcNow,
            request.EventType,
            Guid.Empty,
            request.WorkspaceId,
            request.CorrelationId ?? Guid.NewGuid().ToString("N"),
            "n/a",
            request.StateFrom,
            request.StateTo,
            pid,
            request.SuspendFlag,
            request.MemoryTarget,
            request.ErrorKind,
            request.ActionTaken,
            request.Attribution ?? _resolveAttribution(pid),
            request.Message,
            request.WebViewInstanceId,
            request.ExceptionKind,
            request.OperationId,
            request.IdempotencyKey,
            request.TransitionPhase,
            request.EnvironmentKey));
    }
}

public sealed record SiteTelemetryWriteRequest(
    string EventType,
    string? StateFrom = null,
    string? StateTo = null,
    string? ErrorKind = null,
    string? ActionTaken = null,
    string? Message = null,
    string? WebViewInstanceId = null,
    string? ExceptionKind = null,
    string? OperationId = null,
    string? IdempotencyKey = null,
    string? TransitionPhase = null,
    string? EnvironmentKey = null,
    int? ProcessId = null,
    bool? SuspendFlag = null,
    string? MemoryTarget = null,
    string? Attribution = null,
    string? CorrelationId = null,
    DateTimeOffset? Timestamp = null);

public sealed record EnvironmentTelemetryWriteRequest(
    string EventType,
    string WorkspaceId,
    string? StateFrom = null,
    string? StateTo = null,
    string? ErrorKind = null,
    string? ActionTaken = null,
    string? Message = null,
    string? WebViewInstanceId = null,
    string? ExceptionKind = null,
    string? OperationId = null,
    string? IdempotencyKey = null,
    string? TransitionPhase = null,
    string? EnvironmentKey = null,
    int? ProcessId = null,
    bool? SuspendFlag = null,
    string? MemoryTarget = null,
    string? Attribution = null,
    string? CorrelationId = null,
    DateTimeOffset? Timestamp = null);
