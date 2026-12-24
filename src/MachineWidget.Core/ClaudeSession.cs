namespace MachineWidget.Core;

public enum SessionState { Idle, Working, Asking, Finished }

public sealed record ClaudeSession(string Id, int Pid, string Name, SessionState State, DateTimeOffset Since);
