namespace GoodWeb.Core.Domain;

public sealed class IdempotencySubmissionGate
{
    private readonly int _maxKeysPerScope;
    private readonly Dictionary<Guid, HashSet<string>> _seenByScope = [];
    private readonly Dictionary<Guid, Queue<string>> _orderByScope = [];

    public IdempotencySubmissionGate(int maxKeysPerScope = 128)
    {
        _maxKeysPerScope = Math.Max(8, maxKeysPerScope);
    }

    public bool IsDuplicate(Guid scopeId, string key)
    {
        if (scopeId == Guid.Empty || string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        return _seenByScope.TryGetValue(scopeId, out var seen)
               && seen.Contains(key);
    }

    public void Remember(Guid scopeId, string key)
    {
        if (scopeId == Guid.Empty || string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        if (!_seenByScope.TryGetValue(scopeId, out var seen))
        {
            seen = [];
            _seenByScope[scopeId] = seen;
        }

        if (!_orderByScope.TryGetValue(scopeId, out var order))
        {
            order = [];
            _orderByScope[scopeId] = order;
        }

        if (!seen.Add(key))
        {
            return;
        }

        order.Enqueue(key);
        while (order.Count > _maxKeysPerScope)
        {
            var expired = order.Dequeue();
            seen.Remove(expired);
        }
    }

    public void ClearScope(Guid scopeId)
    {
        _seenByScope.Remove(scopeId);
        _orderByScope.Remove(scopeId);
    }
}

