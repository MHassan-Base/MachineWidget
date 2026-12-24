using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MachineWidget.App;
using MachineWidget.Core;
using static MachineWidget.Tests.Samples;

namespace MachineWidget.Tests;

/// <summary>Uses the real pop-up window, fully transparent.</summary>
public class ToastWindowTests
{
    [Fact]
    public Task Every_alert_is_drawn_once_each_time_the_window_opens() => UiThread.Run(() =>
    {
        var presenter = new AlertPresenter(_ => { });
        var window = new ToastWindow(presenter) { Opacity = 0 };
        try
        {
            // As in the app, where the window has long been waiting when the first alert arrives.
            UiThread.Settle();
            foreach (var titles in new string[][] { ["first"], ["second"], ["third", "fourth"] })
            {
                presenter.Update([.. titles.Select(title => new Alert("done", title, Tone.Done, title, "", null))], Noon);
                UiThread.Settle();
                Assert.True(window.IsVisible);
                Assert.Equal(titles, TextIn(window).Where(text => text.Length > 0));

                presenter.Update([], Noon);
                UiThread.Settle();
                Assert.False(window.IsVisible);
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task It_tells_which_part_of_the_screen_it_covers() => UiThread.Run(() =>
    {
        var presenter = new AlertPresenter(_ => { });
        var window = new ToastWindow(presenter) { Opacity = 0 };
        var told = new List<Rect?>();
        window.AreaChanged += (_, _) => told.Add(window.Area);
        try
        {
            Assert.Null(window.Area);
            for (var opening = 1; opening <= 2; opening++)
            {
                told.Clear();
                presenter.Update([new Alert("done", $"alert {opening}", Tone.Done, "first", "", null)], Noon);
                UiThread.Settle();
                var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
                var area = Assert.NotNull(told.Last());
                Assert.Equal(screen.Right, area.Right, 1.5);
                Assert.InRange(area.Top, screen.Top + screen.Height / 2, screen.Bottom);

                presenter.Update([], Noon);
                UiThread.Settle();
                Assert.Null(told.Last());
            }
        }
        finally
        {
            window.Close();
        }
    });

    private static IEnumerable<string> TextIn(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent)).Select(i => VisualTreeHelper.GetChild(parent, i))
            .SelectMany(child => child is TextBlock { IsVisible: true } text ? [text.Text] : TextIn(child));
}
