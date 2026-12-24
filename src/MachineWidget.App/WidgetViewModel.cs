using MachineWidget.Core;
using MachineWidget.Platform;

namespace MachineWidget.App;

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

public enum RowKind { Plain, Endable, Question, Ending, StillOpen, Refused }

public sealed record RowContent(string Label, string Value = "", double Share = 0, RowKind Kind = RowKind.Plain, string? AppId = null);

public sealed class RowViewModel : Observable
{
    private RowContent? _content;
    private string _label = "", _value = "";
    private double _share;
    private RowKind _kind;
    private string? _appId;
    private bool _isShown;

    public string Label { get => _label; private set => Set(ref _label, value); }
    public string Value { get => _value; private set => Set(ref _value, value); }
    public double Share { get => _share; private set => Set(ref _share, value); }
    public RowKind Kind { get => _kind; private set => Set(ref _kind, value); }
    public string? AppId { get => _appId; private set => Set(ref _appId, value); }
    public bool IsShown { get => _isShown; private set => Set(ref _isShown, value); }

    /// <summary>What the row says, or null to hide it.</summary>
    public RowContent? Content
    {
        set
        {
            if (_content == value) return;
            _content = value;
            IsShown = value is not null;
            if (value is not null) (Label, Value, Share, Kind, AppId) = value;
        }
    }

    /// <summary>What a screen reader calls the item.</summary>
    public override string ToString() => $"{Label} {Value}";
}

public sealed record SessionRow(string Id, string Name, string Text, SessionState State);

/// <summary>What the widget says about the latest sample.</summary>
public sealed class WidgetViewModel : Observable
{
    private const int RowCount = 4, SessionCount = 3;

    private static readonly SessionState[] MostUrgentFirst =
        [SessionState.Asking, SessionState.Finished, SessionState.Working, SessionState.Idle];

    /// <summary>Below this an app would only show as zero.</summary>
    private const double Noticeable = 0.04;

    private readonly IWidgetHost _host;
    private readonly History _history = new();
    private IReadOnlyList<HealthRow> _healthRows = [];
    private IReadOnlyList<ClaudeSession> _claude = [];
    private Sample? _sample, _pinned;
    private Alert? _alert;
    private (string Id, string Name, RowKind Kind)? _ending;
    private Metric _metric;
    private WidgetMode _mode;
    private WidgetTab _tab;
    private Tone _tone;
    private string _headline = "", _subtitle = "";
    private string? _actionLabel;
    private HistoryView? _historyView;
    private IReadOnlyList<HealthRow> _health = [];
    private IReadOnlyList<SessionRow> _sessions = [];
    private int _moment, _lastMoment;

    public WidgetViewModel(Settings saved, SettingsViewModel settings, IWidgetHost host)
    {
        (_metric, _mode, _tab, Settings, _host) = (saved.Metric, saved.Mode, saved.Tab, settings, host);
        Tiles =
        [
            new(Metric.Cpu, "CPU", "CPU"), new(Metric.Memory, "Memory", "Mem"),
            new(Metric.Gpu, "GPU", "GPU"), new(Metric.Heat, "Heat", "Heat"),
        ];
        Rows = [.. Enumerable.Range(0, RowCount).Select(_ => new RowViewModel())];
        SelectMetric = new(metric =>
        {
            Metric = metric;
            _ending = null;
            Refresh();
        });
        OpenMetric = new(metric =>
        {
            SelectMetric.Execute(metric);
            SetMode!.Execute(WidgetMode.Card);
        });
        SetMode = new(mode =>
        {
            Mode = mode;
            KeepApp!.Execute(null);
        });
        ToggleDetails = new(() => SetMode.Execute(Mode == WidgetMode.More ? WidgetMode.Card : WidgetMode.More));
        AskToEnd = new(AskAbout);
        ConfirmEnd = new(() => _ = EndAsync());
        KeepApp = new(() =>
        {
            _ending = null;
            _pinned = null;
            Settings.StopRecording();
            Refresh();
        });
        OpenTerminal = new(host.OpenTerminal);
        StopServer = new(server => _ = StopAsync(server));
        Act = new(() =>
        {
            if (_pinned is not null) KeepApp.Execute(null);
            else if (_alert?.Action is { } action) Do(action);
        });
        Refresh();
    }

    public SettingsViewModel Settings { get; }
    public DevViewModel Dev { get; } = new();
    public IReadOnlyList<TileViewModel> Tiles { get; }
    public IReadOnlyList<RowViewModel> Rows { get; }
    public Command<Metric> SelectMetric { get; }
    public Command<Metric> OpenMetric { get; }
    public Command<WidgetMode> SetMode { get; }
    public Command ToggleDetails { get; }
    public Command<string> AskToEnd { get; }
    public Command ConfirmEnd { get; }

    /// <summary>Drops any question, stops listening for a shortcut and returns to now.</summary>
    public Command KeepApp { get; }

    public Command<string> OpenTerminal { get; }
    public Command<DevServer> StopServer { get; }

    /// <summary>Does what the header's button says.</summary>
    public Command Act { get; }

    public Metric Metric { get => _metric; private set => Set(ref _metric, value); }
    public WidgetTab Tab
    {
        get => _tab;
        set
        {
            if (Set(ref _tab, value)) KeepApp.Execute(null);
        }
    }

    public WidgetMode Mode { get => _mode; private set => Set(ref _mode, value); }
    public Tone Tone { get => _tone; private set => Set(ref _tone, value); }
    public string Headline { get => _headline; private set => Set(ref _headline, value); }
    public string Subtitle { get => _subtitle; private set => Set(ref _subtitle, value); }

    /// <summary>The header button's text, or null when there is nothing to do.</summary>
    public string? ActionLabel { get => _actionLabel; private set => Set(ref _actionLabel, value); }

    /// <summary>The chart's content, kept up to date only while it is on screen.</summary>
    public HistoryView? History { get => _historyView; private set => Set(ref _historyView, value); }
    public IReadOnlyList<HealthRow> Health { get => _health; private set => SetList(ref _health, value); }
    public IReadOnlyList<SessionRow> Sessions { get => _sessions; private set => SetList(ref _sessions, value); }
    public int LastMoment { get => _lastMoment; private set => Set(ref _lastMoment, value); }

    /// <summary>The position in the last hour being looked at. The last one is now.</summary>
    public int Moment
    {
        get => _moment;
        set
        {
            if (value == _moment || value < 0 || value > LastMoment) return;
            _pinned = value == LastMoment ? null : _history.Samples[value];
            _ending = null;
            Refresh();
        }
    }

    /// <summary>Shows the latest readings and returns everything that wants attention.</summary>
    public IReadOnlyList<Alert> Show(Sample sample, IReadOnlyList<ClaudeSession> sessions)
    {
        _sample = sample;
        _claude = [.. sessions.OrderBy(s => Array.IndexOf(MostUrgentFirst, s.State))];
        _history.Add(sample);
        var alerts = Alerts.Evaluate(sample, sessions, Settings.Level);
        _alert = alerts.FirstOrDefault();
        Sessions = [.. _claude.Take(SessionCount).Select(s => new SessionRow(s.Id, s.Name, Doing(s, sample.At), s.State))];
        Refresh();
        return alerts;
    }

    /// <summary>The PC could not be read this time. The old numbers stay, but the header says so.</summary>
    public void ShowUnreadable()
    {
        _alert = new Alert("stale", "stale", Tone.Warn, "No new readings", "Trying again every second", null);
        Refresh();
    }

    public void ShowHealth(IReadOnlyList<HealthRow> rows)
    {
        _healthRows = rows;
        Refresh();
    }

    public void ShowDev(UsageTotals usage, IReadOnlyList<DevServer> servers) => Dev.Show(usage, _claude, servers);

    public void Do(AlertAction action)
    {
        if (action.Kind == ActionKind.EndApp) AskAbout(action.Target);
        else _host.OpenTerminal(action.Target);
    }

    private async Task StopAsync(DevServer server)
    {
        if (await _host.StopServerAsync(server) != EndResult.Ended) Dev.Refuse(server);
    }

    private static string Doing(ClaudeSession session, DateTimeOffset now) => session.State switch
    {
        SessionState.Asking => "Waiting for your OK",
        SessionState.Finished => "Finished",
        SessionState.Idle => "Idle",
        _ when now - session.Since < TimeSpan.FromMinutes(1) => "Working, just now",
        _ => $"Working, {Format.Duration(TimeSpan.FromMinutes(Math.Floor((now - session.Since).TotalMinutes)))}",
    };

    private void AskAbout(string appId)
    {
        if (_sample?.Apps.FirstOrDefault(a => a.Id == appId) is not { CanEnd: true } app) return;
        if (_metric == Metric.Heat) Metric = Metric.Cpu;
        if (Mode == WidgetMode.Pill) Mode = WidgetMode.Card;
        _pinned = null;
        _ending = (app.Id, app.Name, RowKind.Question);
        Refresh();
    }

    private async Task EndAsync()
    {
        if (_ending is not { Kind: RowKind.Question or RowKind.StillOpen } asked) return;
        var ending = asked with { Kind = RowKind.Ending };
        _ending = ending;
        Refresh();

        var result = await _host.EndAppAsync(asked.Id, force: asked.Kind == RowKind.StillOpen);
        // By now the person may be answering a question about another app, which must stay.
        if (_ending is not null && _ending != ending) return;
        _ending = result switch
        {
            EndResult.StillOpen => asked with { Kind = RowKind.StillOpen },
            EndResult.Refused => asked with { Kind = RowKind.Refused },
            _ => null,
        };
        Refresh();
    }

    private void Refresh()
    {
        foreach (var tile in Tiles) tile.IsSelected = tile.Metric == _metric;
        if (_sample is not { } live)
        {
            if (_alert is { } only) (Tone, Headline, Subtitle, ActionLabel) = Describe(only);
            return;
        }

        LastMoment = _history.Samples.Count - 1;
        var pinnedAt = _pinned is null ? -1 : _history.Samples.IndexOf(_pinned);
        if (pinnedAt < 0) _pinned = null;
        Set(ref _moment, _pinned is null ? LastMoment : pinnedAt, nameof(Moment));

        var sample = _pinned ?? live;
        (Tone, Headline, Subtitle, ActionLabel) = Header(live);
        foreach (var tile in Tiles) Fill(tile, sample);
        var rows = _metric == Metric.Heat ? HeatRows(sample) : AppRows(sample);
        for (var i = 0; i < RowCount; i++) Rows[i].Content = rows.ElementAtOrDefault(i);

        if (Mode == WidgetMode.More && Tab == WidgetTab.History) History = new HistoryView([.. _history.Samples], _pinned, _metric);
        if (_healthRows.Count > 0) ShowHealthWith(live.Heat);
    }

    private (Tone, string Headline, string Subtitle, string? Action) Header(Sample live)
    {
        if (_pinned is { } past)
        {
            var question = _metric switch
            {
                Metric.Heat => "How warm it was",
                Metric.Memory => "What was using memory",
                Metric.Disk => "What was using the disk",
                _ => $"What was using the {_metric.ToString().ToUpperInvariant()}",
            };
            return (Tone.Calm, $"At {past.At.ToLocalTime():t}", question, "Back to now");
        }

        return _alert is { } alert ? Describe(alert) : (Tone.Calm, "All good", Calm(live), null);
    }

    private static (Tone, string, string, string?) Describe(Alert alert) => (alert.Tone, alert.Title, alert.Text, alert.Action?.Label);

    private void ShowHealthWith(Heat heat)
    {
        var rows = _healthRows.ToList();
        rows.Insert(rows[0].Name == "Battery" ? 1 : 0, HealthRules.Temperature(heat));
        Health = rows;
    }

    private static void Fill(TileViewModel tile, Sample sample)
    {
        var total = Reading.Total(sample, tile.Metric) ?? 0;
        tile.Value = Reading.Text(sample, tile.Metric);
        tile.Fill = Math.Clamp(total / Reading.Limit(sample, tile.Metric), 0, 1);
        tile.TopShare = total > 0 ? Math.Min(1, sample.Apps.Max(a => Reading.Use(a, tile.Metric)) / total) : 0;
    }

    private List<RowContent> AppRows(Sample sample)
    {
        if (!sample.Apps.Any(a => a.Id == _ending?.Id)) _ending = null;

        var total = Reading.Total(sample, _metric) ?? 0;
        var rows = sample.Apps
            .Select(app => (App: app, Use: Reading.Use(app, _metric)))
            .Where(row => row.Use > Noticeable)
            .OrderByDescending(row => row.Use)
            .Take(RowCount)
            .Select(row => row.App.Id == _ending?.Id ? EndingRow() : new RowContent(
                row.App.Name, Reading.UseText(row.App, _metric), Math.Min(1, row.Use / total),
                row.App.CanEnd && _pinned is null ? RowKind.Endable : RowKind.Plain, row.App.Id))
            .ToList();

        // The question must not slide away from under the pointer when the ranking changes.
        if (_ending is { } ending && !rows.Exists(row => row.AppId == ending.Id)) rows.Insert(0, EndingRow());
        return rows;
    }

    private RowContent EndingRow()
    {
        var (id, name, kind) = _ending!.Value;
        var label = kind switch
        {
            RowKind.Question => $"End {name}?",
            RowKind.Ending => $"Ending {name}",
            RowKind.StillOpen => $"{name} is still open",
            _ => $"Couldn't end {name}",
        };
        return new RowContent(label, Kind: kind, AppId: id);
    }

    private static List<RowContent> HeatRows(Sample sample) =>
    [
        new("GPU", Format.Degrees(sample.Heat.Gpu), (sample.Heat.Gpu ?? 0) / 100),
        new("System", Format.Degrees(sample.Heat.System), (sample.Heat.System ?? 0) / 100),
        new("Slows down at", Format.Degrees(sample.Heat.GpuLimit)),
        new("Power use", sample.Battery switch
        {
            null => Format.Missing,
            { PluggedIn: true } => "Plugged in",
            { Watts: var watts } => Format.Watts(watts),
        }),
    ];

    private static string Calm(Sample sample) => sample.Battery switch
    {
        null => $"CPU {Format.WholePercent(sample.Cpu)}, memory {Format.WholePercent(sample.MemoryPercent)}",
        { PluggedIn: true } battery => $"Battery {Format.WholePercent(battery.Charge)}, plugged in",
        { Left: { } left } battery => $"Battery {Format.WholePercent(battery.Charge)}, {Format.Duration(left)} left",
        { } battery => $"Battery {Format.WholePercent(battery.Charge)}",
    };
}
