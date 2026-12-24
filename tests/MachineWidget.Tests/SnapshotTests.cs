using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MachineWidget.App;
using MachineWidget.Core;
using MachineWidget.Platform;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

/// <summary>Draws the real view off-screen. The pictures land beside the test binaries, under snapshots.</summary>
public class SnapshotTests
{
    [Fact]
    public Task Card_and_pill_draw_at_their_designed_size() => OnUiThread(() =>
    {
        foreach (var dark in new[] { false, true })
        {
            Theme.Apply(Application.Current.Resources, dark);
            var suffix = dark ? "dark" : "light";

            var widget = NewWidget();
            ClaudeSession[] sessions = [Session(SessionState.Working), Session(SessionState.Idle) with { Id = "s2", Name = "portal" }];
            widget.Show(Calm, sessions);
            var card = Draw(widget, $"card-{suffix}");
            Assert.Equal(360, card.ActualWidth);
            Assert.All(TextColours(card), colour => Assert.Equal(dark, Brightness(colour) > 0.5));

            widget.Show(Calm with { MemoryGb = 14, Cpu = 45, Apps = [Chrome with { MemoryGb = 7.1 }, WindowsApp, Node] }, []);
            widget.Act.Execute(null);
            Draw(widget, $"card-alert-{suffix}");

            widget.ToggleDetails.Execute(null);
            for (var i = 0; i < 90; i++) widget.Show(BusyHour(i), sessions);
            widget.ShowHealth([HealthRules.Battery(52007, 34428), HealthRules.Storage("SSD", true, 527, 953), HealthRules.Network("Wi-Fi"),
                HealthRules.Crashes(0), HealthRules.Protection([("Windows Defender", true), ("Norton 360", false)])]);
            Draw(widget, $"more-history-{suffix}");
            widget.Tab = WidgetTab.Health;
            Draw(widget, $"more-health-{suffix}");
            widget.ShowDev(
                new UsageTotals(4.37, 38, new Dictionary<string, SessionUsage> { ["s1"] = new(1.84, 62), ["s2"] = new(2.53, 84) }),
                [new DevServer("orders-api", 3000, 1), new DevServer("portal", 5173, 2)]);
            widget.Tab = WidgetTab.Dev;
            Draw(widget, $"more-dev-{suffix}");
            widget.Tab = WidgetTab.Settings;
            var details = Draw(widget, $"more-settings-{suffix}");
            Assert.Equal(800, details.ActualWidth);
            Assert.Contains("Start with Windows", SpokenNames(UIElementAutomationPeer.CreatePeerForElement(details)));

            widget.SetMode.Execute(WidgetMode.Pill);
            Assert.InRange(Draw(widget, $"pill-{suffix}").ActualHeight, 45, 55);
        }
    });

    private static Sample BusyHour(int step)
    {
        var peak = Math.Exp(-Math.Pow((step - 40) / 5.0, 2));
        return Calm with
        {
            At = Noon.AddSeconds(step * 30), Cpu = 11 + 70 * peak + 3 * Math.Sin(step), DiskMb = 1 + 118 * peak, MemoryGb = 9 + peak,
            Heat = new Heat(45 + 25 * peak, 41, 87), Apps = [Node with { Cpu = 60 * peak, DiskMb = 100 * peak }, Chrome, WindowsApp],
        };
    }

    private static WidgetView Draw(WidgetViewModel widget, string name)
    {
        var view = new WidgetView { DataContext = widget };
        view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        const double scale = 1.5;
        var picture = new RenderTargetBitmap(
            (int)Math.Ceiling(view.ActualWidth * scale), (int)Math.Ceiling(view.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(view);

        var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "snapshots"));
        using var file = File.Create(Path.Combine(folder.FullName, name + ".png"));
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        encoder.Save(file);
        return view;
    }

    /// <summary>Everything a screen reader can reach.</summary>
    private static IEnumerable<string> SpokenNames(AutomationPeer peer) =>
        (peer.GetChildren() ?? []).SelectMany(child => SpokenNames(child).Prepend(child.GetName()));

    private static IEnumerable<Color> TextColours(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBlock { Foreground: SolidColorBrush brush }) yield return brush.Color;
            foreach (var colour in TextColours(child)) yield return colour;
        }
    }

    private static double Brightness(Color colour) => (colour.R + colour.G + colour.B) / 765.0;

    private static Task OnUiThread(Action draw)
    {
        var done = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            try
            {
                _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                draw();
                done.SetResult();
            }
            catch (Exception e)
            {
                done.SetException(e);
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }
}
