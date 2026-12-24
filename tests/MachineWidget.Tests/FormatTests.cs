using MachineWidget.Core;

namespace MachineWidget.Tests;

public class FormatTests
{
    [Theory]
    [InlineData(2.14, "2.1%")]
    [InlineData(80.4, "80%")]
    public void Percent(double value, string expected) => Assert.Equal(expected, Format.Percent(value));

    [Theory]
    [InlineData(0.6, "600 MB")]
    [InlineData(3.4, "3.4 GB")]
    public void Gigabytes(double value, string expected) => Assert.Equal(expected, Format.Gigabytes(value));

    [Theory]
    [InlineData(185, "3 h 5 min")]
    [InlineData(42, "42 min")]
    public void Duration(int minutes, string expected) =>
        Assert.Equal(expected, Format.Duration(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void Missing_degrees_show_a_dash() => Assert.Equal("–", Format.Degrees(null));

    [Fact]
    public void Degrees_are_rounded() => Assert.Equal("45°", Format.Degrees(44.9));
}
