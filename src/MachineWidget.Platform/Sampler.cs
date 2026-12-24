using MachineWidget.Core;

namespace MachineWidget.Platform;

/// <summary>Turns running totals into rates, and processes into apps.</summary>
public sealed class Sampler(Func<Readings> read, AppCatalog catalog, int processors)
{
    private const int IdlePid = 0;
    private const double BytesPerMb = 1 << 20, BytesPerGb = 1 << 30;

    /// <summary>A longer gap means the PC slept, so totals from before it say nothing about now.</summary>
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(5);

    private volatile Dictionary<int, ProcessUse> _previous = [];
    private DateTimeOffset _previousAt;
    private volatile Dictionary<string, List<ProcessUse>> _processesByApp = [];

    public IReadOnlyList<ProcessUse> ProcessesOf(string appId) =>
        _processesByApp.TryGetValue(appId, out var processes) ? processes : [];

    /// <summary>A process as of the latest sample.</summary>
    public ProcessUse? Find(int pid) => _previous.TryGetValue(pid, out var process) ? process : null;

    public Sample Next()
    {
        var now = read();
        var seconds = (now.At - _previousAt).TotalSeconds;
        var comparable = seconds > 0 && seconds <= LongestGap.TotalSeconds;

        var current = new Dictionary<int, ProcessUse>(now.Processes.Count);
        var byApp = new Dictionary<string, List<ProcessUse>>();
        var apps = new Dictionary<string, AppUse>();
        var cpu = 0.0;

        foreach (var process in now.Processes)
        {
            current[process.Pid] = process;
            var (cpuPercent, diskMb) = comparable ? Rates(process, seconds) : default;
            if (process.Pid == IdlePid)
            {
                cpu = comparable && _previous.ContainsKey(IdlePid) ? Math.Clamp(100 - cpuPercent, 0, 100) : 0;
                continue;
            }

            var app = catalog.Resolve(process.Pid, process.Started);
            var use = apps.GetValueOrDefault(app.Id) ?? new AppUse(app.Id, app.Name, true, 0, 0, 0, 0);
            apps[app.Id] = use with
            {
                CanEnd = use.CanEnd && app.CanEnd,
                Cpu = use.Cpu + cpuPercent,
                MemoryGb = use.MemoryGb + process.PrivateBytes / BytesPerGb,
                Gpu = Math.Min(now.Gpu, use.Gpu + now.GpuByProcess.GetValueOrDefault(process.Pid)),
                DiskMb = Math.Min(now.DiskMb, use.DiskMb + diskMb),
            };

            if (!byApp.TryGetValue(app.Id, out var processes)) byApp[app.Id] = processes = [];
            processes.Add(process);
        }

        foreach (var pid in _previous.Keys)
            if (!current.ContainsKey(pid)) catalog.Forget(pid);

        _previous = current;
        _previousAt = now.At;
        _processesByApp = byApp;

        return new Sample(now.At, cpu, now.MemoryGb, now.MemoryTotalGb, now.Gpu, now.DiskMb,
            now.Heat, now.Battery, [.. apps.Values]);
    }

    private (double CpuPercent, double DiskMb) Rates(ProcessUse process, double seconds)
    {
        if (!_previous.TryGetValue(process.Pid, out var before) || before.Started != process.Started) return default;
        var cpu = (process.Cpu - before.Cpu).TotalSeconds / seconds / processors * 100;
        return (Math.Clamp(cpu, 0, 100), Math.Max(0, process.IoBytes - before.IoBytes) / BytesPerMb / seconds);
    }
}
