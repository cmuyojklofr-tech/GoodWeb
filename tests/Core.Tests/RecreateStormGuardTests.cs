using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Tests;

public sealed class RecreateStormGuardTests
{
    [Fact]
    public void TryAcquire_Allows_First_Attempt()
    {
        var guard = new RecreateStormGuard(
            TimeSpan.FromMinutes(1),
            maxAttemptsPerWindow: 3,
            cooldownWindow: TimeSpan.FromSeconds(30),
            baseBackoff: TimeSpan.FromMilliseconds(100),
            maxBackoff: TimeSpan.FromSeconds(2));

        var result = guard.TryAcquire("site-a", DateTimeOffset.UtcNow);
        Assert.True(result.Allowed);
        Assert.Equal("recreate-allowed", result.ActionTaken);
        Assert.Equal(TimeSpan.Zero, result.Delay);
    }

    [Fact]
    public void TryAcquire_Returns_Backoff_After_Consecutive_Failure()
    {
        var now = DateTimeOffset.UtcNow;
        var guard = new RecreateStormGuard(
            TimeSpan.FromMinutes(1),
            maxAttemptsPerWindow: 3,
            cooldownWindow: TimeSpan.FromSeconds(30),
            baseBackoff: TimeSpan.FromMilliseconds(200),
            maxBackoff: TimeSpan.FromSeconds(2));

        _ = guard.TryAcquire("site-a", now);
        guard.ReportResult("site-a", succeeded: false, now);

        var second = guard.TryAcquire("site-a", now.AddSeconds(1));
        Assert.True(second.Allowed);
        Assert.Equal("recreate-backoff-delay", second.ActionTaken);
        Assert.True(second.Delay >= TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public void TryAcquire_Blocks_When_Attempt_Burst_Exceeds_Window()
    {
        var now = DateTimeOffset.UtcNow;
        var guard = new RecreateStormGuard(
            TimeSpan.FromMinutes(1),
            maxAttemptsPerWindow: 2,
            cooldownWindow: TimeSpan.FromSeconds(30),
            baseBackoff: TimeSpan.Zero,
            maxBackoff: TimeSpan.Zero);

        Assert.True(guard.TryAcquire("site-a", now).Allowed);
        Assert.True(guard.TryAcquire("site-a", now.AddSeconds(1)).Allowed);

        var blocked = guard.TryAcquire("site-a", now.AddSeconds(2));
        Assert.False(blocked.Allowed);
        Assert.Equal("recreate-rate-limited", blocked.ActionTaken);
        Assert.NotNull(blocked.CooldownUntilUtc);
    }

    [Fact]
    public void TryAcquire_Blocks_During_Cooldown_Then_Allows_After_Elapsed()
    {
        var now = DateTimeOffset.UtcNow;
        var guard = new RecreateStormGuard(
            TimeSpan.FromMinutes(1),
            maxAttemptsPerWindow: 1,
            cooldownWindow: TimeSpan.FromSeconds(5),
            baseBackoff: TimeSpan.Zero,
            maxBackoff: TimeSpan.Zero);

        Assert.True(guard.TryAcquire("site-a", now).Allowed);
        var blocked = guard.TryAcquire("site-a", now.AddSeconds(1));
        Assert.False(blocked.Allowed);
        Assert.Equal("recreate-rate-limited", blocked.ActionTaken);

        var stillBlocked = guard.TryAcquire("site-a", now.AddSeconds(3));
        Assert.False(stillBlocked.Allowed);
        Assert.Equal("recreate-cooldown-active", stillBlocked.ActionTaken);

        var allowedAgain = guard.TryAcquire("site-a", now.AddSeconds(70));
        Assert.True(allowedAgain.Allowed);
    }

    [Fact]
    public void ReportResult_Success_Resets_Backoff()
    {
        var now = DateTimeOffset.UtcNow;
        var guard = new RecreateStormGuard(
            TimeSpan.FromMinutes(1),
            maxAttemptsPerWindow: 3,
            cooldownWindow: TimeSpan.FromSeconds(20),
            baseBackoff: TimeSpan.FromMilliseconds(200),
            maxBackoff: TimeSpan.FromSeconds(2));

        _ = guard.TryAcquire("site-a", now);
        guard.ReportResult("site-a", succeeded: false, now);
        var delayed = guard.TryAcquire("site-a", now.AddSeconds(1));
        Assert.True(delayed.Delay > TimeSpan.Zero);

        guard.ReportResult("site-a", succeeded: true, now.AddSeconds(2));
        var reset = guard.TryAcquire("site-a", now.AddSeconds(3));
        Assert.Equal(TimeSpan.Zero, reset.Delay);
    }
}
