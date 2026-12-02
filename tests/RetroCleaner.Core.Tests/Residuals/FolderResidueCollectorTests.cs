using RetroCleaner.Core.Residuals;
using RetroCleaner.Core.Residuals.Collectors;

public class FolderResidueCollectorTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "rc-folders-" + Guid.NewGuid().ToString("N"));

    private readonly DateTime _old = DateTime.UtcNow.AddDays(-120);
    private readonly DateTime _recent = DateTime.UtcNow.AddMinutes(-5);

    public FolderResidueCollectorTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // melhor esforço
        }
    }

    private string MakeAppFolder(string name, DateTime? mtime = null, bool withBin = false)
    {
        var dir = Path.Combine(_root, name);
        Directory.CreateDirectory(dir);

        var exe = Path.Combine(dir, "app.exe");
        File.WriteAllText(exe, "x");
        File.SetLastWriteTimeUtc(exe, mtime ?? _old);

        if (withBin)
        {
            var bin = Path.Combine(dir, "bin");
            Directory.CreateDirectory(bin);

            var dll = Path.Combine(bin, "lib.dll");
            File.WriteAllText(dll, "y");
            File.SetLastWriteTimeUtc(dll, mtime ?? _old);
            Directory.SetLastWriteTimeUtc(bin, mtime ?? _old);
        }

        Directory.SetLastWriteTimeUtc(dir, mtime ?? _old);
        return dir;
    }

    private (List<ResidueItem> Items, int Scanned, List<string> Errors) Scan(
        params string[] installedNames)
    {
        return FolderResidueCollector.Scan(
            new[] { _root },
            new HashSet<string>(installedNames, StringComparer.OrdinalIgnoreCase),
            DateTime.UtcNow.AddDays(-45));
    }

    [Fact]
    public void Scan_FindsOldOrphanAppFolder()
    {
        var dir = MakeAppFolder("OrphanApp");

        var (items, scanned, errors) = Scan();

        var item = Assert.Single(items);
        Assert.Equal("OrphanApp", item.Name);
        Assert.Equal(dir, item.Path);
        Assert.Equal(ResidueKind.Folder, item.Kind);
        Assert.True(item.SafeToDelete);
        Assert.Equal(1, item.SizeBytes);
        Assert.Equal("1 entradas", item.Detail);
        Assert.Equal("sem entrada de desinstalação correspondente", item.Note);
        Assert.Equal(1, scanned);
        Assert.Empty(errors);
    }

    [Fact]
    public void Scan_SkipsInstalledApp()
    {
        MakeAppFolder("InstalledApp");

        var (items, _, _) = Scan("InstalledApp");

        Assert.Empty(items);
    }

    [Fact]
    public void Scan_SkipsRecentlyUsedFolder()
    {
        MakeAppFolder("RecentApp", mtime: _recent);

        var (items, _, _) = Scan();

        Assert.Empty(items);
    }

    [Fact]
    public void Scan_SkipsEmptyFolder()
    {
        var empty = Path.Combine(_root, "EmptyFolder");
        Directory.CreateDirectory(empty);
        Directory.SetLastWriteTimeUtc(empty, _old);

        var (items, scanned, _) = Scan();

        Assert.Empty(items);
        Assert.Equal(1, scanned);
    }

    [Fact]
    public void Scan_SkipsSystemFolderNames()
    {
        MakeAppFolder("Windows");

        var (items, _, _) = Scan();

        Assert.Empty(items);
    }

    [Fact]
    public void Scan_SkipsFolderWithoutAppMarkers()
    {
        var dir = Path.Combine(_root, "Notes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "readme.md"), "x");
        File.WriteAllText(Path.Combine(dir, "todo.md"), "y");
        File.SetLastWriteTimeUtc(Path.Combine(dir, "readme.md"), _old);
        File.SetLastWriteTimeUtc(Path.Combine(dir, "todo.md"), _old);
        Directory.SetLastWriteTimeUtc(dir, _old);

        var (items, _, _) = Scan();

        Assert.Empty(items);
    }

    [Fact]
    public void Scan_DetectsFolderWithBinSubfolder()
    {
        MakeAppFolder("WithBin", withBin: true);

        var (items, _, _) = Scan();

        var item = Assert.Single(items);
        Assert.Equal("WithBin", item.Name);
        Assert.Equal(2, item.SizeBytes);
        Assert.Equal("2 entradas", item.Detail);
    }

    [Fact]
    public void Classify_ProgramFilesMarksUnsafe()
    {
        var item = FolderResidueCollector.Classify(
            @"C:\Program Files\Foo", "Foo", FolderRootKind.ProgramFiles, 100, 3);

        Assert.False(item.SafeToDelete);
        Assert.Contains("Program Files", item.Note);
    }

    [Fact]
    public void Classify_UserProfileMarksUnsafe()
    {
        var item = FolderResidueCollector.Classify(
            @"C:\Users\x\AppData\Local\Foo", "Foo", FolderRootKind.UserProfile, 100, 3);

        Assert.False(item.SafeToDelete);
        Assert.Contains("pasta de app/cache", item.Note);
    }

    [Fact]
    public void Classify_EmptyFolderHasEmptyNote()
    {
        var item = FolderResidueCollector.Classify(
            @"C:\Foo", "Foo", FolderRootKind.Other, 0, 0);

        Assert.Equal("pasta vazia ou quase", item.Note);
    }

    [Fact]
    public void ClassifyRoot_DetectsDriveRoot()
    {
        Assert.Equal(FolderRootKind.DriveRoot, FolderResidueCollector.ClassifyRoot(@"C:\"));
    }

    [Fact]
    public void ClassifyRoot_DetectsProgramFiles()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        Assert.Equal(
            FolderRootKind.ProgramFiles,
            FolderResidueCollector.ClassifyRoot(programFiles));
    }

    [Fact]
    public void ClassifyRoot_UnknownPathIsOther()
    {
        Assert.Equal(FolderRootKind.Other, FolderResidueCollector.ClassifyRoot(_root));
    }
}
