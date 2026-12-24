using System.Runtime.InteropServices;

namespace MachineWidget.Platform;

/// <summary>Windows performance counters: GPU use, disk throughput and the system heat sensor.</summary>
public sealed unsafe partial class PdhReader : IDisposable
{
    private const uint FormatDouble = 0x200, MoreData = 0x800007D2;

    private readonly nint _query;
    private readonly nint _gpu, _disk, _zones;
    private byte[] _buffer = new byte[64 << 10];

    public PdhReader()
    {
        Check(PdhOpenQuery(null, 0, out _query));
        _gpu = Add(@"\GPU Engine(*)\Utilization Percentage");
        _disk = Add(@"\PhysicalDisk(_Total)\Disk Bytes/sec");
        _zones = Add(@"\Thermal Zone Information(*)\High Precision Temperature");
        PdhCollectQueryData(_query);
    }

    public void Collect() => PdhCollectQueryData(_query);

    /// <summary>GPU use the way Task Manager counts it: the busiest engine, overall and per process.</summary>
    public (double Total, IReadOnlyDictionary<int, double> ByProcess) Gpu()
    {
        var engines = new Dictionary<string, double>();
        var processes = new Dictionary<int, double>();
        Each(_gpu, (name, value) =>
        {
            // pid_1234_luid_0x0_0x1_phys_0_eng_3_engtype_3D
            if (value <= 0 || name.Length < 5 || name[4..].IndexOf('_') is not (> 0 and var digits)
                || !int.TryParse(name.Slice(4, digits), out var pid)) return;
            var engine = name[(4 + digits)..].ToString();
            engines[engine] = engines.GetValueOrDefault(engine) + value;
            processes[pid] = Math.Max(processes.GetValueOrDefault(pid), value);
        });
        return (engines.Count == 0 ? 0 : Math.Min(100, engines.Values.Max()), processes);
    }

    public double DiskMb()
    {
        var bytes = 0.0;
        Each(_disk, (_, value) => bytes += value);
        return bytes / (1 << 20);
    }

    /// <summary>The hottest zone in °C, or null when the PC reports none.</summary>
    public double? SystemHeat()
    {
        const double freezingInTenthsOfKelvin = 2731.5;
        double? hottest = null;
        Each(_zones, (_, value) =>
        {
            var degrees = (value - freezingInTenthsOfKelvin) / 10;
            if (degrees > 0 && !(hottest >= degrees)) hottest = degrees;
        });
        return hottest;
    }

    public void Dispose() => PdhCloseQuery(_query);

    private nint Add(string path) => PdhAddEnglishCounter(_query, path, 0, out var counter) == 0 ? counter : 0;

    /// <summary>Hands out names without copying them: there are hundreds a second and nearly all are idle.</summary>
    private void Each(nint counter, CounterVisitor visit)
    {
        if (counter == 0) return;
        while (true)
        {
            var size = (uint)_buffer.Length;
            fixed (byte* buffer = _buffer)
            {
                var status = PdhGetFormattedCounterArray(counter, FormatDouble, ref size, out var count, buffer);
                if (status == 0)
                {
                    var items = (CounterItem*)buffer;
                    for (var i = 0; i < count; i++)
                        if (items[i].Status is 0 or 1) visit(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(items[i].Name), items[i].Value);
                    return;
                }

                if (status != MoreData) return;
            }

            _buffer = new byte[size + (size >> 2)];
        }
    }

    private static void Check(uint status)
    {
        if (status != 0) throw new InvalidOperationException($"Performance counters failed: 0x{status:X8}");
    }

    private delegate void CounterVisitor(ReadOnlySpan<char> name, double value);

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public char* Name;
        public uint Status;
        public double Value;
    }

    [LibraryImport("pdh.dll", EntryPoint = "PdhOpenQueryW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PdhOpenQuery(string? source, nint userData, out nint query);

    [LibraryImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PdhAddEnglishCounter(nint query, string path, nint userData, out nint counter);

    [LibraryImport("pdh.dll")]
    private static partial uint PdhCollectQueryData(nint query);

    [LibraryImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static partial uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint size, out uint count, byte* buffer);

    [LibraryImport("pdh.dll")]
    private static partial uint PdhCloseQuery(nint query);
}
