using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MachineWidget.Platform;

/// <summary>The temperature at which the NVIDIA chip slows itself down.</summary>
public static partial class SlowdownPoint
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public static async Task<double?> ReadAsync()
    {
        var tool = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
        if (!File.Exists(tool)) return null;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(tool, "-q -d TEMPERATURE")
            {
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            })!;
            using var timeout = new CancellationTokenSource(Patience);
            try
            {
                return Parse(await process.StandardOutput.ReadToEndAsync(timeout.Token));
            }
            catch (OperationCanceledException)
            {
                process.Kill();
                return null;
            }
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }

    public static double? Parse(string output)
    {
        if (Value(output, "GPU Slowdown Temp") is { } degrees) return degrees;

        // Newer drivers only give distances to the chip's own limit.
        return Value(output, "GPU Current Temp") + Value(output, "GPU T.Limit Temp") - Value(output, "GPU Slowdown T.Limit Temp");
    }

    private static double? Value(string output, string label)
    {
        foreach (Match line in Line().Matches(output))
            if (line.Groups["label"].Value == label)
                return double.Parse(line.Groups["value"].ValueSpan, CultureInfo.InvariantCulture);
        return null;
    }

    [GeneratedRegex(@"^\s*(?<label>\S.*?)\s*:\s*(?<value>-?\d+) C\s*$", RegexOptions.Multiline)]
    private static partial Regex Line();
}
