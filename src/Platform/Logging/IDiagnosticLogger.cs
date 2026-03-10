namespace GoodWeb.Platform.Logging;

public interface IDiagnosticLogger
{
    Task WriteAsync(DiagnosticEvent item, CancellationToken cancellationToken = default);
}
