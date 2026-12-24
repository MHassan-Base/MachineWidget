using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Screen = System.Windows.Forms.Screen;

namespace MachineWidget.App;

/// <summary>The borderless window around the widget. Positions are in physical pixels, which stay valid across screens.</summary>
public partial class WidgetWindow : Window
{
    public static readonly Thickness ShadowRoom = new(24);

    /// <summary>The mockup's distance from the top-left corner of the desktop.</summary>
    private const double FirstOffset = 32;

    /// <summary>The distance to both edges when the widget sits in a corner, the same as the pop-ups keep.</summary>
    private const double CornerGap = 16;

    private static readonly Duration SlideTime = TimeSpan.FromMilliseconds(180);

    /// <summary>How far the pill has come on its way to another corner, 0 to 1.</summary>
    private static readonly DependencyProperty SlideProperty = DependencyProperty.Register(
        "Slide", typeof(double), typeof(WidgetWindow), new PropertyMetadata(1.0, (window, _) => ((WidgetWindow)window).FollowSlide()));

    private readonly WidgetViewModel _widget;
    private readonly IHand _hand;
    private nint _handle;
    private bool _isDragging;

    /// <summary>The mouse was already here or came with Ctrl held, so the pill stays until the mouse has left.</summary>
    private bool _mouseMayStay;

    private Point _slideFrom, _slideTo;
    private Rect? _keepClear;

    public WidgetWindow(WidgetViewModel widget, ScreenPosition? position, IHand hand)
    {
        InitializeComponent();
        DataContext = _widget = widget;
        _hand = hand;
        Position = position;
        View.Grabbed += (_, _) => Drag();
        View.MouseEnter += (_, _) => OnMouseArrived();
        // Windows also reports leaving and arriving when the window moves or changes size under a mouse that stays where it is.
        View.MouseLeave += (_, _) => _mouseMayStay &= MouseIsHere;
        SizeChanged += (_, _) =>
        {
            Place();
            _mouseMayStay = MouseIsHere;
            MakeRoom();
        };
        SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
    }

    /// <summary>Raised after the widget has a new place of its own, by hand or by moving away.</summary>
    public event EventHandler? Moved;

    /// <summary>Where the widget belongs, or null when it was never moved.</summary>
    public ScreenPosition? Position { get; private set; }

    /// <summary>The part of the screen that pop-ups cover. The pill does not sit there.</summary>
    public Rect? KeepClear
    {
        get => _keepClear;
        set
        {
            _keepClear = value;
            MakeRoom();
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        ToolWindow.Apply(this);
        Place();
    }

    private double Scale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private Vector Shadow => new(ShadowRoom.Left * Scale, ShadowRoom.Top * Scale);

    private static IReadOnlyList<Rect> Screens =>
        [.. Screen.AllScreens.Select(s => s.WorkingArea).Select(area => new Rect(area.X, area.Y, area.Width, area.Height))];

    private void OnDisplaysChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Place);

    private void Drag()
    {
        StopSliding();
        var before = TopLeft();
        _isDragging = true;
        DragMove();
        _isDragging = false;
        var dropped = TopLeft();
        if (dropped == before) return;

        Position = new ScreenPosition(dropped.X, dropped.Y);
        var fitted = Home().TopLeft;
        Position = new ScreenPosition(fitted.X, fitted.Y);
        Place();
        _mouseMayStay = MouseIsHere;
        Moved?.Invoke(this, EventArgs.Empty);
    }

    private bool MouseIsHere => Home().Contains(_hand.Cursor);

    /// <summary>Gets the pill out from under the mouse. Holding Ctrl keeps it, to click or drag it.</summary>
    private void OnMouseArrived()
    {
        if (_widget.Mode != WidgetMode.Pill || _isDragging || _mouseMayStay) return;
        if (_hand.CtrlIsDown) _mouseMayStay = true;
        else MoveOn();
    }

    private void MakeRoom()
    {
        if (_widget.Mode == WidgetMode.Pill && !_isDragging && _handle != 0 && KeepClear is { } area && area.IntersectsWith(Home())) MoveOn();
    }

    private void MoveOn()
    {
        var (home, gap) = (Home(), CornerGap * Scale);
        var screen = Placement.ScreenOf(home, Screens);
        var corner = Placement.NextCorner(home, screen, gap, KeepClear);
        var target = Placement.InCorner(home.Size, screen, corner, gap);
        Position = new ScreenPosition(target.X, target.Y, corner);
        SlideTo(target);
        Moved?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Puts the widget where it belongs, or as near as the screens allow. Always starting from that place means it returns there
    /// when the details close or a screen is plugged in again.
    /// </summary>
    private void Place()
    {
        if (_handle == 0 || _isDragging) return;
        StopSliding();
        MoveTo(Home().TopLeft);
    }

    /// <summary>The area the widget takes up once it is where it belongs, without its shadow.</summary>
    private Rect Home()
    {
        var size = new Size(Math.Max(0, ActualWidth - 2 * ShadowRoom.Left) * Scale, Math.Max(0, ActualHeight - 2 * ShadowRoom.Top) * Scale);
        var wanted = Position ?? FirstPosition();
        var point = new Point(wanted.X, wanted.Y);
        return new Rect(wanted.Corner is { } corner
            ? Placement.InCorner(size, Placement.ScreenAt(point, Screens), corner, CornerGap * Scale)
            : Placement.Clamp(new Rect(point, size), Screens), size);
    }

    private ScreenPosition FirstPosition()
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        return new ScreenPosition(area.X + FirstOffset * Scale, area.Y + FirstOffset * Scale);
    }

    private void SlideTo(Point target)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            MoveTo(target);
            return;
        }

        (_slideFrom, _slideTo) = (TopLeft(), target);
        BeginAnimation(SlideProperty, new DoubleAnimation(0, 1, SlideTime) { EasingFunction = new QuadraticEase(), FillBehavior = FillBehavior.Stop });
    }

    private void FollowSlide() => MoveTo(_slideFrom + (_slideTo - _slideFrom) * (double)GetValue(SlideProperty));

    private void StopSliding() => BeginAnimation(SlideProperty, null);

    /// <summary>Where the widget is now, without its shadow.</summary>
    private Point TopLeft() => WindowBounds.Of(this).TopLeft + Shadow;

    private void MoveTo(Point topLeft) => WindowBounds.Move(this, topLeft - Shadow);
}
