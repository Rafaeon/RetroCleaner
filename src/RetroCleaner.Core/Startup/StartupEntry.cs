namespace RetroCleaner.Core.Startup;

/// <summary>Entrada de inicialização do Windows (Run, Startup, tarefa de logon, Winlogon).</summary>
public sealed class StartupEntry
{
    public StartupEntry(
        string name,
        string command,
        StartupSource source,
        string origin,
        string targetPath,
        bool? targetExists,
        bool isTrusted,
        string signer,
        StartupRisk risk,
        string detail)
    {
        Name = name;
        Command = command;
        Source = source;
        Origin = origin;
        TargetPath = targetPath;
        TargetExists = targetExists;
        IsTrusted = isTrusted;
        Signer = signer;
        Risk = risk;
        Detail = detail;
    }

    public string Name { get; }
    public string Command { get; }

    public StartupSource Source { get; }
    /// <summary>Chave do registro, pasta, tarefa ou valor do Winlogon de onde veio.</summary>
    public string Origin { get; }

    /// <summary>Caminho resolvido do alvo (pode ser vazio se não resolvido).</summary>
    public string TargetPath { get; }
    /// <summary>null = não foi possível verificar (alvo relativo/atalho não resolvido).</summary>
    public bool? TargetExists { get; }
    public bool IsTrusted { get; }

    /// <summary>Signatário Authenticode; vazio = sem assinatura embutida.</summary>
    public string Signer { get; }
    public StartupRisk Risk { get; }
    public string Detail { get; }

    public string SourceLabel => Source switch
    {
        StartupSource.RegistryRun => "RUN",
        StartupSource.RegistryRunOnce => "RUNONCE",
        StartupSource.StartupFolder => "STARTUP",
        StartupSource.ScheduledTask => "TAREFA",
        StartupSource.Winlogon => "WINLOGON",
        _ => "OUTRO"
    };

    public string RiskLabel => Risk switch
    {
        StartupRisk.High => "ALTO",
        StartupRisk.Medium => "MÉDIO",
        _ => "BAIXO"
    };
}
