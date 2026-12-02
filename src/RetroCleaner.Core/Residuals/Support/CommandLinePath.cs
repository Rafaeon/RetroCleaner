using System.Text.RegularExpressions;

namespace RetroCleaner.Core.Residuals.Support;

/// <summary>
/// Extrai o caminho do executável de uma linha de comando.
/// Port de _extract_path do CLICleaner v1 (audit/collectors.py).
/// </summary>
public static partial class CommandLinePath
{
    private static readonly string[] ExecutableExtensions =
    [
        ".exe", ".com", ".bat", ".cmd", ".ps1", ".vbs", ".js"
    ];

    [GeneratedRegex("^\"([^\"]+)\"")]
    private static partial Regex QuotedPath();

    [GeneratedRegex(@"^(\S+\.(?:exe|com|bat|cmd|ps1|vbs|js))\b", RegexOptions.IgnoreCase)]
    private static partial Regex BarePath();

    public static string Extract(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return "";

        // Não remove aspas aqui: a linha de comando inteira pode começar com o
        // caminho entre aspas e continuar com argumentos.
        var expanded = ExpandEnvironment(command.Trim());

        var quoted = QuotedPath().Match(expanded);
        if (quoted.Success)
            return ExpandEnvironment(quoted.Groups[1].Value);

        var bare = BarePath().Match(expanded);
        if (bare.Success)
            return ExpandEnvironment(bare.Groups[1].Value);

        var lower = expanded.ToLowerInvariant();
        if (ExecutableExtensions.Any(ext => lower.EndsWith(ext, StringComparison.Ordinal))
            || lower.EndsWith(".lnk", StringComparison.Ordinal))
        {
            return ExpandEnvironment(expanded.Split(" /")[0].Split(" -")[0]);
        }

        return "";
    }

    /// <summary>
    /// Normaliza um caminho: remove aspas, expande variáveis de ambiente e
    /// resolve o prefixo <c>\SystemRoot\</c> usado por drivers e serviços.
    /// </summary>
    public static string Expand(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "";

        return ExpandEnvironment(path.Trim().Trim('"'));
    }

    private static string ExpandEnvironment(string text)
    {
        var expanded = Environment.ExpandEnvironmentVariables(text);

        const string systemRoot = @"\SystemRoot\";
        if (expanded.StartsWith(systemRoot, StringComparison.OrdinalIgnoreCase))
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            expanded = Path.Combine(windows, expanded[systemRoot.Length..]);
        }

        return expanded;
    }
}
