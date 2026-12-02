using RetroCleaner.Core.Startup.Collectors;

namespace RetroCleaner.Core.Startup;

/// <summary>
/// Orquestrador do canal 04 (Startup): coleta Run/RunOnce, pastas Startup,
/// tarefas de logon e Winlogon, resolve alvos e classifica risco.
/// </summary>
public static class StartupScanner
{
    public static StartupReport Scan(
        StartupScanOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new StartupScanOptions();
        cancellationToken.ThrowIfCancellationRequested();

        var wanted = options.Only is not null
            ? new HashSet<StartupSource>(options.Only)
            : new HashSet<StartupSource>(Enum.GetValues<StartupSource>());
        if (options.Exclude is not null)
            wanted.ExceptWith(options.Exclude);

        var report = new StartupReport();
        var candidates = new List<StartupCandidate>();

        if (wanted.Contains(StartupSource.RegistryRun)
            || wanted.Contains(StartupSource.RegistryRunOnce))
        {
            try
            {
                var reader = options.RegistryReader
                    ?? (() => RegistryRunCollector.Collect(report.Errors));
                candidates.AddRange(reader());
            }
            catch (Exception ex)
            {
                report.Errors.Add($"registro: {ex.Message}");
            }
        }

        if (wanted.Contains(StartupSource.Winlogon))
        {
            try
            {
                var reader = options.WinlogonReader
                    ?? (() => WinlogonCollector.Collect(report.Errors));
                candidates.AddRange(reader());
            }
            catch (Exception ex)
            {
                report.Errors.Add($"winlogon: {ex.Message}");
            }
        }

        if (wanted.Contains(StartupSource.StartupFolder))
        {
            var folders = options.StartupFolders ?? DefaultStartupFolders();
            candidates.AddRange(StartupFolderCollector.Collect(folders, report.Errors));
        }

        if (wanted.Contains(StartupSource.ScheduledTask))
        {
            var (entries, errors) = StartupTaskCollector.Collect(
                options.TaskScriptRunner, cancellationToken);
            candidates.AddRange(entries);
            report.Errors.AddRange(errors);
        }

        var filtered = candidates
            .Where(c => wanted.Contains(c.Source))
            .ToList();

        report.Scanned = filtered.Count;

        foreach (var candidate in filtered)
        {
            cancellationToken.ThrowIfCancellationRequested();
            report.Entries.Add(StartupEvaluator.Evaluate(
                candidate,
                options.ShortcutResolver,
                options.SignerReader));
        }

        SortEntries(report.Entries);
        report.FinishedAt = DateTime.UtcNow;
        return report;
    }

    /// <summary>Maior risco primeiro; depois origem e nome.</summary>
    public static void SortEntries(List<StartupEntry> entries)
    {
        entries.Sort((a, b) =>
        {
            int compare = b.Risk.CompareTo(a.Risk);
            if (compare != 0)
                return compare;

            compare = a.Source.CompareTo(b.Source);
            if (compare != 0)
                return compare;

            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static IReadOnlyList<string> DefaultStartupFolders() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
    ];
}
