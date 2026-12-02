namespace RetroCleaner.Core.Startup;

/// <summary>Opções de varredura do canal 04 (Startup).</summary>
public sealed class StartupScanOptions
{
    /// <summary>Se informado, apenas estas origens são varridas.</summary>
    public ISet<StartupSource>? Only { get; init; }

    /// <summary>Origens a ignorar.</summary>
    public ISet<StartupSource>? Exclude { get; init; }

    /// <summary>Pastas Startup alternativas (testes / modo portátil).</summary>
    public IReadOnlyList<string>? StartupFolders { get; init; }

    /// <summary>Runner alternativo do script de tarefas de logon (testes).</summary>
    public Func<string>? TaskScriptRunner { get; init; }

    /// <summary>Leitor alternativo das chaves Run/RunOnce (testes).</summary>
    public Func<IReadOnlyList<StartupCandidate>>? RegistryReader { get; init; }

    /// <summary>Leitor alternativo dos valores do Winlogon (testes).</summary>
    public Func<IReadOnlyList<StartupCandidate>>? WinlogonReader { get; init; }

    /// <summary>Resolvedor alternativo de atalhos .lnk (testes).</summary>
    public Func<string, string>? ShortcutResolver { get; init; }

    /// <summary>Leitor alternativo de assinatura Authenticode (testes).</summary>
    public Func<string, string>? SignerReader { get; init; }
}
