namespace RetroCleaner.Core.Startup;

/// <summary>
/// Entrada bruta de inicialização, antes de resolver o alvo e classificar o risco.
/// Separar coleta de avaliação deixa o canal testável sem tocar no registro real.
/// </summary>
public sealed record StartupCandidate(
    string Name,
    string Command,
    StartupSource Source,
    string Origin);
