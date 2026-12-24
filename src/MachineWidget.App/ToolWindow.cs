using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MachineWidget.App;

internal static class ToolWindow
{
    private const int ExtendedStyle = -20, Tool = 0x80, NeverActive = 0x8000000;

    /// <summary>Keeps a window out of Alt+Tab, and optionally from ever taking the keyboard.</summary>
    public static void Apply(Window window, bool neverActive = false)
    {
        var handle = new WindowInteropHelper(window).Handle;
        SetWindowLongPtr(handle, ExtendedStyle, GetWindowLongPtr(handle, ExtendedStyle) | Tool | (neverActive ? NeverActive : 0));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);
}
