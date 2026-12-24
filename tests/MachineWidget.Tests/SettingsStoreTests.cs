using System.IO;
using System.Windows.Input;
using MachineWidget.App;
using MachineWidget.Core;

namespace MachineWidget.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MachineWidgetTests-" + Guid.NewGuid());
    private readonly SettingsStore _store;

    public SettingsStoreTests() => _store = new SettingsStore(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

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
            Key = new Shortcut(ModifierKeys.Control | ModifierKeys.Shift, Key.D1), Position = new ScreenPosition(-300, 40),
        };
        _store.Save(settings);
        Assert.Equal(settings, _store.Load());
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"Mode\": \"Pi")]
    [InlineData("{ \"Mode\": \"Sideways\" }")]
    [InlineData("{ \"Key\": null }")]
    public void A_damaged_file_falls_back_to_the_defaults(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "settings.json"), content);
        Assert.Equal(new Settings(), _store.Load());
    }
}
