using MachineWidget.App;
using MachineWidget.Core;
using MachineWidget.Platform;

namespace MachineWidget.Tests;

/// <summary>A calm machine that individual tests adjust with <c>with</c>.</summary>
internal static class Samples
{
    public static readonly DateTimeOffset Noon = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    public static readonly AppUse Chrome = new("chrome", "Chrome", true, 4, 3.4, 2, 0.3);
    public static readonly AppUse WindowsApp = new("windows", "Windows", false, 3, 3.6, 2.4, 0.4);
    public static readonly AppUse Node = new("node", "Node", true, 0.4, 0.3, 0, 0);

    public static Sample Calm { get; } = new(
        Noon, Cpu: 11, MemoryGb: 9, MemoryTotalGb: 15, Gpu: 5, DiskMb: 1,
        new Heat(Gpu: 45, System: 41, GpuLimit: 87),
        new Battery(Charge: 64, PluggedIn: false, Watts: 9, Left: TimeSpan.FromMinutes(185)),
        [Chrome, WindowsApp, Node]);

    public static ClaudeSession Session(SessionState state) => new("s1", 42, "machinewidget", state, Noon, "Add history");

    public static WidgetViewModel NewWidget(
        Settings? settings = null, IWidgetHost? host = null) => new(
        settings ?? new Settings(),
        new SettingsViewModel(settings ?? new Settings(), new FakeSystem()),
        host ?? new FakeHost());
}

/// <summary>Stands in for the registry and the global hotkey table.</summary>
internal sealed class FakeSystem : ISystemHooks
{
    public HashSet<string> TakenByOthers { get; } = [];
    public Shortcut? Claimed { get; private set; }
    public bool StartsWithWindows { get; set; }

    public bool Claim(Shortcut shortcut)
    {
        if (TakenByOthers.Contains(shortcut.ToString())) return false;
        Claimed = shortcut;
        return true;
    }

    public void Release() => Claimed = null;
}

/// <summary>Records what the widget asks for. Ending something finishes when the test sets <see cref="Result"/>.</summary>
internal sealed class FakeHost : IWidgetHost
{
    public List<string> Asked { get; } = [];
    public TaskCompletionSource<EndResult> Result { get; } = new();

    public Task<EndResult> EndAppAsync(string appId, bool force) => Ask(force ? appId + " by force" : appId);

    public Task<EndResult> StopServerAsync(DevServer server) => Ask(server.Name);

    public void OpenTerminal(string sessionId) => Asked.Add(sessionId);

    private Task<EndResult> Ask(string what)
    {
        Asked.Add(what);
        return Result.Task;
    }
}
