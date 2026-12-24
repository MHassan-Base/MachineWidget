using System.Diagnostics;

namespace MachineWidget.Platform;

/// <summary>What a program's file says about itself.</summary>
public readonly record struct ProgramLabel(string? Product, string? Description);

public sealed record AppIdentity(string Id, string Name, bool CanEnd);

/// <summary>
/// Groups processes into the apps a person would recognise. Each process is looked up once.
/// Programs that only share a product, such as Word and Excel, stay apart: ending one must never end the other.
/// </summary>
public sealed class AppCatalog(Func<int, string?> pathOf, Func<string, ProgramLabel> labelOf, int ownPid, string windowsFolder)
{
    private static readonly AppIdentity Windows = new("windows", "Windows", CanEnd: false);

    private readonly string _windowsPrefix = windowsFolder.TrimEnd('\\') + "\\";
    private readonly Dictionary<int, (long Started, AppIdentity App)> _known = [];

    public static AppCatalog ForThisMachine() => new(
        ProcessReader.PathOf, LabelOf, Environment.ProcessId,
        Environment.GetFolderPath(Environment.SpecialFolder.Windows));

    public AppIdentity Resolve(int pid, long started)
    {
        if (_known.TryGetValue(pid, out var known) && known.Started == started) return known.App;
        var app = Identify(pid);
        _known[pid] = (started, app);
        return app;
    }

    public void Forget(int pid) => _known.Remove(pid);

    private AppIdentity Identify(int pid)
    {
        // Kernel processes such as memory compression have a bare name or nothing where an app has a path.
        if (pathOf(pid) is not { } path || !path.Contains('\\')
            || path.StartsWith(_windowsPrefix, StringComparison.OrdinalIgnoreCase)) return Windows;

        var (product, description) = labelOf(path);
        if (product?.StartsWith("Microsoft® Windows®", StringComparison.Ordinal) == true) return Windows;

        var program = Path.GetFileNameWithoutExtension(path);
        var name = new[] { description, product }.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text))?.Trim() ?? program;
        return new AppIdentity($"{name}|{program}".ToLowerInvariant(), name, CanEnd: pid != ownPid);
    }

    private static ProgramLabel LabelOf(string path)
    {
        try
        {
            var file = FileVersionInfo.GetVersionInfo(path);
            return new ProgramLabel(file.ProductName, file.FileDescription);
        }
        catch (Exception e) when (SafeFile.IsUnavailable(e))
        {
            return default;
        }
    }
}
