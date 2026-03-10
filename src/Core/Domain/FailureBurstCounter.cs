namespace GoodWeb.Core.Domain;

public sealed class FailureBurstCounter
{
    private readonly TimeSpan _window;
    private readonly int _maxEntriesPerKey;
    private readonly Dictionary<Guid, Queue<DateTimeOffset>> _entries = [];
    private readonly object _gate = new();

    public FailureBurstCounter(TimeSpan window, int maxEntriesPerKey = 16)
    {
        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window));
        }

        if (maxEntriesPerKey <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxEntriesPerKey));
        }

        _window = window;
        _maxEntriesPerKey = maxEntriesPerKey;
    }

    public int Record(Guid key, DateTimeOffset nowUtc)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var queue))
            {
                queue = new Queue<DateTimeOffset>();
                _entries[key] = queue;
            }

            Prune(queue, nowUtc - _window);
            queue.Enqueue(nowUtc);
            while (queue.Count > _maxEntriesPerKey)
            {
                queue.Dequeue();
            }

            return queue.Count;
        }
    }

    public int GetRecentCount(Guid key, DateTimeOffset nowUtc)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var queue))
            {
                return 0;
            }

            Prune(queue, nowUtc - _window);
            return queue.Count;
        }
    }

    public void Clear(Guid key)
    {
        lock (_gate)
        {
            _entries.Remove(key);
        }
    }

    private static void Prune(Queue<DateTimeOffset> queue, DateTimeOffset cutoffUtc)
    {
        while (queue.Count > 0 && queue.Peek() < cutoffUtc)
        {
            queue.Dequeue();
        }
    }
}
