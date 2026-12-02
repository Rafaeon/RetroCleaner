namespace RetroCleaner.Core.Disk;

/// <summary>
/// Analisador de espaço em disco. Versão simplificada do analyzer.py do v1.
/// </summary>
public static class DiskAnalyzer
{
    private static readonly HashSet<string> HeavySystemFolders =
    [
        "$recycle.bin",
        "system volume information",
        "windows"
    ];

    public static DiskAnalyzerOptions DefaultOptions { get; } = new();

    public static DiskReport Analyze(
        string root = @"C:\",
        int depth = 2,
        int topN = 15,
        long largeFileMb = 200)
    {
        var report = new DiskReport(root);
        var rootPath = new DirectoryInfo(root);

        try
        {
            var usage = System.IO.DriveInfo.GetDrives()
                .FirstOrDefault(d => d.RootDirectory.FullName.TrimEnd('\\').Equals(
                    rootPath.Root.FullName.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

            if (usage != null && usage.IsReady)
            {
                report.TotalBytes = usage.TotalSize;
                report.UsedBytes = usage.TotalSize - usage.AvailableFreeSpace;
                report.FreeBytes = usage.AvailableFreeSpace;
            }
        }
        catch { /* ignora erro de disco */ }

        if (!rootPath.Exists)
        {
            report.Errors.Add($"Raiz inválida: {root}");
            return report;
        }

        var candidates = new List<DirSize>();
        var large = new List<DirSize>();
        long largeFileBytes = largeFileMb * 1024 * 1024;

        WalkLevel(rootPath, 0, depth, largeFileBytes, candidates, large, report);

        report.TopDirs = candidates.OrderByDescending(d => d.SizeBytes).Take(topN).ToList();
        report.LargeFiles = large.OrderByDescending(d => d.SizeBytes).Take(topN).ToList();
        return report;
    }

    private static void WalkLevel(
        DirectoryInfo path,
        int level,
        int maxDepth,
        long largeFileBytes,
        List<DirSize> candidates,
        List<DirSize> large,
        DiskReport report)
    {
        FileSystemInfo[] entries;
        try
        {
            entries = path.GetFileSystemInfos();
        }
        catch (Exception exc)
        {
            report.Errors.Add($"{path.FullName}: {exc.Message}");
            return;
        }

        report.ScannedDirs++;

        var dirs = entries.OfType<DirectoryInfo>()
            .Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0)
            .ToList();
        var files = entries.OfType<FileInfo>().ToList();

        foreach (var f in files)
        {
            try
            {
                if (f.Length >= largeFileBytes)
                    large.Add(new DirSize(f.FullName, f.Length, 1));
            }
            catch { /* ignora */ }
        }

        foreach (var d in dirs)
        {
            string nameLower = d.Name.ToLowerInvariant();
            if (HeavySystemFolders.Contains(nameLower))
            {
                if (level == 0)
                {
                    long dirSize = FolderSize(d, maxFiles: 50_000);
                    candidates.Add(new DirSize(d.FullName, dirSize, 0));
                }
                continue;
            }

            if (level >= maxDepth)
                continue;

            long dirSize2 = FolderSize(d);
            candidates.Add(new DirSize(d.FullName, dirSize2, 0));

            if (level + 1 < maxDepth)
                WalkLevel(d, level + 1, maxDepth, largeFileBytes, candidates, large, report);
        }
    }

    private static long FolderSize(DirectoryInfo path, int maxFiles = 200_000)
    {
        long total = 0;
        int count = 0;
        try
        {
            foreach (var file in path.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                try
                {
                    total += file.Length;
                    count++;
                    if (count >= maxFiles)
                        return total;
                }
                catch { /* ignora */ }
            }
        }
        catch { /* ignora */ }
        return total;
    }
}

public sealed class DiskAnalyzerOptions
{
    public int Depth { get; set; } = 2;
    public int TopN { get; set; } = 15;
    public long LargeFileMb { get; set; } = 200;
}
