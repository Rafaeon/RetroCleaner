using RetroCleaner.Core.Residuals;

public class ResidueScannerTests : IDisposable
{
    private readonly string _temp = Path.Combine(
        Path.GetTempPath(), "rc-scanner-" + Guid.NewGuid().ToString("N"));

    public ResidueScannerTests() => Directory.CreateDirectory(_temp);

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
    public void SortItems_PutsSafeAndLargeFirst()
    {
        var items = new List<ResidueItem>
        {
            new(ResidueKind.Service, "zeta", "p", sizeBytes: 0, safeToDelete: false),
            new(ResidueKind.Folder, "big", "p", sizeBytes: 500, safeToDelete: true),
            new(ResidueKind.Folder, "small", "p", sizeBytes: 10, safeToDelete: true),
            new(ResidueKind.UninstallEntry, "alpha", "p", sizeBytes: 0, safeToDelete: false)
        };

        ResidueScanner.SortItems(items);

        Assert.Equal(
            new[] { "big", "small", "alpha", "zeta" },
            items.Select(i => i.Name));
    }

    [Fact]
    public void Scan_WithCustomFolderRoot_FindsOrphanFolder()
    {
        var root = Path.Combine(_temp, "root");
        var orphan = Path.Combine(root, "ZzOrphan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(orphan);
        var exe = Path.Combine(orphan, "app.exe");
        File.WriteAllText(exe, "x");
        var old = DateTime.UtcNow.AddDays(-120);
        File.SetLastWriteTimeUtc(exe, old);
        Directory.SetLastWriteTimeUtc(orphan, old);

        var report = ResidueScanner.Scan(new ResidueScanOptions
        {
            Only = new HashSet<ResidueKind> { ResidueKind.Folder },
            FolderRoots = new[] { root }
        });

        var item = Assert.Single(report.Items);
        Assert.Equal(ResidueKind.Folder, item.Kind);
        Assert.Equal(Path.GetFileName(orphan), item.Name);
        Assert.Equal(1, report.ScannedFolders);
        Assert.NotNull(report.FinishedAt);
    }

    [Fact]
    public void Scan_OnlyScheduledTasks_DoesNotTouchRegistry()
    {
        var missing = Path.Combine(_temp, "missing.exe");
        var csv =
            "\"TaskName\",\"TaskPath\",\"Execute\"\n" +
            $"\"Updater\",\"\\Custom\\\",\"{missing}\"";

        var report = ResidueScanner.Scan(new ResidueScanOptions
        {
            Only = new HashSet<ResidueKind> { ResidueKind.ScheduledTask },
            TaskScriptRunner = () => csv
        });

        var item = Assert.Single(report.Items);
        Assert.Equal("Updater", item.Name);
        Assert.Equal(1, report.ScannedTasks);
        Assert.Equal(0, report.ScannedFolders);
        Assert.Equal(0, report.ScannedEntries);
        Assert.Equal(0, report.ScannedServices);
        Assert.NotNull(report.FinishedAt);
    }

    [Fact]
    public void Scan_WithEmptyOnlySet_ReturnsEmptyReport()
    {
        var report = ResidueScanner.Scan(new ResidueScanOptions
        {
            Only = new HashSet<ResidueKind>()
        });

        Assert.Empty(report.Items);
        Assert.Empty(report.Errors);
        Assert.NotNull(report.FinishedAt);
    }

    [Fact]
    public void Scan_CancelledToken_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            ResidueScanner.Scan(
                new ResidueScanOptions { Only = new HashSet<ResidueKind>() },
                cts.Token));
    }
}
