using MachineWidget.Core;

namespace MachineWidget.Platform;

/// <summary>Reads every live counter on this PC at once.</summary>
public sealed class MachineReader : IDisposable
{
    private readonly ProcessReader _processes = new();
    private readonly PdhReader _counters = new();
    private readonly GpuHeatReader _gpuHeat = new();
    private readonly Task<double?> _slowdownPoint = SlowdownPoint.ReadAsync();

    public Readings Read()
    {
        _counters.Collect();
        var (gpu, gpuByProcess) = _counters.Gpu();
        var (memoryGb, memoryTotalGb) = PowerReader.Memory();
        var heat = new Heat(_gpuHeat.Read(), _counters.SystemHeat(),
            _slowdownPoint.IsCompletedSuccessfully ? _slowdownPoint.Result : null);
        return new Readings(DateTimeOffset.Now, _processes.Read(), gpuByProcess, gpu, _counters.DiskMb(),
            memoryGb, memoryTotalGb, heat, PowerReader.Battery());
    }

    public void Dispose()
    {
        _counters.Dispose();
        _gpuHeat.Dispose();
    }
}
