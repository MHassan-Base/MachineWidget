using MachineWidget.App;
using MachineWidget.Core;
using MachineWidget.Platform;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

public class EndAppFlowTests
{
    private readonly FakeHost _host = new();
    private readonly WidgetViewModel _widget;

    public EndAppFlowTests()
    {
        _widget = NewWidget(host: _host);
        _widget.Show(Calm, []);
    }

    private string[] Labels => [.. _widget.Rows.Where(r => r.IsShown).Select(r => r.Label)];

    [Fact]
    public void Only_apps_that_may_be_ended_are_offered() =>
        Assert.Equal([RowKind.Plain, RowKind.Endable, RowKind.Endable], _widget.Rows.Take(3).Select(r => r.Kind));

    [Fact]
    public void Asks_first_and_keep_changes_nothing()
    {
        _widget.AskToEnd.Execute("chrome");
        Assert.Equal((RowKind.Question, "End Chrome?"), (_widget.Rows[1].Kind, _widget.Rows[1].Label));

        _widget.KeepApp.Execute(null);
        Assert.Equal(["Windows", "Chrome", "Node"], Labels);
        Assert.Empty(_host.Asked);
    }

    [Fact]
    public void The_question_stays_when_the_app_drops_out_of_the_top_four()
    {
        _widget.AskToEnd.Execute("node");
        var busy = Enumerable.Range(1, 5).Select(i => new AppUse($"a{i}", $"App {i}", true, 0, i, 0, 0));
        _widget.Show(Calm with { Apps = [.. busy, Node] }, []);
        Assert.Equal(["End Node?", "App 5", "App 4", "App 3"], Labels);
    }

    [Fact]
    public async Task Confirming_ends_the_app()
    {
        _widget.AskToEnd.Execute("chrome");
        _widget.ConfirmEnd.Execute(null);
        Assert.Equal(["chrome"], _host.Asked);
        Assert.Equal("Ending Chrome", _widget.Rows[1].Label);

        _host.Result.SetResult(EndResult.Ended);
        await Task.Yield();
        Assert.Equal("Chrome", _widget.Rows[1].Label);
    }

    [Fact]
    public async Task A_refusal_is_said_out_loud_until_dismissed()
    {
        _widget.AskToEnd.Execute("chrome");
        _widget.ConfirmEnd.Execute(null);
        _host.Result.SetResult(EndResult.Refused);
        await Task.Yield();
        _widget.Show(Calm, []);
        Assert.Equal((RowKind.Refused, "Couldn't end Chrome"), (_widget.Rows[1].Kind, _widget.Rows[1].Label));

        _widget.KeepApp.Execute(null);
        Assert.Equal("Chrome", _widget.Rows[1].Label);
    }

    [Fact]
    public void The_question_goes_away_when_the_app_closes_itself()
    {
        _widget.AskToEnd.Execute("node");
        _widget.Show(Calm with { Apps = [Chrome, WindowsApp] }, []);
        Assert.Equal(["Windows", "Chrome"], Labels);
    }

    [Fact]
    public void The_header_offers_to_end_the_app_behind_an_alert()
    {
        _widget.Show(Calm with { Cpu = 90, Apps = [Chrome with { Cpu = 70 }, WindowsApp] }, []);
        Assert.Equal("End Chrome", _widget.ActionLabel);

        _widget.SetMode.Execute(WidgetMode.Pill);
        _widget.SelectMetric.Execute(Metric.Heat);
        _widget.Act.Execute(null);
        Assert.Equal(WidgetMode.Card, _widget.Mode);
        Assert.Contains("End Chrome?", Labels);
    }

    [Fact]
    public void A_calm_header_has_no_action() => Assert.Null(_widget.ActionLabel);

    [Fact]
    public async Task An_app_with_unsaved_work_needs_a_second_answer()
    {
        _widget.AskToEnd.Execute("chrome");
        _widget.ConfirmEnd.Execute(null);
        _host.Result.SetResult(EndResult.StillOpen);
        await Task.Yield();
        Assert.Equal((RowKind.StillOpen, "Chrome is still open"), (_widget.Rows[1].Kind, _widget.Rows[1].Label));

        _widget.ConfirmEnd.Execute(null);
        Assert.Equal(["chrome", "chrome by force"], _host.Asked);
    }

    [Fact]
    public async Task A_late_answer_does_not_replace_a_question_about_another_app()
    {
        _widget.AskToEnd.Execute("chrome");
        _widget.ConfirmEnd.Execute(null);
        _widget.AskToEnd.Execute("node");
        _host.Result.SetResult(EndResult.Refused);
        await Task.Yield();
        Assert.Contains("End Node?", Labels);
    }
}
