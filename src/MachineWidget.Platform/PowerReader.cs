using System.Runtime.InteropServices;
using MachineWidget.Core;

namespace MachineWidget.Platform;

/// <summary>Battery and memory totals, both cheap enough to read every second.</summary>
public static partial class PowerReader
{
    private const int SystemBatteryState = 5;
    private const uint UnknownTime = uint.MaxValue;
    private const int UnknownRate = int.MinValue;

    /// <summary>Null on a PC without a battery.</summary>
    public static Battery? Battery()
    {
        if (CallNtPowerInformation(SystemBatteryState, 0, 0, out var state, (uint)Marshal.SizeOf<BatteryState>()) != 0
            || state.Present == 0 || state.MaxCapacity == 0) return null;

        var charge = Math.Min(100, 100.0 * state.RemainingCapacity / state.MaxCapacity);
        var pluggedIn = state.OnMains != 0;
        return new Battery(charge, pluggedIn,
            Watts: state.Discharging != 0 ? Drain(state.Rate) : 0,
            Left: pluggedIn || state.EstimatedSeconds is 0 or UnknownTime ? null : TimeSpan.FromSeconds(state.EstimatedSeconds));
    }

    /// <summary>Watts from Windows' rate in milliwatts, which is negative while discharging.</summary>
    public static double? Drain(int milliwatts) => milliwatts == UnknownRate ? null : Math.Abs(milliwatts) / 1000.0;

    public static (double UsedGb, double TotalGb) Memory()
    {
        const double gb = 1 << 30;
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status)) throw new InvalidOperationException("Memory status failed.");
        return ((status.TotalPhysical - status.AvailablePhysical) / gb, status.TotalPhysical / gb);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BatteryState
    {
        public byte OnMains, Present, Charging, Discharging, Spare1, Spare2, Spare3, Tag;
        public uint MaxCapacity, RemainingCapacity;
        public int Rate;
        public uint EstimatedSeconds, DefaultAlert1, DefaultAlert2;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtended;
    }

    [LibraryImport("powrprof.dll")]
    private static partial uint CallNtPowerInformation(int level, nint input, uint inputSize, out BatteryState output, uint outputSize);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
