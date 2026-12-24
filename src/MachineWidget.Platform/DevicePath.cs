using System.Runtime.InteropServices;

namespace MachineWidget.Platform;

/// <summary>Turns <c>\Device\HarddiskVolume3\x</c> into <c>C:\x</c>.</summary>
internal static partial class DevicePath
{
    private static readonly Lazy<(string Device, string Drive)[]> Drives = new(() =>
        [.. Environment.GetLogicalDrives().Select(root => root[..2]).Select(drive => (DeviceOf(drive), drive))]);

    public static string ToDrivePath(string path)
    {
        foreach (var (device, drive) in Drives.Value)
            if (device.Length > 0 && path.StartsWith(device + "\\", StringComparison.OrdinalIgnoreCase))
                return drive + path[device.Length..];
        return path;
    }

    private static string DeviceOf(string drive)
    {
        var buffer = new char[1024];
        var length = QueryDosDevice(drive, buffer, buffer.Length);
        return length == 0 ? "" : new string(buffer, 0, Array.IndexOf(buffer, '\0'));
    }

    [LibraryImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int QueryDosDevice(string drive, [Out] char[] buffer, int length);
}
