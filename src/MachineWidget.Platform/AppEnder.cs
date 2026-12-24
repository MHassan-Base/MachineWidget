using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MachineWidget.Platform;

public enum EndResult { Ended, StillOpen, Refused }

/// <summary>Ends an app without discarding unsaved work, unless told to.</summary>
public static partial class AppEnder
{
    private const uint Terminate = 0x1, QueryLimited = 0x1000, Synchronize = 0x100000;
    private const uint CloseMessage = 0x10;
    private const int AlreadyGone = 87; // ERROR_INVALID_PARAMETER: no process has this id.
    private static readonly TimeSpan Courtesy = TimeSpan.FromSeconds(3), Poll = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Asks the app's windows to close and stops what has no window. A process that keeps running after its window was asked is
    /// probably showing "Save changes?", so nothing is stopped then, unless <paramref name="force"/> says to.
    /// </summary>
    public static Task<EndResult> EndAsync(IReadOnlyList<ProcessUse> processes, bool force) => Task.Run(async () =>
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
                    refused |= Marshal.GetLastPInvokeError() != AlreadyGone;
                    handle.Dispose();
                }
                else if (StartedAt(handle) == process.Started) open.Add((process.Pid, handle));
                else handle.Dispose();
            }

            var handles = open.ConvertAll(p => p.Handle);
            if (!force)
            {
                var asked = AskWindowsToClose([.. open.Select(p => p.Pid)]);
                if (asked.Count > 0) await AllGoneAsync(handles, Courtesy);
                if (open.Exists(p => asked.Contains(p.Pid) && IsRunning(p.Handle))) return EndResult.StillOpen;
            }

            // A process that is already on its way out refuses to be stopped, so judge by what is left.
            foreach (var handle in handles.Where(IsRunning)) TerminateProcess(handle, 1);
            refused |= !await AllGoneAsync(handles, Courtesy);
            return refused ? EndResult.Refused : EndResult.Ended;
        }
        finally
        {
            foreach (var (_, handle) in open) handle.Dispose();
        }
    });

    private static async Task<bool> AllGoneAsync(IEnumerable<SafeProcessHandle> processes, TimeSpan patience)
    {
        var waited = Stopwatch.StartNew();
        while (processes.Any(IsRunning))
        {
            if (waited.Elapsed >= patience) return false;
            await Task.Delay(Poll);
        }

        return true;
    }

    /// <summary>Returns the processes whose windows were asked.</summary>
    private static HashSet<int> AskWindowsToClose(HashSet<int> pids)
    {
        var asked = new HashSet<int>();
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var pid);
            if (pids.Contains(pid) && IsWindowVisible(window) && PostMessage(window, CloseMessage, 0, 0)) asked.Add(pid);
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
