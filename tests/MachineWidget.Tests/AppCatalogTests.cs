using MachineWidget.Platform;

namespace MachineWidget.Tests;

public class AppCatalogTests
{
    private const int OwnPid = 7;

    private static AppIdentity Resolve(string? path, string? product = null, string? description = null, int pid = 100) =>
        new AppCatalog(_ => path, _ => new ProgramLabel(product, description), OwnPid, @"C:\Windows").Resolve(pid, started: 1);

    [Theory]
    [InlineData(@"C:\Windows\System32\svchost.exe", null)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows Defender\MsMpEng.exe", "Microsoft® Windows® Operating System")]
    [InlineData("MemCompression", null)]
    [InlineData(null, null)]
    public void System_processes_are_Windows_and_cannot_be_ended(string? path, string? product) =>
        Assert.Equal(new AppIdentity("windows", "Windows", false), Resolve(path, product));

    [Fact]
    public void Folder_that_only_starts_like_Windows_is_not_Windows() =>
        Assert.Equal("Tool", Resolve(@"C:\WindowsTools\tool.exe", description: "Tool").Name);

    [Fact]
    public void Programs_of_one_suite_are_separate_apps()
    {
        var word = Resolve(@"C:\Office\WINWORD.EXE", "Microsoft Office", "Microsoft Word");
        var excel = Resolve(@"C:\Office\EXCEL.EXE", "Microsoft Office", "Microsoft Excel");
        Assert.Equal(("Microsoft Word", "Microsoft Excel"), (word.Name, excel.Name));
        Assert.NotEqual(word.Id, excel.Id);
    }

    [Fact]
    public void Different_programs_with_the_same_description_are_separate_apps() => Assert.NotEqual(
        Resolve(@"C:\One\one.exe", description: "Electron").Id, Resolve(@"C:\Two\two.exe", description: "Electron").Id);

    [Fact]
    public void The_widget_cannot_end_itself() =>
        Assert.False(Resolve(@"C:\Apps\MachineWidget.exe", description: "Machine widget", pid: OwnPid).CanEnd);

    [Theory]
    [InlineData("Suite", "Editor", "Editor")]
    [InlineData("Suite", "  ", "Suite")]
    [InlineData(null, null, "tool")]
    public void An_app_is_called_by_the_best_name_it_has(string? product, string? description, string expected) =>
        Assert.Equal(expected, Resolve(@"C:\Apps\tool.exe", product, description).Name);

    [Fact]
    public void A_reused_process_id_is_looked_up_again()
    {
        var path = @"C:\Apps\first.exe";
        var catalog = new AppCatalog(_ => path, _ => default, OwnPid, @"C:\Windows");
        Assert.Equal("first", catalog.Resolve(100, started: 1).Name);

        path = @"C:\Apps\second.exe";
        Assert.Equal("first", catalog.Resolve(100, started: 1).Name);
        Assert.Equal("second", catalog.Resolve(100, started: 2).Name);
    }
}
