using System.IO;

namespace MachineWidget.App;

/// <summary>Where the widget keeps its files, for this user only.</summary>
internal static class DataFolder
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MachineWidget");

    public static string ClaudeUsage { get; } = Path.Combine(Root, "claude");
}
