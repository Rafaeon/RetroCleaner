using RetroCleaner.Core.Startup;

namespace RetroCleaner.Core.Tests.Startup;

public class StartupEvaluatorTests : IDisposable
{
    private readonly string _temp = Path.Combine(
        Path.GetTempPath(), "rc-startup-eval-" + Guid.NewGuid().ToString("N"));

    public StartupEvaluatorTests() => Directory.CreateDirectory(_temp);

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

    private static StartupCandidate Registry(string name, string command) =>
        new(name, command, StartupSource.RegistryRun, @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run");

    [Fact]
    public void Evaluate_MissingTarget_IsHighAndNotExisting()
    {
        var missing = Path.Combine(_temp, "missing.exe");

        var entry = StartupEvaluator.Evaluate(Registry("Ghost", missing));

        Assert.Equal(StartupRisk.High, entry.Risk);
        Assert.False(entry.TargetExists);
        Assert.False(entry.IsTrusted);
        Assert.Equal("", entry.Signer);
        Assert.Contains("não existe", entry.Detail);
        Assert.Equal("ALTO", entry.RiskLabel);
        Assert.Equal("RUN", entry.SourceLabel);
    }

    [Fact]
    public void Evaluate_RelativeName_LeavesTargetUnverified()
    {
        var entry = StartupEvaluator.Evaluate(Registry("Loose", "notepad"));

        Assert.Equal("", entry.TargetPath);
        Assert.Null(entry.TargetExists);
        Assert.Equal(StartupRisk.Medium, entry.Risk);
        Assert.Contains("não verificável", entry.Detail);
    }

    [Fact]
    public void Evaluate_TrustedWindowsPath_IsLow()
    {
        var system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var cmd = Path.Combine(system32, "cmd.exe");

        var entry = StartupEvaluator.Evaluate(Registry("Shell", $"\"{cmd}\" /c echo hi"));

        Assert.True(entry.TargetExists);
        Assert.True(entry.IsTrusted);
        Assert.Equal(StartupRisk.Low, entry.Risk);
        Assert.Contains("confiável", entry.Detail);
    }

    [Fact]
    public void Evaluate_SignedBinary_IsLow()
    {
        var exe = Path.Combine(_temp, "signed.exe");
        File.WriteAllText(exe, "x");

        var entry = StartupEvaluator.Evaluate(
            Registry("Signed", exe),
            signerReader: _ => "Contoso Ltda");

        Assert.Equal(StartupRisk.Low, entry.Risk);
        Assert.Equal("Contoso Ltda", entry.Signer);
        Assert.Contains("assinado por Contoso", entry.Detail);
    }

    [Fact]
    public void Evaluate_UnsignedTempBinary_IsHigh()
    {
        var exe = Path.Combine(_temp, "dropper.exe");
        File.WriteAllText(exe, "x");

        var entry = StartupEvaluator.Evaluate(Registry("Temp", exe));

        Assert.True(entry.TargetExists);
        Assert.Equal(StartupRisk.High, entry.Risk);
        Assert.Contains("temporária", entry.Detail);
    }

    [Fact]
    public void Evaluate_Shortcut_UsesInjectedResolver()
    {
        var exe = Path.Combine(_temp, "shortcut-target.exe");
        File.WriteAllText(exe, "x");
        var lnk = Path.Combine(_temp, "Atalho.lnk");
        File.WriteAllText(lnk, "fake");

        var candidate = new StartupCandidate(
            "Atalho.lnk", lnk, StartupSource.StartupFolder, _temp);

        var entry = StartupEvaluator.Evaluate(
            candidate,
            shortcutResolver: path =>
            {
                Assert.Equal(lnk, path);
                return exe;
            },
            signerReader: _ => "Contoso Ltda");

        Assert.Equal(exe, entry.TargetPath);
        Assert.Equal(StartupRisk.Low, entry.Risk);
    }

    [Fact]
    public void Evaluate_UnresolvedShortcut_IsNotFlaggedAsMissing()
    {
        var lnk = Path.Combine(_temp, "Broken.lnk");
        File.WriteAllText(lnk, "fake");

        var candidate = new StartupCandidate(
            "Broken.lnk", lnk, StartupSource.StartupFolder, _temp);

        var entry = StartupEvaluator.Evaluate(candidate, shortcutResolver: _ => "");

        Assert.Equal("", entry.TargetPath);
        Assert.Null(entry.TargetExists);
        Assert.Equal(StartupRisk.Medium, entry.Risk);
    }

    [Fact]
    public void Evaluate_UnsignedWinlogonValue_IsHigh()
    {
        var exe = Path.Combine(_temp, "shell.exe");
        File.WriteAllText(exe, "x");

        var candidate = new StartupCandidate(
            "Shell", exe, StartupSource.Winlogon,
            @"HKLM\Software\Microsoft\Windows NT\CurrentVersion\Winlogon");

        var entry = StartupEvaluator.Evaluate(candidate);

        Assert.Equal(StartupRisk.High, entry.Risk);
        Assert.Contains("Winlogon", entry.Detail);
    }
}
