using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace MachineWidget.Platform;

public sealed record DevServer(string Name, int Port, int Pid);

/// <summary>Development servers: listening ports held by a language runtime, named after their project folder.</summary>
public sealed partial class DevServers(Func<int, string?> programOf, Func<int, string?> folderOf)
{
    private const int IPv4 = 2, IPv6 = 23, ListenersWithOwner = 3, InsufficientBuffer = 122;

    /// <summary>Row size and the positions of port and owner in MIB_TCPROW_OWNER_PID and MIB_TCP6ROW_OWNER_PID.</summary>
    private static readonly (int Family, int Row, int Port, int Pid)[] Tables = [(IPv4, 24, 8, 20), (IPv6, 56, 20, 52)];

    private static readonly HashSet<string> Runtimes = new(StringComparer.OrdinalIgnoreCase)
        { "node", "bun", "deno", "python", "pythonw", "php", "ruby", "java", "dotnet", "go" };

    public IReadOnlyList<DevServer> Read() =>
    [
        .. Tables.SelectMany(Listeners).Distinct()
            .Select(listener => (listener.Port, listener.Pid, Program: Path.GetFileNameWithoutExtension(programOf(listener.Pid))))
            .Where(listener => listener.Program is not null && Runtimes.Contains(listener.Program))
            .Select(listener => new DevServer(NameOf(listener.Pid) ?? listener.Program!, listener.Port, listener.Pid))
            .OrderBy(server => server.Port),
    ];

    private string? NameOf(int pid) => Path.GetFileName(folderOf(pid)) is { Length: > 0 } name ? name : null;

    private static IEnumerable<(int Port, int Pid)> Listeners((int Family, int Row, int Port, int Pid) table)
    {
        var size = 0;
        var rows = Array.Empty<byte>();
        int status;
        while ((status = GetExtendedTcpTable(rows, ref size, false, table.Family, ListenersWithOwner, 0)) == InsufficientBuffer)
            rows = new byte[size];
        if (status != 0 || rows.Length == 0) return [];

        var count = BitConverter.ToInt32(rows);
        return Enumerable.Range(0, count).Select(i => sizeof(int) + i * table.Row).Select(row => (
            (int)BinaryPrimitives.ReadUInt16BigEndian(rows.AsSpan(row + table.Port)),
            BitConverter.ToInt32(rows, row + table.Pid)));
    }

    [LibraryImport("iphlpapi.dll")]
    private static partial int GetExtendedTcpTable([In, Out] byte[] table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool sorted, int family, int kind, int reserved);
}
