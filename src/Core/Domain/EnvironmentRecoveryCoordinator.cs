namespace GoodWeb.Core.Domain;

public sealed class EnvironmentRecoveryCoordinator
{
    private sealed class Entry
    {
        public bool InFlight { get; set; }
        public DateTimeOffset LastCompletedUtc { get; set; }
        public string LastOperationId { get; set; } = string.Empty;
    }

    private readonly TimeSpan _duplicateWindow;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public EnvironmentRecoveryCoordinator(TimeSpan? duplicateWindow = null)
    {
        _duplicateWindow = duplicateWindow ?? TimeSpan.FromSeconds(12);
        if (_duplicateWindow < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duplicateWindow));
        }
    }

    public bool TryBegin(string environmentKey, DateTimeOffset nowUtc, out string operationId, out string blockReason)
    {
        if (string.IsNullOrWhiteSpace(environmentKey))
        {
            throw new ArgumentException("environmentKey is required.", nameof(environmentKey));
        }

        lock (_gate)
        {
            if (!_entries.TryGetValue(environmentKey, out var entry))
            {
                entry = new Entry();
                _entries[environmentKey] = entry;
            }

            if (entry.InFlight)
            {
                operationId = entry.LastOperationId;
                blockReason = "env-failure-duplicate-inflight";
                return false;
            }

            if (entry.LastCompletedUtc != default && nowUtc - entry.LastCompletedUtc <= _duplicateWindow)
            {
                operationId = entry.LastOperationId;
                blockReason = "env-failure-duplicate-window";
                return false;
            }

            operationId = Guid.NewGuid().ToString("N");
            blockReason = "env-failure-accepted";
            entry.InFlight = true;
            entry.LastOperationId = operationId;
            return true;
        }
    }

    public void Complete(string environmentKey, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(environmentKey))
        {
            return;
        }

        lock (_gate)
        {
            if (!_entries.TryGetValue(environmentKey, out var entry))
            {
                return;
            }

            entry.InFlight = false;
            entry.LastCompletedUtc = nowUtc;
        }
    }
}
