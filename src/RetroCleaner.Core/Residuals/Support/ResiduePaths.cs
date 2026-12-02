namespace RetroCleaner.Core.Residuals.Support;

internal static class ResiduePaths
{
    public static bool Exists(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && (File.Exists(path) || Directory.Exists(path));

    /// <summary>
    /// Só faz sentido checar existência de caminho absoluto: nomes como
    /// <c>MsiExec.exe</c> ou <c>cmd.exe</c> são resolvidos pelo Windows e não
    /// podem ser validados daqui (evita falso positivo).
    /// </summary>
    public static bool IsRooted(string? path) =>
        !string.IsNullOrWhiteSpace(path) && Path.IsPathRooted(path);
}
