using System.Globalization;

namespace MachineWidget.Core;

public enum HealthState { Good, Check, Bad }

public sealed record HealthRow(string Name, string Text, HealthState State);

/// <summary>Turns plain facts about the PC into one line each.</summary>
public static class HealthRules
{
    private const double WornBelow = 80, NearlyFullBelow = 10;
    private static readonly TimeSpan UpdatesAreOld = TimeSpan.FromDays(60);

    public static HealthRow Battery(double designed, double full)
    {
        var percent = Math.Min(100, full / designed * 100);
        var text = $"It holds {Format.WholePercent(percent)} of what it did when new.";
        return percent < WornBelow ? new("Battery", "Worn. " + text, HealthState.Check) : new("Battery", text, HealthState.Good);
    }

    public static HealthRow Temperature(Heat heat) => new("Temperature",
        $"GPU {Format.Degrees(heat.Gpu)}, system {Format.Degrees(heat.System)}",
        heat.Gpu >= heat.GpuLimit ? HealthState.Bad : HealthState.Good);

    public static HealthRow Storage(string kind, bool healthy, double freeGb, double totalGb)
    {
        if (!healthy) return new("Storage", $"{kind} reports a problem. Back up your files.", HealthState.Bad);
        return freeGb / totalGb * 100 < NearlyFullBelow
            ? new("Storage", $"Nearly full, {freeGb:0} GB free", HealthState.Check)
            : new("Storage", $"{kind} is healthy, {freeGb:0} GB free", HealthState.Good);
    }

    /// <param name="connection">What the PC is online through, or null when it is offline.</param>
    public static HealthRow Network(string? connection) => connection is null
        ? new("Network", "Offline", HealthState.Check)
        : new("Network", $"Online through {connection}", HealthState.Good);

    public static HealthRow Crashes(int blueScreens) => blueScreens == 0
        ? new("Crashes", "No blue screens in 30 days", HealthState.Good)
        : new("Crashes", $"{blueScreens} blue {(blueScreens == 1 ? "screen" : "screens")} in 30 days", HealthState.Check);

    public static HealthRow Protection(IReadOnlyList<(string Name, bool IsOn)> products)
    {
        if (!products.Any(p => p.IsOn)) return new("Protection", "Nothing is protecting this PC.", HealthState.Bad);
        var sentences = products.OrderByDescending(p => p.IsOn).Select(p => p.IsOn ? $"{p.Name} is on." : $"{p.Name} is installed but off.");
        return new("Protection", string.Join(" ", sentences), HealthState.Good);
    }

    public static HealthRow Updates(DateTime lastInstalled, bool restartWaiting, DateTime today)
    {
        var date = lastInstalled.ToString("d MMMM", CultureInfo.InvariantCulture);
        if (restartWaiting) return new("Updates", $"Installed {date}, waiting for a restart", HealthState.Check);
        return today - lastInstalled > UpdatesAreOld
            ? new("Updates", $"Nothing installed since {date}", HealthState.Check)
            : new("Updates", $"Installed {date}, no restart waiting", HealthState.Good);
    }
}
