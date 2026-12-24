using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;
using MachineWidget.Core;
using MachineWidget.Platform;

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

/// <summary>Clockwise.</summary>
public enum ScreenCorner { TopLeft, TopRight, BottomRight, BottomLeft }

/// <summary>In physical pixels. With a corner, the widget keeps to that corner of the screen the point is on.</summary>
public sealed record ScreenPosition(double X, double Y, ScreenCorner? Corner = null);

/// <summary>What the widget remembers between runs.</summary>
/// <remarks>Settable, because the JSON reader only keeps the defaults of missing settings when it can set the others afterwards.</remarks>
public sealed record Settings
{
    public WidgetMode Mode { get; set; } = WidgetMode.Card;
    public WidgetTab Tab { get; set; } = WidgetTab.History;
    public Metric Metric { get; set; } = Metric.Memory;
    public bool Sound { get; set; } = true;
    public AlertLevel Level { get; set; } = AlertLevel.Normal;
    public Shortcut Key { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, System.Windows.Input.Key.M);
    public ScreenPosition? Position { get; set; }

    /// <summary>False when a file names a choice that does not exist.</summary>
    [JsonIgnore]
    public bool IsValid => Enum.IsDefined(Mode) && Enum.IsDefined(Tab) && Enum.IsDefined(Metric) && Enum.IsDefined(Level)
        && (Position?.Corner is not { } corner || Enum.IsDefined(corner));
}

public sealed class SettingsStore(string folder)
{
    private readonly string _file = Path.Combine(folder, "settings.json");

    /// <summary>A missing or damaged file gives the defaults.</summary>
    public Settings Load()
    {
        try
        {
            using var file = SafeFile.OpenRead(_file);
            return JsonSerializer.Deserialize(file, SettingsJson.Default.Settings) is { IsValid: true } saved ? saved : new Settings();
        }
        catch (Exception e) when (e is JsonException || SafeFile.IsUnavailable(e))
        {
            return new Settings();
        }
    }

    public void Save(Settings settings) =>
        SafeFile.Replace(_file, JsonSerializer.SerializeToUtf8Bytes(settings, SettingsJson.Default.Settings));
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(Settings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
