using System.Globalization;

namespace MachineWidget.Core;

public static class Format
{
    public const string Missing = "–";

    public static string Percent(double value) => Number(value, value < 10 ? "0.0" : "0") + "%";

    /// <summary>For totals, where a decimal would only flicker.</summary>
    public static string WholePercent(double value) => Number(value, "0") + "%";

    public static string Gigabytes(double value) =>
        value < 1 ? Number(Math.Round(value * 100) * 10, "0") + " MB" : Number(value, "0.0") + " GB";

    public static string DiskRate(double value) => Number(value, "0.0") + " MB/s";

    public static string WholeDiskRate(double value) => Number(value, "0") + " MB/s";

    public static string Watts(double? value) => value is { } watts ? Number(watts, "0") + " W" : Missing;

    public static string Dollars(double value) => "$" + Number(value, "0.00");

    public static string Degrees(double? value) => value is { } degrees ? Number(degrees, "0") + "°" : Missing;

    public static string Duration(TimeSpan value)
    {
        var minutes = (int)Math.Round(value.TotalMinutes);
        return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";
    }

    private static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
}
