using MachineWidget.Core;
using MachineWidget.Platform;

namespace MachineWidget.Tests;

public class HealthRulesTests
{
    private static readonly DateTime Today = new(2026, 12, 24);

    [Fact]
    public void Worn_battery() => Assert.Equal(
        new HealthRow("Battery", "Worn. It holds 66% of what it did when new.", HealthState.Check), HealthRules.Battery(52007, 34428));

    [Fact]
    public void Fresh_battery() => Assert.Equal(
        new HealthRow("Battery", "It holds 95% of what it did when new.", HealthState.Good), HealthRules.Battery(100, 95));

    [Theory]
    [InlineData(true, 527, "SSD is healthy, 527 GB free", HealthState.Good)]
    [InlineData(true, 40, "Nearly full, 40 GB free", HealthState.Check)]
    [InlineData(false, 527, "SSD reports a problem. Back up your files.", HealthState.Bad)]
    public void Storage(bool healthy, double free, string text, HealthState state) =>
        Assert.Equal(new HealthRow("Storage", text, state), HealthRules.Storage("SSD", healthy, free, 953));

    [Theory]
    [InlineData(0, "No blue screens in 30 days", HealthState.Good)]
    [InlineData(1, "1 blue screen in 30 days", HealthState.Check)]
    [InlineData(3, "3 blue screens in 30 days", HealthState.Check)]
    public void Crashes(int count, string text, HealthState state) =>
        Assert.Equal(new HealthRow("Crashes", text, state), HealthRules.Crashes(count));

    [Fact]
    public void Protection_names_what_is_on_and_off() => Assert.Equal(
        new HealthRow("Protection", "Windows Defender is on. Norton 360 is installed but off.", HealthState.Good),
        HealthRules.Protection([("Norton 360", false), ("Windows Defender", true)]));

    [Fact]
    public void No_protection_is_bad() => Assert.Equal(
        new HealthRow("Protection", "Nothing is protecting this PC.", HealthState.Bad), HealthRules.Protection([("Norton 360", false)]));

    [Fact]
    public void Updates()
    {
        Assert.Equal(new HealthRow("Updates", "Installed 11 December, no restart waiting", HealthState.Good),
            HealthRules.Updates(new DateTime(2026, 12, 11), restartWaiting: false, Today));
        Assert.Equal(new HealthRow("Updates", "Installed 11 December, waiting for a restart", HealthState.Check),
            HealthRules.Updates(new DateTime(2026, 12, 11), restartWaiting: true, Today));
        Assert.Equal(new HealthRow("Updates", "Nothing installed since 1 September", HealthState.Check),
            HealthRules.Updates(new DateTime(2026, 9, 1), restartWaiting: false, Today));
    }

    [Theory]
    [InlineData("Wi-Fi", "Online through Wi-Fi", HealthState.Good)]
    [InlineData(null, "Offline", HealthState.Check)]
    public void Network(string? connection, string text, HealthState state) =>
        Assert.Equal(new HealthRow("Network", text, state), HealthRules.Network(connection));

    [Fact]
    public async Task One_failing_source_leaves_the_others_intact()
    {
        var reader = new HealthReader(
        [
            new("Storage", () => throw new InvalidOperationException("no access")),
            new("Battery", () => null),
            new("Crashes", () => HealthRules.Crashes(0)),
        ]);
        Assert.Equal(
            [new HealthRow("Storage", "Couldn't check", HealthState.Check), HealthRules.Crashes(0)],
            await reader.ReadAsync());
    }

    [Fact]
    public async Task This_machine_answers_every_question()
    {
        var rows = await HealthReader.ForThisMachine().ReadAsync();
        foreach (var row in rows) TestContext.Current.TestOutputHelper!.WriteLine($"{row}");
        Assert.DoesNotContain(rows, r => r.Text == "Couldn't check");
        Assert.True(rows.Count >= 5);
    }
}
