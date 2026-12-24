using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MachineWidget.Platform;

public enum EndResult { Ended, Refused }

/// <summary>Ends an app: asks its windows to close, then stops whatever is left.</summary>
public static partial class AppEnder
{
    private const uint Terminate = 0x1, QueryLimited = 0x1000, Synchronize = 0x100000;
    private const uint CloseMessage = 0x10;
    private const int AlreadyGone = 87; // ERROR_INVALID_PARAMETER: no process has this id.
    private static readonly TimeSpan Courtesy = TimeSpan.FromSeconds(3), Poll = TimeSpan.FromMilliseconds(100);

    public static Task<EndResult> EndAsync(IReadOnlyList<ProcessUse> processes) => Task.Run(async () =>
    {
        var refused = false;
        var open = new List<(int Pid, SafeProcessHandle Handle)>();
        try
        {
            // An open handle pins the id, so checking the start time once is enough.
            foreach (var process in processes)
            {
                var handle = OpenProcess(Terminate | QueryLimited | Synchronize, false, process.Pid);
                if (handle.IsInvalid)
                {
                    refused |= !HasGone(process);
                    handle.Dispose();
                }
                else if (StartedAt(handle) == process.Started) open.Add((process.Pid, handle));
                else handle.Dispose();
            }

            if (AskWindowsToClose([.. open.Select(p => p.Pid)]))
            {
                var patience = Stopwatch.StartNew();
                while (patience.Elapsed < Courtesy && open.Exists(p => IsRunning(p.Handle))) await Task.Delay(Poll);
            }

            foreach (var (_, handle) in open)
                refused |= IsRunning(handle) && !TerminateProcess(handle, 1) && IsRunning(handle);
            return refused ? EndResult.Refused : EndResult.Ended;
        }
        finally
        {
            foreach (var (_, handle) in open) handle.Dispose();
        }
    });

    /// <summary>Windows also denies access to a process that has ended but is still referenced, so look closer.</summary>
    private static bool HasGone(ProcessUse process)
    {
        using var handle = OpenProcess(QueryLimited | Synchronize, false, process.Pid);
        return handle.IsInvalid
            ? Marshal.GetLastPInvokeError() == AlreadyGone
            : StartedAt(handle) != process.Started || !IsRunning(handle);
    }

    private static bool AskWindowsToClose(HashSet<int> pids)
    {
        var asked = false;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var pid);
            if (pids.Contains(pid) && IsWindowVisible(window)) asked |= PostMessage(window, CloseMessage, 0, 0);
            return true;
        }, 0);
        return asked;
    }

    private static bool IsRunning(SafeProcessHandle process)
    {
        const uint timedOut = 0x102;
        return WaitForSingleObject(process, 0) == timedOut;
    }

    private static long StartedAt(SafeProcessHandle process) =>
        GetProcessTimes(process, out var started, out _, out _, out _) ? started : -1;

    private delegate bool WindowVisitor(nint window, nint state);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessTimes(SafeProcessHandle process, out long started, out long exited, out long kernel, out long user);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateProcess(SafeProcessHandle process, uint exitCode);

    [LibraryImport("kernel32.dll")]
    private static partial uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows([MarshalAs(UnmanagedType.FunctionPtr)] WindowVisitor visitor, nint state);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out int pid);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint w, nint l);
}
