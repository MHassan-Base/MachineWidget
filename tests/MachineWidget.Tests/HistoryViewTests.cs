using MachineWidget.App;
using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

public class HistoryViewTests
{
    private const double Width = 400;
    private readonly WidgetViewModel _widget = NewWidget();

    private static Sample At(int minutes) => Calm with { At = Noon.AddMinutes(minutes), Cpu = minutes };

    private static readonly Sample[] Hour = [.. Enumerable.Range(0, 61).Select(At)];

    [Theory]
    [InlineData(-50, 0)]
    [InlineData(200, 30)]
    [InlineData(399, 60)]
    [InlineData(900, 60)]
    public void Sideways_picks_the_moment(double x, int expected) =>
        Assert.Equal(expected, HistoryLayout.IndexAt(x, Width, Hour));

    [Fact]
    public void A_short_history_sits_at_the_right() =>
        Assert.Equal(0, HistoryLayout.IndexAt(10, Width, [.. Hour.TakeLast(3)]));

    [Theory]
    [InlineData(-5, Metric.Cpu)]
    [InlineData(80, Metric.Memory)]
    [InlineData(300, Metric.Disk)]
    [InlineData(900, Metric.Disk)]
    public void Up_and_down_picks_the_reading(double y, Metric expected) => Assert.Equal(expected, HistoryLayout.MetricAt(y));

    [Fact]
    public void Going_back_shows_that_moment_without_offering_to_end_apps()
    {
        foreach (var sample in Hour) _widget.Show(sample, []);
        _widget.Moment = 5;

        Assert.Equal($"At {Noon.AddMinutes(5).ToLocalTime():t}", _widget.Headline);
        Assert.Equal(("What was using memory", "Back to now", "5%"), (_widget.Subtitle, _widget.ActionLabel, _widget.Tiles[0].Value));
        Assert.All(_widget.Rows.Where(r => r.IsShown), row => Assert.Equal(RowKind.Plain, row.Kind));
    }

    [Fact]
    public void The_chosen_moment_stays_put_while_time_moves_on()
    {
        for (var i = 0; i < 121; i++) _widget.Show(Calm with { At = Noon.AddSeconds(i * 30), Cpu = i / 2.0 }, []);
        _widget.Moment = 10;
        _widget.Show(Calm with { At = Noon.AddSeconds(121 * 30) }, []);
        Assert.Equal((9, "5%"), (_widget.Moment, _widget.Tiles[0].Value));
    }

    [Fact]
    public void The_header_button_returns_to_now()
    {
        foreach (var sample in Hour) _widget.Show(sample, []);
        _widget.Moment = 5;
        _widget.Act.Execute(null);
        Assert.Equal((60, "All good", (string?)null), (_widget.Moment, _widget.Headline, _widget.ActionLabel));
    }

    [Fact]
    public void Leaving_the_history_returns_to_now()
    {
        foreach (var sample in Hour) _widget.Show(sample, []);
        _widget.Moment = 5;
        _widget.Tab = WidgetTab.Settings;
        Assert.Equal("All good", _widget.Headline);
    }

    [Fact]
    public void Temperature_joins_the_other_health_rows()
    {
        _widget.ShowHealth([HealthRules.Battery(100, 95), HealthRules.Crashes(0)]);
        _widget.Show(Calm with { Heat = new Heat(88, 60, 87) }, []);
        Assert.Equal(["Battery", "Temperature", "Crashes"], _widget.Health.Select(r => r.Name));
        Assert.Equal(("GPU 88°, system 60°", HealthState.Bad), (_widget.Health[1].Text, _widget.Health[1].State));
    }
}
