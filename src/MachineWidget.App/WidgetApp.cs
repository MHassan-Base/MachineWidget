using System.Windows;
using MachineWidget.Platform;
using Microsoft.Win32;

namespace MachineWidget.App;

/// <summary>Connects the readings, the window and the tray icon.</summary>
public sealed class WidgetApp : Application
{
    private static readonly TimeSpan Beat = TimeSpan.FromSeconds(1);

    private readonly CancellationTokenSource _closing = new();
    private readonly WidgetViewModel _widget;
    private Sampler? _sampler;
    private WidgetWindow? _window;
    private TrayIcon? _tray;

    public WidgetApp()
    {
        _widget = new WidgetViewModel(appId => AppEnder.EndAsync(_sampler!.ProcessesOf(appId)));
    }

    /// <summary>Brings the widget back when it is started a second time.</summary>
    public void Reveal() => SetShown(true);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Theme.Apply(Resources, Theme.AppsAreDark);
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;

        _tray = new TrayIcon(() => SetShown(!_window!.IsVisible), Shutdown);
        _window = new WidgetWindow(_widget);
        _ = WatchAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _closing.Cancel();
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        _tray?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Samples off the UI thread and only hands over finished results.</summary>
    private async Task WatchAsync()
    {
        using var machine = await Task.Run(() => new MachineReader());
        _sampler = new Sampler(machine.Read, AppCatalog.ForThisMachine(), Environment.ProcessorCount);
        using var timer = new PeriodicTimer(Beat);
        do
        {
            _widget.Show(await Task.Run(_sampler.Next), []);
            if (_window!.IsLoaded is false) SetShown(true);
        }
        while (await timer.WaitForNextTickAsync(_closing.Token));
    }

    private void SetShown(bool shown)
    {
        if (shown) _window!.Show();
        else _window!.Hide();
        _tray!.WidgetIsShown = shown;
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General) return;
        Dispatcher.BeginInvoke(() =>
        {
            Theme.Apply(Resources, Theme.AppsAreDark);
            _tray?.Repaint();
        });
    }
}
