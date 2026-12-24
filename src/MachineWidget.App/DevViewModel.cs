using MachineWidget.Core;
using MachineWidget.Platform;

namespace MachineWidget.App;

/// <param name="Context">Percent of the context window in use, 0 when unknown.</param>
public sealed record DevSession(string Id, string Name, string Text, double Context)
{
    private const double NearlyFull = 80;

    public bool IsNearlyFull => Context >= NearlyFull;
}

public sealed record DevServerRow(DevServer Server, string Text)
{
    public string Name => Server.Name;
}

/// <summary>What Claude Code has used, and the development servers that are running.</summary>
public sealed class DevViewModel : Observable
{
    private readonly HashSet<DevServer> _refused = [];
    private string _summary = "Claude";
    private IReadOnlyList<DevSession> _sessions = [];
    private IReadOnlyList<DevServerRow> _servers = [];

    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    public IReadOnlyList<DevSession> Sessions { get => _sessions; private set => SetList(ref _sessions, value); }
    public IReadOnlyList<DevServerRow> Servers { get => _servers; private set => SetList(ref _servers, value); }

    public void Show(UsageTotals usage, IReadOnlyList<ClaudeSession> sessions, IReadOnlyList<DevServer> servers)
    {
        string?[] parts =
        [
            "Claude",
            usage.CostToday is { } cost ? $"about {Format.Dollars(cost)} today" : null,
            usage.FiveHour is { } used ? $"{Format.WholePercent(used)} of your 5-hour limit" : null,
        ];
        Summary = string.Join(", ", parts.OfType<string>());
        Sessions = [.. sessions.Select(session => Describe(session, usage.Sessions.GetValueOrDefault(session.Id)))];

        _refused.IntersectWith(servers);
        Servers = [.. servers.Select(s => new DevServerRow(s, _refused.Contains(s) ? "Couldn't stop it" : $"localhost:{s.Port}"))];
    }

    public void Refuse(DevServer server) => _refused.Add(server);

    private static DevSession Describe(ClaudeSession session, SessionUsage? usage)
    {
        var context = usage?.Context is { } percent ? $"Context {Format.WholePercent(percent)} full" : $"Context {Format.Missing}";
        var cost = usage is null ? $"cost {Format.Missing}" : Format.Dollars(usage.Cost);
        return new DevSession(session.Id, session.Name, $"{context}, {cost}", usage?.Context ?? 0);
    }
}
