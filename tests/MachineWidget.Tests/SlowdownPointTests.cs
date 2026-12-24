using MachineWidget.Platform;

namespace MachineWidget.Tests;

public class SlowdownPointTests
{
    [Fact]
    public void Newer_drivers_report_margins() => Assert.Equal(77, SlowdownPoint.Parse("""
        Temperature
            GPU Current Temp                               : 47 C
            GPU T.Limit Temp                               : 28 C
            GPU Shutdown T.Limit Temp                      : -12 C
            GPU Slowdown T.Limit Temp                      : -2 C
        """));

    [Fact]
    public void Older_drivers_report_the_temperature() => Assert.Equal(93, SlowdownPoint.Parse("""
            GPU Current Temp                  : 47 C
            GPU Shutdown Temp                 : 96 C
            GPU Slowdown Temp                 : 93 C
        """));

    [Theory]
    [InlineData("")]
    [InlineData("GPU Current Temp : 47 C\nGPU T.Limit Temp : N/A\nGPU Slowdown T.Limit Temp : -2 C")]
    public void Anything_else_is_unknown(string output) => Assert.Null(SlowdownPoint.Parse(output));
}
