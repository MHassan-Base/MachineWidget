using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;
using MachineWidget.Core;

namespace MachineWidget.App;

public enum WidgetMode { Card, More, Pill }

public enum WidgetTab { History, Health, Dev, Settings }

/// <summary>A key combination that works from any app.</summary>
public sealed record Shortcut(ModifierKeys Modifiers, Key Key)
{
    public override string ToString()
    {
        var name = Key.ToString();
        var isDigit = Key is >= Key.D0 and <= Key.D9;
        string?[] parts =
        [
            Modifiers.HasFlag(ModifierKeys.Control) ? "Ctrl" : null,
            Modifiers.HasFlag(ModifierKeys.Alt) ? "Alt" : null,
            Modifiers.HasFlag(ModifierKeys.Shift) ? "Shift" : null,
            isDigit ? name[1..] : name,
        ];
        return string.Join(" + ", parts.OfType<string>());
    }
}

/// <summary>In physical pixels.</summary>
public sealed record ScreenPosition(double X, double Y);

/// <summary>What the widget remembers between runs.</summary>
public sealed record Settings
{
    public WidgetMode Mode { get; init; } = WidgetMode.Card;
    public WidgetTab Tab { get; init; } = WidgetTab.History;
    public Metric Metric { get; init; } = Metric.Memory;
    public bool Sound { get; init; } = true;
    public AlertLevel Level { get; init; } = AlertLevel.Normal;
    public Shortcut Key { get; init; } = new(ModifierKeys.Control | ModifierKeys.Alt, System.Windows.Input.Key.M);
    public ScreenPosition? Position { get; init; }
}

public sealed class SettingsStore(string folder)
{
    private readonly string _file = Path.Combine(folder, "settings.json");

    /// <summary>A missing or damaged file gives the defaults.</summary>
    public Settings Load()
    {
        try
        {
            using var file = File.OpenRead(_file);
            return JsonSerializer.Deserialize(file, SettingsJson.Default.Settings) ?? new Settings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings();
        }
    }

    /// <summary>Writes beside the file and swaps, so a crash never leaves half a file.</summary>
    public void Save(Settings settings)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var draft = _file + ".new";
            File.WriteAllBytes(draft, JsonSerializer.SerializeToUtf8Bytes(settings, SettingsJson.Default.Settings));
            File.Move(draft, _file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A full or locked disk costs a preference, not the widget. The next change saves everything again.
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(Settings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
