using RetroCleaner.Core.Residuals.Support;

public class TrustedPathsTests
{
    [Theory]
    [InlineData(@"C:\Windows\System32\svchost.exe", true)]
    [InlineData(@"C:\Windows\SysWOW64\cmd.exe", true)]
    [InlineData(@"C:\Windows\WinSxS\amd64_thing\thing.exe", true)]
    [InlineData(@"C:\Program Files\Microsoft\Edge\Application\msedge.exe", true)]
    [InlineData(@"C:\Program Files (x86)\Microsoft\Office\OUTLOOK.EXE", true)]
    [InlineData(@"C:\Windows\explorer.exe", true)]
    [InlineData(@"C:\Program Files\SomeApp\app.exe", false)]
    [InlineData(@"C:\Users\rafel\AppData\Local\thing.exe", false)]
    [InlineData("", false)]
    public void IsTrusted_ClassifiesPaths(string path, bool expected)
    {
        Assert.Equal(expected, TrustedPaths.IsTrusted(path));
    }

    [Fact]
    public void IsTrusted_ExpandsSystemRootPrefix()
    {
        Assert.True(TrustedPaths.IsTrusted(@"\SystemRoot\System32\drivers\foo.sys"));
    }
}
