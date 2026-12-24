using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32;

namespace MachineWidget.App;

/// <summary>The global shortcut and starting with Windows, both for the current user only.</summary>
public sealed class SystemHooks : ISystemHooks, IDisposable
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "MachineWidget";
    private const int HotkeyMessage = 0x312, HotkeyId = 1, MessageOnlyParent = -3;
    private const uint NoRepeat = 0x4000;

    private readonly HwndSource _window;

    public SystemHooks(Action pressed)
    {
        _window = new HwndSource(new HwndSourceParameters("MachineWidget shortcut") { ParentWindow = MessageOnlyParent });
        _window.AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
        {
            if (message != HotkeyMessage) return 0;
            handled = true;
            pressed();
            return 0;
        });
    }

    public bool StartsWithWindows
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            return run?.GetValue(RunName) is string command && command == Command;
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) run.SetValue(RunName, Command);
            else run.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public bool Claim(Shortcut shortcut)
    {
        Release();
        // ModifierKeys has the same values as the MOD_ constants.
        return RegisterHotKey(_window.Handle, HotkeyId, (uint)shortcut.Modifiers | NoRepeat, (uint)KeyInterop.VirtualKeyFromKey(shortcut.Key));
    }

    public void Release() => UnregisterHotKey(_window.Handle, HotkeyId);

    public void Dispose()
    {
        Release();
        _window.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);
}
