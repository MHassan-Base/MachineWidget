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
    private bool _isDragging;

    public WidgetWindow(WidgetViewModel widget, ScreenPosition? position)
    {
        InitializeComponent();
        DataContext = widget;
        Position = position;
        View.Grabbed += (_, _) => Drag();
        SizeChanged += (_, _) => Place();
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
        Place();
    }

    private double Scale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private void OnDisplaysChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Place);

    private void Drag()
    {
        var before = Corner();
        _isDragging = true;
        DragMove();
        _isDragging = false;
        if (Corner() == before) return;

        Position = Corner();
        Position = Place();
        Moved?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Puts the widget where the person wants it, or as near as the screens allow. Always starting from the wanted place means it
    /// returns there when the details close or a screen is plugged in again.
    /// </summary>
    private ScreenPosition Place()
    {
        var wanted = Position ?? FirstPosition();
        if (_handle == 0 || _isDragging) return wanted;

        var (scale, shadow) = (Scale, ShadowRoom.Left);
        var size = new Size(Math.Max(0, ActualWidth - 2 * shadow) * scale, Math.Max(0, ActualHeight - 2 * shadow) * scale);
        var target = Placement.Clamp(new Rect(new Point(wanted.X, wanted.Y), size), [.. Screen.AllScreens.Select(s => s.WorkingArea)
            .Select(area => new Rect(area.X, area.Y, area.Width, area.Height))]);
        SetWindowPos(_handle, 0, (int)Math.Round(target.X - shadow * scale), (int)Math.Round(target.Y - shadow * scale), 0, 0,
            NoSize | NoZOrder | NoActivate);
        return new ScreenPosition(target.X, target.Y);
    }

    private ScreenPosition FirstPosition()
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        return new ScreenPosition(area.X + FirstOffset * Scale, area.Y + FirstOffset * Scale);
    }

    /// <summary>Where the widget is now, without its shadow.</summary>
    private ScreenPosition Corner()
    {
        GetWindowRect(_handle, out var window);
        var shadow = ShadowRoom.Left * Scale;
        return new ScreenPosition(window.Left + shadow, window.Top + shadow);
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
