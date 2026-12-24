using System.IO;
using MachineWidget.Platform;

namespace MachineWidget.Tests;

public sealed class ClaudeUsageTests : IDisposable
{
    private const string First = "11111111-1111-1111-1111-111111111111", Second = "22222222-2222-2222-2222-222222222222";
    private static readonly DateTimeOffset Now = DateTimeOffset.Now;

    private readonly TempFolder _folder = new();
    private readonly ClaudeUsage _usage;

    public ClaudeUsageTests() => _usage = new ClaudeUsage(_folder.Path);

    public void Dispose() => _folder.Dispose();

    private static string StatusLine(string id, string cost = "1.84", string context = "62.4", string limits = "") =>
        $$"""{ "session_id": "{{id}}", "cost": { "total_cost_usd": {{cost}} }, "context_window": { "used_percentage": {{context}} }{{limits}} }""";

    private static string FiveHour(double used, DateTimeOffset resets) =>
        $$""", "rate_limits": { "five_hour": { "used_percentage": {{used}}, "resets_at": {{resets.ToUnixTimeSeconds()}} } }""";

    [Fact]
    public void Keeps_the_numbers_and_prints_a_short_line()
    {
        Assert.Equal("Context 62%, $1.84, 38% of 5-hour limit",
            _usage.Record(StatusLine(First, limits: FiveHour(38, Now.AddHours(2)))));
        var totals = _usage.Read(Now);
        Assert.Equal((1.84, 38), (totals.CostToday, totals.FiveHour));
        Assert.Equal(new SessionUsage(1.84, 62.4), totals.Sessions[First]);
    }

    [Fact]
    public void Missing_numbers_stay_missing()
    {
        Assert.Equal("$0.00", _usage.Record($$"""{ "session_id": "{{First}}", "context_window": { "used_percentage": null } }"""));
        var totals = _usage.Read(Now);
        Assert.Null(totals.FiveHour);
        Assert.Equal(new SessionUsage(0, null), totals.Sessions[First]);
    }

    [Fact]
    public void Adds_up_today_and_trusts_the_newest_limit()
    {
        _usage.Record(StatusLine(First, limits: FiveHour(20, Now.AddHours(2))));
        File.SetLastWriteTime(_folder.File(First + ".json"), Now.LocalDateTime.AddSeconds(-30));
        _usage.Record(StatusLine(Second, "2.5", limits: FiveHour(38, Now.AddHours(2))));
        var totals = _usage.Read(Now);
        Assert.Equal((4.34, 38), (Math.Round(totals.CostToday!.Value, 2), totals.FiveHour));
    }

    [Fact]
    public void A_limit_that_has_reset_is_no_longer_known()
    {
        _usage.Record(StatusLine(First, limits: FiveHour(90, Now.AddMinutes(-1))));
        Assert.Null(_usage.Read(Now).FiveHour);
    }

    [Fact]
    public void Yesterday_is_cleared_away()
    {
        _usage.Record(StatusLine(First));
        File.SetLastWriteTime(_folder.File(First + ".json"), Now.LocalDateTime.AddDays(-1));
        Assert.Null(_usage.Read(Now).CostToday);
        Assert.Empty(Directory.GetFiles(_folder.Path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{ \"session_id\": \"..\\\\..\\\\settings\" }")]
    public void Unusable_input_is_ignored(string input)
    {
        Assert.Equal("", _usage.Record(input));
        Assert.Empty(Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void A_damaged_file_does_not_hide_the_others()
    {
        _usage.Record(StatusLine(First));
        File.WriteAllText(_folder.File(Second + ".json"), "{ \"Cost\":");
        Assert.Equal(1.84, _usage.Read(Now).CostToday);
    }

    [Fact]
    public void Nothing_recorded_yet_is_unknown() =>
        Assert.Equal((null, null), (new ClaudeUsage(_folder.File("missing")).Read(Now).CostToday, _usage.Read(Now).FiveHour));

    [Fact]
    public void Still_prints_the_line_when_the_file_is_busy()
    {
        _usage.Record(StatusLine(First));
        using (File.Open(_folder.File(First + ".json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.Equal("Context 70%, $2.00", _usage.Record(StatusLine(First, "2", "70")));
        Assert.Single(Directory.GetFiles(_folder.Path));
    }
}
