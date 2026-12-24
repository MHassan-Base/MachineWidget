using System.Diagnostics;
using MachineWidget.Platform;

namespace MachineWidget.Tests;

public class AppEnderTests
{
    private static Process StartChild() => Process.Start(
        new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { CreateNoWindow = true, RedirectStandardOutput = true })!;

    private static ProcessUse Reading(int pid) => new ProcessReader().Read().Single(p => p.Pid == pid);

    [Fact]
    public async Task Ends_every_process_of_the_app()
    {
        using var first = StartChild();
        using var second = StartChild();
        Assert.Equal(EndResult.Ended, await AppEnder.EndAsync([Reading(first.Id), Reading(second.Id)], force: false));
        Assert.True(first.WaitForExit(1000) && second.WaitForExit(1000));
    }

    [Fact]
    public async Task Leaves_a_new_process_that_reused_the_id_alone()
    {
        using var child = StartChild();
        try
        {
            var stale = Reading(child.Id) with { Started = 1 };
            Assert.Equal(EndResult.Ended, await AppEnder.EndAsync([stale], force: true));
            Assert.False(child.HasExited);
        }
        finally
        {
            child.Kill();
        }
    }

    [Fact]
    public async Task An_app_that_already_closed_counts_as_ended()
    {
        using var child = StartChild();
        var reading = Reading(child.Id);
        child.Kill();
        await child.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(EndResult.Ended, await AppEnder.EndAsync([reading], force: false));
    }

    [Fact]
    public async Task Reports_a_process_Windows_protects()
    {
        const int systemPid = 4; // The kernel itself: Windows refuses this for everyone.
        Assert.Equal(EndResult.Refused, await AppEnder.EndAsync([Reading(systemPid)], force: true));
    }

    [Fact]
    public async Task An_app_that_asks_about_unsaved_work_is_left_open_until_told_otherwise()
    {
        // A window that refuses to close, as one does while it shows "Save changes?".
        const string script = "Add-Type -AssemblyName System.Windows.Forms; $f = New-Object Windows.Forms.Form; $f.Opacity = 0; "
            + "$f.ShowInTaskbar = $false; $f.add_FormClosing({ $_.Cancel = $true }); $f.add_Shown({ [Console]::WriteLine('ready') }); [void]$f.ShowDialog()";
        using var app = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-Command", script])
            { CreateNoWindow = true, RedirectStandardOutput = true })!;
        try
        {
            Assert.Equal("ready", await app.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken));
            Assert.Equal(EndResult.StillOpen, await AppEnder.EndAsync([Reading(app.Id)], force: false));
            Assert.False(app.HasExited);

            Assert.Equal(EndResult.Ended, await AppEnder.EndAsync([Reading(app.Id)], force: true));
            Assert.True(app.WaitForExit(1000));
        }
        finally
        {
            if (!app.HasExited) app.Kill();
        }
    }
}
