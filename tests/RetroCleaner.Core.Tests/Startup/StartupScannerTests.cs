using RetroCleaner.Core.Startup;

namespace RetroCleaner.Core.Tests.Startup;

public class StartupScannerTests : IDisposable
{
    private readonly string _temp = Path.Combine(
        Path.GetTempPath(), "rc-startup-scan-" + Guid.NewGuid().ToString("N"));

    public StartupScannerTests() => Directory.CreateDirectory(_temp);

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

    private static StartupCandidate Candidate(string name, string command) =>
        new(name, command, StartupSource.RegistryRun, @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run");

    [Fact]
    public void Scan_OnlyRegistry_UsesInjectedReaderAndSortsByRisk()
    {
        var missing = Path.Combine(_temp, "ghost.exe");
        var trusted = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");

        var report = StartupScanner.Scan(new StartupScanOptions
        {
            Only = new HashSet<StartupSource> { StartupSource.RegistryRun },
            RegistryReader = () => new[]
            {
                Candidate("Alive", trusted),
                Candidate("Ghost", missing)
            }
        });

        Assert.Equal(2, report.Scanned);
        Assert.Equal(2, report.Entries.Count);
        Assert.Equal("Ghost", report.Entries[0].Name);
        Assert.Equal(StartupRisk.High, report.Entries[0].Risk);
        Assert.Equal("Alive", report.Entries[1].Name);
        Assert.Equal(StartupRisk.Low, report.Entries[1].Risk);
        Assert.Equal(1, report.HighRiskCount);
        Assert.Equal(1, report.LowRiskCount);
        Assert.NotNull(report.FinishedAt);
    }

    [Fact]
    public void Scan_OnlyFolder_DoesNotReadRegistry()
    {
        File.WriteAllText(Path.Combine(_temp, "app.exe"), "x");

        var report = StartupScanner.Scan(new StartupScanOptions
        {
            Only = new HashSet<StartupSource> { StartupSource.StartupFolder },
            StartupFolders = new[] { _temp },
            RegistryReader = () => throw new InvalidOperationException("não deveria ler o registro"),
            SignerReader = _ => "Contoso Ltda"
        });

        var entry = Assert.Single(report.Entries);
        Assert.Equal(StartupSource.StartupFolder, entry.Source);
        Assert.Equal(StartupRisk.Low, entry.Risk);
        Assert.Empty(report.Errors);
    }

    [Fact]
    public void Scan_ExcludingEverything_ReturnsEmptyReport()
    {
        var report = StartupScanner.Scan(new StartupScanOptions
        {
            Only = new HashSet<StartupSource> { StartupSource.RegistryRun },
            Exclude = new HashSet<StartupSource> { StartupSource.RegistryRun },
            RegistryReader = () => throw new InvalidOperationException("não deveria ler o registro")
        });

        Assert.Empty(report.Entries);
        Assert.Empty(report.Errors);
        Assert.Equal(0, report.Scanned);
        Assert.NotNull(report.FinishedAt);
    }

    [Fact]
    public void Scan_OnlyScheduledTasks_FiltersMicrosoftTasks()
    {
        var missing = Path.Combine(_temp, "missing.exe");
        var csv =
            "\"TaskName\",\"TaskPath\",\"Execute\",\"Arguments\"\n" +
            $"\"Updater\",\"\\Custom\\\",\"{missing}\",\"\"\n" +
            "\"Windows\",\"\\Microsoft\\Windows\\Foo\\\",\"C:\\Windows\\System32\\x.exe\",\"\"";

        var report = StartupScanner.Scan(new StartupScanOptions
        {
            Only = new HashSet<StartupSource> { StartupSource.ScheduledTask },
            TaskScriptRunner = () => csv
        });

        var entry = Assert.Single(report.Entries);
        Assert.Equal("Updater", entry.Name);
        Assert.Equal(StartupSource.ScheduledTask, entry.Source);
        Assert.Equal(StartupRisk.High, entry.Risk);
        Assert.Equal(1, report.Scanned);
        Assert.Empty(report.Errors);
    }

    [Fact]
    public void Scan_RegistryReaderThrows_ReportsError()
    {
        var report = StartupScanner.Scan(new StartupScanOptions
        {
            Only = new HashSet<StartupSource> { StartupSource.RegistryRun },
            RegistryReader = () => throw new InvalidOperationException("acesso negado")
        });

        Assert.Empty(report.Entries);
        Assert.Contains(report.Errors, e => e.Contains("acesso negado"));
    }

    [Fact]
    public void Scan_CancelledToken_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            StartupScanner.Scan(
                new StartupScanOptions { Only = new HashSet<StartupSource>() },
                cts.Token));
    }
}
