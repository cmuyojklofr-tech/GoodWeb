namespace GoodWeb.Platform.Logging;

public sealed class NoopOtelBridge : IOtelBridge
{
    public static readonly NoopOtelBridge Instance = new();

    public bool IsEnabled => false;

    public Task TryExportAsync(DiagnosticEvent item, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
