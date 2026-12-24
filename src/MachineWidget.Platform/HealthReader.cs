using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Management;
using System.Net.NetworkInformation;
using System.Xml.Linq;
using MachineWidget.Core;
using Microsoft.Win32;

namespace MachineWidget.Platform;

/// <summary>One health question. A null answer means it does not apply to this PC.</summary>
public sealed record HealthSource(string Name, Func<HealthRow?> Read);

/// <summary>Asks every health question at once. These are slow, so call it only while someone is looking.</summary>
public sealed class HealthReader(IReadOnlyList<HealthSource> sources)
{
    private static readonly TimeSpan BatteryReportLife = TimeSpan.FromDays(1), BatteryReportPatience = TimeSpan.FromSeconds(20);

    public static HealthReader ForThisMachine()
    {
        var battery = new Cached<HealthRow?>(BatteryReportLife, Battery);
        return new HealthReader(
        [
            new("Battery", battery.Get), new("Storage", Storage), new("Network", () => HealthRules.Network(Connection())),
            new("Crashes", Crashes), new("Protection", Protection), new("Updates", Updates),
        ]);
    }

    public async Task<IReadOnlyList<HealthRow>> ReadAsync()
    {
        var rows = await Task.WhenAll(sources.Select(source => Task.Run(() => Ask(source))));
        return [.. rows.OfType<HealthRow>()];
    }

    private static HealthRow? Ask(HealthSource source)
    {
        try
        {
            return source.Read();
        }
        catch (Exception)
        {
            // Each source is a different part of Windows with its own errors, and none may take the others down.
            return new HealthRow(source.Name, "Couldn't check", HealthState.Check);
        }
    }

    /// <summary>Windows only gives the designed capacity to a normal user through its battery report.</summary>
    private static HealthRow? Battery()
    {
        var file = Path.Combine(Path.GetTempPath(), $"MachineWidget-{Guid.NewGuid()}.xml");
        try
        {
            var tool = Path.Combine(Environment.SystemDirectory, "powercfg.exe");
            using var report = Process.Start(new ProcessStartInfo(tool, ["/batteryreport", "/xml", "/output", file]) { CreateNoWindow = true })!;
            if (!report.WaitForExit(BatteryReportPatience))
            {
                report.Kill();
                throw new TimeoutException("The battery report took too long.");
            }

            var battery = XDocument.Load(file).Descendants().FirstOrDefault(e => e.Name.LocalName == "Battery");
            if (battery is null) return null;
            return HealthRules.Battery(Capacity(battery, "DesignCapacity"), Capacity(battery, "FullChargeCapacity"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static double Capacity(XElement battery, string name) =>
        double.Parse(battery.Elements().First(e => e.Name.LocalName == name).Value, CultureInfo.InvariantCulture);

    private static HealthRow Storage()
    {
        const ushort healthy = 0, hardDisk = 3;
        var disks = Query(@"root\Microsoft\Windows\Storage", "SELECT HealthStatus, MediaType FROM MSFT_PhysicalDisk",
            disk => (IsHealthy: (ushort)disk["HealthStatus"] == healthy, Kind: (ushort)disk["MediaType"] == hardDisk ? "Hard disk" : "SSD"));
        var worst = disks.OrderBy(disk => disk.IsHealthy).First();
        const double gb = 1 << 30;
        var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        return HealthRules.Storage(worst.Kind, worst.IsHealthy, drive.AvailableFreeSpace / gb, drive.TotalSize / gb);
    }

    private static string? Connection() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0)
        .Select(n => n.NetworkInterfaceType switch
        {
            NetworkInterfaceType.Wireless80211 => "Wi-Fi",
            NetworkInterfaceType.Ethernet => "Ethernet",
            _ => n.Name,
        })
        .FirstOrDefault();

    private static HealthRow Crashes()
    {
        const string blueScreensIn30Days =
            "*[System[Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and TimeCreated[timediff(@SystemTime) <= 2592000000]]]";
        using var events = new EventLogReader(new EventLogQuery("System", PathType.LogName, blueScreensIn30Days));
        var count = 0;
        while (events.ReadEvent() is { } crash)
        {
            crash.Dispose();
            count++;
        }

        return HealthRules.Crashes(count);
    }

    private static HealthRow Protection()
    {
        const uint isOn = 0x1000;
        return HealthRules.Protection(Query(@"root\SecurityCenter2", "SELECT displayName, productState FROM AntiVirusProduct",
            product => ((string)product["displayName"], ((uint)product["productState"] & isOn) != 0)));
    }

    private static HealthRow Updates()
    {
        var installed = Query(@"root\cimv2", "SELECT InstalledOn FROM Win32_QuickFixEngineering", fix => fix["InstalledOn"] as string)
            .Select(text => DateTime.TryParseExact(text, "M/d/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : default)
            .Max();
        if (installed == default) throw new InvalidOperationException("Windows lists no update dates.");

        using var restart = Registry.LocalMachine.OpenSubKey(
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");
        return HealthRules.Updates(installed, restart is not null, DateTime.Today);
    }

    private static List<T> Query<T>(string scope, string query, Func<ManagementBaseObject, T> read)
    {
        using var searcher = new ManagementObjectSearcher(scope, query);
        using var found = searcher.Get();
        var results = new List<T>();
        foreach (var item in found)
            using (item) results.Add(read(item));
        return results;
    }

    /// <summary>Keeps an expensive answer for a while. A failure is not kept.</summary>
    private sealed class Cached<T>(TimeSpan life, Func<T> read)
    {
        private readonly Lock _lock = new();
        private (T Value, DateTime At)? _kept;

        public T Get()
        {
            lock (_lock)
            {
                if (_kept is { } kept && DateTime.UtcNow - kept.At < life) return kept.Value;
                var value = read();
                _kept = (value, DateTime.UtcNow);
                return value;
            }
        }
    }
}
