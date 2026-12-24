using MachineWidget.Core;
using MachineWidget.Platform;

namespace MachineWidget.Tests;

public class SamplerTests
{
    private const long Gb = 1L << 30, Mb = 1L << 20;
    private const int Idle = 0, Tool = 100, Helper = 101;

    private Readings _now = Read(0);
    private readonly Sampler _sampler;

    public SamplerTests()
    {
        var catalog = new AppCatalog(pid => pid == Idle ? null : @"C:\Apps\tool.exe", _ => new ProgramLabel(null, "Tool"), 7, @"C:\Windows");
        _sampler = new Sampler(() => _now, catalog, processors: 4);
    }

    private static Readings Read(double second, params ProcessUse[] processes) => new(
        Samples.Noon.AddSeconds(second), processes, new Dictionary<int, double>(),
        Gpu: 0, DiskMb: 500, MemoryGb: 9, MemoryTotalGb: 15, Samples.Calm.Heat, null);

    private static ProcessUse Process(int pid, double cpuSeconds, long memory = Gb, long io = 0, long started = 1) =>
        new(pid, started, TimeSpan.FromSeconds(cpuSeconds), memory, io, Parent: 0);

    private Sample Next(Readings readings)
    {
        _now = readings;
        return _sampler.Next();
    }

    [Fact]
    public void First_sample_has_memory_but_no_rates()
    {
        var app = Assert.Single(Next(Read(0, Process(Tool, 500, io: 900 * Mb))).Apps);
        Assert.Equal((0, 1, 0), (app.Cpu, app.MemoryGb, app.DiskMb));
    }

    [Fact]
    public void Rates_cover_the_whole_machine_and_join_processes_of_one_app()
    {
        Next(Read(0, Process(Idle, 0), Process(Tool, 10), Process(Helper, 10)));
        var sample = Next(Read(2, Process(Idle, 6), Process(Tool, 11, io: 20 * Mb), Process(Helper, 11)));

        Assert.Equal(25, sample.Cpu, 3);
        var tool = Assert.Single(sample.Apps);
        Assert.Equal(25, tool.Cpu, 3);
        Assert.Equal(2, tool.MemoryGb, 3);
        Assert.Equal(10, tool.DiskMb, 3);
    }

    [Fact]
    public void Waking_from_sleep_does_not_look_like_a_spike()
    {
        Next(Read(0, Process(Idle, 0), Process(Tool, 10)));
        var sample = Next(Read(3600, Process(Idle, 1), Process(Tool, 900, io: 900 * Mb)));
        Assert.Equal((0, 0, 0), (sample.Cpu, sample.Apps[0].Cpu, sample.Apps[0].DiskMb));
    }

    [Fact]
    public void A_reused_process_id_starts_from_zero()
    {
        Next(Read(0, Process(Tool, 1)));
        var sample = Next(Read(1, Process(Tool, 90, started: 2)));
        Assert.Equal(0, sample.Apps[0].Cpu);
    }

    [Fact]
    public void Gives_the_processes_behind_an_app()
    {
        Next(Read(0, Process(Tool, 1), Process(Helper, 1)));
        Assert.Equal([Tool, Helper], _sampler.ProcessesOf(_sampler.Next().Apps[0].Id).Select(p => p.Pid));
        Assert.Empty(_sampler.ProcessesOf("gone"));
    }
}
