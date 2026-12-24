using MachineWidget.App;
using MachineWidget.Core;
using MachineWidget.Platform;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

public class ClaudeViewTests
{
    private readonly FakeHost _host = new();
    private readonly WidgetViewModel _widget;

    public ClaudeViewTests() => _widget = NewWidget(host: _host);

    private static ClaudeSession Named(string name, SessionState state, int minutesAgo = 0) =>
        new(name, 1, name, state, Noon.AddMinutes(-minutesAgo), name);

    [Fact]
    public void Sessions_are_listed_most_urgent_first_and_three_at_most()
    {
        _widget.Show(Calm,
        [
            Named("a", SessionState.Idle), Named("b", SessionState.Working, 4), Named("c", SessionState.Asking), Named("d", SessionState.Finished),
        ]);
        Assert.Equal(["c Waiting for your OK", "d Finished", "b Working, 4 min"], _widget.Sessions.Select(s => $"{s.Name} {s.Text}"));
    }

    [Fact]
    public void Work_that_just_began_says_so()
    {
        _widget.Show(Calm, [Named("a", SessionState.Working)]);
        Assert.Equal("Working, just now", _widget.Sessions[0].Text);
    }

    [Fact]
    public void The_header_opens_the_terminal_that_is_waiting()
    {
        _widget.Show(Calm, [Named("a", SessionState.Asking)]);
        _widget.Act.Execute(null);
        Assert.Equal(["a"], _host.Asked);
    }

    [Fact]
    public void Dev_tab_sums_up_Claude()
    {
        _widget.Show(Calm, [Named("a", SessionState.Idle), Named("b", SessionState.Idle)]);
        _widget.ShowDev(new UsageTotals(4.37, 38, new Dictionary<string, SessionUsage> { ["a"] = new(1.84, 84) }), []);
        Assert.Equal("Claude, about $4.37 today, 38% of your 5-hour limit", _widget.Dev.Summary);
        Assert.Equal([("a", "Context 84% full, $1.84", true), ("b", "Context –, cost –", false)],
            _widget.Dev.Sessions.Select(s => (s.Name, s.Text, s.IsNearlyFull)));
    }

    [Fact]
    public void Unknown_totals_are_left_out()
    {
        _widget.ShowDev(new UsageTotals(null, null, new Dictionary<string, SessionUsage>()), []);
        Assert.Equal("Claude", _widget.Dev.Summary);
    }

    [Fact]
    public async Task A_server_that_cannot_be_stopped_says_so()
    {
        var server = new DevServer("portal", 5173, 9);
        var nothing = new UsageTotals(null, null, new Dictionary<string, SessionUsage>());
        _widget.ShowDev(nothing, [server]);
        Assert.Equal("localhost:5173", _widget.Dev.Servers[0].Text);

        _widget.StopServer.Execute(server);
        Assert.Equal(["portal"], _host.Asked);
        _host.Result.SetResult(EndResult.Refused);
        await Task.Yield();
        _widget.ShowDev(nothing, [server]);
        Assert.Equal("Couldn't stop it", _widget.Dev.Servers[0].Text);
    }
}
