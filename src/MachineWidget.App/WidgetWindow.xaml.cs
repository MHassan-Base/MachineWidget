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

    private const uint NoSize = 0x1, NoZOrder = 0x4, NoActivate = 0x10;

    /// <summary>The mockup's distance from the top-left corner of the desktop.</summary>
    private const double FirstOffset = 32;

    private nint _handle;

    public WidgetWindow(WidgetViewModel widget, ScreenPosition? position)
    {
        InitializeComponent();
        DataContext = widget;
        Position = position;
        View.Dragged += (_, _) =>
        {
            Position = KeepOnScreen();
            Moved?.Invoke(this, EventArgs.Empty);
        };
        SizeChanged += (_, _) => KeepOnScreen();
        SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
    }

    /// <summary>Raised after the person has moved the widget.</summary>
    public event EventHandler? Moved;

    /// <summary>Where the person last put the widget, or null when it was never moved.</summary>
    public ScreenPosition? Position { get; private set; }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        ToolWindow.Apply(this);
        if (Position is { } saved)
        {
            MoveTo(new Point(saved.X, saved.Y));
            return;
        }

        var corner = Screen.PrimaryScreen!.WorkingArea;
        var offset = FirstOffset * Scale;
        MoveTo(new Point(corner.X + offset, corner.Y + offset));
    }

    private double Scale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private void OnDisplaysChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() => KeepOnScreen());

    private ScreenPosition? KeepOnScreen()
    {
        if (_handle == 0 || !GetWindowRect(_handle, out var window)) return Position;
        var shadow = ShadowRoom.Left * Scale;
        var widget = new Rect(window.Left + shadow, window.Top + shadow,
            Math.Max(0, window.Right - window.Left - 2 * shadow), Math.Max(0, window.Bottom - window.Top - 2 * shadow));
        var target = Placement.Clamp(widget, [.. Screen.AllScreens.Select(s => s.WorkingArea)
            .Select(area => new Rect(area.X, area.Y, area.Width, area.Height))]);
        if (target != widget.TopLeft) MoveTo(target);
        return new ScreenPosition(target.X, target.Y);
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
}
