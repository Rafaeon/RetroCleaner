using Microsoft.Win32;

namespace RetroCleaner.Core.Startup.Collectors;

/// <summary>
/// Valores Shell e Userinit do Winlogon — pontos clássicos de persistência.
/// Port de check_autostart do CLICleaner v1.
/// </summary>
public static class WinlogonCollector
{
    private const string SubKey = @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon";
    private static readonly string[] ValueNames = ["Shell", "Userinit"];

    public static IReadOnlyList<StartupCandidate> Collect(List<string>? errors = null)
    {
        var entries = new List<StartupCandidate>();

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(SubKey);
            if (key is null)
                return entries;

            foreach (var valueName in ValueNames)
            {
                try
                {
                    var value = key.GetValue(valueName)?.ToString();
                    if (string.IsNullOrWhiteSpace(value))
                        continue;

                    entries.Add(new StartupCandidate(
                        valueName,
                        value,
                        StartupSource.Winlogon,
                        @"HKLM\" + SubKey));
                }
                catch (Exception ex)
                {
                    errors?.Add($@"HKLM\{SubKey}\{valueName}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            errors?.Add($@"HKLM\{SubKey}: {ex.Message}");
        }

        return entries;
    }
}
