namespace GoodWeb.Core.Domain;

public static class SiteStateMachine
{
    public static StateTransitionResult ValidateTransition(SiteLifecycleState from, SiteLifecycleState to)
    {
        if (from == to)
        {
            return StateTransitionResult.Blocked(from, to, "已經在目標狀態。");
        }

        return (from, to) switch
        {
            (SiteLifecycleState.Active, SiteLifecycleState.KeepAliveLowMem) => StateTransitionResult.Allowed(from, to),
            (SiteLifecycleState.Active, SiteLifecycleState.Suspended) => StateTransitionResult.Allowed(from, to),
            (SiteLifecycleState.Active, SiteLifecycleState.Unplugged) => StateTransitionResult.Allowed(from, to),

            (SiteLifecycleState.KeepAliveLowMem, SiteLifecycleState.Active) => StateTransitionResult.Allowed(from, to),
            (SiteLifecycleState.KeepAliveLowMem, SiteLifecycleState.Suspended) => StateTransitionResult.Allowed(from, to),
            (SiteLifecycleState.KeepAliveLowMem, SiteLifecycleState.Unplugged) => StateTransitionResult.Allowed(from, to),

            (SiteLifecycleState.Suspended, SiteLifecycleState.Active) => StateTransitionResult.Allowed(from, to),
            (SiteLifecycleState.Suspended, SiteLifecycleState.KeepAliveLowMem) => StateTransitionResult.Allowed(from, to),
            (SiteLifecycleState.Suspended, SiteLifecycleState.Unplugged) => StateTransitionResult.Allowed(from, to),

            (SiteLifecycleState.Unplugged, SiteLifecycleState.Active) => StateTransitionResult.Allowed(from, to),

            (SiteLifecycleState.Unplugged, SiteLifecycleState.Suspended) => StateTransitionResult.Blocked(from, to, "已卸載網站不可直接凍結。"),
            (SiteLifecycleState.Unplugged, SiteLifecycleState.KeepAliveLowMem) => StateTransitionResult.Blocked(from, to, "已卸載網站不可切換為省記憶體模式。"),
            _ => StateTransitionResult.Blocked(from, to, "非法生命週期轉移。")
        };
    }
}
