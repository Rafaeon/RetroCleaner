namespace RetroCleaner.Core.Startup.Collectors;

/// <summary>
/// Arquivos nas pastas Startup do usuário e de todos os usuários.
/// Atalhos (.lnk) são resolvidos depois, na avaliação.
/// </summary>
public static class StartupFolderCollector
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".lnk", ".exe", ".bat", ".cmd", ".ps1", ".vbs"
    };

    public static IReadOnlyList<StartupCandidate> Collect(
        IEnumerable<string> folders,
        List<string>? errors = null)
    {
        var entries = new List<StartupCandidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in folders)
        {
            if (string.IsNullOrWhiteSpace(folder) || !seen.Add(folder))
                continue;

            try
            {
                if (!Directory.Exists(folder))
                    continue;

                foreach (var file in Directory.EnumerateFiles(folder))
                {
                    if (!AllowedExtensions.Contains(Path.GetExtension(file)))
                        continue;

                    entries.Add(new StartupCandidate(
                        Path.GetFileName(file),
                        file,
                        StartupSource.StartupFolder,
                        folder));
                }
            }
            catch (Exception ex)
            {
                errors?.Add($"{folder}: {ex.Message}");
            }
        }

        return entries;
    }
}
