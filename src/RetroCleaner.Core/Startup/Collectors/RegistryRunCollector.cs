using Microsoft.Win32;

namespace RetroCleaner.Core.Startup.Collectors;

/// <summary>
/// Lê as chaves Run/RunOnce do usuário e da máquina (incluindo WOW6432Node).
/// Port de check_autostart do CLICleaner v1 (audit/collectors.py).
/// </summary>
public static class RegistryRunCollector
{
    private static readonly (RegistryHive Hive, RegistryView View, string SubKey,
        StartupSource Source, string Label)[] Sources =
    [
        (RegistryHive.CurrentUser, RegistryView.Default,
            @"Software\Microsoft\Windows\CurrentVersion\Run",
            StartupSource.RegistryRun, @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run"),
        (RegistryHive.CurrentUser, RegistryView.Default,
            @"Software\Microsoft\Windows\CurrentVersion\RunOnce",
            StartupSource.RegistryRunOnce, @"HKCU\Software\Microsoft\Windows\CurrentVersion\RunOnce"),
        (RegistryHive.LocalMachine, RegistryView.Registry64,
            @"Software\Microsoft\Windows\CurrentVersion\Run",
            StartupSource.RegistryRun, @"HKLM\Software\Microsoft\Windows\CurrentVersion\Run"),
        (RegistryHive.LocalMachine, RegistryView.Registry64,
            @"Software\Microsoft\Windows\CurrentVersion\RunOnce",
            StartupSource.RegistryRunOnce, @"HKLM\Software\Microsoft\Windows\CurrentVersion\RunOnce"),
        (RegistryHive.LocalMachine, RegistryView.Registry64,
            @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
            StartupSource.RegistryRun,
            @"HKLM\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"),
        (RegistryHive.LocalMachine, RegistryView.Registry64,
            @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce",
            StartupSource.RegistryRunOnce,
            @"HKLM\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce")
    ];

    public static IReadOnlyList<StartupCandidate> Collect(List<string>? errors = null)
    {
        var entries = new List<StartupCandidate>();

        foreach (var (hive, view, subKey, source, label) in Sources)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var key = baseKey.OpenSubKey(subKey);
                if (key is null)
                    continue;

                foreach (var name in key.GetValueNames())
                {
                    try
                    {
                        var value = key.GetValue(name)?.ToString();
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(value))
                            continue;

                        entries.Add(new StartupCandidate(name, value, source, label));
                    }
                    catch (Exception ex)
                    {
                        errors?.Add($"{label}\\{name}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                errors?.Add($"{label}: {ex.Message}");
            }
        }

        return entries;
    }
}
