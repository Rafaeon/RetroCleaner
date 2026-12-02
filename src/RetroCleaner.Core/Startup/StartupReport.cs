namespace RetroCleaner.Core.Startup;

/// <summary>Resultado da auditoria de inicialização.</summary>
public sealed class StartupReport
{
    public List<StartupEntry> Entries { get; } = new();
    public List<string> Errors { get; } = new();
    public int Scanned { get; set; }

    public DateTime StartedAt { get; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }

    public int HighRiskCount => Entries.Count(e => e.Risk == StartupRisk.High);
    public int MediumRiskCount => Entries.Count(e => e.Risk == StartupRisk.Medium);
    public int LowRiskCount => Entries.Count(e => e.Risk == StartupRisk.Low);

    public IEnumerable<IGrouping<StartupSource, StartupEntry>> BySource =>
        Entries.GroupBy(e => e.Source);
}
