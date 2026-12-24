using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MachineWidget.Platform;

/// <summary>The folder a process is working in, which for a dev server is its project.</summary>
public static unsafe partial class ProcessFolder
{
    private const uint QueryAndRead = 0x410;

    // Offsets in 64-bit Windows: the process block points to its parameters, which hold the current directory.
    private const int ParametersOffset = 0x20, CurrentDirectoryOffset = 0x38;

    /// <summary>Null when the process has ended or belongs to someone else.</summary>
    public static string? Of(int pid)
    {
        using var process = OpenProcess(QueryAndRead, false, pid);
        if (process.IsInvalid
            || NtQueryInformationProcess(process, 0, out var basic, sizeof(BasicInformation), out _) < 0
            || !Read(process, basic.ProcessBlock + ParametersOffset, out nint parameters)
            || !Read(process, parameters + CurrentDirectoryOffset, out RemoteString folder)) return null;

        var characters = new char[folder.Length / sizeof(char)];
        fixed (char* buffer = characters)
            return ReadProcessMemory(process, folder.Buffer, buffer, folder.Length, out _) ? new string(characters).TrimEnd('\\') : null;
    }

    private static bool Read<T>(SafeProcessHandle process, nint address, out T value) where T : unmanaged
    {
        fixed (T* target = &value) return ReadProcessMemory(process, address, target, sizeof(T), out _);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicInformation
    {
        public nint ExitStatus, ProcessBlock, Affinity, Priority, Id, Parent;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RemoteString
    {
        public ushort Length, MaximumLength;
        public nint Buffer;
    }

    [LibraryImport("kernel32.dll")]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [LibraryImport("ntdll.dll")]
    private static partial int NtQueryInformationProcess(SafeProcessHandle process, int kind, out BasicInformation information, int size, out int needed);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadProcessMemory(SafeProcessHandle process, nint address, void* buffer, nint size, out nint read);
}
