using System.Collections.ObjectModel;
using MachineWidget.Core;

namespace MachineWidget.App;

/// <summary>Decides which alerts pop up, once each, and when they close.</summary>
public sealed class AlertPresenter
{
    /// <summary>A reading that hovers around its limit must be calm for this many updates before it may pop again.</summary>
    private const int CalmUpdates = 4;
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(10), PauseLength = TimeSpan.FromHours(1);

    private readonly Dictionary<string, int> _updatesSinceSeen = [];
    private readonly Dictionary<string, DateTimeOffset> _openedAt = [];
    private DateTimeOffset? _pausedUntil;

    public AlertPresenter(Action<AlertAction> act)
    {
        Dismiss = new(Close);
        Act = new(alert =>
        {
            Close(alert);
            if (alert.Action is { } action) act(action);
        });
    }

    public ObservableCollection<Alert> Open { get; } = [];
    public Command<Alert> Dismiss { get; }
    public Command<Alert> Act { get; }
    public bool IsPaused => _pausedUntil is not null;

    public void Pause(DateTimeOffset now) => _pausedUntil = now + PauseLength;

    public void Resume() => _pausedUntil = null;

    /// <summary>Returns the alerts that have just popped up.</summary>
    public IReadOnlyList<Alert> Update(IReadOnlyList<Alert> alerts, DateTimeOffset now)
    {
        if (now >= _pausedUntil) Resume();

        foreach (var key in _updatesSinceSeen.Keys.Where(key => !alerts.Any(a => a.Key == key)).ToList())
            if (++_updatesSinceSeen[key] > CalmUpdates) _updatesSinceSeen.Remove(key);

        foreach (var alert in Open.Where(open => HasExpired(open, now) || !alerts.Any(a => a.Key == open.Key)).ToList())
            Close(alert);

        var fresh = new List<Alert>();
        foreach (var alert in alerts)
        {
            var isNew = !_updatesSinceSeen.ContainsKey(alert.Key);
            _updatesSinceSeen[alert.Key] = 0;
            // A busy CPU is worth a colour, not an interruption.
            if (!isNew || IsPaused || alert.Kind == "cpu") continue;
            fresh.Add(alert);
            Open.Add(alert);
            _openedAt[alert.Key] = now;
        }

        return fresh;
    }

    private bool HasExpired(Alert alert, DateTimeOffset now) => alert.Kind != "ask" && now - _openedAt[alert.Key] >= Lifetime;

    private void Close(Alert alert)
    {
        Open.Remove(alert);
        _openedAt.Remove(alert.Key);
    }
}
