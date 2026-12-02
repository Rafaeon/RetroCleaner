namespace RetroCleaner.Core.Residuals;

/// <summary>Resultado agregado de uma varredura de resíduos.</summary>
public sealed class ResidueReport
{
    public List<ResidueItem> Items { get; } = new();
    public List<string> Errors { get; } = new();

    public int ScannedFolders { get; set; }
    public int ScannedEntries { get; set; }
    public int ScannedServices { get; set; }
    public int ScannedTasks { get; set; }

    public DateTime StartedAt { get; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }

    public long TotalBytes => Items.Sum(i => i.SizeBytes);
    public long DeletableBytes => Items.Where(i => i.SafeToDelete).Sum(i => i.SizeBytes);

    public IEnumerable<IGrouping<ResidueKind, ResidueItem>> ByKind =>
        Items.GroupBy(i => i.Kind);
}
