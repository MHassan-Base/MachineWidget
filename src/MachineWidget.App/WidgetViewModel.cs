using MachineWidget.Core;

namespace MachineWidget.App;

public enum WidgetMode { Card, Pill }

public sealed class TileViewModel(Metric metric, string name, string shortName) : Observable
{
    private string _value = Format.Missing;
    private double _fill, _topShare;
    private bool _isSelected;

    public Metric Metric => metric;
    public string Name => name;
    public string ShortName => shortName;
    public string Value { get => _value; set => Set(ref _value, value); }

    /// <summary>How full the tile is, 0 to 1.</summary>
    public double Fill { get => _fill; set => Set(ref _fill, value); }

    /// <summary>The largest app's part of the filled area, 0 to 1.</summary>
    public double TopShare { get => _topShare; set => Set(ref _topShare, value); }

    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    /// <summary>What a screen reader calls the item.</summary>
    public override string ToString() => Name;
}

public sealed class RowViewModel : Observable
{
    private string _label = "", _value = "";
    private double _share;
    private bool _isShown;

    public string Label { get => _label; private set => Set(ref _label, value); }
    public string Value { get => _value; private set => Set(ref _value, value); }
    public double Share { get => _share; private set => Set(ref _share, value); }
    public bool IsShown { get => _isShown; private set => Set(ref _isShown, value); }

    public void Show(string label, string value, double share)
    {
        (Label, Value, Share, IsShown) = (label, value, share, true);
    }

    public void Hide() => IsShown = false;
}

/// <summary>What the widget says about the latest sample.</summary>
public sealed class WidgetViewModel : Observable
{
    private const int RowCount = 4;

    /// <summary>Below this an app would only show as zero.</summary>
    private const double Noticeable = 0.04;

    private Sample? _sample;
    private Metric _metric = Metric.Memory;
    private WidgetMode _mode;
    private Tone _tone;
    private string _headline = "", _subtitle = "";

    public WidgetViewModel()
    {
        Tiles =
        [
            new(Metric.Cpu, "CPU", "CPU"), new(Metric.Memory, "Memory", "Mem"),
            new(Metric.Gpu, "GPU", "GPU"), new(Metric.Heat, "Heat", "Heat"),
        ];
        Rows = [.. Enumerable.Range(0, RowCount).Select(_ => new RowViewModel())];
        SelectMetric = new(metric =>
        {
            _metric = metric;
            Refresh();
        });
        OpenMetric = new(metric =>
        {
            SelectMetric.Execute(metric);
            Mode = WidgetMode.Card;
        });
        SetMode = new(mode => Mode = mode);
    }

    public IReadOnlyList<TileViewModel> Tiles { get; }
    public IReadOnlyList<RowViewModel> Rows { get; }
    public Command<Metric> SelectMetric { get; }
    public Command<Metric> OpenMetric { get; }
    public Command<WidgetMode> SetMode { get; }

    public WidgetMode Mode { get => _mode; private set => Set(ref _mode, value); }
    public Tone Tone { get => _tone; private set => Set(ref _tone, value); }
    public string Headline { get => _headline; private set => Set(ref _headline, value); }
    public string Subtitle { get => _subtitle; private set => Set(ref _subtitle, value); }

    public void Show(Sample sample, IReadOnlyList<ClaudeSession> sessions)
    {
        _sample = sample;
        var alert = Alerts.Evaluate(sample, sessions, AlertLevel.Normal).FirstOrDefault();
        (Tone, Headline, Subtitle) = alert is null
            ? (Tone.Calm, "All good", Calm(sample))
            : (alert.Tone, alert.Title, alert.Text);
        Refresh();
    }

    private void Refresh()
    {
        foreach (var tile in Tiles) tile.IsSelected = tile.Metric == _metric;
        if (_sample is not { } sample) return;

        foreach (var tile in Tiles) Fill(tile, sample);
        var rows = _metric == Metric.Heat ? HeatRows(sample) : AppRows(sample);
        for (var i = 0; i < RowCount; i++)
        {
            if (i < rows.Count) Rows[i].Show(rows[i].Label, rows[i].Value, rows[i].Share);
            else Rows[i].Hide();
        }
    }

    private static void Fill(TileViewModel tile, Sample sample)
    {
        var (percent, value) = tile.Metric switch
        {
            Metric.Cpu => (sample.Cpu, Format.WholePercent(sample.Cpu)),
            Metric.Memory => (sample.MemoryPercent, Format.WholePercent(sample.MemoryPercent)),
            Metric.Gpu => (sample.Gpu, Format.WholePercent(sample.Gpu)),
            _ => (sample.Heat.Gpu ?? 0, Format.Degrees(sample.Heat.Gpu)),
        };
        tile.Value = value;
        tile.Fill = Math.Clamp(percent / 100, 0, 1);

        var total = Total(sample, tile.Metric);
        tile.TopShare = total > 0 ? Math.Min(1, sample.Apps.Max(a => Use(a, tile.Metric)) / total) : 0;
    }

    private List<(string Label, string Value, double Share)> AppRows(Sample sample)
    {
        var total = Total(sample, _metric);
        return
        [
            .. sample.Apps
                .Select(app => (app.Name, Use: Use(app, _metric)))
                .Where(app => app.Use > Noticeable)
                .OrderByDescending(app => app.Use)
                .Take(RowCount)
                .Select(app => (app.Name, Text(app.Use, _metric), Math.Min(1, app.Use / total))),
        ];
    }

    private static List<(string Label, string Value, double Share)> HeatRows(Sample sample) =>
    [
        ("GPU", Format.Degrees(sample.Heat.Gpu), (sample.Heat.Gpu ?? 0) / 100),
        ("System", Format.Degrees(sample.Heat.System), (sample.Heat.System ?? 0) / 100),
        ("Slows down at", Format.Degrees(sample.Heat.GpuLimit), 0),
        ("Power use", sample.Battery switch
        {
            null => Format.Missing,
            { PluggedIn: true } => "Plugged in",
            { Watts: var watts } => Format.Watts(watts),
        }, 0),
    ];

    private static string Calm(Sample sample) => sample.Battery switch
    {
        null => $"CPU {Format.WholePercent(sample.Cpu)}, memory {Format.WholePercent(sample.MemoryPercent)}",
        { PluggedIn: true } battery => $"Battery {Format.WholePercent(battery.Charge)}, plugged in",
        { Left: { } left } battery => $"Battery {Format.WholePercent(battery.Charge)}, {Format.Duration(left)} left",
        { } battery => $"Battery {Format.WholePercent(battery.Charge)}",
    };

    private static double Total(Sample sample, Metric metric) => metric switch
    {
        Metric.Cpu => sample.Cpu,
        Metric.Memory => sample.MemoryGb,
        Metric.Gpu => sample.Gpu,
        Metric.Disk => sample.DiskMb,
        _ => 0,
    };

    private static double Use(AppUse app, Metric metric) => metric switch
    {
        Metric.Cpu => app.Cpu,
        Metric.Memory => app.MemoryGb,
        Metric.Gpu => app.Gpu,
        Metric.Disk => app.DiskMb,
        _ => 0,
    };

    private static string Text(double use, Metric metric) => metric switch
    {
        Metric.Memory => Format.Gigabytes(use),
        Metric.Disk => Format.DiskRate(use),
        _ => Format.Percent(use),
    };
}
