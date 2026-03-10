using GoodWeb.Core.Domain;
using Microsoft.Web.WebView2.Core;
using System.Runtime.InteropServices;

namespace GoodWeb.Platform.WebView;

public enum WebViewApplyErrorKind
{
    None,
    SuspendReturnedFalse,
    DisposedInvalidOperation,
    RpcDisconnectedCom,
    ComFailure,
    Unknown
}

public static class WebViewLifecycleService
{
    public static async Task<(bool Success, string? Error, bool IsSuspended, MemoryTargetMode MemoryTarget, WebViewApplyErrorKind ErrorKind)> ApplyAsync(
        CoreWebView2 core,
        SiteLifecycleState target,
        CancellationToken cancellationToken = default)
    {
        try
        {
            switch (target)
            {
                case SiteLifecycleState.Active:
                    core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
                    core.Resume();
                    return (true, null, core.IsSuspended, MemoryTargetMode.Normal, WebViewApplyErrorKind.None);

                case SiteLifecycleState.KeepAliveLowMem:
                    core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                    core.Resume();
                    return (true, null, core.IsSuspended, MemoryTargetMode.Low, WebViewApplyErrorKind.None);

                case SiteLifecycleState.Suspended:
                    // LIM-001: TrySuspendAsync is best-effort and can be implicitly resumed by page/runtime activity.
                    var suspended = await core.TrySuspendAsync();
                    if (!suspended)
                    {
                        return (false, "TrySuspendAsync returned false.", core.IsSuspended, ToMemoryTarget(core.MemoryUsageTargetLevel), WebViewApplyErrorKind.SuspendReturnedFalse);
                    }

                    return (true, null, core.IsSuspended, ToMemoryTarget(core.MemoryUsageTargetLevel), WebViewApplyErrorKind.None);

                default:
                    return (false, "Unplugged must be handled by host disposal logic.", core.IsSuspended, ToMemoryTarget(core.MemoryUsageTargetLevel), WebViewApplyErrorKind.Unknown);
            }
        }
        catch (InvalidOperationException ex)
        {
            var kind = IsDisposedLikeMessage(ex.Message)
                ? WebViewApplyErrorKind.DisposedInvalidOperation
                : WebViewApplyErrorKind.Unknown;
            var state = TryReadCoreState(core);
            return (false, ex.Message, state.IsSuspended, state.MemoryTarget, kind);
        }
        catch (COMException ex)
        {
            var kind = ex.HResult == unchecked((int)0x80010108)
                ? WebViewApplyErrorKind.RpcDisconnectedCom
                : WebViewApplyErrorKind.ComFailure;
            var state = TryReadCoreState(core);
            return (false, ex.Message, state.IsSuspended, state.MemoryTarget, kind);
        }
        catch (Exception ex)
        {
            var state = TryReadCoreState(core);
            return (false, ex.Message, state.IsSuspended, state.MemoryTarget, WebViewApplyErrorKind.Unknown);
        }
    }

    public static MemoryTargetMode ToMemoryTarget(CoreWebView2MemoryUsageTargetLevel value)
        => value switch
        {
            CoreWebView2MemoryUsageTargetLevel.Normal => MemoryTargetMode.Normal,
            CoreWebView2MemoryUsageTargetLevel.Low => MemoryTargetMode.Low,
            _ => MemoryTargetMode.Unknown,
        };

    private static bool IsDisposedLikeMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        var text = message.ToLowerInvariant();
        return text.Contains("disposed")
            || text.Contains("cannot be accessed after")
            || text.Contains("is no longer valid");
    }

    private static (bool IsSuspended, MemoryTargetMode MemoryTarget) TryReadCoreState(CoreWebView2 core)
    {
        try
        {
            return (core.IsSuspended, ToMemoryTarget(core.MemoryUsageTargetLevel));
        }
        catch
        {
            return (false, MemoryTargetMode.Unknown);
        }
    }
}
