namespace MachineWidget.Core;

public enum Metric { Cpu, Memory, Gpu, Heat, Disk }

/// <summary>What one app is using. Percentages are of the whole machine; disk is MB/s.</summary>
public sealed record AppUse(string Id, string Name, bool CanEnd, double Cpu, double MemoryGb, double Gpu, double DiskMb);

/// <summary>Temperatures in °C. Anything this PC does not report is null.</summary>
public sealed record Heat(double? Gpu, double? System, double? GpuLimit);

/// <summary><paramref name="Watts"/> is the drain while on battery, null when Windows does not know it.</summary>
public sealed record Battery(double Charge, bool PluggedIn, double? Watts, TimeSpan? Left);

public sealed record Sample(
    DateTimeOffset At,
    double Cpu,
    double MemoryGb,
    double MemoryTotalGb,
    double Gpu,
    double DiskMb,
    Heat Heat,
    Battery? Battery,
    IReadOnlyList<AppUse> Apps)
{
    public double MemoryPercent => MemoryGb / MemoryTotalGb * 100;
}
