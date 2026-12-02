using System.Diagnostics;
using System.Text;

namespace RetroCleaner.Core.Residuals.Support;

/// <summary>
/// Executa scripts PowerShell e devolve stdout.
/// Port de _run_ps do CLICleaner v1, com timeout e encoding UTF-8 forçado.
/// </summary>
public static class PowerShellRunner
{
    public static string Run(
        string script,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " + script);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Não foi possível iniciar o PowerShell.");

        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        _ = process.StandardError.ReadToEndAsync(cancellationToken);

        var exited = process.WaitForExit((int)Math.Max(1, timeout.TotalMilliseconds));
        if (!exited)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // processo já encerrou
            }

            return "";
        }

        return stdout.GetAwaiter().GetResult();
    }
}
