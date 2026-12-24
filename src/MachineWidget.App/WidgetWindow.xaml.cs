using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Screen = System.Windows.Forms.Screen;

namespace MachineWidget.App;

/// <summary>The borderless window around the widget. Positions are in physical pixels, which stay valid across screens.</summary>
public partial class WidgetWindow : Window
{
    public static readonly Thickness ShadowRoom = new(24);

    private const int ExtendedStyle = -20, ToolWindow = 0x80;
    private const uint NoSize = 0x1, NoZOrder = 0x4, NoActivate = 0x10;

    /// <summary>The mockup's distance from the top-left corner of the desktop.</summary>
    private const double FirstOffset = 32;

    private nint _handle;

    public WidgetWindow(WidgetViewModel widget)
    {
        InitializeComponent();
        DataContext = widget;
        View.Dragged += (_, _) => KeepOnScreen();
        SizeChanged += (_, _) => KeepOnScreen();
        SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        // Keeps the widget out of Alt+Tab.
        SetWindowLongPtr(_handle, ExtendedStyle, GetWindowLongPtr(_handle, ExtendedStyle) | ToolWindow);
        var corner = Screen.PrimaryScreen!.WorkingArea;
        var offset = FirstOffset * Scale;
        MoveTo(new Point(corner.X + offset, corner.Y + offset));
    }

    private double Scale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private void OnDisplaysChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(KeepOnScreen);

    private void KeepOnScreen()
    {
        if (_handle == 0 || !GetWindowRect(_handle, out var window)) return;
        var shadow = ShadowRoom.Left * Scale;
        var widget = new Rect(window.Left + shadow, window.Top + shadow,
            Math.Max(0, window.Right - window.Left - 2 * shadow), Math.Max(0, window.Bottom - window.Top - 2 * shadow));
        var target = Placement.Clamp(widget, [.. Screen.AllScreens.Select(s => s.WorkingArea)
            .Select(area => new Rect(area.X, area.Y, area.Width, area.Height))]);
        if (target != widget.TopLeft) MoveTo(target);
    }

    private void MoveTo(Point widget)
    {
        var shadow = ShadowRoom.Left * Scale;
        SetWindowPos(_handle, 0, (int)Math.Round(widget.X - shadow), (int)Math.Round(widget.Y - shadow), 0, 0, NoSize | NoZOrder | NoActivate);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out WindowRect rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);
}
