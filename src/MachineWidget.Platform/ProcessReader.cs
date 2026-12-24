using System.Runtime.InteropServices;

namespace MachineWidget.Platform;

/// <summary>One process at one moment. <paramref name="Started"/> tells apart processes that reuse an id.</summary>
public readonly record struct ProcessUse(int Pid, long Started, TimeSpan Cpu, long PrivateBytes, long IoBytes, int Parent);

/// <summary>Reads every process, protected ones included, in a single system call.</summary>
public sealed unsafe partial class ProcessReader
{
    private const int SystemProcessInformation = 5;
    private const int SystemProcessIdInformation = 88;
    private const int InfoLengthMismatch = unchecked((int)0xC0000004);

    private byte[] _buffer = new byte[1 << 20];

    public IReadOnlyList<ProcessUse> Read()
    {
        int status;
        while (true)
        {
            fixed (byte* buffer = _buffer)
            {
                status = NtQuerySystemInformation(SystemProcessInformation, buffer, _buffer.Length, out var needed);
                if (status >= 0) return Parse(buffer);
                if (status != InfoLengthMismatch) throw new InvalidOperationException($"Process list failed: 0x{status:X8}");
                _buffer = new byte[needed + (needed >> 2)];
            }
        }
    }

    /// <summary>The full path of a process, or null for kernel processes and ones that have ended.</summary>
    public static string? PathOf(int pid)
    {
        const int maxBytes = 65534;
        var characters = new char[maxBytes / 2];
        fixed (char* path = characters)
        {
            var query = new ProcessIdInformation
            {
                ProcessId = pid,
                ImageName = new UnicodeString { MaximumLength = maxBytes, Buffer = path },
            };
            var status = NtQuerySystemInformation(SystemProcessIdInformation, &query, sizeof(ProcessIdInformation), out _);
            return status >= 0 && query.ImageName.Length > 0
                ? DevicePath.ToDrivePath(new string(path, 0, query.ImageName.Length / 2))
                : null;
        }
    }

    private static List<ProcessUse> Parse(byte* buffer)
    {
        var processes = new List<ProcessUse>(400);
        for (var entry = (ProcessInformation*)buffer; ; entry = (ProcessInformation*)((byte*)entry + entry->NextEntryOffset))
        {
            processes.Add(new ProcessUse(
                (int)entry->ProcessId,
                entry->CreateTime,
                TimeSpan.FromTicks(entry->UserTime + entry->KernelTime),
                entry->WorkingSetPrivateSize,
                entry->ReadTransferCount + entry->WriteTransferCount,
                (int)entry->ParentProcessId));
            if (entry->NextEntryOffset == 0) return processes;
        }
    }

    [LibraryImport("ntdll.dll")]
    private static partial int NtQuerySystemInformation(int kind, void* buffer, int length, out int needed);

    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public char* Buffer;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessIdInformation
    {
        public nint ProcessId;
        public UnicodeString ImageName;
    }

    /// <summary>SYSTEM_PROCESS_INFORMATION on 64-bit Windows, only the fields used here.</summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct ProcessInformation
    {
        [FieldOffset(0)] public uint NextEntryOffset;
        [FieldOffset(8)] public long WorkingSetPrivateSize;
        [FieldOffset(32)] public long CreateTime;
        [FieldOffset(40)] public long UserTime;
        [FieldOffset(48)] public long KernelTime;
        [FieldOffset(80)] public nint ProcessId;
        [FieldOffset(88)] public nint ParentProcessId;
        [FieldOffset(232)] public long ReadTransferCount;
        [FieldOffset(240)] public long WriteTransferCount;
    }
}
