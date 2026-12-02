using RetroCleaner.Core.Residuals;
using RetroCleaner.Core.Residuals.Collectors;

public class ScheduledTaskCollectorTests : IDisposable
{
    private readonly string _temp = Path.Combine(
        Path.GetTempPath(), "rc-tasks-" + Guid.NewGuid().ToString("N"));

    public ScheduledTaskCollectorTests() => Directory.CreateDirectory(_temp);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_temp, recursive: true);
        }
        catch
        {
            // melhor esforço
        }
    }

    [Fact]
    public void ParseCsv_ReadsHeaderAndQuotedFields()
    {
        var csv =
            "\"TaskName\",\"TaskPath\",\"Execute\"\n" +
            "\"Updater\",\"\\Custom\\\",\"C:\\Nope\\upd.exe --silent\"\n" +
            "\"Comma,Task\",\"\\Custom\\\",\"C:\\Nope\\a.exe\"\n" +
            "\"Quoted\",\"\\Custom\\\",\"\"\"C:\\Nope\\q.exe\"\" -x\"";

        var rows = ScheduledTaskCollector.ParseCsv(csv);

        Assert.Equal(3, rows.Count);
        Assert.Equal("Updater", rows[0].TaskName);
        Assert.Equal(@"\Custom\", rows[0].TaskPath);
        Assert.Equal(@"C:\Nope\upd.exe --silent", rows[0].Execute);
        Assert.Equal("Comma,Task", rows[1].TaskName);
        Assert.Equal(@"""C:\Nope\q.exe"" -x", rows[2].Execute);
    }

    [Fact]
    public void ParseCsv_EmptyOrHeaderOnly_ReturnsEmpty()
    {
        Assert.Empty(ScheduledTaskCollector.ParseCsv(null));
        Assert.Empty(ScheduledTaskCollector.ParseCsv(""));
        Assert.Empty(ScheduledTaskCollector.ParseCsv("\"TaskName\",\"TaskPath\",\"Execute\""));
    }

    [Fact]
    public void Evaluate_MissingExecutable_ReturnsItem()
    {
        var entry = new ScheduledTaskEntry(
            "Updater", @"\Custom\", Path.Combine(_temp, "missing.exe"));

        var item = ScheduledTaskCollector.Evaluate(entry);

        Assert.NotNull(item);
        Assert.Equal(ResidueKind.ScheduledTask, item!.Kind);
        Assert.Equal("Updater", item.Name);
        Assert.False(item.SafeToDelete);
        Assert.Contains(@"\Custom\Updater", item.Detail);
    }

    [Fact]
    public void Evaluate_MicrosoftTask_ReturnsNull()
    {
        var entry = new ScheduledTaskEntry(
            "WindowsThing", @"\Microsoft\Windows\Foo\", Path.Combine(_temp, "missing.exe"));

        Assert.Null(ScheduledTaskCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_ExistingExecutable_ReturnsNull()
    {
        var exe = Path.Combine(_temp, "alive.exe");
        File.WriteAllText(exe, "x");

        var entry = new ScheduledTaskEntry("Alive", @"\Custom\", exe);

        Assert.Null(ScheduledTaskCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_EmptyExecute_ReturnsNull()
    {
        Assert.Null(ScheduledTaskCollector.Evaluate(
            new ScheduledTaskEntry("Empty", @"\Custom\", "")));
    }

    [Fact]
    public void Evaluate_RelativeExecute_ReturnsNull()
    {
        var entry = new ScheduledTaskEntry("Cmd", @"\Custom\", "cmd.exe /c echo hi");

        Assert.Null(ScheduledTaskCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_TrustedPath_ReturnsNull()
    {
        var entry = new ScheduledTaskEntry(
            "Win", @"\Custom\", @"C:\Windows\System32\gone.exe");

        Assert.Null(ScheduledTaskCollector.Evaluate(entry));
    }

    [Fact]
    public void Scan_UsesInjectedRunnerAndCountsRows()
    {
        var missing = Path.Combine(_temp, "missing.exe");
        var csv =
            "\"TaskName\",\"TaskPath\",\"Execute\"\n" +
            $"\"Updater\",\"\\Custom\\\",\"{missing}\"\n" +
            "\"Sys\",\"\\Microsoft\\Windows\\Foo\\\",\"C:\\Windows\\System32\\gone.exe\"";

        var (items, scanned, errors) = ScheduledTaskCollector.Scan(() => csv);

        Assert.Equal(2, scanned);
        var item = Assert.Single(items);
        Assert.Equal("Updater", item.Name);
        Assert.Empty(errors);
    }

    [Fact]
    public void Scan_EmptyOutput_ReportsError()
    {
        var (items, scanned, errors) = ScheduledTaskCollector.Scan(() => "");

        Assert.Empty(items);
        Assert.Equal(0, scanned);
        Assert.Contains("não foi possível enumerar tarefas", errors);
    }
}
