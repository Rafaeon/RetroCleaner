using RetroCleaner.Core.Residuals;
using RetroCleaner.Core.Residuals.Collectors;

public class UninstallEntryCollectorTests : IDisposable
{
    private readonly string _temp = Path.Combine(
        Path.GetTempPath(), "rc-uninstall-" + Guid.NewGuid().ToString("N"));

    public UninstallEntryCollectorTests() => Directory.CreateDirectory(_temp);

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
    public void Evaluate_MissingLocationAndUninstall_ReturnsItem()
    {
        var missing = Path.Combine(_temp, "nope");
        var entry = new UninstallEntry(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OldApp",
            "Old App",
            missing,
            $"\"{Path.Combine(missing, "uninst.exe")}\" /S",
            "",
            "Old Publisher");

        var item = UninstallEntryCollector.Evaluate(entry);

        Assert.NotNull(item);
        Assert.Equal(ResidueKind.UninstallEntry, item!.Kind);
        Assert.Equal("Old App", item.Name);
        Assert.Equal(entry.KeyPath, item.Path);
        Assert.False(item.SafeToDelete);
        Assert.Contains("InstallLocation", item.Detail);
        Assert.Contains("UninstallString", item.Detail);
        Assert.Contains("publisher=Old Publisher", item.Detail);
    }

    [Fact]
    public void Evaluate_ExistingPaths_ReturnsNull()
    {
        var exe = Path.Combine(_temp, "uninst.exe");
        File.WriteAllText(exe, "x");

        var entry = new UninstallEntry("key", "App", _temp, $"\"{exe}\" /S", "", "");

        Assert.Null(UninstallEntryCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_RelativeUninstallString_ReturnsNull()
    {
        // MsiExec.exe /I{GUID}: nome resolvido pelo Windows, não validável daqui.
        var entry = new UninstallEntry(
            "key", "MSI Component", "", "MsiExec.exe /I{70A7EA05-A86B-4E12-A4DA-63D0B12FD2F1}", "", "Microsoft");

        Assert.Null(UninstallEntryCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_TrustedInstallLocation_ReturnsNull()
    {
        var entry = new UninstallEntry(
            "key",
            "Componente do Windows",
            @"C:\Windows\System32",
            @"C:\Windows\System32\gone.exe",
            "",
            "Microsoft");

        Assert.Null(UninstallEntryCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_WithoutLocationOrUninstall_ReturnsNull()
    {
        var entry = new UninstallEntry("key", "App", "", "", "", "");

        Assert.Null(UninstallEntryCollector.Evaluate(entry));
    }

    [Fact]
    public void CollectInstalledNames_IncludesDisplayNameAndFolderNames()
    {
        var entries = new[]
        {
            new UninstallEntry("key", "Microsoft Visual Studio Code", @"C:\Program Files\VSCode", "", "", "")
        };

        var names = UninstallEntryCollector.CollectInstalledNames(entries);

        Assert.Contains("Microsoft Visual Studio Code", names);
        Assert.Contains("VSCode", names);
    }
}
