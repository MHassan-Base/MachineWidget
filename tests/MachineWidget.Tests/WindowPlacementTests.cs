using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using MachineWidget.App;
using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

/// <summary>Uses the real window, fully transparent, on the real screens.</summary>
public class WindowPlacementTests
{
    private static readonly Point FarAway = new(-90000, -90000);

    private readonly FakeHand _hand = new() { Cursor = FarAway };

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
            UiThread.Settle();
            Assert.True(Bounds(window).Width > before.Width);
            AssertInView(window);

            widget.ToggleDetails.Execute(null);
            UiThread.Settle();
            Assert.Equal(before, Bounds(window));
        });
    });

    [Fact]
    public Task The_pill_moves_to_the_next_corner_when_the_mouse_arrives() => UiThread.Run(() =>
        With(Held(ScreenCorner.TopLeft), (widget, window) =>
        {
            widget.SetMode.Execute(WidgetMode.Pill);
            var moves = 0;
            window.Moved += (_, _) => moves++;
            foreach (var corner in new[] { ScreenCorner.TopRight, ScreenCorner.BottomRight, ScreenCorner.BottomLeft, ScreenCorner.TopLeft })
            {
                MouseArrives(window);
                Assert.Equal(corner, window.Position!.Corner);
                AssertSettlesIn(corner, window);
            }

            Assert.Equal(4, moves);
        }));

    [Fact]
    public Task The_pill_stays_while_ctrl_is_held() => UiThread.Run(() =>
        With(Held(ScreenCorner.TopLeft), (widget, window) =>
        {
            widget.SetMode.Execute(WidgetMode.Pill);
            _hand.CtrlIsDown = true;
            MouseArrives(window);
            _hand.CtrlIsDown = false;
            AssertSettlesIn(ScreenCorner.TopLeft, window);

            MouseLeaves(window);
            MouseArrives(window);
            AssertSettlesIn(ScreenCorner.TopRight, window);
        }));

    [Fact]
    public Task A_card_shrunk_under_the_mouse_stays_until_the_mouse_has_left() => UiThread.Run(() =>
        With(Held(ScreenCorner.TopLeft), (widget, window) =>
        {
            _hand.Cursor = Centre(window) with { Y = Bounds(window).Top + 20 };
            widget.SetMode.Execute(WidgetMode.Pill);
            UiThread.Settle();

            // Windows may report leaving and arriving while the window changes under a mouse that never moved.
            RaiseMouse(window, Mouse.MouseLeaveEvent);
            RaiseMouse(window, Mouse.MouseEnterEvent);
            AssertSettlesIn(ScreenCorner.TopLeft, window);

            MouseLeaves(window);
            MouseArrives(window);
            AssertSettlesIn(ScreenCorner.TopRight, window);
        }));

    [Fact]
    public Task The_open_card_stays_when_the_mouse_arrives() => UiThread.Run(() =>
        With(Held(ScreenCorner.TopLeft), (_, window) =>
        {
            MouseArrives(window);
            Assert.Equal(ScreenCorner.TopLeft, window.Position!.Corner);
        }));

    [Theory]
    [InlineData(ScreenCorner.TopRight)]
    [InlineData(ScreenCorner.BottomRight)]
    [InlineData(ScreenCorner.BottomLeft)]
    public Task Every_size_keeps_to_the_corner(ScreenCorner corner) => UiThread.Run(() =>
        With(Held(corner), (widget, window) =>
        {
            foreach (var mode in new[] { WidgetMode.Pill, WidgetMode.Card, WidgetMode.More, WidgetMode.Pill })
            {
                widget.SetMode.Execute(mode);
                AssertSettlesIn(corner, window);
            }
        }));

    [Fact]
    public Task A_corner_of_a_missing_screen_comes_back_into_view() => UiThread.Run(() =>
        With(new ScreenPosition(90000, 90000, ScreenCorner.TopRight), (_, window) => AssertInView(window)));

    [Fact]
    public Task The_pill_makes_room_for_pop_ups() => UiThread.Run(() =>
        With(Held(ScreenCorner.BottomRight), (widget, window) =>
        {
            widget.SetMode.Execute(WidgetMode.Pill);
            UiThread.Settle();
            window.KeepClear = Bounds(window);
            AssertSettlesIn(ScreenCorner.BottomLeft, window);

            window.KeepClear = null;
            AssertSettlesIn(ScreenCorner.BottomLeft, window);
        }));

    [Fact]
    public Task A_card_over_a_pop_up_makes_room_once_it_shrinks() => UiThread.Run(() =>
        With(Held(ScreenCorner.BottomRight), (widget, window) =>
        {
            window.KeepClear = Bounds(window);
            AssertSettlesIn(ScreenCorner.BottomRight, window);

            widget.SetMode.Execute(WidgetMode.Pill);
            AssertSettlesIn(ScreenCorner.BottomLeft, window);
        }));

    private static ScreenPosition Held(ScreenCorner corner) => new(MainArea.X + 1, MainArea.Y + 1, corner);

    private static System.Drawing.Rectangle MainArea => System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;

    private void MouseArrives(WidgetWindow window)
    {
        UiThread.Settle();
        _hand.Cursor = Centre(window);
        RaiseMouse(window, Mouse.MouseEnterEvent);
    }

    private void MouseLeaves(WidgetWindow window)
    {
        _hand.Cursor = FarAway;
        RaiseMouse(window, Mouse.MouseLeaveEvent);
    }

    private static void RaiseMouse(WidgetWindow window, RoutedEvent what) =>
        ((UIElement)window.FindName("View")).RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = what });

    private static Point Centre(WidgetWindow window)
    {
        var bounds = Bounds(window);
        return new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    }

    private static void AssertSettlesIn(ScreenCorner corner, WidgetWindow window)
    {
        double[] Gaps()
        {
            var bounds = Bounds(window);
            return
            [
                corner is ScreenCorner.TopLeft or ScreenCorner.BottomLeft ? bounds.Left - MainArea.Left : MainArea.Right - bounds.Right,
                corner is ScreenCorner.TopLeft or ScreenCorner.TopRight ? bounds.Top - MainArea.Top : MainArea.Bottom - bounds.Bottom,
            ];
        }

        UiThread.Settle();
        var gap = 16 * VisualTreeHelper.GetDpi(window).DpiScaleX;
        UiThread.WaitFor(() => Gaps().All(actual => Math.Abs(actual - gap) <= 1.5));
        Assert.All(Gaps(), actual => Assert.Equal(gap, actual, 1.5));
    }

    private void With(ScreenPosition position, Action<WidgetViewModel, WidgetWindow> test)
    {
        var widget = NewWidget();
        widget.Show(Calm, []);
        var window = new WidgetWindow(widget, position, _hand) { Opacity = 0 };
        window.Show();
        try
        {
            UiThread.Settle();
            test(widget, window);
        }
        finally
        {
            window.Close();
        }
    }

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
        var shadow = WidgetWindow.ShadowRoom.Left * VisualTreeHelper.GetDpi(window).DpiScaleX;
        return new Rect(r.Left + shadow, r.Top + shadow, r.Right - r.Left - 2 * shadow, r.Bottom - r.Top - 2 * shadow);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);

    private sealed class FakeHand : IHand
    {
        public Point Cursor { get; set; }
        public bool CtrlIsDown { get; set; }
    }
}
