using System.Collections.Concurrent;
using System.Diagnostics;

namespace GoodWeb.Platform.Process;

public sealed class ProcessResourceSampler
{
    private readonly ConcurrentDictionary<int, (TimeSpan cpu, DateTimeOffset time)> _history = new();

    public ResourceSample? TrySample(int processId, string attribution)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(processId);
            var now = DateTimeOffset.UtcNow;
            var cpu = process.TotalProcessorTime;
            var ws = process.WorkingSet64;
            var pb = process.PrivateMemorySize64;

            var cpuPercent = 0.0;
            if (_history.TryGetValue(processId, out var prev))
            {
                var cpuDelta = cpu - prev.cpu;
                var wallDelta = now - prev.time;
                if (wallDelta.TotalMilliseconds > 0)
                {
                    cpuPercent = cpuDelta.TotalMilliseconds / (wallDelta.TotalMilliseconds * Environment.ProcessorCount) * 100.0;
                    if (cpuPercent < 0)
                    {
                        cpuPercent = 0;
                    }
                }
            }

            _history[processId] = (cpu, now);
            return new ResourceSample(now, processId, ws, pb, Math.Round(cpuPercent, 2), attribution);
        }
        catch
        {
            return null;
        }
    }
}
