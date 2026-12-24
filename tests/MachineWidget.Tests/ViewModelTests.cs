using MachineWidget.App;
using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

public class ViewModelTests
{
    private readonly WidgetViewModel _widget = NewWidget();

    private string[] RowText() => [.. _widget.Rows.Where(r => r.IsShown).Select(r => $"{r.Label} {r.Value}")];

    [Fact]
    public void Calm_machine_says_all_good()
    {
        _widget.Show(Calm, []);
        Assert.Equal((Tone.Calm, "All good", "Battery 64%, 3 h 5 min left"), (_widget.Tone, _widget.Headline, _widget.Subtitle));
    }

    [Fact]
    public void Plugged_in_battery_says_so()
    {
        _widget.Show(Calm with { Battery = new Battery(17.1, true, 0, null) }, []);
        Assert.Equal("Battery 17%, plugged in", _widget.Subtitle);
    }

    [Fact]
    public void Pc_without_a_battery_shows_use_instead()
    {
        _widget.Show(Calm with { Battery = null }, []);
        Assert.Equal("CPU 11%, memory 60%", _widget.Subtitle);
    }

    [Fact]
    public void Headline_is_the_most_urgent_alert()
    {
        _widget.Show(Calm with { Cpu = 90, MemoryGb = 14 }, []);
        Assert.Equal((Tone.Bad, "Memory is full"), (_widget.Tone, _widget.Headline));
    }

    [Fact]
    public void Tiles_show_all_four_readings()
    {
        _widget.Show(Calm, []);
        Assert.Equal(["CPU 11%", "Memory 60%", "GPU 5%", "Heat 45°"], _widget.Tiles.Select(t => $"{t.Name} {t.Value}"));
        Assert.Equal(0.6, _widget.Tiles[1].Fill, 3);
        Assert.Equal(3.6 / 9, _widget.Tiles[1].TopShare, 3);
    }

    [Fact]
    public void Unknown_heat_is_a_dash_not_a_number()
    {
        _widget.Show(Calm with { Heat = new Heat(null, null, null) }, []);
        Assert.Equal(("–", 0), (_widget.Tiles[3].Value, _widget.Tiles[3].Fill));
    }

    [Fact]
    public void Rows_rank_the_top_four_for_the_selected_reading()
    {
        var apps = Enumerable.Range(1, 6).Select(i => new AppUse($"a{i}", $"App {i}", true, i, 7 - i, 0, 0)).ToList();
        _widget.Show(Calm with { Apps = apps }, []);
        Assert.Equal(["App 1 6.0 GB", "App 2 5.0 GB", "App 3 4.0 GB", "App 4 3.0 GB"], RowText());

        _widget.SelectMetric.Execute(Metric.Cpu);
        Assert.Equal(["App 6 6.0%", "App 5 5.0%", "App 4 4.0%", "App 3 3.0%"], RowText());
        Assert.True(_widget.Tiles[0].IsSelected);
        Assert.False(_widget.Tiles[1].IsSelected);
    }

    [Fact]
    public void Apps_using_nothing_are_left_out()
    {
        _widget.SelectMetric.Execute(Metric.Gpu);
        _widget.Show(Calm, []);
        Assert.Equal(["Windows 2.4%", "Chrome 2.0%"], RowText());
    }

    [Theory]
    [InlineData(false, "Power use 9 W")]
    [InlineData(true, "Power use Plugged in")]
    public void Heat_rows_explain_the_temperature(bool pluggedIn, string power)
    {
        _widget.SelectMetric.Execute(Metric.Heat);
        _widget.Show(Calm with { Battery = Calm.Battery! with { PluggedIn = pluggedIn } }, []);
        Assert.Equal(["GPU 45°", "System 41°", "Slows down at 87°", power], RowText());
    }

    [Fact]
    public void The_chosen_level_decides_when_to_alert()
    {
        _widget.Settings.Level = AlertLevel.Early;
        _widget.Show(Calm with { Cpu = 65 }, []);
        Assert.Equal(Tone.Warn, _widget.Tone);
    }

    [Fact]
    public void Details_open_and_close()
    {
        _widget.ToggleDetails.Execute(null);
        Assert.Equal(WidgetMode.More, _widget.Mode);
        _widget.ToggleDetails.Execute(null);
        Assert.Equal(WidgetMode.Card, _widget.Mode);
    }

    [Fact]
    public void Starts_the_way_it_was_left()
    {
        var widget = NewWidget(new Settings { Mode = WidgetMode.Pill, Metric = Metric.Gpu });
        Assert.Equal((WidgetMode.Pill, Metric.Gpu), (widget.Mode, widget.Metric));
        Assert.True(widget.Tiles[2].IsSelected);
    }

    [Fact]
    public void Says_so_when_readings_stop_and_recovers()
    {
        _widget.Show(Calm, []);
        _widget.ShowUnreadable();
        Assert.Equal((Tone.Warn, "No new readings", "Trying again every second"), (_widget.Tone, _widget.Headline, _widget.Subtitle));
        _widget.SelectMetric.Execute(Metric.Cpu);
        Assert.Equal("No new readings", _widget.Headline);

        _widget.Show(Calm, []);
        Assert.Equal("All good", _widget.Headline);
    }

    [Fact]
    public void Unknown_power_use_is_a_dash()
    {
        _widget.SelectMetric.Execute(Metric.Heat);
        _widget.Show(Calm with { Battery = Calm.Battery! with { Watts = null } }, []);
        Assert.Contains("Power use –", RowText());
    }

    [Fact]
    public void Leaving_the_settings_stops_listening_for_a_shortcut()
    {
        _widget.ToggleDetails.Execute(null);
        _widget.Settings.Record.Execute(null);
        _widget.ToggleDetails.Execute(null);
        Assert.Equal((false, "Ctrl + Alt + M"), (_widget.Settings.IsRecording, _widget.Settings.KeyText));
    }

    [Fact]
    public void Says_so_when_even_the_first_reading_fails()
    {
        _widget.ShowUnreadable();
        Assert.Equal("No new readings", _widget.Headline);
    }
}
