using System.IO;
using System.Windows.Input;
using MachineWidget.App;
using MachineWidget.Core;

namespace MachineWidget.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly SettingsStore _store;

    public SettingsStoreTests() => _store = new SettingsStore(_folder.Path);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void First_run_uses_the_defaults()
    {
        var settings = _store.Load();
        Assert.Equal(new Settings(), settings);
        Assert.Equal("Ctrl + Alt + M", settings.Key.ToString());
    }

    [Fact]
    public void Remembers_everything()
    {
        var settings = new Settings
        {
            Mode = WidgetMode.Pill, Metric = Metric.Heat, Sound = false, Level = AlertLevel.Early,
            Key = new Shortcut(ModifierKeys.Control | ModifierKeys.Shift, Key.D1), Position = new ScreenPosition(-300, 40, ScreenCorner.BottomLeft),
        };
        _store.Save(settings);
        Assert.Equal(settings, _store.Load());
        Assert.Single(Directory.GetFiles(_folder.Path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"Mode\": \"Pi")]
    [InlineData("{ \"Mode\": \"Sideways\" }")]
    [InlineData("{ \"Key\": null }")]
    public void A_damaged_file_falls_back_to_the_defaults(string content)
    {
        File.WriteAllText(_folder.File("settings.json"), content);
        Assert.Equal(new Settings(), _store.Load());
    }

    [Fact]
    public void A_file_that_cannot_be_written_does_not_stop_the_widget()
    {
        _store.Save(new Settings());
        using (File.Open(_folder.File("settings.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            _store.Save(new Settings { Sound = false });
        Assert.True(_store.Load().Sound);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{ \"Sound\": true }")]
    [InlineData("{ \"Level\": 7 }")]
    [InlineData("{ \"Position\": { \"X\": 1, \"Y\": 2, \"Corner\": 7 } }")]
    public void Missing_or_impossible_settings_keep_their_defaults(string content)
    {
        File.WriteAllText(_folder.File("settings.json"), content);
        Assert.Equal(new Settings(), _store.Load());
    }

    [Fact]
    public void A_position_saved_before_corners_existed_is_kept()
    {
        File.WriteAllText(_folder.File("settings.json"), "{ \"Position\": { \"X\": 1340, \"Y\": 30 } }");
        Assert.Equal(new ScreenPosition(1340, 30), _store.Load().Position);
    }
}
