using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Tests;

public sealed class IdempotencySubmissionGateTests
{
    [Fact]
    public void Remember_Marks_Key_As_Duplicate_For_Same_Scope()
    {
        var gate = new IdempotencySubmissionGate();
        var siteId = Guid.NewGuid();
        const string key = "k-1";

        Assert.False(gate.IsDuplicate(siteId, key));
        gate.Remember(siteId, key);
        Assert.True(gate.IsDuplicate(siteId, key));
    }

    [Fact]
    public void Remember_Isolated_Per_Scope()
    {
        var gate = new IdempotencySubmissionGate();
        var siteA = Guid.NewGuid();
        var siteB = Guid.NewGuid();
        const string key = "same-key";

        gate.Remember(siteA, key);
        Assert.True(gate.IsDuplicate(siteA, key));
        Assert.False(gate.IsDuplicate(siteB, key));
    }

    [Fact]
    public void Remember_Evicts_Oldest_Key_When_Over_Capacity()
    {
        var gate = new IdempotencySubmissionGate(maxKeysPerScope: 8);
        var siteId = Guid.NewGuid();

        for (var i = 0; i < 12; i++)
        {
            gate.Remember(siteId, $"k-{i}");
        }

        Assert.False(gate.IsDuplicate(siteId, "k-0"));
        Assert.False(gate.IsDuplicate(siteId, "k-3"));
        Assert.True(gate.IsDuplicate(siteId, "k-11"));
    }

    [Fact]
    public void ClearScope_Removes_All_Remembered_Keys_For_That_Scope()
    {
        var gate = new IdempotencySubmissionGate();
        var siteId = Guid.NewGuid();
        gate.Remember(siteId, "k-1");
        gate.Remember(siteId, "k-2");

        gate.ClearScope(siteId);

        Assert.False(gate.IsDuplicate(siteId, "k-1"));
        Assert.False(gate.IsDuplicate(siteId, "k-2"));
    }
}

