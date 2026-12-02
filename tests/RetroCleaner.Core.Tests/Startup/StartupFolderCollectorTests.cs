using RetroCleaner.Core.Startup;
using RetroCleaner.Core.Startup.Collectors;

namespace RetroCleaner.Core.Tests.Startup;

public class StartupFolderCollectorTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(), "rc-startup-folder-" + Guid.NewGuid().ToString("N"));

    public StartupFolderCollectorTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch
        {
            // melhor esforço
        }
    }

    [Fact]
    public void Collect_ReturnsOnlySupportedExtensions()
    {
        File.WriteAllText(Path.Combine(_folder, "app.lnk"), "x");
        File.WriteAllText(Path.Combine(_folder, "run.exe"), "x");
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "x");
        Directory.CreateDirectory(Path.Combine(_folder, "sub"));

        var errors = new List<string>();
        var entries = StartupFolderCollector.Collect(new[] { _folder }, errors);

        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.Equal(StartupSource.StartupFolder, e.Source));
        Assert.All(entries, e => Assert.Equal(_folder, e.Origin));
        Assert.Contains(entries, e => e.Name == "app.lnk");
        Assert.Contains(entries, e => e.Name == "run.exe");
        Assert.Empty(errors);
    }

    [Fact]
    public void Collect_MissingFolder_IsIgnored()
    {
        var entries = StartupFolderCollector.Collect(
            new[] { Path.Combine(_folder, "nope") });

        Assert.Empty(entries);
    }

    [Fact]
    public void Collect_DuplicateFolders_AreVisitedOnce()
    {
        File.WriteAllText(Path.Combine(_folder, "only.exe"), "x");

        var entries = StartupFolderCollector.Collect(new[] { _folder, _folder });

        Assert.Single(entries);
    }
}
