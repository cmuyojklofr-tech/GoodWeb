namespace GoodWeb.Platform.Logging;

public sealed record DiagnosticEvent(
    DateTimeOffset Timestamp,
    string EventType,
    Guid SiteId,
    string WorkspaceId,
    string CorrelationId,
    string UrlSanitized,
    string? StateFrom,
    string? StateTo,
    int? Pid,
    bool? SuspendFlag,
    string? MemoryTarget,
    string? ErrorKind,
    string? ActionTaken,
    string? Attribution,
    string? Message,
    string? WebViewInstanceId = null,
    string? ExceptionKind = null,
    string? OperationId = null,
    string? IdempotencyKey = null,
    string? TransitionPhase = null,
    string? EnvironmentKey = null,
    string? SchemaVersion = null,
    string? EventId = null,
    long? Sequence = null)
{
    public const string CurrentSchemaVersion = "2.0";
}
