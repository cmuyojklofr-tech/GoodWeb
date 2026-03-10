namespace GoodWeb.Core.Domain;

public enum ProcessFailureKind
{
    Unknown = 0,
    BrowserProcessExited = 1,      // K1
    RenderProcessExited = 2,       // K2
    FrameRenderProcessExited = 3,  // K3
    RenderProcessUnresponsive = 4, // K4
    GpuProcessExited = 5,          // K5
    UtilityProcessExited = 6       // K6
}

public sealed record ProcessFailureDecisionInput(
    ProcessFailureKind Kind,
    bool HasActiveHandle,
    bool ReloadSucceeded = true,
    bool DegradeSucceeded = true,
    int RecentRenderFailures = 0,
    int RecentUnresponsiveFailures = 0,
    int ExitCode = 0,
    int FailedFrameCount = 0,
    string? ProcessDescription = null);

public sealed record ProcessFailureDecision(
    bool ShouldRecoverEnvironment,
    bool ShouldRecreateSite,
    bool ShouldNotifyReload,
    bool ShouldAttemptLowMemDegrade,
    string ActionTaken,
    string DispatchMessage,
    string RecreateFlowTag,
    int RecentFailuresForEscalation);

public static class ProcessFailureDecisionPolicy
{
    public static ProcessFailureDecision Evaluate(ProcessFailureDecisionInput input)
    {
        switch (input.Kind)
        {
            case ProcessFailureKind.BrowserProcessExited:
                return new ProcessFailureDecision(
                    ShouldRecoverEnvironment: true,
                    ShouldRecreateSite: false,
                    ShouldNotifyReload: false,
                    ShouldAttemptLowMemDegrade: false,
                    ActionTaken: "k1-defer-env-coordinator",
                    DispatchMessage: "browser-process-exited",
                    RecreateFlowTag: "k1",
                    RecentFailuresForEscalation: 0);

            case ProcessFailureKind.RenderProcessExited:
            {
                var shouldEscalate = input.RecentRenderFailures >= 3;
                var shouldNotifyReload = input.HasActiveHandle && input.ReloadSucceeded;
                var shouldRecreate = shouldEscalate || !input.HasActiveHandle || !input.ReloadSucceeded;
                var actionTaken = shouldEscalate
                    ? "k2-reload-then-recreate"
                    : input.HasActiveHandle
                        ? input.ReloadSucceeded
                            ? "k2-reload"
                            : "k2-reload-threw-recreate"
                        : "k2-missing-handle-recreate";
                return new ProcessFailureDecision(
                    ShouldRecoverEnvironment: false,
                    ShouldRecreateSite: shouldRecreate,
                    ShouldNotifyReload: shouldNotifyReload,
                    ShouldAttemptLowMemDegrade: false,
                    ActionTaken: actionTaken,
                    DispatchMessage: $"recovery-dispatch; recentFailures={input.RecentRenderFailures}",
                    RecreateFlowTag: "k2",
                    RecentFailuresForEscalation: shouldEscalate ? input.RecentRenderFailures : 0);
            }

            case ProcessFailureKind.FrameRenderProcessExited:
            {
                var shouldNotifyReload = input.HasActiveHandle && input.ReloadSucceeded;
                var actionTaken = input.HasActiveHandle
                    ? input.ReloadSucceeded
                        ? "k3-minimal-reload"
                        : "k3-minimal-reload-failed-observe"
                    : "k3-observe-no-handle";
                return new ProcessFailureDecision(
                    ShouldRecoverEnvironment: false,
                    ShouldRecreateSite: false,
                    ShouldNotifyReload: shouldNotifyReload,
                    ShouldAttemptLowMemDegrade: false,
                    ActionTaken: actionTaken,
                    DispatchMessage: $"frameCount={input.FailedFrameCount}",
                    RecreateFlowTag: "k3",
                    RecentFailuresForEscalation: 0);
            }

            case ProcessFailureKind.RenderProcessUnresponsive:
            {
                var shouldEscalate = input.RecentUnresponsiveFailures >= 3;
                var actionTaken = shouldEscalate
                    ? "k4-unresponsive-escalate-recreate"
                    : input.HasActiveHandle
                        ? input.DegradeSucceeded
                            ? "k4-unresponsive-degrade"
                            : "k4-unresponsive-degrade-failed"
                        : "k4-unresponsive-no-handle";
                return new ProcessFailureDecision(
                    ShouldRecoverEnvironment: false,
                    ShouldRecreateSite: shouldEscalate,
                    ShouldNotifyReload: false,
                    ShouldAttemptLowMemDegrade: input.HasActiveHandle,
                    ActionTaken: actionTaken,
                    DispatchMessage: $"recovery-dispatch; exitCode={input.ExitCode}; stillActive={input.ExitCode == 259}; recentUnresponsive={input.RecentUnresponsiveFailures}",
                    RecreateFlowTag: "k4",
                    RecentFailuresForEscalation: shouldEscalate ? input.RecentUnresponsiveFailures : 0);
            }

            case ProcessFailureKind.GpuProcessExited:
                return new ProcessFailureDecision(
                    ShouldRecoverEnvironment: false,
                    ShouldRecreateSite: false,
                    ShouldNotifyReload: false,
                    ShouldAttemptLowMemDegrade: input.HasActiveHandle,
                    ActionTaken: "k5-gpu-observe-degrade",
                    DispatchMessage: "broadcast-gpu-exited; observe-only",
                    RecreateFlowTag: "k5",
                    RecentFailuresForEscalation: 0);

            case ProcessFailureKind.UtilityProcessExited:
                return new ProcessFailureDecision(
                    ShouldRecoverEnvironment: false,
                    ShouldRecreateSite: false,
                    ShouldNotifyReload: false,
                    ShouldAttemptLowMemDegrade: false,
                    ActionTaken: "k6-utility-observe-degrade",
                    DispatchMessage: $"broadcast-utility-exited; observe-only; processDescription={input.ProcessDescription}",
                    RecreateFlowTag: "k6",
                    RecentFailuresForEscalation: 0);

            default:
            {
                var shouldNotifyReload = input.HasActiveHandle && input.ReloadSucceeded;
                var actionTaken = input.HasActiveHandle
                    ? input.ReloadSucceeded
                        ? "process-failed-reload"
                        : "process-failed-reload-failed"
                    : "process-failed-no-handle";
                return new ProcessFailureDecision(
                    ShouldRecoverEnvironment: false,
                    ShouldRecreateSite: !input.HasActiveHandle || !input.ReloadSucceeded,
                    ShouldNotifyReload: shouldNotifyReload,
                    ShouldAttemptLowMemDegrade: false,
                    ActionTaken: actionTaken,
                    DispatchMessage: "recovery-dispatch",
                    RecreateFlowTag: "unknown",
                    RecentFailuresForEscalation: 0);
            }
        }
    }
}
