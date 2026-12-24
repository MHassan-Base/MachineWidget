using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MachineWidget.App;

/// <summary>Where a window is, in physical pixels, which stay valid across screens.</summary>
internal static class WindowBounds
{
    private const uint NoSize = 0x1, NoZOrder = 0x4, NoActivate = 0x10;

    public static Rect Of(Window window)
    {
        GetWindowRect(new WindowInteropHelper(window).Handle, out var edges);
        return new Rect(new Point(edges.Left, edges.Top), new Point(edges.Right, edges.Bottom));
    }

    public static void Move(Window window, Point topLeft) =>
        SetWindowPos(new WindowInteropHelper(window).Handle, 0, (int)Math.Round(topLeft.X), (int)Math.Round(topLeft.Y), 0, 0, NoSize | NoZOrder | NoActivate);

    [StructLayout(LayoutKind.Sequential)]
    private struct Edges
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Edges edges);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
