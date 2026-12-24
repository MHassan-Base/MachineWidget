using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using MachineWidget.App;

namespace MachineWidget.Tests;

/// <summary>WPF allows one Application per process, so every test that draws shares this one.</summary>
internal static class UiThread
{
    private static readonly Lazy<Task<Dispatcher>> Shared = new(() =>
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Theme.Apply(app.Resources, dark: false);
            ready.SetResult(app.Dispatcher);
            app.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task;
    });

    public static async Task Run(Action test) => await (await Shared.Value).InvokeAsync(test);

    /// <summary>Lets everything that is waiting to be laid out or drawn happen.</summary>
    public static void Settle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    /// <summary>Keeps the window alive until something has happened, or two seconds have passed.</summary>
    public static void WaitFor(Func<bool> condition)
    {
        for (var waited = Stopwatch.StartNew(); !condition() && waited.Elapsed < TimeSpan.FromSeconds(2);) Settle();
    }
}
