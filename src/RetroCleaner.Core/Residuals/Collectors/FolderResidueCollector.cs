namespace RetroCleaner.Core.Residuals.Collectors;

public enum FolderRootKind
{
    DriveRoot,
    ProgramFiles,
    UserProfile,
    ProgramData,
    Other
}

/// <summary>
/// Pastas em locais comuns que parecem sobras de software desinstalado.
/// Port de find_folder_residues do CLICleaner v1 (residue/collectors.py).
/// </summary>
public static class FolderResidueCollector
{
    private static readonly HashSet<string> SystemDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "windows", "program files", "program files (x86)", "programdata", "users",
        "perflogs", "recovery", "system volume information", "documents and settings",
        "$recycle.bin", "config.msi", "msocache", "$winreagent", "$sysreset",
        "$windows.~bt", "$windows.~ws", "inetpub"
    };

    private static readonly HashSet<string> KnownProgramFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "common files", "windows defender", "windows defender advanced threat protection",
        "windows mail", "windows media player", "windows nt", "windows photo viewer",
        "windows portable devices", "windows security", "windowspowershell",
        "microsoft", "microsoft.net", "internet explorer", "dotnet", "nodejs",
        "python", "python312", "python311", "python310", "java", "git", "uv",
        "windowsapps", "uninstall information", "installshield installation information",
        "reference assemblies"
    };

    private static readonly HashSet<string> KnownAppData = new(StringComparer.OrdinalIgnoreCase)
    {
        "packages", "microsoft", "temp", "tempo", "caches", "d3dscache",
        "connecteddevicesplatform", "crashdumps", "devhome", "dsc",
        "elevateddiagnostics", "fontcache", "group policy", "history", "mozilla",
        "nvidia corporation", "nvidia", "oracle", "peerdistrepub", "pip",
        "powerautomate", "programs", "publishers", "usoshared", "uspshared",
        "usoprivate", "vaults", "virtualstore", "yarn"
    };

    private static readonly HashSet<string> KnownRootTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "ghost toolbox", "ghosttoolbox", "ghost spectre", "ghostspectre", "gamingos",
        "atlasos", "atlas", "windows-ameliorated", "ameliorated", "nano11",
        "revios", "revi-os", "tiny11", "tiny10"
    };

    private static readonly HashSet<string> RootSkip = new(StringComparer.OrdinalIgnoreCase)
    {
        "intel", "amd", "nvidia", "perflogs", "python", "node_modules", "users",
        "windows", "program files", "program files (x86)", "programdata",
        "onedrivetemp"
    };

    private static readonly string[] AppFolderMarkers =
    [
        "bin", "data", "logs", "config", "resources", "plugins"
    ];

    private static readonly string[] LooseFileMarkers =
    [
        ".ini", ".json", ".xml", ".txt", ".log", ".dat"
    ];

    private const int MaxFilesForSize = 50_000;
    private const int MaxFilesForRecency = 200;

    public static (List<ResidueItem> Items, int Scanned, List<string> Errors) Scan(
        IReadOnlyList<string> roots,
        IReadOnlySet<string> installedNames,
        DateTime recentCutoff,
        IReadOnlyCollection<string>? servicePaths = null,
        CancellationToken cancellationToken = default)
    {
        var items = new List<ResidueItem>();
        var errors = new List<string>();
        int scanned = 0;

        foreach (var root in roots
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!Directory.Exists(root))
                continue;

            var kind = ClassifyRoot(root);
            IEnumerable<string> children;

            try
            {
                children = Directory.EnumerateDirectories(root);
            }
            catch (Exception ex)
            {
                errors.Add($"{root}: {ex.Message}");
                continue;
            }

            foreach (var child in children)
            {
                cancellationToken.ThrowIfCancellationRequested();
                scanned++;

                var name = Path.GetFileName(child);
                if (string.IsNullOrEmpty(name) || name.StartsWith('.'))
                    continue;

                if (SystemDirs.Contains(name))
                    continue;
                if (kind == FolderRootKind.ProgramFiles && KnownProgramFiles.Contains(name))
                    continue;
                if ((kind == FolderRootKind.UserProfile || kind == FolderRootKind.ProgramData)
                    && KnownAppData.Contains(name))
                {
                    continue;
                }
                if (kind == FolderRootKind.DriveRoot
                    && (KnownRootTools.Contains(name) || RootSkip.Contains(name)))
                {
                    continue;
                }

                if (IsInstalled(name, installedNames))
                    continue;

                if (!LooksLikeAppFolder(child))
                    continue;

                if (IsRecentlyUsed(child, recentCutoff))
                    continue;

                var size = DirSize(child);

                if (kind == FolderRootKind.ProgramFiles
                    && servicePaths is { Count: > 0 }
                    && IsReferencedByService(child, servicePaths))
                {
                    continue;
                }

                items.Add(Classify(child, name, kind, size, CountEntries(child)));
            }
        }

        return (items, scanned, errors);
    }

    public static FolderRootKind ClassifyRoot(string root)
    {
        var full = SafeFullPath(root);

        if (full.Length == 3 && full[1] == ':' && full[2] == '\\')
            return FolderRootKind.DriveRoot;

        foreach (var programFiles in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
                 })
        {
            if (!string.IsNullOrEmpty(programFiles)
                && full.Equals(SafeFullPath(programFiles), StringComparison.OrdinalIgnoreCase))
            {
                return FolderRootKind.ProgramFiles;
            }
        }

        foreach (var userFolder in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                     Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                 })
        {
            if (!string.IsNullOrEmpty(userFolder)
                && full.Equals(SafeFullPath(userFolder), StringComparison.OrdinalIgnoreCase))
            {
                return FolderRootKind.UserProfile;
            }
        }

        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (!string.IsNullOrEmpty(programData)
            && full.Equals(SafeFullPath(programData), StringComparison.OrdinalIgnoreCase))
        {
            return FolderRootKind.ProgramData;
        }

        return FolderRootKind.Other;
    }

    public static ResidueItem Classify(
        string path,
        string name,
        FolderRootKind kind,
        long sizeBytes,
        int entryCount)
    {
        string note;
        bool safe = true;

        switch (kind)
        {
            case FolderRootKind.ProgramFiles:
                safe = false;
                note = "em Program Files sem entrada de desinstalação — confirme antes de apagar";
                break;
            case FolderRootKind.UserProfile:
            case FolderRootKind.ProgramData:
                safe = false;
                note = "parece pasta de app/cache — apague só se o programa já foi desinstalado";
                break;
            case FolderRootKind.DriveRoot:
                note = "provável app portable / resíduo na raiz";
                break;
            default:
                note = "sem entrada de desinstalação correspondente";
                break;
        }

        if (sizeBytes == 0)
            note = "pasta vazia ou quase";

        return new ResidueItem(
            ResidueKind.Folder,
            name,
            path,
            $"{entryCount} entradas",
            sizeBytes,
            safe,
            note);
    }

    private static bool IsInstalled(string name, IReadOnlySet<string> installedNames)
    {
        if (installedNames.Contains(name))
            return true;

        foreach (var installed in installedNames)
        {
            if (installed.Length > 0
                && installed.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeAppFolder(string path)
    {
        string[] entries;

        try
        {
            entries = Directory.GetFileSystemEntries(path);
        }
        catch
        {
            return false;
        }

        if (entries.Length == 0)
            return false;

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var suffixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in entries)
        {
            names.Add(Path.GetFileName(entry));

            if (!Directory.Exists(entry))
                suffixes.Add(Path.GetExtension(entry));
        }

        if (suffixes.Contains(".exe") || suffixes.Contains(".dll"))
            return true;

        if (AppFolderMarkers.Any(names.Contains))
            return true;

        return LooseFileMarkers.Any(suffixes.Contains) && entries.Length >= 2;
    }

    private static bool IsRecentlyUsed(string path, DateTime cutoff)
    {
        try
        {
            if (Directory.GetLastWriteTimeUtc(path) >= cutoff)
                return true;

            int inspected = 0;
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) >= cutoff)
                        return true;
                }
                catch
                {
                    continue;
                }

                inspected++;
                if (inspected > MaxFilesForRecency)
                    return false;
            }
        }
        catch
        {
            return false;
        }

        return false;
    }

    private static bool IsReferencedByService(string folder, IReadOnlyCollection<string> servicePaths)
    {
        foreach (var servicePath in servicePaths)
        {
            if (servicePath.Contains(folder, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static long DirSize(string path)
    {
        long total = 0;
        int inspected = 0;

        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch
                {
                    continue;
                }

                inspected++;
                if (inspected >= MaxFilesForSize)
                    return total;
            }
        }
        catch
        {
            // pastas inacessíveis: devolve o que já somou
        }

        return total;
    }

    private static int CountEntries(string path)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(path).Count();
        }
        catch
        {
            return -1;
        }
    }

    private static string SafeFullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path).TrimEnd('\\') + "\\";
        }
        catch
        {
            return path;
        }
    }
}
