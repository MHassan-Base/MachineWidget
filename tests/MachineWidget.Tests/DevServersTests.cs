using System.IO;
using System.Net;
using System.Net.Sockets;
using MachineWidget.Platform;

namespace MachineWidget.Tests;

public class DevServersTests
{
    [Theory]
    [InlineData(@"C:\Program Files\nodejs\node.exe", true)]
    [InlineData(@"C:\Windows\System32\svchost.exe", false)]
    [InlineData(null, false)]
    public void Lists_only_development_programs_by_their_folder(string? program, bool isListed)
    {
        using var both = new TcpListener(IPAddress.IPv6Any, 0);
        both.Server.DualMode = true;
        both.Start();
        var port = ((IPEndPoint)both.LocalEndpoint).Port;

        var found = new DevServers(_ => program, ProcessFolder.Of).Read().Where(s => s.Port == port);
        var folder = Path.GetFileName(Environment.CurrentDirectory.TrimEnd('\\'));
        Assert.Equal(isListed ? [new DevServer(folder, port, Environment.ProcessId)] : [], found);
    }

    [Theory]
    [InlineData(new[] { 2, 1 }, 2)]
    [InlineData(new[] { 1 }, null)]
    public void The_nearest_window_counts_and_the_desktop_never_does(int[] withWindow, int? expected)
    {
        const int desktop = 1;
        ProcessUse Process(int pid) => new(pid, pid, default, 0, 0, pid - 1);
        Assert.Equal(expected, TerminalFocus.WindowOwner(4, pid => pid > 0 ? Process(pid) : null, withWindow.Contains, desktop));
    }

    [Fact]
    public void Walks_up_to_the_window_but_not_through_a_reused_id()
    {
        ProcessUse Process(int pid, long started, int parent) => new(pid, started, default, 0, 0, parent);
        var processes = new[] { Process(4, 40, 3), Process(3, 30, 2), Process(2, 99, 1), Process(1, 10, 0) }.ToDictionary(p => p.Pid);
        Assert.Equal([4, 3], TerminalFocus.Ancestry(4, pid => processes.TryGetValue(pid, out var p) ? p : null).Select(p => p.Pid));
    }
}
