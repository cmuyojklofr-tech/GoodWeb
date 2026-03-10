using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using GoodWeb.Core.Domain;
using Microsoft.Web.WebView2.Core;

namespace GoodWeb.Platform.WebView;

public sealed class WebViewEnvironmentPool : IDisposable
{
    public sealed record EnvironmentLease(string EnvironmentKey, string UserDataFolder, CoreWebView2Environment Environment);

    private sealed class UserDataFolderLockLease : IDisposable
    {
        private readonly Mutex _mutex;
        private bool _disposed;

        public UserDataFolderLockLease(Mutex mutex)
        {
            _mutex = mutex;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                _mutex.ReleaseMutex();
            }
            catch
            {
                // Ignore release races during shutdown.
            }

            _mutex.Dispose();
        }
    }

    private readonly string _basePath;
    private readonly ConcurrentDictionary<string, Lazy<Task<CoreWebView2Environment>>> _environments = new();
    private readonly ConcurrentDictionary<string, UserDataFolderLockLease> _udfLocks = new();

    public WebViewEnvironmentPool(string basePath)
    {
        _basePath = basePath;
    }

    public async Task<EnvironmentLease> GetEnvironmentLeaseAsync(Guid siteId, IsolationMode mode, string sharedProfileFolderName)
    {
        var key = ResolveEnvironmentKey(siteId, mode);
        var udf = BuildUserDataFolder(siteId, mode, sharedProfileFolderName);

        var lazy = _environments.GetOrAdd(key, _ =>
            new Lazy<Task<CoreWebView2Environment>>(() =>
            {
                Directory.CreateDirectory(udf);
                if (mode == IsolationMode.SharedProfile)
                {
                    AcquireSharedUserDataFolderLock(udf);
                }
                return CoreWebView2Environment.CreateAsync(userDataFolder: udf);
            }));

        var environment = await lazy.Value;
        return new EnvironmentLease(key, udf, environment);
    }

    public async Task<CoreWebView2Environment> GetEnvironmentAsync(Guid siteId, IsolationMode mode, string sharedProfileFolderName)
    {
        var lease = await GetEnvironmentLeaseAsync(siteId, mode, sharedProfileFolderName);
        return lease.Environment;
    }

    public static string ResolveEnvironmentKey(Guid siteId, IsolationMode mode)
    {
        return mode == IsolationMode.SharedProfile ? "shared" : siteId.ToString("N");
    }

    public void Dispose()
    {
        foreach (var lease in _udfLocks.Values)
        {
            lease.Dispose();
        }

        _udfLocks.Clear();
    }

    private void AcquireSharedUserDataFolderLock(string udf)
    {
        var lockKey = $"shared::{udf}";
        _udfLocks.GetOrAdd(lockKey, _ =>
        {
            var mutexName = BuildMutexName(udf);
            var mutex = new Mutex(initiallyOwned: false, name: mutexName);
            if (!mutex.WaitOne(0))
            {
                mutex.Dispose();
                throw new InvalidOperationException(
                    "SharedProfile userDataFolder is currently used by another process. " +
                    "Close the other GoodWeb instance or switch to IsolatedPerSite.");
            }

            return new UserDataFolderLockLease(mutex);
        });
    }

    private static string BuildMutexName(string udf)
    {
        using var sha1 = SHA1.Create();
        var hash = Convert.ToHexString(sha1.ComputeHash(Encoding.UTF8.GetBytes(udf.ToLowerInvariant())));
        return $"Global\\GoodWeb_UDF_{hash}";
    }

    private string BuildUserDataFolder(Guid siteId, IsolationMode mode, string sharedProfileFolderName)
    {
        var profileFolder = mode == IsolationMode.SharedProfile
            ? sharedProfileFolderName
            : $"site-{siteId:N}";
        return Path.Combine(_basePath, "profiles", profileFolder);
    }
}
