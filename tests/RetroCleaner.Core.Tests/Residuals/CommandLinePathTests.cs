using RetroCleaner.Core.Residuals.Support;

public class CommandLinePathTests
{
    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" --silent", @"C:\Program Files\App\app.exe")]
    [InlineData(@"C:\Tools\app.exe /background", @"C:\Tools\app.exe")]
    [InlineData(@"C:\Tools\app.exe", @"C:\Tools\app.exe")]
    [InlineData(@"C:\Tools\run.bat", @"C:\Tools\run.bat")]
    [InlineData(@"C:\Tools\update.ps1", @"C:\Tools\update.ps1")]
    public void Extract_RecognizesExecutablePaths(string command, string expected)
    {
        Assert.Equal(expected, CommandLinePath.Extract(command));
    }

    [Fact]
    public void Extract_WithoutExecutableExtension_ReturnsEmpty()
    {
        Assert.Equal("", CommandLinePath.Extract(@"C:\Tools\app"));
    }

    [Fact]
    public void Extract_EmptyOrNull_ReturnsEmpty()
    {
        Assert.Equal("", CommandLinePath.Extract(null));
        Assert.Equal("", CommandLinePath.Extract("   "));
    }

    [Fact]
    public void Extract_ExpandsEnvironmentVariables()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        var result = CommandLinePath.Extract(@"%WINDIR%\System32\cmd.exe");

        Assert.Equal(Path.Combine(windows, @"System32\cmd.exe"), result,
            StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Extract_ResolvesSystemRootPrefix()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        var result = CommandLinePath.Extract(@"\SystemRoot\System32\svchost.exe -k netsvcs");

        Assert.Equal(Path.Combine(windows, @"System32\svchost.exe"), result,
            StringComparer.OrdinalIgnoreCase);
    }
}
