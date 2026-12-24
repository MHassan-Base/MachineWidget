using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

public class AlertsTests
{
    private static string[] Kinds(Sample sample, AlertLevel level = AlertLevel.Normal, params ClaudeSession[] sessions) =>
        [.. Alerts.Evaluate(sample, sessions, level).Select(a => a.Kind)];

    [Fact]
    public void Calm_machine_wants_nothing() => Assert.Empty(Kinds(Calm));

    [Fact]
    public void Most_urgent_comes_first()
    {
        var everything = Calm with
        {
            Cpu = 100, MemoryGb = 15, Heat = new Heat(99, 50, 87),
            Battery = new Battery(5, false, 30, TimeSpan.FromMinutes(9)),
        };
        Assert.Equal(["ask", "heat", "batt", "mem", "done", "cpu"],
            Kinds(everything, AlertLevel.Normal, Session(SessionState.Finished), Session(SessionState.Asking)));
    }

    [Theory]
    [InlineData(AlertLevel.Urgent, 95)]
    [InlineData(AlertLevel.Normal, 85)]
    [InlineData(AlertLevel.Early, 75)]
    public void Memory_alerts_at_its_threshold(AlertLevel level, double percent)
    {
        var full = Calm with { MemoryTotalGb = 100, MemoryGb = percent };
        Assert.Equal(["mem"], Kinds(full, level));
        Assert.Empty(Kinds(full with { MemoryGb = percent - 0.1 }, level));
    }

    [Theory]
    [InlineData(AlertLevel.Urgent, 99)]
    [InlineData(AlertLevel.Normal, 80)]
    [InlineData(AlertLevel.Early, 60)]
    public void Cpu_alerts_at_its_threshold(AlertLevel level, double percent)
    {
        Assert.Equal(["cpu"], Kinds(Calm with { Cpu = percent }, level));
        Assert.Empty(Kinds(Calm with { Cpu = percent - 0.1 }, level));
    }

    [Theory]
    [InlineData(AlertLevel.Urgent, 10)]
    [InlineData(AlertLevel.Normal, 20)]
    [InlineData(AlertLevel.Early, 30)]
    public void Battery_alerts_at_its_threshold(AlertLevel level, double charge)
    {
        var low = Calm with { Battery = Calm.Battery! with { Charge = charge } };
        Assert.Equal(["batt"], Kinds(low, level));
        Assert.Empty(Kinds(low with { Battery = low.Battery! with { Charge = charge + 0.1 } }, level));
    }

    [Theory]
    [InlineData(AlertLevel.Urgent, 89)]
    [InlineData(AlertLevel.Normal, 87)]
    [InlineData(AlertLevel.Early, 77)]
    public void Heat_alerts_around_the_slowdown_point(AlertLevel level, double degrees)
    {
        Assert.Equal(["heat"], Kinds(Calm with { Heat = new Heat(degrees, 41, 87) }, level));
        Assert.Empty(Kinds(Calm with { Heat = new Heat(degrees - 0.1, 41, 87) }, level));
    }

    [Fact]
    public void Low_battery_is_ignored_while_plugged_in() =>
        Assert.Empty(Kinds(Calm with { Battery = new Battery(7, true, 0, null) }));

    [Fact]
    public void Missing_battery_and_heat_raise_nothing() =>
        Assert.Empty(Kinds(Calm with { Battery = null, Heat = new Heat(null, null, 87) }));

    [Fact]
    public void Heat_never_alerts_without_a_known_slowdown_point() =>
        Assert.Empty(Kinds(Calm with { Heat = new Heat(99, 50, null) }));

    [Fact]
    public void Battery_title_omits_an_unknown_time() =>
        Assert.Equal("Plug in", Assert.Single(Alerts.Evaluate(
            Calm with { Battery = new Battery(9, false, 0, null) }, [], AlertLevel.Normal)).Title);

    [Fact]
    public void Memory_alert_names_the_largest_app_and_offers_to_end_it()
    {
        var alert = Assert.Single(Alerts.Evaluate(
            Calm with { MemoryGb = 14, Apps = [Chrome with { MemoryGb = 7.1 }, WindowsApp] }, [], AlertLevel.Normal));
        Assert.Equal(new Alert("mem", "mem", Tone.Bad, "Memory is full", "Chrome has 7.1 GB",
            new AlertAction("End Chrome", ActionKind.EndApp, "chrome")), alert);
    }

    [Fact]
    public void An_app_that_cannot_be_ended_has_no_action() =>
        Assert.Null(Assert.Single(Alerts.Evaluate(Calm with { MemoryGb = 14 }, [], AlertLevel.Normal)).Action);

    [Fact]
    public void Claude_alert_opens_its_terminal() =>
        Assert.Equal(new Alert("ask", $"ask s1 {Noon.ToUnixTimeMilliseconds()}", Tone.Warn, "Claude needs your OK", "machinewidget",
            new AlertAction("Open terminal", ActionKind.OpenTerminal, "s1")),
            Assert.Single(Alerts.Evaluate(Calm, [Session(SessionState.Asking)], AlertLevel.Normal)));

    [Fact]
    public void Every_waiting_session_gets_its_own_alert()
    {
        var alerts = Alerts.Evaluate(Calm, [Session(SessionState.Asking), Session(SessionState.Asking) with { Id = "s2" }], AlertLevel.Normal);
        Assert.Equal(["s1", "s2"], alerts.Select(a => a.Action!.Target));
        Assert.Equal(2, alerts.DistinctBy(a => a.Key).Count());
    }

    [Fact]
    public void Asking_again_is_a_new_alert()
    {
        string Key(DateTimeOffset since) =>
            Assert.Single(Alerts.Evaluate(Calm, [Session(SessionState.Asking) with { Since = since }], AlertLevel.Normal)).Key;
        Assert.NotEqual(Key(Noon), Key(Noon.AddSeconds(3)));
    }
}
