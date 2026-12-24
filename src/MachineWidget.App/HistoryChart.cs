using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MachineWidget.Core;

namespace MachineWidget.App;

/// <summary>Draws the last hour. Dragging picks a moment sideways and a reading up and down.</summary>
public sealed class HistoryChart : FrameworkElement
{
    private const double Amplitude = 40, Baseline = 62, LabelAbove = 59, FootnoteTop = 358, TextSize = 13;

    /// <summary>A quick disk would flatten everything else if the scale followed it from zero.</summary>
    private const double DiskScale = 160;

    /// <summary>Room kept free for the strip's name and current value.</summary>
    private const double NameRoom = 70, ValueRoom = 90;

    /// <summary>Beyond this the PC was asleep or the widget was off, and a line would invent readings.</summary>
    private static readonly TimeSpan LongestJoin = TimeSpan.FromMinutes(2);

    public static readonly DependencyProperty ViewProperty = Painted<HistoryView?>(nameof(View));
    public static readonly DependencyProperty InkProperty = Painted<Brush?>(nameof(Ink));
    public static readonly DependencyProperty SoftProperty = Painted<Brush?>(nameof(Soft));
    public static readonly DependencyProperty AccentProperty = Painted<Brush?>(nameof(Accent));
    public static readonly DependencyProperty LowProperty = Painted<Brush?>(nameof(Low));
    public static readonly DependencyProperty HighProperty = Painted<Brush?>(nameof(High));
    public static readonly DependencyProperty FontProperty = Painted<FontFamily?>(nameof(Font));

    /// <summary>Raised with the sample's position and the reading under the pointer.</summary>
    public event Action<int, Metric>? Picked;

    public HistoryView? View { get => (HistoryView?)GetValue(ViewProperty); set => SetValue(ViewProperty, value); }
    public Brush? Ink { get => (Brush?)GetValue(InkProperty); set => SetValue(InkProperty, value); }
    public Brush? Soft { get => (Brush?)GetValue(SoftProperty); set => SetValue(SoftProperty, value); }
    public Brush? Accent { get => (Brush?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public Brush? Low { get => (Brush?)GetValue(LowProperty); set => SetValue(LowProperty, value); }
    public Brush? High { get => (Brush?)GetValue(HighProperty); set => SetValue(HighProperty, value); }
    public FontFamily? Font { get => (FontFamily?)GetValue(FontProperty); set => SetValue(FontProperty, value); }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        Pick(e.GetPosition(this));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnRender(DrawingContext drawing)
    {
        // Without a background the gaps between lines would not react to the pointer.
        drawing.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (View is not { Samples: { Count: > 0 } samples } view) return;

        foreach (var metric in HistoryLayout.Strips) DrawStrip(drawing, view, metric);

        var live = samples[^1];
        DrawText(drawing, "1 hour ago", Soft, 0, FootnoteTop, TextAlignment.Left);
        DrawText(drawing, "Now", Soft, ActualWidth, FootnoteTop, TextAlignment.Right);
        if (view.Pinned is not { } pinned) return;
        var x = HistoryLayout.XOf(pinned, live, ActualWidth);
        drawing.DrawLine(new Pen(Ink, 1.5), new Point(x, 4), new Point(x, 355));
    }

    private void Pick(Point point)
    {
        if (View is { Samples: { Count: > 0 } samples })
            Picked?.Invoke(HistoryLayout.IndexAt(point.X, ActualWidth, samples), HistoryLayout.MetricAt(point.Y));
    }

    private void DrawStrip(DrawingContext drawing, HistoryView view, Metric metric)
    {
        var samples = view.Samples;
        var live = samples[^1];
        var bottom = (int)metric * HistoryLayout.StripHeight + Baseline;
        var values = samples.Select(s => Reading.Total(s, metric)).ToArray();
        var peak = values.Max() ?? 0;
        var scale = metric == Metric.Disk ? Math.Max(DiskScale, peak) : Reading.Limit(live, metric);
        var isChosen = view.Metric == metric;
        var pen = new Pen(Accent, 2) { LineJoin = PenLineJoin.Round };

        foreach (var run in Runs(samples, values))
        {
            var points = run.Select(i => new Point(
                HistoryLayout.XOf(samples[i], live, ActualWidth), bottom - Math.Min(1, values[i]!.Value / scale) * Amplitude)).ToList();
            drawing.DrawGeometry(isChosen ? High : Low, null,
                Shape([new Point(points[0].X, bottom), .. points, new Point(points[^1].X, bottom)], closed: true));
            drawing.PushOpacity(isChosen ? 1 : 0.45);
            drawing.DrawGeometry(null, pen, Shape(points, closed: false));
            drawing.Pop();
        }

        var top = bottom - LabelAbove;
        DrawText(drawing, metric.ToString() is "Cpu" or "Gpu" ? metric.ToString().ToUpperInvariant() : metric.ToString(),
            isChosen ? Ink : Soft, 0, top, TextAlignment.Left, isChosen);
        DrawText(drawing, Reading.Text(view.Pinned ?? live, metric), Ink, ActualWidth, top, TextAlignment.Right, bold: true);
        DrawCulprit(drawing, samples, metric, values, top);
    }

    /// <summary>Names the app behind a peak that clearly stands out.</summary>
    private void DrawCulprit(DrawingContext drawing, IReadOnlyList<Sample> samples, Metric metric, double?[] values, double top)
    {
        if (metric is Metric.Heat or Metric.Memory) return;
        var peakAt = Array.IndexOf(values, values.Max());
        var usual = values.Order().ElementAt(values.Length / 2);
        if (!(values[peakAt] > usual * 3)) return;

        var x = HistoryLayout.XOf(samples[peakAt], samples[^1], ActualWidth);
        var app = samples[peakAt].Apps.MaxBy(a => Reading.Use(a, metric));
        if (app is not null && x > NameRoom && x < ActualWidth - ValueRoom) DrawText(drawing, app.Name, Soft, x, top, TextAlignment.Center);
    }

    private static IEnumerable<List<int>> Runs(IReadOnlyList<Sample> samples, double?[] values)
    {
        var run = new List<int>();
        for (var i = 0; i < values.Length; i++)
        {
            var isBroken = values[i] is null || (i > 0 && samples[i].At - samples[i - 1].At > LongestJoin);
            if (isBroken && run.Count > 0)
            {
                yield return run;
                run = [];
            }

            if (values[i] is not null) run.Add(i);
        }

        if (run.Count > 0) yield return run;
    }

    private static StreamGeometry Shape(IReadOnlyList<Point> points, bool closed)
    {
        var shape = new StreamGeometry();
        using (var pen = shape.Open())
        {
            pen.BeginFigure(points[0], closed, closed);
            pen.PolyLineTo([.. points.Skip(1)], true, true);
        }

        shape.Freeze();
        return shape;
    }

    private void DrawText(DrawingContext drawing, string text, Brush? brush, double x, double top, TextAlignment alignment, bool bold = false)
    {
        var face = new Typeface(Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
        drawing.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, TextSize, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip) { TextAlignment = alignment }, new Point(x, top));
    }

    private static DependencyProperty Painted<T>(string name) => DependencyProperty.Register(
        name, typeof(T), typeof(HistoryChart), new FrameworkPropertyMetadata(default(T), FrameworkPropertyMetadataOptions.AffectsRender));
}
