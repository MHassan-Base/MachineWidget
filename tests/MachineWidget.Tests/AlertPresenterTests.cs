using MachineWidget.App;
using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

public class AlertPresenterTests
{
    private readonly AlertPresenter _presenter = new(_ => { });
    private int _second;

    private static Alert Of(string key) => new(key.Split(' ')[0], key, Tone.Bad, key, "", null);

    private string[] Tick(params string[] kinds) =>
        [.. _presenter.Update([.. kinds.Select(Of)], Noon.AddSeconds(_second++)).Select(a => a.Key)];

    [Fact]
    public void Each_alert_pops_once()
    {
        Assert.Equal(["mem"], Tick("mem"));
        Assert.Empty(Tick("mem"));
        Assert.Equal(["heat"], Tick("heat", "mem"));
    }

    [Fact]
    public void A_flickering_alert_does_not_pop_again_until_it_was_gone_for_a_while()
    {
        Tick("mem");
        for (var i = 0; i < 4; i++) Tick();
        Assert.Empty(Tick("mem"));

        for (var i = 0; i < 5; i++) Tick();
        Assert.Equal(["mem"], Tick("mem"));
    }

    [Fact]
    public void A_busy_cpu_never_pops() => Assert.Empty(Tick("cpu"));

    [Fact]
    public void Pop_ups_close_after_ten_seconds_except_a_question()
    {
        Tick("ask", "mem");
        for (var i = 0; i < 9; i++) Tick("ask", "mem");
        Assert.Equal(["ask", "mem"], _presenter.Open.Select(a => a.Key));
        Tick("ask", "mem");
        Assert.Equal(["ask"], _presenter.Open.Select(a => a.Key));
    }

    [Fact]
    public void A_pop_up_closes_when_its_reason_is_gone()
    {
        Tick("ask");
        Tick();
        Assert.Empty(_presenter.Open);
    }

    [Fact]
    public void Paused_alerts_stay_quiet_for_an_hour()
    {
        _presenter.Pause(Noon);
        Assert.Empty(Tick("mem"));
        _second = 3599;
        Assert.Empty(Tick("heat"));
        Assert.Equal(["batt"], Tick("batt"));
        Assert.False(_presenter.IsPaused);
    }

    [Fact]
    public void Acting_on_a_pop_up_closes_it()
    {
        var done = new List<AlertAction>();
        var presenter = new AlertPresenter(done.Add);
        var action = new AlertAction("End Chrome", ActionKind.EndApp, "chrome");
        presenter.Update([Of("mem") with { Action = action }], Noon);

        presenter.Act.Execute(presenter.Open[0]);
        Assert.Equal([action], done);
        Assert.Empty(presenter.Open);
    }

    [Fact]
    public void A_second_session_pops_and_closes_on_its_own()
    {
        Tick("ask a");
        Assert.Equal(["ask b"], Tick("ask a", "ask b"));
        Tick("ask b");
        Assert.Equal(["ask b"], _presenter.Open.Select(a => a.Key));
    }
}
