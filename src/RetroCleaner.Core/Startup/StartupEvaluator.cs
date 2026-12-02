using RetroCleaner.Core.Residuals.Support;
using RetroCleaner.Core.Startup.Support;

namespace RetroCleaner.Core.Startup;

/// <summary>
/// Resolve o alvo de uma entrada e classifica o risco.
/// Heurística baseada no check_autostart do CLICleaner v1, adaptada para
/// não tratar "sem assinatura embutida" como prova de software malicioso
/// (muitos binários legítimos são assinados por catálogo, não embutido).
/// </summary>
public static class StartupEvaluator
{
    public static StartupEntry Evaluate(
        StartupCandidate candidate,
        Func<string, string>? shortcutResolver = null,
        Func<string, string>? signerReader = null)
    {
        var command = candidate.Command?.Trim() ?? "";
        var target = ResolveTarget(candidate, command, shortcutResolver);

        bool rooted = !string.IsNullOrWhiteSpace(target) && Path.IsPathRooted(target);
        bool? targetExists = rooted ? (File.Exists(target) || Directory.Exists(target)) : null;

        bool isTrusted = TrustedPaths.IsTrusted(target);

        string signer = "";
        if (targetExists == true && File.Exists(target))
            signer = (signerReader ?? SignatureReader.GetSigner)(target)?.Trim() ?? "";

        var (risk, reason) = Classify(candidate, target, targetExists, isTrusted, signer);

        return new StartupEntry(
            candidate.Name,
            command,
            candidate.Source,
            candidate.Origin,
            target,
            targetExists,
            isTrusted,
            signer,
            risk,
            reason);
    }

    private static string ResolveTarget(
        StartupCandidate candidate,
        string command,
        Func<string, string>? shortcutResolver)
    {
        if (candidate.Source == StartupSource.StartupFolder
            && command.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            return (shortcutResolver ?? ShortcutResolver.Resolve)(command)?.Trim() ?? "";
        }

        return TargetResolver.Resolve(command);
    }

    private static (StartupRisk Risk, string Reason) Classify(
        StartupCandidate candidate,
        string target,
        bool? targetExists,
        bool isTrusted,
        string signer)
    {
        if (targetExists == false)
            return (StartupRisk.High, "alvo não existe");

        if (isTrusted)
            return (StartupRisk.Low, "caminho confiável do Windows");

        if (!string.IsNullOrWhiteSpace(signer))
            return (StartupRisk.Low, $"assinado por {signer}");

        if (InProgramFiles(target))
            return (StartupRisk.Low, "instalado em Program Files");

        if (candidate.Source == StartupSource.Winlogon)
            return (StartupRisk.High, "Winlogon alterado fora do padrão do Windows");

        if (InSuspiciousPath(target))
            return (StartupRisk.High, "sem assinatura embutida em pasta temporária/usuário");

        if (InUserWritablePath(target))
            return (StartupRisk.Medium, "sem assinatura embutida em pasta do usuário");

        if (targetExists is null)
            return (StartupRisk.Medium, "alvo não verificável (nome relativo)");

        return (StartupRisk.Medium, "sem assinatura embutida");
    }

    private static bool InProgramFiles(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return IsUnder(path, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))
            || IsUnder(path, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
    }

    private static bool InSuspiciousPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return IsUnder(path, Path.GetTempPath())
            || IsUnder(path, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"))
            || IsUnder(path, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))
            || IsUnder(path, Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments))
            || IsUnder(path, Environment.GetEnvironmentVariable("PUBLIC"));
    }

    private static bool InUserWritablePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return IsUnder(path, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
            || IsUnder(path, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
            || IsUnder(path, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
    }

    private static bool IsUnder(string path, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return false;

        var root = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (root.Length == 0)
            return false;

        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(path, root, StringComparison.OrdinalIgnoreCase);
    }
}
