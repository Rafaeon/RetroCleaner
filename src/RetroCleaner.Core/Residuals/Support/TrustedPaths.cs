namespace RetroCleaner.Core.Residuals.Support;

/// <summary>
/// Caminhos de sistema que não devem ser tratados como resíduo.
/// Port de _is_trusted_path do CLICleaner v1 (audit/collectors.py).
/// </summary>
public static class TrustedPaths
{
    private static readonly string[] TrustedPrefixes =
    [
        @"C:\Windows\System32",
        @"C:\Windows\SysWOW64",
        @"C:\Windows\WinSxS",
        @"C:\Program Files\Windows Defender",
        @"C:\Program Files\WindowsApps",
        @"C:\Program Files (x86)\Microsoft",
        @"C:\Program Files\Microsoft"
    ];

    private static readonly HashSet<string> WindowsBinaries = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe",
        "securityhealthsystray.exe",
        "securityhealthservice.exe",
        "ctfmon.exe",
        "sihost.exe",
        "taskhostw.exe",
        "userinit.exe",
        "logonui.exe",
        "dwm.exe"
    };

    public static bool IsTrusted(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var expanded = CommandLinePath.Expand(path);
        if (string.IsNullOrWhiteSpace(expanded))
            return false;

        var lower = expanded.ToLowerInvariant();
        var name = lower[(lower.LastIndexOf('\\') + 1)..];

        if (WindowsBinaries.Contains(name))
            return true;

        foreach (var prefix in TrustedPrefixes)
        {
            if (lower.StartsWith(prefix.ToLowerInvariant(), StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
