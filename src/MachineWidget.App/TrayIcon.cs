using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MachineWidget.App;

/// <summary>The four bars beside the clock, and their menu.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _toggle = new(), _pause = new("Pause alerts for an hour");

    public TrayIcon(Action toggle, Action togglePause, Action quit)
    {
        var menu = new ContextMenuStrip();
        _toggle.Click += (_, _) => toggle();
        _pause.Click += (_, _) => togglePause();
        menu.Items.AddRange([_toggle, _pause]);
        menu.Items.Add("Turn off", null, (_, _) => quit());

        _icon = new NotifyIcon { Text = "Machine widget", ContextMenuStrip = menu };
        _icon.MouseClick += (_, click) =>
        {
            if (click.Button == MouseButtons.Left) toggle();
        };
        Repaint();
        _icon.Visible = true;
    }

    public bool WidgetIsShown
    {
        set => _toggle.Text = value ? "Hide" : "Show";
    }

    public string Shortcut
    {
        set => _toggle.ShortcutKeyDisplayString = value;
    }

    public bool AlertsArePaused
    {
        set => _pause.Checked = value;
    }

    /// <summary>Redraws in black or white to suit the taskbar.</summary>
    public void Repaint()
    {
        var before = _icon.Icon;
        _icon.Icon = Draw(Theme.TaskbarIsDark ? Color.White : Color.Black);
        Release(before);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip!.Dispose();
        var icon = _icon.Icon;
        _icon.Dispose();
        Release(icon);
    }

    private static Icon Draw(Color colour)
    {
        using var picture = new Bitmap(32, 32);
        using (var canvas = Graphics.FromImage(picture))
        using (var pen = new Pen(colour, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.ScaleTransform(1.6f, 1.6f);
            canvas.DrawLine(pen, 4, 16, 4, 11);
            canvas.DrawLine(pen, 8, 16, 8, 5);
            canvas.DrawLine(pen, 12, 16, 12, 9);
            canvas.DrawLine(pen, 16, 16, 16, 13);
        }

        return Icon.FromHandle(picture.GetHicon());
    }

    private static void Release(Icon? icon)
    {
        // Icon.FromHandle does not own the handle.
        if (icon is not null) DestroyIcon(icon.Handle);
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);
}
