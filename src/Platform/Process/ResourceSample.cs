namespace GoodWeb.Platform.Process;

public sealed record ResourceSample(
    DateTimeOffset Timestamp,
    int ProcessId,
    long WorkingSetBytes,
    long PrivateBytes,
    double CpuPercent,
    string Attribution);
