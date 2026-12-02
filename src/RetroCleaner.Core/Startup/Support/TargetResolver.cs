using RetroCleaner.Core.Residuals.Support;

namespace RetroCleaner.Core.Startup.Support;

/// <summary>
/// Resolve o alvo de uma linha de comando: usa o caminho absoluto quando houver
/// e, para nomes soltos (ex.: <c>rundll32.exe</c>), procura em System32/Windows/PATH.
/// </summary>
public static class TargetResolver
{
    public static string Resolve(string? command)
    {
        var extracted = CommandLinePath.Extract(command);
        if (string.IsNullOrWhiteSpace(extracted))
            return "";

        if (Path.IsPathRooted(extracted))
            return extracted;

        if (!Path.HasExtension(extracted))
            return "";

        var fileName = Path.GetFileName(extracted);
        if (string.IsNullOrWhiteSpace(fileName))
            return "";

        foreach (var directory in CandidateDirectories())
        {
            try
            {
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch (ArgumentException)
            {
                // entrada inválida no PATH
            }
        }

        return "";
    }

    private static IEnumerable<string> CandidateDirectories()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var system = Environment.SystemDirectory;
        if (!string.IsNullOrWhiteSpace(system) && seen.Add(system))
            yield return system;

        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrWhiteSpace(windows) && seen.Add(windows))
            yield return windows;

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var part in path.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Path.IsPathRooted(part))
                continue;
            if (seen.Add(part))
                yield return part;
        }
    }
}
