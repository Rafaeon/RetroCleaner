namespace RetroCleaner.Core.Cleaning;

using RetroCleaner.Core.Targets;

/// <summary>Resultado de um único alvo de limpeza.</summary>
public sealed class TargetResult
{
    public CleanTarget Target { get; }
    public List<CleanItem> Items { get; internal set; } = new();
    public int Deleted { get; set; }
    public long FreedBytes { get; set; }
    public List<string> Errors { get; } = new();
    public string? SkippedReason { get; set; }

    public TargetResult(CleanTarget target) => Target = target;

    public long TotalBytes => Items.Sum(i => i.SizeBytes);
}

public sealed class CleanItem
{
    public string Path { get; }
    public long SizeBytes { get; }
    public bool IsDir { get; }

    public CleanItem(string path, long sizeBytes, bool isDir)
    {
        Path = path;
        SizeBytes = sizeBytes;
        IsDir = isDir;
    }
}
