using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using MachineWidget.App;
using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

/// <summary>Uses the real window, fully transparent, on the real screens.</summary>
public class WindowPlacementTests
{
    [Fact]
    public Task A_position_on_a_missing_screen_comes_back_into_view() => UiThread.Run(() =>
        With(new ScreenPosition(90000, 90000), (_, window) => AssertInView(window)));

    [Fact]
    public Task Details_open_in_view_and_closing_them_restores_the_place() => UiThread.Run(() =>
    {
        With(new ScreenPosition(90000, 100), (widget, window) =>
        {
            var before = Bounds(window);
            widget.ToggleDetails.Execute(null);
            Settle();
            Assert.True(Bounds(window).Width > before.Width);
            AssertInView(window);

            widget.ToggleDetails.Execute(null);
            Settle();
            Assert.Equal(before, Bounds(window));
        });
    });

    private static void With(ScreenPosition position, Action<WidgetViewModel, WidgetWindow> test)
    {
        var widget = NewWidget();
        widget.Show(Calm, []);
        var window = new WidgetWindow(widget, position) { Opacity = 0 };
        window.Show();
        try
        {
            Settle();
            test(widget, window);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Settle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void AssertInView(WidgetWindow window)
    {
        var bounds = Bounds(window);
        Assert.Contains(System.Windows.Forms.Screen.AllScreens, screen => new Rect(
            screen.WorkingArea.X - 1, screen.WorkingArea.Y - 1, screen.WorkingArea.Width + 2, screen.WorkingArea.Height + 2).Contains(bounds));
    }

    /// <summary>The widget without its shadow, in physical pixels.</summary>
    private static Rect Bounds(WidgetWindow window)
    {
        GetWindowRect(new WindowInteropHelper(window).Handle, out var r);
        var shadow = WidgetWindow.ShadowRoom.Left * System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
        return new Rect(r.Left + shadow, r.Top + shadow, r.Right - r.Left - 2 * shadow, r.Bottom - r.Top - 2 * shadow);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);
}
