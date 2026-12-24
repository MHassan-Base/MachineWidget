using System.Windows.Input;
using MachineWidget.App;

namespace MachineWidget.Tests;

public class SettingsViewModelTests
{
    private const ModifierKeys CtrlShift = ModifierKeys.Control | ModifierKeys.Shift;

    private readonly FakeSystem _system = new();
    private readonly SettingsViewModel _settings;

    public SettingsViewModelTests() => _settings = new SettingsViewModel(new Settings(), _system);

    [Fact]
    public void Claims_the_saved_key_at_the_start()
    {
        Assert.Equal("Ctrl + Alt + M", _system.Claimed?.ToString());
        Assert.Equal(("Ctrl + Alt + M", "Works from any app"), (_settings.KeyText, _settings.KeyNote));
    }

    [Fact]
    public void Records_a_new_key()
    {
        _settings.Record.Execute(null);
        Assert.Equal(("Listening", "Press new keys, or Esc"), (_settings.KeyText, _settings.KeyNote));
        Assert.Null(_system.Claimed);

        _settings.Press(CtrlShift, Key.LeftShift);
        _settings.Press(ModifierKeys.None, Key.K);
        Assert.True(_settings.IsRecording);

        _settings.Press(CtrlShift, Key.K);
        Assert.Equal(("Ctrl + Shift + K", "Ctrl + Shift + K"), (_settings.KeyText, _system.Claimed?.ToString()));
    }

    [Fact]
    public void Escape_keeps_the_old_key()
    {
        _settings.Record.Execute(null);
        _settings.Press(ModifierKeys.None, Key.Escape);
        Assert.Equal(("Ctrl + Alt + M", "Ctrl + Alt + M"), (_settings.KeyText, _system.Claimed?.ToString()));
    }

    [Fact]
    public void A_key_another_app_holds_is_refused()
    {
        _system.TakenByOthers.Add("Ctrl + Shift + K");
        _settings.Record.Execute(null);
        _settings.Press(CtrlShift, Key.K);
        Assert.Equal(("Ctrl + Alt + M", "Ctrl + Shift + K is already in use"), (_settings.KeyText, _settings.KeyNote));
        Assert.Equal("Ctrl + Alt + M", _system.Claimed?.ToString());
    }

    [Fact]
    public void Says_so_when_the_saved_key_is_taken()
    {
        var system = new FakeSystem { TakenByOthers = { "Ctrl + Alt + M" } };
        Assert.Equal("Ctrl + Alt + M is already in use", new SettingsViewModel(new Settings(), system).KeyNote);
    }

    [Fact]
    public void Start_with_Windows_goes_straight_to_the_system()
    {
        _settings.StartsWithWindows = true;
        Assert.True(_system.StartsWithWindows);
    }

    [Fact]
    public void The_Windows_key_is_not_accepted()
    {
        _settings.Record.Execute(null);
        _settings.Press(ModifierKeys.Control | ModifierKeys.Windows, Key.K);
        Assert.True(_settings.IsRecording);
    }
}
