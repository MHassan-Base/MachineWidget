using System.IO;
using System.Runtime.CompilerServices;
using MachineWidget.Platform;

namespace MachineWidget.App;

public static class Program
{
    private const string InstanceName = @"Local\MachineWidget", StatusLine = "--statusline";

    [STAThread]
    public static void Main(string[] arguments)
    {
        if (arguments is [StatusLine]) WriteStatusLine();
        else RunWidget();
    }

    /// <summary>Claude Code calls this often and waits for it, so it must not load the user interface.</summary>
    private static void WriteStatusLine()
    {
        using var input = new StreamReader(Console.OpenStandardInput());
        using var output = new StreamWriter(Console.OpenStandardOutput());
        output.WriteLine(new ClaudeUsage(DataFolder.ClaudeUsage).Record(input.ReadToEnd()));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunWidget()
    {
        using var reveal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName, out var isFirst);
        if (!isFirst)
        {
            reveal.Set();
            return;
        }

        var app = new WidgetApp();
        var waiting = ThreadPool.RegisterWaitForSingleObject(
            reveal, (_, _) => app.Dispatcher.BeginInvoke(app.Reveal), null, Timeout.Infinite, executeOnlyOnce: false);
        app.Run();
        waiting.Unregister(null);
    }
}
