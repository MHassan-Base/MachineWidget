using MachineWidget.Platform;

namespace MachineWidget.Tests;

/// <summary>Reads the real machine, so only broad plausibility is asserted.</summary>
public class LiveReadingTests
{
    [Theory]
    [InlineData(-12500, 12.5)]
    [InlineData(int.MinValue, null)]
    public void Windows_unknown_battery_rate_is_unknown(int milliwatts, double? expected) =>
        Assert.Equal(expected, PowerReader.Drain(milliwatts));

    [Fact]
    public async Task This_machine_gives_plausible_readings()
    {
        using var machine = new MachineReader();
        var sampler = new Sampler(machine.Read, AppCatalog.ForThisMachine(), Environment.ProcessorCount);
        sampler.Next();
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        var sample = sampler.Next();

        Assert.InRange(sample.Cpu, 0, 100);
        Assert.InRange(sample.Gpu, 0, 100);
        Assert.InRange(sample.MemoryGb, 1, sample.MemoryTotalGb);
        Assert.InRange(sample.Heat.Gpu ?? 45, 10, 110);
        Assert.InRange(sample.Heat.System ?? 45, 10, 110);
        Assert.InRange(sample.Battery?.Charge ?? 50, 0, 100);
        Assert.Contains(sample.Apps, a => a.Id == "windows");
        Assert.True(sample.Apps.Sum(a => a.MemoryGb) < sample.MemoryTotalGb);

        TestContext.Current.TestOutputHelper!.WriteLine($"{sample}");
        foreach (var app in sample.Apps.OrderByDescending(a => a.MemoryGb).Take(8))
            TestContext.Current.TestOutputHelper!.WriteLine($"{app}");
    }
}
