namespace RetroCleaner.Core.Disk;

/// <summary>Tamanho agregado de uma pasta.</summary>
public sealed class DirSize
{
    public string Path { get; }
    public long SizeBytes { get; }
    public int FileCount { get; }

    public DirSize(string path, long sizeBytes, int fileCount)
    {
        Path = path;
        SizeBytes = sizeBytes;
        FileCount = fileCount;
    }
}

/// <summary>Relatório de uso de disco em uma raiz.</summary>
public sealed class DiskReport
{
    public string Root { get; }
    public long TotalBytes { get; set; }
    public long UsedBytes { get; set; }
    public long FreeBytes { get; set; }
    public List<DirSize> TopDirs { get; internal set; } = new();
    public List<DirSize> LargeFiles { get; internal set; } = new();
    public int ScannedDirs { get; set; }
    public List<string> Errors { get; } = new();

    public DiskReport(string root) => Root = root;
}
