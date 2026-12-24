using System.Diagnostics;

namespace MachineWidget.Platform;

public sealed record AppIdentity(string Id, string Name, bool CanEnd);

/// <summary>Groups processes into the apps a person would recognise. Each process is looked up once.</summary>
public sealed class AppCatalog(Func<int, string?> pathOf, Func<string, string?> productOf, int ownPid, string windowsFolder)
{
    private static readonly AppIdentity Windows = new("windows", "Windows", CanEnd: false);

    private readonly string _windowsPrefix = windowsFolder.TrimEnd('\\') + "\\";
    private readonly Dictionary<int, (long Started, AppIdentity App)> _known = [];

    public static AppCatalog ForThisMachine() => new(
        ProcessReader.PathOf, ProductNameOf, Environment.ProcessId,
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

        var product = productOf(path)?.Trim();
        if (product?.StartsWith("Microsoft® Windows®", StringComparison.Ordinal) == true) return Windows;

        var name = string.IsNullOrEmpty(product) ? Path.GetFileNameWithoutExtension(path) : product;
        return new AppIdentity(name.ToLowerInvariant(), name, CanEnd: pid != ownPid);
    }

    private static string? ProductNameOf(string path)
    {
        try
        {
            return FileVersionInfo.GetVersionInfo(path).ProductName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
