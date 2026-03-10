namespace GoodWeb.Platform.Logging;

/// <summary>
/// Placeholder contract for future OpenTelemetry export bridge.
/// Current production path remains local JSONL only.
/// </summary>
public interface IOtelBridge
{
    bool IsEnabled { get; }

    Task TryExportAsync(DiagnosticEvent item, CancellationToken cancellationToken = default);
}
