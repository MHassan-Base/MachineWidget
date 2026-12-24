using System.Diagnostics;
using System.Windows;
using MachineWidget.Core;
using MachineWidget.Platform;
using Microsoft.Win32;

namespace MachineWidget.App;

/// <summary>Connects the readings, the window and the tray icon.</summary>
public sealed class WidgetApp : Application
{
    private static readonly TimeSpan Beat = TimeSpan.FromSeconds(1), HealthLife = TimeSpan.FromMinutes(1);

    private readonly CancellationTokenSource _closing = new();
    private readonly SettingsStore _store = new(DataFolder.Root);
    private readonly WidgetHost _host = new();
    private readonly SystemHooks _system;
    private readonly WidgetViewModel _widget;
    private readonly AlertPresenter _presenter;
    private readonly WidgetWindow _window;
    private readonly ToastWindow _toasts;
    private readonly TrayIcon _tray;
    private readonly HealthReader _health = HealthReader.ForThisMachine();
    private DateTimeOffset _healthReadAt;
    private bool _hasAppeared;

    public WidgetApp()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Theme.Apply(Resources, Theme.AppsAreDark);

        var saved = _store.Load();
        _system = new SystemHooks(ToggleShown);
        _widget = new WidgetViewModel(saved, new SettingsViewModel(saved, _system), _host);
        _presenter = new AlertPresenter(Act);
        _window = new WidgetWindow(_widget, saved.Position, new Hand());
        _toasts = new ToastWindow(_presenter);
        _tray = new TrayIcon(ToggleShown, TogglePause, Shutdown) { Shortcut = _widget.Settings.KeyText };

        _window.Moved += (_, _) => Save();
        _toasts.AreaChanged += (_, _) => _window.KeepClear = _toasts.Area;
        _widget.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(WidgetViewModel.Mode) or nameof(WidgetViewModel.Tab) or nameof(WidgetViewModel.Metric)) Save();
        };
        _widget.Settings.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(SettingsViewModel.Key)) _tray.Shortcut = _widget.Settings.Key.ToString();
            if (change.PropertyName is nameof(SettingsViewModel.Key) or nameof(SettingsViewModel.Sound) or nameof(SettingsViewModel.Level)) Save();
        };
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
    }

    /// <summary>Brings the widget back when it is started a second time.</summary>
    public void Reveal() => SetShown(true);

    /// <remarks>Awaited here so that a bug ends the app visibly instead of leaving old numbers on screen.</remarks>
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            await WatchAsync();
        }
        catch (OperationCanceledException)
        {
            // Closing.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _closing.Cancel();
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        _tray.Dispose();
        _system.Dispose();
        base.OnExit(e);
    }

    /// <summary>Samples off the UI thread and only hands over finished results. A failed reading is tried again on the next beat.</summary>
    private async Task WatchAsync()
    {
        using var timer = new PeriodicTimer(Beat);
        do
        {
            if (await TryReadAsync(_host.Read) is var (sample, sessions))
            {
                var fresh = _presenter.Update(_widget.Show(sample, sessions), sample.At);
                if (fresh.Count > 0 && _widget.Settings.Sound) Chime.Play();
                _tray.AlertsArePaused = _presenter.IsPaused;
                if (IsOpen(WidgetTab.Health) && sample.At - _healthReadAt > HealthLife) _ = ReadHealthAsync(sample.At);
            }

            if (IsOpen(WidgetTab.Dev) && await TryReadAsync(_host.ReadDev) is var (usage, servers)) _widget.ShowDev(usage, servers);
            if (!_hasAppeared) SetShown(true);
        }
        while (await timer.WaitForNextTickAsync(_closing.Token));
    }

    private async Task<T?> TryReadAsync<T>(Func<T> read) where T : struct
    {
        try
        {
            return await Task.Run(read);
        }
        catch (Exception e)
        {
            Trace.TraceError(e.ToString());
            _widget.ShowUnreadable();
            return null;
        }
    }

    private bool IsOpen(WidgetTab tab) => _window.IsVisible && _widget.Mode == WidgetMode.More && _widget.Tab == tab;

    private async Task ReadHealthAsync(DateTimeOffset now)
    {
        _healthReadAt = now;
        _widget.ShowHealth(await _health.ReadAsync());
    }

    private void ToggleShown() => SetShown(!_window.IsVisible);

    private void SetShown(bool shown)
    {
        _hasAppeared = true;
        if (shown) _window.Show();
        else _window.Hide();
        _tray.WidgetIsShown = shown;
    }

    private void TogglePause()
    {
        if (_presenter.IsPaused) _presenter.Resume();
        else _presenter.Pause(DateTimeOffset.Now);
        _tray.AlertsArePaused = _presenter.IsPaused;
    }

    private void Act(AlertAction action)
    {
        if (action.Kind == ActionKind.EndApp) SetShown(true);
        _widget.Do(action);
    }

    private void Save() => _store.Save(new Settings
    {
        Mode = _widget.Mode,
        Tab = _widget.Tab,
        Metric = _widget.Metric,
        Sound = _widget.Settings.Sound,
        Level = _widget.Settings.Level,
        Key = _widget.Settings.Key,
        Position = _window.Position,
    });

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General) return;
        Dispatcher.BeginInvoke(() =>
        {
            Theme.Apply(Resources, Theme.AppsAreDark);
            _tray.Repaint();
        });
    }
}
