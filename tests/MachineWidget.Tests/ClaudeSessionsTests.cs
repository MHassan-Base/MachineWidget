using System.IO;
using MachineWidget.Core;
using MachineWidget.Platform;

namespace MachineWidget.Tests;

public sealed class ClaudeSessionsTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly HashSet<int> _running = [42];
    private readonly ClaudeSessions _sessions;

    public ClaudeSessionsTests() =>
        _sessions = new ClaudeSessions(_folder.Path, (pid, started) => _running.Contains(pid) && started == 777);

    public void Dispose() => _folder.Dispose();

    private void Write(string status, int pid = 42, string kind = "interactive", long at = 1798104900965) => File.WriteAllText(_folder.File($"{pid}.json"), $$"""
        { "pid": {{pid}}, "sessionId": "s{{pid}}", "cwd": "C:\\work\\portal", "procStart": "777", "kind": "{{kind}}",
          "name": "Fix the table", "status": "{{status}}", "statusUpdatedAt": {{at}}, "somethingNew": [1] }
        """);

    private SessionState State() => Assert.Single(_sessions.Read()).State;

    [Theory]
    [InlineData("busy", SessionState.Working)]
    [InlineData("waiting", SessionState.Asking)]
    [InlineData("idle", SessionState.Idle)]
    [InlineData("invented-later", SessionState.Idle)]
    public void Reads_the_state(string status, SessionState expected)
    {
        Write(status);
        Assert.Equal(new ClaudeSession("s42", 42, "portal", expected, DateTimeOffset.FromUnixTimeMilliseconds(1798104900965), "Fix the table"),
            Assert.Single(_sessions.Read()));
    }

    [Fact]
    public void Work_that_stops_is_finished_until_it_is_seen()
    {
        Write("busy");
        State();
        Write("idle");
        Assert.Equal(SessionState.Finished, State());
        Assert.Equal(SessionState.Finished, State());

        _sessions.MarkSeen("s42");
        Assert.Equal(SessionState.Idle, State());
    }

    [Fact]
    public void A_new_prompt_starts_over()
    {
        foreach (var status in new[] { "busy", "idle", "busy" })
        {
            Write(status);
            State();
        }

        Assert.Equal(SessionState.Working, State());
        Write("idle");
        Assert.Equal(SessionState.Finished, State());
    }

    [Fact]
    public void A_half_written_file_keeps_the_last_state()
    {
        Write("waiting");
        State();
        File.WriteAllText(_folder.File("42.json"), "{ \"pid\": 42, \"sess");
        Assert.Equal(SessionState.Asking, State());
    }

    [Fact]
    public void Sessions_whose_process_is_gone_are_dropped()
    {
        Write("busy");
        State();
        _running.Clear();
        Assert.Empty(_sessions.Read());
    }

    [Fact]
    public void Background_sessions_and_other_files_are_ignored()
    {
        Write("busy", kind: "background");
        File.WriteAllText(_folder.File("42.abc.key"), "secret");
        File.WriteAllText(_folder.File("odd.json"), "[]");
        Assert.Empty(_sessions.Read());
    }

    [Fact]
    public void Pc_without_Claude_has_no_sessions() =>
        Assert.Empty(new ClaudeSessions(_folder.File("missing"), (_, _) => true).Read());

    [Fact]
    public void An_impossible_time_is_treated_like_a_damaged_file()
    {
        Write("busy", at: long.MaxValue);
        Assert.Empty(_sessions.Read());
    }

    [Fact]
    public void An_unfamiliar_status_after_work_is_not_finished()
    {
        Write("busy");
        State();
        Write("compacting");
        Assert.Equal(SessionState.Idle, State());
    }

    [Fact]
    public void A_damaged_file_of_a_closed_session_is_dropped()
    {
        Write("waiting");
        State();
        File.WriteAllText(_folder.File("42.json"), "{");
        _running.Clear();
        Assert.Empty(_sessions.Read());
    }
}
