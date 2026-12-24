namespace MachineWidget.Core;

/// <summary>One reading of a sample: its size, its wording, and each app's part in it.</summary>
public static class Reading
{
    /// <summary>In the reading's own unit; null when this PC does not report it.</summary>
    public static double? Total(Sample sample, Metric metric) => metric switch
    {
        Metric.Cpu => sample.Cpu,
        Metric.Memory => sample.MemoryGb,
        Metric.Gpu => sample.Gpu,
        Metric.Heat => sample.Heat.Gpu,
        Metric.Disk => sample.DiskMb,
        _ => throw new ArgumentOutOfRangeException(nameof(metric)),
    };

    /// <summary>What counts as full.</summary>
    public static double Limit(Sample sample, Metric metric) => metric == Metric.Memory ? sample.MemoryTotalGb : 100;

    public static string Text(Sample sample, Metric metric) => metric switch
    {
        Metric.Cpu => Format.WholePercent(sample.Cpu),
        Metric.Memory => Format.WholePercent(sample.MemoryPercent),
        Metric.Gpu => Format.WholePercent(sample.Gpu),
        Metric.Heat => Format.Degrees(sample.Heat.Gpu),
        Metric.Disk => Format.WholeDiskRate(sample.DiskMb),
        _ => throw new ArgumentOutOfRangeException(nameof(metric)),
    };

    /// <summary>An app's part. Heat belongs to no app.</summary>
    public static double Use(AppUse app, Metric metric) => metric switch
    {
        Metric.Cpu => app.Cpu,
        Metric.Memory => app.MemoryGb,
        Metric.Gpu => app.Gpu,
        Metric.Disk => app.DiskMb,
        _ => 0,
    };

    public static string UseText(AppUse app, Metric metric) => metric switch
    {
        Metric.Memory => Format.Gigabytes(app.MemoryGb),
        Metric.Disk => Format.DiskRate(app.DiskMb),
        _ => Format.Percent(Use(app, metric)),
    };
}
