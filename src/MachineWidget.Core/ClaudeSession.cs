namespace MachineWidget.Core;

public enum SessionState { Idle, Working, Asking, Finished }

/// <param name="Name">The project folder.</param>
/// <param name="Title">What Claude Code calls the conversation, which is also in its terminal tab.</param>
public sealed record ClaudeSession(string Id, int Pid, string Name, SessionState State, DateTimeOffset Since, string Title);
