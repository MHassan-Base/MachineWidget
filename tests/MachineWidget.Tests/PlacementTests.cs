using System.Windows;
using MachineWidget.App;

namespace MachineWidget.Tests;

public class PlacementTests
{
    private static readonly Rect Main = new(0, 0, 1920, 1040), Right = new(1920, 0, 1280, 1000);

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
}
