namespace RetroCleaner.Core.Startup;

/// <summary>Origem de uma entrada de inicialização.</summary>
public enum StartupSource
{
    RegistryRun,
    RegistryRunOnce,
    StartupFolder,
    ScheduledTask,
    Winlogon
}
