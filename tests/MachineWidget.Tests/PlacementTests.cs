using System.Windows;
using MachineWidget.App;

namespace MachineWidget.Tests;

public class PlacementTests
{
    private static readonly Rect Main = new(0, 0, 1920, 1040), Right = new(1920, 0, 1280, 1000);
    private static readonly Size Pill = new(460, 50);
    private const double Gap = 16;

    [Theory]
    [InlineData(100, 100, 100, 100)]
    [InlineData(2000, 50, 2000, 50)]
    [InlineData(-300, -20, 0, 0)]
    [InlineData(1700, 900, 1560, 540)]
    public void Stays_fully_on_the_nearest_screen(double x, double y, double expectedX, double expectedY) =>
        Assert.Equal(new Point(expectedX, expectedY), Placement.Clamp(new Rect(x, y, 360, 500), [Main, Right]));

    [Fact]
    public void Returns_to_view_when_its_screen_is_unplugged() =>
        Assert.Equal(new Point(1560, 50), Placement.Clamp(new Rect(2800, 50, 360, 500), [Main]));

    [Fact]
    public void Keeps_its_header_visible_when_taller_than_the_screen() =>
        Assert.Equal(0, Placement.Clamp(new Rect(10, 10, 360, 2000), [Main]).Y);

    [Theory]
    [InlineData(ScreenCorner.TopLeft, 1936, 16)]
    [InlineData(ScreenCorner.TopRight, 2724, 16)]
    [InlineData(ScreenCorner.BottomRight, 2724, 934)]
    [InlineData(ScreenCorner.BottomLeft, 1936, 934)]
    public void Sits_in_a_corner_with_a_gap_to_both_edges(ScreenCorner corner, double x, double y) =>
        Assert.Equal(new Point(x, y), Placement.InCorner(Pill, Right, corner, Gap));

    [Fact]
    public void Keeps_its_header_visible_in_a_bottom_corner_when_taller_than_the_screen() =>
        Assert.Equal(0, Placement.InCorner(new Size(360, 2000), Main, ScreenCorner.BottomLeft, Gap).Y);

    [Theory]
    [InlineData(ScreenCorner.TopLeft, ScreenCorner.TopRight)]
    [InlineData(ScreenCorner.TopRight, ScreenCorner.BottomRight)]
    [InlineData(ScreenCorner.BottomRight, ScreenCorner.BottomLeft)]
    [InlineData(ScreenCorner.BottomLeft, ScreenCorner.TopLeft)]
    public void The_next_corner_is_clockwise(ScreenCorner from, ScreenCorner next) =>
        Assert.Equal(next, Placement.NextCorner(new Rect(Placement.InCorner(Pill, Main, from, Gap), Pill), Main, Gap, null));

    [Fact]
    public void The_next_corner_counts_from_the_nearest_one() =>
        Assert.Equal(ScreenCorner.BottomRight, Placement.NextCorner(new Rect(new Point(1200, 200), Pill), Main, Gap, null));

    [Fact]
    public void A_covered_corner_is_skipped() =>
        Assert.Equal(ScreenCorner.BottomLeft, Placement.NextCorner(new Rect(new Point(1400, 16), Pill), Main, Gap, new Rect(1540, 900, 380, 124)));

    [Fact]
    public void The_nearest_screen_is_found_for_a_point_outside_them_all() =>
        Assert.Equal(Right, Placement.ScreenAt(new Point(5000, 50), [Main, Right]));

    [Fact]
    public void A_widget_against_a_shared_edge_belongs_to_the_screen_it_covers() =>
        Assert.Equal(Right, Placement.ScreenOf(new Rect(new Point(1920, 0), Pill), [Main, Right]));
}
