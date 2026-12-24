using System.Windows;

namespace MachineWidget.App;

public static class Placement
{
    /// <summary>The closest position that keeps the whole widget on one screen, favouring its top-left corner.</summary>
    public static Point Clamp(Rect widget, IReadOnlyList<Rect> screens)
    {
        var screen = ScreenOf(widget, screens);
        return new Point(
            Math.Max(screen.Left, Math.Min(widget.X, screen.Right - widget.Width)),
            Math.Max(screen.Top, Math.Min(widget.Y, screen.Bottom - widget.Height)));
    }

    /// <summary>The screen under the widget's centre, or else the closest one.</summary>
    public static Rect ScreenOf(Rect widget, IReadOnlyList<Rect> screens) =>
        ScreenAt(new Point(widget.X + widget.Width / 2, widget.Y + widget.Height / 2), screens);

    /// <summary>The screen the point is on, or else the closest one.</summary>
    public static Rect ScreenAt(Point point, IReadOnlyList<Rect> screens) => screens.MinBy(s => (Nearest(point, s) - point).LengthSquared);

    /// <summary>Where a widget of this size goes to sit in a corner, a gap away from both edges.</summary>
    public static Point InCorner(Size widget, Rect screen, ScreenCorner corner, double gap) => Clamp(new Rect(new Point(
        corner is ScreenCorner.TopLeft or ScreenCorner.BottomLeft ? screen.Left + gap : screen.Right - gap - widget.Width,
        corner is ScreenCorner.TopLeft or ScreenCorner.TopRight ? screen.Top + gap : screen.Bottom - gap - widget.Height), widget), [screen]);

    /// <summary>The corner clockwise from the one the widget is nearest to, passing over any where it would touch what must stay clear.</summary>
    public static ScreenCorner NextCorner(Rect widget, Rect screen, double gap, Rect? keepClear)
    {
        var corners = Enum.GetValues<ScreenCorner>();
        var here = corners.MinBy(corner => (InCorner(widget.Size, screen, corner, gap) - widget.TopLeft).LengthSquared);
        var others = Enumerable.Range(1, corners.Length - 1).Select(step => corners[((int)here + step) % corners.Length]).ToList();
        // With every corner covered, moving on still beats staying under the mouse.
        return others.Cast<ScreenCorner?>().FirstOrDefault(corner =>
            keepClear is not { } area || !area.IntersectsWith(new Rect(InCorner(widget.Size, screen, corner!.Value, gap), widget.Size))) ?? others[0];
    }

    private static Point Nearest(Point point, Rect screen) =>
        new(Math.Clamp(point.X, screen.Left, screen.Right), Math.Clamp(point.Y, screen.Top, screen.Bottom));
}
