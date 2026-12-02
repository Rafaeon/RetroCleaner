using RetroCleaner.Core.Startup;
using RetroCleaner.Core.Startup.Collectors;

namespace RetroCleaner.Core.Tests.Startup;

public class StartupTaskCollectorTests
{
    [Fact]
    public void Parse_ReadsFieldsAndJoinsArguments()
    {
        var csv =
            "\"TaskName\",\"TaskPath\",\"Execute\",\"Arguments\"\n" +
            "\"Updater\",\"\\Custom\\\",\"C:\\Apps\\upd.exe\",\"--silent\"\n" +
            "\"Windowless\",\"\\Custom\\\",\"\"\"C:\\Apps\\win.exe\"\"\",\"\"\n" +
            "\"Windows\",\"\\Microsoft\\Windows\\Foo\\\",\"C:\\Windows\\System32\\x.exe\",\"\"";

        var entries = StartupTaskCollector.Parse(csv);

        Assert.Equal(2, entries.Count);
        Assert.Equal("Updater", entries[0].Name);
        Assert.Equal("C:\\Apps\\upd.exe --silent", entries[0].Command);
        Assert.Equal(@"\Custom\Updater", entries[0].Origin);
        Assert.Equal(StartupSource.ScheduledTask, entries[0].Source);
        Assert.Equal(@"""C:\Apps\win.exe""", entries[1].Command);
    }

    [Fact]
    public void Parse_EmptyOrHeaderOnly_ReturnsEmpty()
    {
        Assert.Empty(StartupTaskCollector.Parse(null));
        Assert.Empty(StartupTaskCollector.Parse(""));
        Assert.Empty(StartupTaskCollector.Parse(
            "\"TaskName\",\"TaskPath\",\"Execute\",\"Arguments\""));
    }

    [Fact]
    public void Collect_UsesInjectedRunner()
    {
        var csv =
            "\"TaskName\",\"TaskPath\",\"Execute\",\"Arguments\"\n" +
            "\"Startup\",\"\\Custom\\\",\"C:\\Apps\\app.exe\",\"\"\n";

        var (entries, errors) = StartupTaskCollector.Collect(() => csv);

        Assert.Single(entries);
        Assert.Empty(errors);
    }

    [Fact]
    public void Collect_EmptyOutput_ReportsError()
    {
        var (entries, errors) = StartupTaskCollector.Collect(() => "");

        Assert.Empty(entries);
        Assert.Contains("não foi possível enumerar tarefas de logon", errors);
    }
}
