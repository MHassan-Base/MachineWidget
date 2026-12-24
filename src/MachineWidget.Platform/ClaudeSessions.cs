using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MachineWidget.Core;

namespace MachineWidget.Platform;

/// <summary>
/// Claude Code's running sessions, from the files it keeps in ~/.claude/sessions.
/// The format is not documented, so everything that knows it is in this class, and anything unfamiliar reads as idle.
/// </summary>
/// <param name="isRunning">Whether a process with this id and start time still exists.</param>
public sealed class ClaudeSessions(string folder, Func<int, long, bool> isRunning)
{
    private readonly Lock _lock = new();
    private Dictionary<string, ClaudeSession> _known = [];

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "sessions");

    public IReadOnlyList<ClaudeSession> Read()
    {
        lock (_lock)
        {
            var current = new Dictionary<string, ClaudeSession>();
            foreach (var file in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json") : [])
                if (ReadSession(file) is { } session) current[file] = session;
            _known = current;
            return [.. current.Values];
        }
    }

    /// <summary>The person has looked at a finished session.</summary>
    public void MarkSeen(string sessionId)
    {
        lock (_lock)
            foreach (var (file, session) in _known.Where(k => k.Value.Id == sessionId && k.Value.State == SessionState.Finished).ToList())
                _known[file] = session with { State = SessionState.Idle };
    }

    private ClaudeSession? ReadSession(string path)
    {
        var before = _known.GetValueOrDefault(path);
        SessionFile? file;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            file = JsonSerializer.Deserialize(stream, ClaudeSessionJson.Default.SessionFile);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Caught in the middle of a write: what was true a second ago still is.
            return before;
        }

        if (file is not { Kind: "interactive", SessionId: { } id, Cwd: { } cwd }
            || !long.TryParse(file.ProcStart, CultureInfo.InvariantCulture, out var started) || !isRunning(file.Pid, started)) return null;

        var state = file.Status switch
        {
            "busy" => SessionState.Working,
            "waiting" => SessionState.Asking,
            _ when before is { State: not SessionState.Idle } && before.Id == id => SessionState.Finished,
            _ => SessionState.Idle,
        };
        return new ClaudeSession(id, file.Pid, Path.GetFileName(cwd.TrimEnd('\\', '/')), state,
            DateTimeOffset.FromUnixTimeMilliseconds(file.StatusUpdatedAt), file.Name ?? "");
    }
}

internal sealed record SessionFile(
    int Pid, string? SessionId, string? Cwd, string? ProcStart, string? Kind, string? Name, string? Status, long StatusUpdatedAt);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SessionFile))]
internal sealed partial class ClaudeSessionJson : JsonSerializerContext;
