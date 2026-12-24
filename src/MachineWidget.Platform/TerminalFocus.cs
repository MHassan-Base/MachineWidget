using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace MachineWidget.Platform;

/// <summary>Finds the window a command-line program is running in.</summary>
public static partial class TerminalFocus
{
    private const int Restore = 9;

    /// <summary>The process and its parents. A "parent" that started later only reuses the id.</summary>
    public static IEnumerable<ProcessUse> Ancestry(int pid, Func<int, ProcessUse?> find)
    {
        for (var process = find(pid); process is { } current;)
        {
            yield return current;
            process = find(current.Parent) is { } parent && parent.Started < current.Started ? parent : null;
        }
    }

    /// <summary>
    /// The nearest process in the ancestry that has a window: the terminal. Never the desktop, which starts most programs
    /// and is in front whenever nothing else is.
    /// </summary>
    public static int? WindowOwner(int pid, Func<int, ProcessUse?> find, Func<int, bool> hasWindow, int desktop) =>
        Ancestry(pid, find).Select(process => (int?)process.Pid)
            .TakeWhile(ancestor => ancestor != desktop).FirstOrDefault(ancestor => hasWindow(ancestor!.Value));

    public static bool IsInFront(int pid, Func<int, ProcessUse?> find) => TerminalOf(pid, find) == OwnerOf(GetForegroundWindow());

    /// <summary>Brings the program's window forward, on the tab whose title contains <paramref name="title"/>. False when that failed.</summary>
    public static bool Open(int pid, string title, Func<int, ProcessUse?> find)
    {
        if (TerminalOf(pid, find) is not { } terminal || WindowsOf(terminal) is not { Count: > 0 } windows) return false;
        var window = windows.Find(candidate => SelectTab(candidate, title)) is var match and not 0 ? match : windows[0];
        if (IsIconic(window)) ShowWindow(window, Restore);
        return SetForegroundWindow(window);
    }

    private static int? TerminalOf(int pid, Func<int, ProcessUse?> find) =>
        WindowOwner(pid, find, candidate => WindowsOf(candidate).Count > 0, OwnerOf(GetShellWindow()));

    private static int OwnerOf(nint window)
    {
        GetWindowThreadProcessId(window, out var owner);
        return owner;
    }

    private static bool SelectTab(nint window, string title)
    {
        if (title.Length == 0) return false;
        try
        {
            var tab = AutomationElement.FromHandle(window)
                .FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))
                .Cast<AutomationElement>().FirstOrDefault(tab => tab.Current.Name.Contains(title, StringComparison.Ordinal));
            if (tab?.GetCurrentPattern(SelectionItemPattern.Pattern) is not SelectionItemPattern item) return false;
            item.Select();
            return true;
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            // Without its tab, the window is still the right one to open.
            return false;
        }
    }

    private static List<nint> WindowsOf(int pid)
    {
        var windows = new List<nint>();
        EnumWindows((window, _) =>
        {
            if (OwnerOf(window) == pid && IsWindowVisible(window) && GetWindowTextLength(window) > 0) windows.Add(window);
            return true;
        }, 0);
        return windows;
    }

    private delegate bool WindowVisitor(nint window, nint state);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows([MarshalAs(UnmanagedType.FunctionPtr)] WindowVisitor visitor, nint state);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out int pid);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
    private static partial int GetWindowTextLength(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial nint GetShellWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);
}
