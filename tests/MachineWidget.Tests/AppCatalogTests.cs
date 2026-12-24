using MachineWidget.Platform;

namespace MachineWidget.Tests;

public class AppCatalogTests
{
    private const int OwnPid = 7;

    private static AppIdentity Resolve(string? path, string? product = null, int pid = 100) =>
        new AppCatalog(_ => path, _ => product, OwnPid, @"C:\Windows").Resolve(pid, started: 1);

    [Theory]
    [InlineData(@"C:\Windows\System32\svchost.exe", null)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows Defender\MsMpEng.exe", "Microsoft® Windows® Operating System")]
    [InlineData("MemCompression", null)]
    [InlineData(null, null)]
    public void System_processes_are_Windows_and_cannot_be_ended(string? path, string? product) =>
        Assert.Equal(new AppIdentity("windows", "Windows", false), Resolve(path, product));

    [Fact]
    public void Folder_that_only_starts_like_Windows_is_not_Windows() =>
        Assert.Equal("Tool", Resolve(@"C:\WindowsTools\tool.exe", "Tool").Name);

    [Fact]
    public void Claude_command_line_is_Claude_Code() =>
        Assert.Equal(new AppIdentity("claude code", "Claude Code", true),
            Resolve(@"C:\Users\me\.local\bin\claude.exe", "Claude Code"));

    [Fact]
    public void Claude_desktop_app_keeps_its_own_name() =>
        Assert.Equal("Claude", Resolve(@"C:\Program Files\WindowsApps\Claude_1\app\claude.exe", "Claude").Name);

    [Fact]
    public void The_widget_cannot_end_itself() =>
        Assert.False(Resolve(@"C:\Apps\MachineWidget.exe", "Machine widget", OwnPid).CanEnd);

    [Fact]
    public void Other_apps_use_their_product_name() =>
        Assert.Equal(new AppIdentity("google chrome", "Google Chrome", true),
            Resolve(@"C:\Program Files\Google\Chrome\chrome.exe", "Google Chrome"));

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void An_app_without_a_product_name_uses_its_file_name(string? product) =>
        Assert.Equal("tool", Resolve(@"C:\Apps\tool.exe", product).Name);

    [Fact]
    public void A_reused_process_id_is_looked_up_again()
    {
        var path = @"C:\Apps\first.exe";
        var catalog = new AppCatalog(_ => path, _ => null, OwnPid, @"C:\Windows");
        Assert.Equal("first", catalog.Resolve(100, started: 1).Name);

        path = @"C:\Apps\second.exe";
        Assert.Equal("first", catalog.Resolve(100, started: 1).Name);
        Assert.Equal("second", catalog.Resolve(100, started: 2).Name);
    }
}
