using MachineWidget.Core;
using MachineWidget.Platform;

namespace MachineWidget.App;

/// <summary>What the widget can ask this PC to do.</summary>
public interface IWidgetHost
{
    /// <param name="force">Also when the app still has a window open, which may lose unsaved work.</param>
    Task<EndResult> EndAppAsync(string appId, bool force);

    Task<EndResult> StopServerAsync(DevServer server);

    void OpenTerminal(string sessionId);
}

/// <summary>
/// The real PC. Reads run on a background thread, one at a time. It lives as long as the app and is never disposed,
/// because a read may still be running when the app closes.
/// </summary>
public sealed class WidgetHost : IWidgetHost
{
    /// <summary>Long enough for a pop-up to be seen before a finished session counts as read.</summary>
    private static readonly TimeSpan ReadingTime = TimeSpan.FromSeconds(10);

    private readonly Sampler _sampler;
    private readonly ClaudeSessions _sessions;
    private readonly ClaudeUsage _usage = new(DataFolder.ClaudeUsage);
    private readonly DevServers _servers = new(ProcessReader.PathOf, ProcessFolder.Of);
    private volatile IReadOnlyList<ClaudeSession> _latest = [];

    public WidgetHost()
    {
        _sampler = new Sampler(new MachineReader().Read, AppCatalog.ForThisMachine(), Environment.ProcessorCount);
        _sessions = new ClaudeSessions(ClaudeSessions.DefaultFolder, (pid, started) => _sampler.Find(pid)?.Started == started);
    }

    public (Sample Sample, IReadOnlyList<ClaudeSession> Sessions) Read()
    {
        var sample = _sampler.Next();
        _latest = _sessions.Read();
        foreach (var session in _latest)
            if (session.State == SessionState.Finished && sample.At - session.Since > ReadingTime
                && TerminalFocus.IsInFront(session.Pid, _sampler.Find)) _sessions.MarkSeen(session.Id);
        return (sample, _latest);
    }

    public (UsageTotals Usage, IReadOnlyList<DevServer> Servers) ReadDev() => (_usage.Read(DateTimeOffset.Now), _servers.Read());

    public Task<EndResult> EndAppAsync(string appId, bool force) => AppEnder.EndAsync(_sampler.ProcessesOf(appId), force);

    public Task<EndResult> StopServerAsync(DevServer server) => Task.Run(() =>
    {
        // Look again: since the list was drawn the server may have stopped and its id gone to something else.
        var process = _servers.Read().Contains(server) ? _sampler.Find(server.Pid) : null;
        return AppEnder.EndAsync(process is { } found ? [found] : [], force: false);
    });

    public void OpenTerminal(string sessionId)
    {
        if (_latest.FirstOrDefault(s => s.Id == sessionId) is not { } session) return;
        // Finding the tab talks to the terminal, which may take a moment to answer.
        Task.Run(() =>
        {
            if (TerminalFocus.Open(session.Pid, session.Title, _sampler.Find)) _sessions.MarkSeen(sessionId);
        });
    }
}
