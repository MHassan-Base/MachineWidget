using MachineWidget.Core;

namespace MachineWidget.App;

/// <summary>What the history chart shows.</summary>
public sealed record HistoryView(IReadOnlyList<Sample> Samples, Sample? Pinned, Metric Metric);

/// <summary>Where things are on the history chart: five strips over one shared hour.</summary>
public static class HistoryLayout
{
    public const double StripHeight = 71, Height = 375;
    public static readonly IReadOnlyList<Metric> Strips = Enum.GetValues<Metric>();
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    /// <summary>The live sample is always at the right edge.</summary>
    public static double XOf(Sample sample, Sample live, double width) =>
        1 + (width - 2) * Math.Max(0, 1 - (live.At - sample.At) / Hour);

    public static int IndexAt(double x, double width, IReadOnlyList<Sample> samples) =>
        Enumerable.Range(0, samples.Count).MinBy(i => Math.Abs(XOf(samples[i], samples[^1], width) - x));

    public static Metric MetricAt(double y) => Strips[Math.Clamp((int)(y / StripHeight), 0, Strips.Count - 1)];
}
