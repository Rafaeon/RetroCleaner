namespace RetroCleaner.Core.Residuals;

/// <summary>
/// Item suspeito de ser sobra de software desinstalado.
/// Equivalente a ResidueItem do CLICleaner v1 (residue/models.py).
/// </summary>
public sealed class ResidueItem
{
    public ResidueItem(
        ResidueKind kind,
        string name,
        string path,
        string detail = "",
        long sizeBytes = 0,
        bool safeToDelete = true,
        string note = "")
    {
        Kind = kind;
        Name = name;
        Path = path;
        Detail = detail;
        SizeBytes = sizeBytes;
        SafeToDelete = safeToDelete;
        Note = note;
    }

    public ResidueKind Kind { get; }
    public string Name { get; }
    public string Path { get; }
    public string Detail { get; }
    public long SizeBytes { get; }
    /// <summary>true = remoção considerada segura pela heurística.</summary>
    public bool SafeToDelete { get; }
    public string Note { get; }

    public string KindLabel => Kind switch
    {
        ResidueKind.Folder => "PASTA",
        ResidueKind.UninstallEntry => "REGISTRO",
        ResidueKind.Service => "SERVIÇO",
        ResidueKind.ScheduledTask => "TAREFA",
        _ => "OUTRO"
    };
}
