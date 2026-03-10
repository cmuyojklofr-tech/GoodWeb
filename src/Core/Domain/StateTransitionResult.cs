namespace GoodWeb.Core.Domain;

public sealed record StateTransitionResult(
    bool IsAllowed,
    SiteLifecycleState From,
    SiteLifecycleState To,
    string Reason)
{
    public static StateTransitionResult Allowed(SiteLifecycleState from, SiteLifecycleState to)
        => new(true, from, to, "allowed");

    public static StateTransitionResult Blocked(SiteLifecycleState from, SiteLifecycleState to, string reason)
        => new(false, from, to, reason);
}
