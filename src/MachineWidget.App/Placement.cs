using System.Windows;

namespace MachineWidget.App;

public static class Placement
{
    /// <summary>The closest position that keeps the whole widget on one screen, favouring its top-left corner.</summary>
    public static Point Clamp(Rect widget, IReadOnlyList<Rect> screens)
    {
        var centre = new Point(widget.X + widget.Width / 2, widget.Y + widget.Height / 2);
        var screen = screens.MinBy(s => (Nearest(centre, s) - centre).LengthSquared);
        return new Point(
            Math.Max(screen.Left, Math.Min(widget.X, screen.Right - widget.Width)),
            Math.Max(screen.Top, Math.Min(widget.Y, screen.Bottom - widget.Height)));
    }

    private static Point Nearest(Point point, Rect screen) =>
        new(Math.Clamp(point.X, screen.Left, screen.Right), Math.Clamp(point.Y, screen.Top, screen.Bottom));
}
