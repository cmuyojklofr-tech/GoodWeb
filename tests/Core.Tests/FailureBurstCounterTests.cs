using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Tests;

public sealed class FailureBurstCounterTests
{
    [Fact]
    public void Record_Increments_Within_Window()
    {
        var counter = new FailureBurstCounter(TimeSpan.FromSeconds(30));
        var key = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        Assert.Equal(1, counter.Record(key, now));
        Assert.Equal(2, counter.Record(key, now.AddSeconds(1)));
        Assert.Equal(2, counter.GetRecentCount(key, now.AddSeconds(2)));
    }

    [Fact]
    public void Record_Prunes_Expired_Entries()
    {
        var counter = new FailureBurstCounter(TimeSpan.FromSeconds(10));
        var key = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        Assert.Equal(1, counter.Record(key, now));
        Assert.Equal(1, counter.Record(key, now.AddSeconds(15)));
        Assert.Equal(1, counter.GetRecentCount(key, now.AddSeconds(16)));
    }

    [Fact]
    public void Record_Bounded_By_MaxEntries()
    {
        var counter = new FailureBurstCounter(TimeSpan.FromMinutes(5), maxEntriesPerKey: 3);
        var key = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        counter.Record(key, now);
        counter.Record(key, now.AddSeconds(1));
        counter.Record(key, now.AddSeconds(2));
        Assert.Equal(3, counter.Record(key, now.AddSeconds(3)));
        Assert.Equal(3, counter.GetRecentCount(key, now.AddSeconds(4)));
    }

    [Fact]
    public void Clear_Removes_Key_History()
    {
        var counter = new FailureBurstCounter(TimeSpan.FromMinutes(1));
        var key = Guid.NewGuid();

        counter.Record(key, DateTimeOffset.UtcNow);
        counter.Clear(key);

        Assert.Equal(0, counter.GetRecentCount(key, DateTimeOffset.UtcNow));
    }
}
