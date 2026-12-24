namespace MachineWidget.Core;

public enum Tone { Calm, Done, Warn, Bad }

public enum AlertLevel { Urgent, Normal, Early }

public enum ActionKind { EndApp, OpenTerminal }

public sealed record AlertAction(string Label, ActionKind Kind, string Target);

/// <param name="Key">The same for as long as it is the same alert. Every Claude question is a new one.</param>
public sealed record Alert(string Kind, string Key, Tone Tone, string Title, string Text, AlertAction? Action);

/// <summary>Everything that wants attention, most urgent first.</summary>
public static class Alerts
{
    private readonly record struct Limits(double Memory, double Cpu, double HeatOffset, double Battery);

    private static Limits For(AlertLevel level) => level switch
    {
        AlertLevel.Urgent => new(95, 99, 2, 10),
        AlertLevel.Normal => new(85, 80, 0, 20),
        AlertLevel.Early => new(75, 60, -10, 30),
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };

    public static IReadOnlyList<Alert> Evaluate(Sample sample, IReadOnlyList<ClaudeSession> sessions, AlertLevel level)
    {
        var limits = For(level);
        IEnumerable<Alert?> candidates =
        [
            .. Claude(sessions, SessionState.Asking, "ask", Tone.Warn, "Claude needs your OK"),
            Hot(sample, limits),
            LowBattery(sample, limits),
            FullMemory(sample, limits),
            .. Claude(sessions, SessionState.Finished, "done", Tone.Done, "Claude is finished"),
            BusyCpu(sample, limits),
        ];
        return [.. candidates.OfType<Alert>()];
    }

    private static IEnumerable<Alert> Claude(IReadOnlyList<ClaudeSession> sessions, SessionState state, string kind, Tone tone, string title) =>
        sessions.Where(session => session.State == state).Select(session => new Alert(
            kind, $"{kind} {session.Id} {session.Since.ToUnixTimeMilliseconds()}", tone, title, session.Name,
            new AlertAction("Open terminal", ActionKind.OpenTerminal, session.Id)));

    private static Alert? Hot(Sample sample, Limits limits) =>
        sample.Heat is { Gpu: { } degrees, GpuLimit: { } limit } && degrees >= limit + limits.HeatOffset
            ? new Alert("heat", "heat", Tone.Bad, "Too hot",
                degrees >= limit
                    ? $"GPU is {Format.Degrees(degrees)} and slowing down"
                    : $"GPU is {Format.Degrees(degrees)}, it slows down at {Format.Degrees(limit)}",
                End(Top(sample, a => a.Gpu)))
            : null;

    private static Alert? LowBattery(Sample sample, Limits limits)
    {
        if (sample.Battery is not { PluggedIn: false } battery || battery.Charge > limits.Battery) return null;
        var title = battery.Left is { } left ? $"Plug in, {Format.Duration(left)} left" : "Plug in";
        var drain = sample.Apps.Where(a => a.CanEnd).MaxBy(a => a.Cpu * 0.3 + a.Gpu * 0.35);
        return new Alert("batt", "batt", Tone.Bad, title,
            drain is null ? $"Battery {Format.WholePercent(battery.Charge)}" : $"{drain.Name} is likely draining it", null);
    }

    private static Alert? FullMemory(Sample sample, Limits limits)
    {
        if (sample.MemoryPercent < limits.Memory) return null;
        var app = Top(sample, a => a.MemoryGb);
        return new Alert("mem", "mem", Tone.Bad, "Memory is full",
            app is null ? $"{Format.WholePercent(sample.MemoryPercent)} used" : $"{app.Name} has {Format.Gigabytes(app.MemoryGb)}", End(app));
    }

    private static Alert? BusyCpu(Sample sample, Limits limits)
    {
        if (sample.Cpu < limits.Cpu) return null;
        var app = Top(sample, a => a.Cpu);
        return new Alert("cpu", "cpu", Tone.Warn, app is null ? "CPU is busy" : $"{app.Name} is busy",
            $"Using {Format.Percent(app?.Cpu ?? sample.Cpu)} of the CPU", End(app));
    }

    private static AppUse? Top(Sample sample, Func<AppUse, double> use) => sample.Apps.MaxBy(use);

    private static AlertAction? End(AppUse? app) =>
        app is { CanEnd: true } ? new AlertAction($"End {app.Name}", ActionKind.EndApp, app.Id) : null;
}
