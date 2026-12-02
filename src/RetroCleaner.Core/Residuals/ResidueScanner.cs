using RetroCleaner.Core.Residuals.Collectors;
using RetroCleaner.Core.Residuals.Support;

namespace RetroCleaner.Core.Residuals;

public sealed class ResidueScanOptions
{
    /// <summary>Se informado, apenas estes tipos são varridos.</summary>
    public ISet<ResidueKind>? Only { get; init; }

    /// <summary>Tipos a ignorar.</summary>
    public ISet<ResidueKind>? Exclude { get; init; }

    /// <summary>Raízes alternativas (testes / modo portátil).</summary>
    public IReadOnlyList<string>? FolderRoots { get; init; }

    /// <summary>Runner alternativo do script de tarefas agendadas (testes).</summary>
    public Func<string>? TaskScriptRunner { get; init; }

    /// <summary>Relógio alternativo para o filtro de "uso recente" (testes).</summary>
    public DateTime? Now { get; init; }

    public int RecentDays { get; init; } = 45;
}

/// <summary>
/// Orquestrador do caçador de resíduos.
/// Port de run_residue_scan do CLICleaner v1 (residue/finder.py).
/// </summary>
public static class ResidueScanner
{
    public static ResidueReport Scan(
        ResidueScanOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new ResidueScanOptions();
        cancellationToken.ThrowIfCancellationRequested();

        var wanted = options.Only is not null
            ? new HashSet<ResidueKind>(options.Only)
            : new HashSet<ResidueKind>(Enum.GetValues<ResidueKind>());
        if (options.Exclude is not null)
            wanted.ExceptWith(options.Exclude);

        var report = new ResidueReport();

        var uninstallEntries =
            wanted.Contains(ResidueKind.Folder) || wanted.Contains(ResidueKind.UninstallEntry)
                ? UninstallEntryCollector.Enumerate(report.Errors)
                : Array.Empty<UninstallEntry>();

        var services =
            wanted.Contains(ResidueKind.Service) || wanted.Contains(ResidueKind.Folder)
                ? ServiceResidueCollector.Enumerate(report.Errors)
                : Array.Empty<ServiceEntry>();

        if (wanted.Contains(ResidueKind.Folder))
        {
            var installed = UninstallEntryCollector.CollectInstalledNames(uninstallEntries);
            var roots = options.FolderRoots ?? DefaultRoots();
            var cutoff = (options.Now ?? DateTime.UtcNow).AddDays(-options.RecentDays);
            var servicePaths = services
                .Select(s => CommandLinePath.Extract(s.ImagePath))
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToList();

            var (items, scanned, errors) = FolderResidueCollector.Scan(
                roots, installed, cutoff, servicePaths, cancellationToken);

            report.Items.AddRange(items);
            report.ScannedFolders = scanned;
            report.Errors.AddRange(errors);
        }

        if (wanted.Contains(ResidueKind.UninstallEntry))
        {
            report.ScannedEntries = uninstallEntries.Count;

            foreach (var entry in uninstallEntries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = UninstallEntryCollector.Evaluate(entry);
                if (item is not null)
                    report.Items.Add(item);
            }
        }

        if (wanted.Contains(ResidueKind.Service))
        {
            report.ScannedServices = services.Count;

            foreach (var service in services)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = ServiceResidueCollector.Evaluate(service);
                if (item is not null)
                    report.Items.Add(item);
            }
        }

        if (wanted.Contains(ResidueKind.ScheduledTask))
        {
            var (items, scanned, errors) = ScheduledTaskCollector.Scan(
                options.TaskScriptRunner, cancellationToken);

            report.Items.AddRange(items);
            report.ScannedTasks = scanned;
            report.Errors.AddRange(errors);
        }

        SortItems(report.Items);
        report.FinishedAt = DateTime.UtcNow;
        return report;
    }

    /// <summary>
    /// Seguros primeiro, depois maiores pastas, tipo e nome
    /// (mesma ordenação do v1).
    /// </summary>
    public static void SortItems(List<ResidueItem> items)
    {
        items.Sort((a, b) =>
        {
            int compare = (a.SafeToDelete ? 0 : 1).CompareTo(b.SafeToDelete ? 0 : 1);
            if (compare != 0)
                return compare;

            compare = b.SizeBytes.CompareTo(a.SizeBytes);
            if (compare != 0)
                return compare;

            compare = a.Kind.CompareTo(b.Kind);
            if (compare != 0)
                return compare;

            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static IReadOnlyList<string> DefaultRoots()
    {
        var systemDrive = Path.GetPathRoot(Environment.SystemDirectory);

        var roots = new List<string>
        {
            string.IsNullOrWhiteSpace(systemDrive) ? @"C:\" : systemDrive,
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        };

        return roots
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
