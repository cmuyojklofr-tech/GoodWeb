using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Tests;

public class SiteGenerationTrackerTests
{
    [Fact]
    public void Next_Increments_PerSite_Generation()
    {
        var tracker = new SiteGenerationTracker();
        var siteA = Guid.NewGuid();
        var siteB = Guid.NewGuid();

        Assert.Equal(1, tracker.Next(siteA));
        Assert.Equal(2, tracker.Next(siteA));
        Assert.Equal(1, tracker.Next(siteB));
        Assert.Equal(2, tracker.GetCurrent(siteA));
        Assert.Equal(1, tracker.GetCurrent(siteB));
    }

    [Fact]
    public void IsCurrent_Returns_True_Only_For_CurrentGeneration()
    {
        var tracker = new SiteGenerationTracker();
        var siteId = Guid.NewGuid();
        var g1 = tracker.Next(siteId);
        var g2 = tracker.Next(siteId);

        Assert.False(tracker.IsCurrent(siteId, g1));
        Assert.True(tracker.IsCurrent(siteId, g2));
        Assert.False(tracker.IsCurrent(siteId, 0));
        Assert.False(tracker.IsCurrent(siteId, -1));
    }

    [Fact]
    public void Remove_Resets_Generation_For_Site()
    {
        var tracker = new SiteGenerationTracker();
        var siteId = Guid.NewGuid();
        tracker.Next(siteId);
        tracker.Next(siteId);
        Assert.Equal(2, tracker.GetCurrent(siteId));

        tracker.Remove(siteId);
        Assert.Equal(0, tracker.GetCurrent(siteId));
        Assert.Equal(1, tracker.Next(siteId));
    }
}
