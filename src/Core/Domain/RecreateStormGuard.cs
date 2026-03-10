namespace GoodWeb.Core.Domain;

public sealed class RecreateStormGuard
{
    public sealed record AcquireResult(
        bool Allowed,
        TimeSpan Delay,
        string ActionTaken,
        int RecentAttempts,
        DateTimeOffset? CooldownUntilUtc);

    private sealed class Entry
    {
        public Queue<DateTimeOffset> Attempts { get; } = new();
        public int ConsecutiveFailures { get; set; }
        public DateTimeOffset CooldownUntilUtc { get; set; }
    }

    private readonly TimeSpan _window;
    private readonly int _maxAttemptsPerWindow;
    private readonly TimeSpan _cooldownWindow;
    private readonly TimeSpan _baseBackoff;
    private readonly TimeSpan _maxBackoff;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public RecreateStormGuard(
        TimeSpan window,
        int maxAttemptsPerWindow,
        TimeSpan cooldownWindow,
        TimeSpan baseBackoff,
        TimeSpan maxBackoff)
    {
        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window));
        }

        if (maxAttemptsPerWindow <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttemptsPerWindow));
        }

        if (cooldownWindow < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(cooldownWindow));
        }

        if (baseBackoff < TimeSpan.Zero || maxBackoff < TimeSpan.Zero || maxBackoff < baseBackoff)
        {
            throw new ArgumentOutOfRangeException(nameof(baseBackoff));
        }

        _window = window;
        _maxAttemptsPerWindow = maxAttemptsPerWindow;
        _cooldownWindow = cooldownWindow;
        _baseBackoff = baseBackoff;
        _maxBackoff = maxBackoff;
    }

    public AcquireResult TryAcquire(string key, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("key is required.", nameof(key));
        }

        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                entry = new Entry();
                _entries[key] = entry;
            }

            Prune(entry.Attempts, nowUtc - _window);

            if (entry.CooldownUntilUtc > nowUtc)
            {
                return new AcquireResult(
                    false,
                    TimeSpan.Zero,
                    "recreate-cooldown-active",
                    entry.Attempts.Count,
                    entry.CooldownUntilUtc);
            }

            if (entry.Attempts.Count >= _maxAttemptsPerWindow)
            {
                entry.CooldownUntilUtc = nowUtc + _cooldownWindow;
                return new AcquireResult(
                    false,
                    TimeSpan.Zero,
                    "recreate-rate-limited",
                    entry.Attempts.Count,
                    entry.CooldownUntilUtc);
            }

            var delay = ComputeBackoff(entry.ConsecutiveFailures);
            entry.Attempts.Enqueue(nowUtc);
            return new AcquireResult(
                true,
                delay,
                delay > TimeSpan.Zero ? "recreate-backoff-delay" : "recreate-allowed",
                entry.Attempts.Count,
                null);
        }
    }

    public void ReportResult(string key, bool succeeded, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                return;
            }

            if (succeeded)
            {
                entry.ConsecutiveFailures = 0;
                return;
            }

            entry.ConsecutiveFailures++;
            if (entry.ConsecutiveFailures >= _maxAttemptsPerWindow)
            {
                entry.CooldownUntilUtc = nowUtc + _cooldownWindow;
            }
        }
    }

    public void Clear(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        lock (_gate)
        {
            _entries.Remove(key);
        }
    }

    private TimeSpan ComputeBackoff(int consecutiveFailures)
    {
        if (_baseBackoff <= TimeSpan.Zero || consecutiveFailures <= 0)
        {
            return TimeSpan.Zero;
        }

        var exponent = Math.Min(consecutiveFailures, 8);
        var factor = Math.Pow(2, exponent);
        var delayTicks = (long)Math.Min(_baseBackoff.Ticks * factor, _maxBackoff.Ticks);
        return TimeSpan.FromTicks(delayTicks);
    }

    private static void Prune(Queue<DateTimeOffset> attempts, DateTimeOffset cutoffUtc)
    {
        while (attempts.Count > 0 && attempts.Peek() < cutoffUtc)
        {
            attempts.Dequeue();
        }
    }
}
