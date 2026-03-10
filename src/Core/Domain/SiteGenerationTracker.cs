namespace GoodWeb.Core.Domain;

public sealed class SiteGenerationTracker
{
    private readonly Dictionary<Guid, int> _siteGenerations = [];

    public int Next(Guid siteId)
    {
        var current = GetCurrent(siteId);
        var next = current + 1;
        _siteGenerations[siteId] = next;
        return next;
    }

    public int GetCurrent(Guid siteId)
    {
        return _siteGenerations.TryGetValue(siteId, out var current)
            ? current
            : 0;
    }

    public bool IsCurrent(Guid siteId, int generation)
    {
        if (generation <= 0)
        {
            return false;
        }

        return GetCurrent(siteId) == generation;
    }

    public void Remove(Guid siteId)
    {
        _siteGenerations.Remove(siteId);
    }
}
