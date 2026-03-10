using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Tests;

public class SiteStateMachineTests
{
    [Theory]
    [InlineData(SiteLifecycleState.Active, SiteLifecycleState.KeepAliveLowMem)]
    [InlineData(SiteLifecycleState.Active, SiteLifecycleState.Suspended)]
    [InlineData(SiteLifecycleState.Active, SiteLifecycleState.Unplugged)]
    [InlineData(SiteLifecycleState.KeepAliveLowMem, SiteLifecycleState.Active)]
    [InlineData(SiteLifecycleState.KeepAliveLowMem, SiteLifecycleState.Suspended)]
    [InlineData(SiteLifecycleState.Suspended, SiteLifecycleState.Active)]
    [InlineData(SiteLifecycleState.Suspended, SiteLifecycleState.Unplugged)]
    [InlineData(SiteLifecycleState.Unplugged, SiteLifecycleState.Active)]
    public void ValidateTransition_Allows_ValidTransitions(SiteLifecycleState from, SiteLifecycleState to)
    {
        var result = SiteStateMachine.ValidateTransition(from, to);
        Assert.True(result.IsAllowed);
    }

    [Theory]
    [InlineData(SiteLifecycleState.Unplugged, SiteLifecycleState.Suspended)]
    [InlineData(SiteLifecycleState.Unplugged, SiteLifecycleState.KeepAliveLowMem)]
    [InlineData(SiteLifecycleState.Active, SiteLifecycleState.Active)]
    public void ValidateTransition_Blocks_InvalidTransitions(SiteLifecycleState from, SiteLifecycleState to)
    {
        var result = SiteStateMachine.ValidateTransition(from, to);
        Assert.False(result.IsAllowed);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
    }
}
