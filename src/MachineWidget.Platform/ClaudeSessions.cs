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
    private const long LatestTime = 253_402_300_799_999; // The end of the year 9999, where DateTimeOffset stops.

    private readonly Lock _lock = new();
    private Dictionary<string, Known> _known = [];

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "sessions");

    public IReadOnlyList<ClaudeSession> Read()
    {
        lock (_lock)
        {
            var current = new Dictionary<string, Known>();
            foreach (var file in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json") : [])
                if (ReadSession(file) is { } session) current[file] = session;
            _known = current;
            return [.. current.Values.Select(known => known.Session)];
        }
    }

    /// <summary>The person has looked at a finished session.</summary>
    public void MarkSeen(string sessionId)
    {
        lock (_lock)
            foreach (var (file, known) in _known.Where(k => k.Value.Session is { State: SessionState.Finished } s && s.Id == sessionId).ToList())
                _known[file] = known with { Session = known.Session with { State = SessionState.Idle } };
    }

    private Known? ReadSession(string path)
    {
        // Caught in the middle of a write, what was true a second ago still is, unless the session has closed since.
        var before = _known.GetValueOrDefault(path) is { } known && isRunning(known.Session.Pid, known.Started) ? known : null;
        SessionFile? file;
        try
        {
            using var stream = SafeFile.OpenRead(path);
            file = JsonSerializer.Deserialize(stream, ClaudeSessionJson.Default.SessionFile);
        }
        catch (Exception e) when (e is JsonException || SafeFile.IsUnavailable(e))
        {
            return before;
        }

        if (file?.StatusUpdatedAt is < 0 or > LatestTime) return before;

        if (file is not { Kind: "interactive", SessionId: { } id, Cwd: { } cwd }
            || !long.TryParse(file.ProcStart, CultureInfo.InvariantCulture, out var started) || !isRunning(file.Pid, started)) return null;

        var state = file.Status switch
        {
            "busy" => SessionState.Working,
            "waiting" => SessionState.Asking,
            "idle" when before is { Session.State: not SessionState.Idle } && before.Session.Id == id => SessionState.Finished,
            _ => SessionState.Idle,
        };
        return new Known(started, new ClaudeSession(id, file.Pid, Path.GetFileName(cwd.TrimEnd('\\', '/')), state,
            DateTimeOffset.FromUnixTimeMilliseconds(file.StatusUpdatedAt), file.Name ?? ""));
    }

    private sealed record Known(long Started, ClaudeSession Session);
}

internal sealed record SessionFile(
    int Pid, string? SessionId, string? Cwd, string? ProcStart, string? Kind, string? Name, string? Status, long StatusUpdatedAt);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SessionFile))]
internal sealed partial class ClaudeSessionJson : JsonSerializerContext;
