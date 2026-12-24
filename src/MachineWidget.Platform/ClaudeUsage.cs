using System.Text.Json;
using System.Text.Json.Serialization;
using MachineWidget.Core;

namespace MachineWidget.Platform;

/// <param name="Context">Percent of the context window in use.</param>
public sealed record SessionUsage(double Cost, double? Context);

/// <param name="FiveHour">Percent of the five-hour limit in use.</param>
public sealed record UsageTotals(double? CostToday, double? FiveHour, IReadOnlyDictionary<string, SessionUsage> Sessions);

/// <summary>Keeps what Claude Code tells its status line, one small file per session.</summary>
public sealed class ClaudeUsage(string folder)
{
    /// <summary>Stores the numbers from one status-line call and returns the line to show.</summary>
    public string Record(string input)
    {
        StatusLineInput? status;
        try
        {
            status = JsonSerializer.Deserialize(input, ClaudeUsageJson.Default.StatusLineInput);
        }
        catch (JsonException)
        {
            return "";
        }

        // The id becomes a file name, so nothing but a plain id may pass.
        if (!Guid.TryParseExact(status?.SessionId, "D", out var id)) return "";

        var fiveHour = status!.RateLimits?.FiveHour;
        var usage = new UsageFile(status.Cost?.TotalCostUsd ?? 0, status.ContextWindow?.UsedPercentage, fiveHour?.UsedPercentage, fiveHour?.ResetsAt);
        Directory.CreateDirectory(folder);
        var draft = Path.Combine(folder, $"{Guid.NewGuid()}.new");
        File.WriteAllBytes(draft, JsonSerializer.SerializeToUtf8Bytes(usage, ClaudeUsageJson.Default.UsageFile));
        File.Move(draft, Path.Combine(folder, $"{id}.json"), overwrite: true);

        string?[] parts =
        [
            usage.Context is { } context ? $"Context {Format.WholePercent(context)}" : null,
            Format.Dollars(usage.Cost),
            usage.FiveHour is { } used ? $"{Format.WholePercent(used)} of 5-hour limit" : null,
        ];
        return string.Join(", ", parts.OfType<string>());
    }

    public UsageTotals Read(DateTimeOffset now)
    {
        var today = new List<(string Id, DateTime At, UsageFile Usage)>();
        foreach (var file in Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles("*.json") : [])
        {
            try
            {
                if (file.LastWriteTime.Date < now.LocalDateTime.Date) file.Delete();
                else if (JsonSerializer.Deserialize(File.ReadAllBytes(file.FullName), ClaudeUsageJson.Default.UsageFile) is { } usage)
                    today.Add((Path.GetFileNameWithoutExtension(file.Name), file.LastWriteTime, usage));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                // Being replaced right now; the next read gets it.
            }
        }

        var limit = today.Where(t => t.Usage.FiveHour is not null).OrderByDescending(t => t.At).FirstOrDefault().Usage;
        return new UsageTotals(
            today.Count == 0 ? null : today.Sum(t => t.Usage.Cost),
            limit?.ResetsAt > now.ToUnixTimeSeconds() ? limit.FiveHour : null,
            today.ToDictionary(t => t.Id, t => new SessionUsage(t.Usage.Cost, t.Usage.Context)));
    }
}

internal sealed record UsageFile(double Cost, double? Context, double? FiveHour, long? ResetsAt);

internal sealed record StatusLineInput(string? SessionId, CostInput? Cost, ContextInput? ContextWindow, LimitsInput? RateLimits);

internal sealed record CostInput(double? TotalCostUsd);

internal sealed record ContextInput(double? UsedPercentage);

internal sealed record LimitsInput(LimitInput? FiveHour);

internal sealed record LimitInput(double? UsedPercentage, long? ResetsAt);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(StatusLineInput))]
[JsonSerializable(typeof(UsageFile))]
internal sealed partial class ClaudeUsageJson : JsonSerializerContext;
