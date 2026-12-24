using MachineWidget.Core;

namespace MachineWidget.Platform;

/// <summary>Raw counters from one moment. Process counters are running totals; the rest are current values.</summary>
public sealed record Readings(
    DateTimeOffset At,
    IReadOnlyList<ProcessUse> Processes,
    IReadOnlyDictionary<int, double> GpuByProcess,
    double Gpu,
    double DiskMb,
    double MemoryGb,
    double MemoryTotalGb,
    Heat Heat,
    Battery? Battery);
