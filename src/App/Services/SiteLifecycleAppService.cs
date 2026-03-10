using GoodWeb.Core.Domain;
using System.Security.Cryptography;
using System.Text;

namespace GoodWeb.App.Services;

public sealed class SiteLifecycleAppService
{
    private readonly IdempotencySubmissionGate _idempotencyGate;

    public SiteLifecycleAppService(IdempotencySubmissionGate? idempotencyGate = null)
    {
        _idempotencyGate = idempotencyGate ?? new IdempotencySubmissionGate();
    }

    public LifecycleTransitionStartResult BeginTransition(
        Guid siteId,
        SiteLifecycleState from,
        SiteLifecycleState target,
        string? idempotencyKey)
    {
        var transition = SiteStateMachine.ValidateTransition(from, target);
        var operationId = Guid.NewGuid().ToString("N");
        if (!transition.IsAllowed)
        {
            return new LifecycleTransitionStartResult(transition, operationId, null, IsDuplicate: false);
        }

        var normalizedIdempotencyKey = NormalizeIdempotencyKey(idempotencyKey);
        var isDuplicate = !string.IsNullOrWhiteSpace(normalizedIdempotencyKey)
            && _idempotencyGate.IsDuplicate(siteId, normalizedIdempotencyKey);
        return new LifecycleTransitionStartResult(transition, operationId, normalizedIdempotencyKey, isDuplicate);
    }

    public void CommitTransition(Guid siteId, string? normalizedIdempotencyKey)
    {
        if (!string.IsNullOrWhiteSpace(normalizedIdempotencyKey))
        {
            _idempotencyGate.Remember(siteId, normalizedIdempotencyKey);
        }
    }

    public void ClearScope(Guid siteId)
    {
        _idempotencyGate.ClearScope(siteId);
    }

    private static string? NormalizeIdempotencyKey(string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return null;
        }

        var normalized = idempotencyKey.Trim();
        if (normalized.Length <= 180)
        {
            return normalized;
        }

        using var sha1 = SHA1.Create();
        var hash = Convert.ToHexString(sha1.ComputeHash(Encoding.UTF8.GetBytes(normalized)));
        return $"sha1:{hash}";
    }
}

public sealed record LifecycleTransitionStartResult(
    StateTransitionResult Transition,
    string OperationId,
    string? NormalizedIdempotencyKey,
    bool IsDuplicate);
