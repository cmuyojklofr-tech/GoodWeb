using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GoodWeb.Linux.Services;

public static class BrowserLauncher
{
    public static bool TryOpen(Uri uri, out string reason)
    {
        try
        {
            using var process = RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
                ? Process.Start(new ProcessStartInfo
                {
                    FileName = "xdg-open",
                    Arguments = uri.AbsoluteUri,
                    UseShellExecute = false,
                })
                : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                    ? Process.Start("open", uri.AbsoluteUri)
                    : Process.Start(new ProcessStartInfo
                    {
                        FileName = uri.AbsoluteUri,
                        UseShellExecute = true,
                    });

            reason = string.Empty;
            return process is not null;
        }
        catch (Exception ex)
        {
            reason = ex.Message;
            return false;
        }
    }
}
