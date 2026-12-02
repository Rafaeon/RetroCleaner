using Microsoft.Win32;
using RetroCleaner.Core.Residuals.Support;

namespace RetroCleaner.Core.Residuals.Collectors;

public sealed record UninstallEntry(
    string KeyPath,
    string DisplayName,
    string InstallLocation,
    string UninstallString,
    string DisplayIcon,
    string Publisher);

/// <summary>
/// Entradas de desinstalação do Windows e pastas correspondentes.
/// Port de find_orphan_uninstall_entries/_installed_names do CLICleaner v1.
/// </summary>
public static class UninstallEntryCollector
{
    private static readonly (RegistryHive Hive, RegistryView View, string SubKey)[] Sources =
    [
        (RegistryHive.LocalMachine, RegistryView.Registry64,
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall"),
        (RegistryHive.LocalMachine, RegistryView.Registry32,
            @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
        (RegistryHive.CurrentUser, RegistryView.Default,
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall")
    ];

    public static IReadOnlyList<UninstallEntry> Enumerate(List<string>? errors = null)
    {
        var entries = new List<UninstallEntry>();

        foreach (var (hive, view, subKey) in Sources)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var root = baseKey.OpenSubKey(subKey);
                if (root is null)
                    continue;

                foreach (var name in root.GetSubKeyNames())
                {
                    try
                    {
                        using var key = root.OpenSubKey(name);
                        if (key is null)
                            continue;

                        var display = ReadString(key, "DisplayName");
                        if (string.IsNullOrWhiteSpace(display))
                            continue;

                        entries.Add(new UninstallEntry(
                            $"{subKey}\\{name}",
                            display,
                            ReadString(key, "InstallLocation"),
                            ReadString(key, "UninstallString"),
                            ReadString(key, "DisplayIcon"),
                            ReadString(key, "Publisher")));
                    }
                    catch (Exception ex)
                    {
                        errors?.Add($"{subKey}\\{name}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                errors?.Add($"{subKey}: {ex.Message}");
            }
        }

        return entries;
    }

    /// <summary>Nomes de apps instalados usados para não marcar pastas válidas.</summary>
    public static HashSet<string> CollectInstalledNames(IEnumerable<UninstallEntry> entries)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in entries)
        {
            AddName(names, entry.DisplayName);
            AddName(names, entry.InstallLocation);
            AddName(names, entry.DisplayIcon);
        }

        return names;
    }

    public static ResidueItem? Evaluate(UninstallEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.InstallLocation)
            && string.IsNullOrWhiteSpace(entry.UninstallString))
        {
            return null;
        }

        var location = CommandLinePath.Expand(entry.InstallLocation);
        bool locationMissing = ResiduePaths.IsRooted(location)
            && !ResiduePaths.Exists(location);

        var uninstallPath = CommandLinePath.Extract(entry.UninstallString);
        bool uninstallMissing = ResiduePaths.IsRooted(uninstallPath)
            && !ResiduePaths.Exists(uninstallPath);

        if (!locationMissing && !uninstallMissing)
            return null;

        if (!string.IsNullOrWhiteSpace(entry.InstallLocation) && TrustedPaths.IsTrusted(location))
            return null;

        var missing = new List<string>();
        if (locationMissing)
            missing.Add($"InstallLocation não existe: {entry.InstallLocation}");
        if (uninstallMissing)
            missing.Add($"UninstallString não existe: {entry.UninstallString}");

        var detail = string.Join("; ", missing);
        if (!string.IsNullOrWhiteSpace(entry.Publisher))
            detail += $" | publisher={entry.Publisher}";

        return new ResidueItem(
            ResidueKind.UninstallEntry,
            entry.DisplayName,
            entry.KeyPath,
            detail,
            sizeBytes: 0,
            safeToDelete: false,
            note: "registro órfão — limpe com um desinstalador ou remova a chave manualmente");
    }

    private static string ReadString(RegistryKey key, string name) =>
        key.GetValue(name) as string ?? "";

    private static void AddName(HashSet<string> names, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        var cleaned = value.Trim().Trim('"');
        names.Add(cleaned);

        var extracted = CommandLinePath.Extract(cleaned);
        var candidate = string.IsNullOrEmpty(extracted) ? cleaned : extracted;

        try
        {
            var folder = Path.GetFileName(candidate.TrimEnd('\\', '/'));
            if (!string.IsNullOrEmpty(folder))
                names.Add(folder);
        }
        catch (ArgumentException)
        {
            // caminho inválido no registro — ignora
        }
    }
}
