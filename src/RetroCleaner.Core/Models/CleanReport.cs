namespace RetroCleaner.Core.Cleaning;

/// <summary>Resultado agregado de uma limpeza (dry-run ou apply).</summary>
public sealed class CleanReport
{
    public List<TargetResult> Results { get; } = new();
    public bool DryRun { get; }
    public DateTime StartedAt { get; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }

    public CleanReport(bool dryRun) => DryRun = dryRun;

    public long TotalFoundBytes => Results.Sum(r => r.TotalBytes);
    public long TotalFreedBytes => Results.Sum(r => r.FreedBytes);
    public int TotalDeleted => Results.Sum(r => r.Deleted);
}
