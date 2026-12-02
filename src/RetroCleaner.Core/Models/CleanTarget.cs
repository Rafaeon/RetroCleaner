namespace RetroCleaner.Core.Targets;

/// <summary>
/// Alvo de limpeza seguro no Windows. Equivalente a CleanTarget do CLICleaner v1.
/// </summary>
public sealed class CleanTarget
{
    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    /// <summary>Caminhos (podem conter variáveis de ambiente e curingas).</summary>
    public IReadOnlyList<string> Paths { get; }
    public bool RequiresAdmin { get; }
    /// <summary>Remove apenas arquivos com idade mínima (horas). 0 = sem filtro.</summary>
    public double MinAgeHours { get; }
    /// <summary>Nunca tocar nestas pastas/árvores.</summary>
    public IReadOnlyList<string> Protect { get; }

    public CleanTarget(
        string id,
        string name,
        string description,
        IEnumerable<string> paths,
        bool requiresAdmin = false,
        double minAgeHours = 0.0,
        IEnumerable<string>? protect = null)
    {
        Id = id;
        Name = name;
        Description = description;
        Paths = paths.ToList().AsReadOnly();
        RequiresAdmin = requiresAdmin;
        MinAgeHours = minAgeHours;
        Protect = (protect ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
    }
}
