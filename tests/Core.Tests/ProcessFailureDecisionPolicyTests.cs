using GoodWeb.Core.Domain;

namespace GoodWeb.Core.Tests;

public sealed class ProcessFailureDecisionPolicyTests
{
    [Fact]
    public void K1_BrowserProcessExited_ShouldRecoverEnvironment()
    {
        var decision = ProcessFailureDecisionPolicy.Evaluate(new ProcessFailureDecisionInput(
            Kind: ProcessFailureKind.BrowserProcessExited,
            HasActiveHandle: true));

        Assert.True(decision.ShouldRecoverEnvironment);
        Assert.False(decision.ShouldRecreateSite);
        Assert.Equal("k1-defer-env-coordinator", decision.ActionTaken);
    }

    [Fact]
    public void K2_RenderProcessExited_ShouldEscalateAfterBurstThreshold()
    {
        var decision = ProcessFailureDecisionPolicy.Evaluate(new ProcessFailureDecisionInput(
            Kind: ProcessFailureKind.RenderProcessExited,
            HasActiveHandle: true,
            ReloadSucceeded: true,
            RecentRenderFailures: 3));

        Assert.True(decision.ShouldRecreateSite);
        Assert.True(decision.ShouldNotifyReload);
        Assert.Equal("k2-reload-then-recreate", decision.ActionTaken);
        Assert.Equal(3, decision.RecentFailuresForEscalation);
    }

    [Fact]
    public void K3_FrameRenderProcessExited_ShouldUseMinimalReload()
    {
        var decision = ProcessFailureDecisionPolicy.Evaluate(new ProcessFailureDecisionInput(
            Kind: ProcessFailureKind.FrameRenderProcessExited,
            HasActiveHandle: true,
            ReloadSucceeded: true,
            FailedFrameCount: 4));

        Assert.False(decision.ShouldRecreateSite);
        Assert.True(decision.ShouldNotifyReload);
        Assert.Equal("k3-minimal-reload", decision.ActionTaken);
        Assert.Contains("frameCount=4", decision.DispatchMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void K4_Unresponsive_ShouldEscalateRecreateAfterThreshold()
    {
        var decision = ProcessFailureDecisionPolicy.Evaluate(new ProcessFailureDecisionInput(
            Kind: ProcessFailureKind.RenderProcessUnresponsive,
            HasActiveHandle: true,
            DegradeSucceeded: true,
            RecentUnresponsiveFailures: 3,
            ExitCode: 259));

        Assert.True(decision.ShouldAttemptLowMemDegrade);
        Assert.True(decision.ShouldRecreateSite);
        Assert.Equal("k4-unresponsive-escalate-recreate", decision.ActionTaken);
        Assert.Equal(3, decision.RecentFailuresForEscalation);
    }

    [Fact]
    public void K5_Gpu_ShouldBeObserveOnly()
    {
        var decision = ProcessFailureDecisionPolicy.Evaluate(new ProcessFailureDecisionInput(
            Kind: ProcessFailureKind.GpuProcessExited,
            HasActiveHandle: true));

        Assert.False(decision.ShouldRecoverEnvironment);
        Assert.False(decision.ShouldRecreateSite);
        Assert.False(decision.ShouldNotifyReload);
        Assert.Equal("k5-gpu-observe-degrade", decision.ActionTaken);
    }

    [Fact]
    public void K6_Utility_ShouldBeObserveOnlyWithDescription()
    {
        var decision = ProcessFailureDecisionPolicy.Evaluate(new ProcessFailureDecisionInput(
            Kind: ProcessFailureKind.UtilityProcessExited,
            HasActiveHandle: false,
            ProcessDescription: "network"));

        Assert.False(decision.ShouldRecoverEnvironment);
        Assert.False(decision.ShouldRecreateSite);
        Assert.False(decision.ShouldNotifyReload);
        Assert.Equal("k6-utility-observe-degrade", decision.ActionTaken);
        Assert.Contains("network", decision.DispatchMessage, StringComparison.Ordinal);
    }
}
