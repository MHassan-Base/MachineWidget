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

    public static bool IsInFront(int pid, Func<int, ProcessUse?> find)
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var owner);
        return Ancestry(pid, find).Any(process => process.Pid == owner);
    }

    /// <summary>Brings the program's window forward, on the tab whose title contains <paramref name="title"/>.</summary>
    public static bool Open(int pid, string title, Func<int, ProcessUse?> find)
    {
        var windows = Ancestry(pid, find).Select(process => WindowsOf(process.Pid)).FirstOrDefault(found => found.Count > 0);
        if (windows is null) return false;

        var (window, tab) = windows.Select(handle => (Window: handle, Tab: TabOf(handle, title)))
            .OrderByDescending(found => found.Tab is not null).First();
        if (IsIconic(window)) ShowWindow(window, Restore);
        tab?.Select();
        return SetForegroundWindow(window);
    }

    private static SelectionItemPattern? TabOf(nint window, string title)
    {
        if (title.Length == 0) return null;
        try
        {
            var tabs = AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem));
            return tabs.Cast<AutomationElement>()
                .Where(tab => tab.Current.Name.Contains(title, StringComparison.Ordinal))
                .Select(tab => tab.GetCurrentPattern(SelectionItemPattern.Pattern))
                .OfType<SelectionItemPattern>().FirstOrDefault();
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            // The window is still the right one to open.
            return null;
        }
    }

    private static List<nint> WindowsOf(int pid)
    {
        var windows = new List<nint>();
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var owner);
            if (owner == pid && IsWindowVisible(window) && GetWindowTextLength(window) > 0) windows.Add(window);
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
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);
}
