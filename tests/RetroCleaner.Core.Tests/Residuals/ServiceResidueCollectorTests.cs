using RetroCleaner.Core.Residuals;
using RetroCleaner.Core.Residuals.Collectors;

public class ServiceResidueCollectorTests : IDisposable
{
    private readonly string _temp = Path.Combine(
        Path.GetTempPath(), "rc-service-" + Guid.NewGuid().ToString("N"));

    public ServiceResidueCollectorTests() => Directory.CreateDirectory(_temp);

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
    public void Evaluate_MissingBinary_ReturnsItem()
    {
        var entry = new ServiceEntry(
            "OldSvc",
            "Old Service",
            $"\"{Path.Combine(_temp, "old.exe")}\" -run",
            Start: 2,
            Type: 0x10);

        var item = ServiceResidueCollector.Evaluate(entry);

        Assert.NotNull(item);
        Assert.Equal(ResidueKind.Service, item!.Kind);
        Assert.Equal("Old Service", item.Name);
        Assert.Equal(Path.Combine(_temp, "old.exe"), item.Path);
        Assert.Contains("OldSvc", item.Detail);
        Assert.False(item.SafeToDelete);
    }

    [Fact]
    public void Evaluate_ExistingBinary_ReturnsNull()
    {
        var exe = Path.Combine(_temp, "alive.exe");
        File.WriteAllText(exe, "x");

        var entry = new ServiceEntry("Svc", "Svc", exe, 2, 0x10);

        Assert.Null(ServiceResidueCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_Driver_ReturnsNull()
    {
        var entry = new ServiceEntry(
            "OldDriver", "Old Driver", Path.Combine(_temp, "missing.sys"), 2, 1);

        Assert.Null(ServiceResidueCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_DisabledService_ReturnsNull()
    {
        var entry = new ServiceEntry(
            "OldSvc", "Old Svc", Path.Combine(_temp, "missing.exe"), 4, 0x10);

        Assert.Null(ServiceResidueCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_RelativeImagePath_ReturnsNull()
    {
        var entry = new ServiceEntry("Svc", "Svc", "svchost.exe -k netsvcs", 2, 0x10);

        Assert.Null(ServiceResidueCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_TrustedMissingBinary_ReturnsNull()
    {
        var entry = new ServiceEntry(
            "WinSvc", "Windows Svc", @"C:\Windows\System32\gone.exe", 2, 0x10);

        Assert.Null(ServiceResidueCollector.Evaluate(entry));
    }

    [Fact]
    public void Evaluate_EmptyDisplayName_FallsBackToServiceName()
    {
        var entry = new ServiceEntry(
            "OldSvc", "", Path.Combine(_temp, "missing.exe"), 2, 0x10);

        var item = ServiceResidueCollector.Evaluate(entry);

        Assert.NotNull(item);
        Assert.Equal("OldSvc", item!.Name);
    }
}
