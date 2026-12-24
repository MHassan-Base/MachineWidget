namespace MachineWidget.App;

public static class Program
{
    private const string InstanceName = @"Local\MachineWidget";

    [STAThread]
    public static void Main()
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
