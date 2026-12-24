using System.Runtime.InteropServices;

namespace MachineWidget.Platform;

/// <summary>Graphics temperature from the display driver, the same source Task Manager uses.</summary>
public sealed unsafe partial class GpuHeatReader : IDisposable
{
    private const int AdapterRegistryInfo = 8, AdapterPerfData = 62;
    private const int RegistryInfoBytes = 4 * 260 * sizeof(char);

    private readonly List<uint> _adapters = [];
    private readonly uint? _nvidia;

    public GpuHeatReader()
    {
        var request = default(EnumAdapters);
        if (D3DKMTEnumAdapters2(ref request) < 0) return;
        var found = new AdapterInfo[request.Count];
        fixed (AdapterInfo* adapters = found)
        {
            request.Adapters = adapters;
            if (D3DKMTEnumAdapters2(ref request) < 0) return;
        }

        foreach (var adapter in found.AsSpan(0, (int)request.Count))
        {
            _adapters.Add(adapter.Handle);
            if (NameOf(adapter.Handle).StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase)) _nvidia ??= adapter.Handle;
        }
    }

    /// <summary>The NVIDIA chip when there is one, because the slowdown point describes it; otherwise the hottest.</summary>
    public double? Read() => _nvidia is { } nvidia ? HeatOf(nvidia) : _adapters.Max(HeatOf);

    public void Dispose()
    {
        foreach (var adapter in _adapters)
        {
            var close = adapter;
            D3DKMTCloseAdapter(ref close);
        }
    }

    private static double? HeatOf(uint adapter)
    {
        var data = default(PerfData);
        return Query(adapter, AdapterPerfData, &data, sizeof(PerfData)) && data.Temperature > 0 ? data.Temperature / 10.0 : null;
    }

    private static string NameOf(uint adapter)
    {
        var name = stackalloc char[RegistryInfoBytes / sizeof(char)];
        return Query(adapter, AdapterRegistryInfo, name, RegistryInfoBytes) ? new string(name) : "";
    }

    private static bool Query(uint adapter, int type, void* data, int size)
    {
        var query = new QueryAdapterInfo { Adapter = adapter, Type = type, Data = data, Size = (uint)size };
        return D3DKMTQueryAdapterInfo(ref query) >= 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterInfo
    {
        public uint Handle;
        public uint LuidLow;
        public int LuidHigh;
        public uint Sources;
        public int PresentRegions;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EnumAdapters
    {
        public uint Count;
        public AdapterInfo* Adapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryAdapterInfo
    {
        public uint Adapter;
        public int Type;
        public void* Data;
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PerfData
    {
        public uint PhysicalAdapter;
        public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOverclocked, MemoryBandwidth, PcieBandwidth;
        public uint FanRpm, Power, Temperature;
        public byte PowerStateOverride;
    }

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTEnumAdapters2(ref EnumAdapters request);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTQueryAdapterInfo(ref QueryAdapterInfo query);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTCloseAdapter(ref uint adapter);
}
