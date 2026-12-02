namespace RetroCleaner.Core.Cleaning;

using RetroCleaner.Core.Targets;

/// <summary>
/// Progresso do envio de um alvo para a Lixeira, reportado a cada lote.
/// Permite que a GUI atualize a barra e o total liberado sem esperar o alvo terminar.
/// </summary>
public sealed class CleanProgress
{
    public CleanProgress(
        CleanTarget target,
        int targetIndex,
        int targetCount,
        int processed,
        int total,
        long freedBytes)
    {
        Target = target;
        TargetIndex = targetIndex;
        TargetCount = targetCount;
        Processed = processed;
        Total = total;
        FreedBytes = freedBytes;
    }

    public CleanTarget Target { get; }

    /// <summary>Índice do alvo na seleção (0-based).</summary>
    public int TargetIndex { get; }

    /// <summary>Quantidade de alvos na seleção.</summary>
    public int TargetCount { get; }

    /// <summary>Itens do alvo atual já processados (enviados ou com erro).</summary>
    public int Processed { get; }

    /// <summary>Total de itens do alvo atual.</summary>
    public int Total { get; }

    /// <summary>Bytes liberados no alvo atual até agora.</summary>
    public long FreedBytes { get; }

    /// <summary>Fração do alvo atual concluída (0 a 1).</summary>
    public double Fraction => Total <= 0 ? 0 : (double)Processed / Total;
}
