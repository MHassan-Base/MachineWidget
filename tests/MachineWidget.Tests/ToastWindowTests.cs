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

    private static IEnumerable<string> TextIn(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent)).Select(i => VisualTreeHelper.GetChild(parent, i))
            .SelectMany(child => child is TextBlock { IsVisible: true } text ? [text.Text] : TextIn(child));
}
