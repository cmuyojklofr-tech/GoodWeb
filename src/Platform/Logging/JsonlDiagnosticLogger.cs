using System.Text.Json;
using System.Threading;

namespace GoodWeb.Platform.Logging;

public sealed class JsonlDiagnosticLogger : IDiagnosticLogger
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IOtelBridge _otelBridge;
    private long _sequence;

    public JsonlDiagnosticLogger(string path, IOtelBridge? otelBridge = null)
    {
        _path = path;
        _otelBridge = otelBridge ?? NoopOtelBridge.Instance;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    public async Task WriteAsync(DiagnosticEvent item, CancellationToken cancellationToken = default)
    {
        var sequence = Interlocked.Increment(ref _sequence);
        var normalized = Normalize(item, sequence);
        var line = JsonSerializer.Serialize(normalized, JsonOptions);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(_path, line + Environment.NewLine, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }

        // OTel bridge is optional and must never break the local JSONL path.
        try
        {
            await _otelBridge.TryExportAsync(normalized, cancellationToken);
        }
        catch
        {
            // Intentionally swallowed: OTel is a non-blocking extension point.
        }
    }

    private static DiagnosticEvent Normalize(DiagnosticEvent item, long sequence)
    {
        var schemaVersion = string.IsNullOrWhiteSpace(item.SchemaVersion)
            ? DiagnosticEvent.CurrentSchemaVersion
            : item.SchemaVersion;
        var eventId = string.IsNullOrWhiteSpace(item.EventId)
            ? Guid.NewGuid().ToString("N")
            : item.EventId;

        return item with
        {
            SchemaVersion = schemaVersion,
            EventId = eventId,
            Sequence = sequence
        };
    }
}
