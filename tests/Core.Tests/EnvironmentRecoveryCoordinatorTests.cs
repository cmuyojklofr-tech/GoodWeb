using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Tests;

public sealed class EnvironmentRecoveryCoordinatorTests
{
    [Fact]
    public void TryBegin_Blocks_Duplicate_While_InFlight()
    {
        var coordinator = new EnvironmentRecoveryCoordinator(TimeSpan.FromSeconds(10));
        var key = "shared";
        var now = DateTimeOffset.UtcNow;

        Assert.True(coordinator.TryBegin(key, now, out var op1, out var reason1));
        Assert.Equal("env-failure-accepted", reason1);

        Assert.False(coordinator.TryBegin(key, now.AddMilliseconds(10), out var op2, out var reason2));
        Assert.Equal("env-failure-duplicate-inflight", reason2);
        Assert.Equal(op1, op2);
    }

    [Fact]
    public void TryBegin_Blocks_Duplicate_In_Window_After_Complete()
    {
        var coordinator = new EnvironmentRecoveryCoordinator(TimeSpan.FromSeconds(5));
        var key = "shared";
        var now = DateTimeOffset.UtcNow;

        Assert.True(coordinator.TryBegin(key, now, out var op1, out _));
        coordinator.Complete(key, now.AddMilliseconds(200));

        Assert.False(coordinator.TryBegin(key, now.AddSeconds(2), out var op2, out var reason2));
        Assert.Equal("env-failure-duplicate-window", reason2);
        Assert.Equal(op1, op2);
    }

    [Fact]
    public void TryBegin_Allows_New_Operation_After_Window_Elapsed()
    {
        var coordinator = new EnvironmentRecoveryCoordinator(TimeSpan.FromSeconds(1));
        var key = "shared";
        var now = DateTimeOffset.UtcNow;

        Assert.True(coordinator.TryBegin(key, now, out var op1, out _));
        coordinator.Complete(key, now);

        Assert.True(coordinator.TryBegin(key, now.AddSeconds(2), out var op2, out var reason2));
        Assert.Equal("env-failure-accepted", reason2);
        Assert.NotEqual(op1, op2);
    }

    [Fact]
    public void TryBegin_Isolated_Per_Environment()
    {
        var coordinator = new EnvironmentRecoveryCoordinator(TimeSpan.FromSeconds(10));
        var now = DateTimeOffset.UtcNow;

        Assert.True(coordinator.TryBegin("env-a", now, out _, out _));
        Assert.True(coordinator.TryBegin("env-b", now, out _, out _));
    }
}
