using System.Windows;
using Microsoft.Win32;

namespace MachineWidget.App;

/// <summary>Light and dark colours, following Windows.</summary>
public static class Theme
{
    private const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool AppsAreDark => IsDark("AppsUseLightTheme");

    public static bool TaskbarIsDark => IsDark("SystemUsesLightTheme");

    public static void Apply(ResourceDictionary resources, bool dark)
    {
        resources.MergedDictionaries.Clear();
        resources.MergedDictionaries.Add(Load(dark ? "Dark" : "Light"));
        resources.MergedDictionaries.Add(Load("Controls"));
    }

    private static bool IsDark(string value) => Registry.GetValue(Personalize, value, 1) is 0;

    private static ResourceDictionary Load(string name) =>
        new() { Source = new Uri($"/MachineWidget;component/Themes/{name}.xaml", UriKind.Relative) };
}
