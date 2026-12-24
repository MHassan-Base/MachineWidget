using System.Windows.Input;
using MachineWidget.Core;

namespace MachineWidget.App;

/// <summary>The parts of Windows that settings reach into.</summary>
public interface ISystemHooks
{
    bool StartsWithWindows { get; set; }

    /// <summary>Takes the shortcut, replacing the one held before. False when another app has it.</summary>
    bool Claim(Shortcut shortcut);

    void Release();
}

public sealed record LevelChoice(AlertLevel Level, string Name)
{
    public override string ToString() => Name;
}

public sealed class SettingsViewModel : Observable
{
    private readonly ISystemHooks _system;
    private bool _sound, _isRecording;
    private AlertLevel _level;
    private Shortcut _key;
    private string _keyText = "", _keyNote = "";

    public SettingsViewModel(Settings saved, ISystemHooks system)
    {
        (_system, _sound, _level, _key) = (system, saved.Sound, saved.Level, saved.Key);
        Record = new(() =>
        {
            if (IsRecording) StopRecording();
            else Listen();
        });
        UseKey(_key);
    }

    public IReadOnlyList<LevelChoice> Levels { get; } =
        [new(AlertLevel.Urgent, "Only urgent"), new(AlertLevel.Normal, "Normal"), new(AlertLevel.Early, "Early")];

    public Command Record { get; }

    public bool Sound { get => _sound; set => Set(ref _sound, value); }
    public AlertLevel Level { get => _level; set => Set(ref _level, value); }
    public Shortcut Key { get => _key; private set => Set(ref _key, value); }
    public bool IsRecording { get => _isRecording; private set => Set(ref _isRecording, value); }
    public string KeyText { get => _keyText; private set => Set(ref _keyText, value); }
    public string KeyNote { get => _keyNote; private set => Set(ref _keyNote, value); }

    public bool StartsWithWindows { get => _system.StartsWithWindows; set => _system.StartsWithWindows = value; }

    /// <summary>A key pressed while recording.</summary>
    public void Press(ModifierKeys modifiers, Key key)
    {
        if (key == System.Windows.Input.Key.Escape)
        {
            StopRecording();
            return;
        }

        var isModifier = key is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl
            or System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt
            or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift
            or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin;
        // Without Ctrl or Alt the shortcut would swallow ordinary typing everywhere, and the Windows key belongs to Windows.
        if (!isModifier && !modifiers.HasFlag(ModifierKeys.Windows) && (modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) UseKey(new Shortcut(modifiers, key));
    }

    /// <summary>Goes back to the shortcut from before.</summary>
    public void StopRecording()
    {
        if (IsRecording) UseKey(_key);
    }

    private void Listen()
    {
        // Let go of the current shortcut, or pressing it would hide the widget instead of being heard.
        _system.Release();
        (IsRecording, KeyText, KeyNote) = (true, "Listening", "Press new keys, or Esc");
    }

    private void UseKey(Shortcut wanted)
    {
        var claimed = _system.Claim(wanted);
        if (claimed) Key = wanted;
        else if (wanted != _key) _system.Claim(_key);
        (IsRecording, KeyText, KeyNote) = (false, _key.ToString(), claimed ? "Works from any app" : $"{wanted} is already in use");
    }
}
