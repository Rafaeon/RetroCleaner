namespace RetroCleaner.Core.Startup.Support;

/// <summary>
/// Resolve o alvo de um atalho (.lnk) via WScript.Shell.
/// Devolve vazio quando o atalho é inválido ou não foi possível ler.
/// </summary>
public static class ShortcutResolver
{
    public static string Resolve(string shortcutPath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
                return "";

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell is null)
                return "";

            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            string target = (string)shortcut.TargetPath;
            return target?.Trim() ?? "";
        }
        catch
        {
            return "";
        }
    }
}
