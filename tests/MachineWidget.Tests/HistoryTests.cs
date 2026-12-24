using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

public class HistoryTests
{
    private static Sample At(double seconds) => Calm with { At = Noon.AddSeconds(seconds), Cpu = seconds };

    [Fact]
    public void Live_sample_is_replaced_until_thirty_seconds_pass()
    {
        var history = new History();
        foreach (var second in new[] { 0, 1, 29 }) history.Add(At(second));
        Assert.Equal([0, 29], history.Samples.Select(s => s.Cpu));

        history.Add(At(30));
        history.Add(At(31));
        Assert.Equal([0, 30, 31], history.Samples.Select(s => s.Cpu));
    }

    [Fact]
    public void Keeps_one_hour()
    {
        var history = new History();
        for (var i = 0; i < 200; i++) history.Add(At(i * 30));
        Assert.Equal(121, history.Samples.Count);
        Assert.Equal(199 * 30, history.Samples[^1].Cpu);
    }
}
