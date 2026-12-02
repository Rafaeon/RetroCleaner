using RetroCleaner.Core.Residuals.Support;
using RetroCleaner.Core.Support;

namespace RetroCleaner.Core.Residuals.Collectors;

public sealed record ScheduledTaskEntry(string TaskName, string TaskPath, string Execute);

/// <summary>
/// Tarefas agendadas ativas que apontam para um executável inexistente.
/// Port de find_broken_tasks do CLICleaner v1 (Get-ScheduledTask + CSV).
/// </summary>
public static class ScheduledTaskCollector
{
    private const string QueryScript = """
        Get-ScheduledTask | Where-Object { $_.State -ne 'Disabled' } | ForEach-Object {
          $a = $_.Actions | Select-Object -First 1
          [PSCustomObject]@{
            TaskName = $_.TaskName
            TaskPath = $_.TaskPath
            Execute  = $a.Execute
          }
        } | ConvertTo-Csv -NoTypeInformation
        """;

    public static (List<ResidueItem> Items, int Scanned, List<string> Errors) Scan(
        Func<string>? runScript = null,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        string output;

        try
        {
            output = runScript is null
                ? PowerShellRunner.Run(QueryScript, TimeSpan.FromSeconds(60), cancellationToken)
                : runScript();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            errors.Add($"não foi possível enumerar tarefas: {ex.Message}");
            return (new List<ResidueItem>(), 0, errors);
        }

        var rows = ParseCsv(output);
        if (rows.Count == 0)
        {
            errors.Add("não foi possível enumerar tarefas");
            return (new List<ResidueItem>(), 0, errors);
        }

        var items = new List<ResidueItem>();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = Evaluate(row);
            if (item is not null)
                items.Add(item);
        }

        return (items, rows.Count, errors);
    }

    public static List<ScheduledTaskEntry> ParseCsv(string? csv)
    {
        var result = new List<ScheduledTaskEntry>();
        if (string.IsNullOrWhiteSpace(csv))
            return result;

        var rows = CsvTable.Parse(csv);
        if (rows.Count < 2)
            return result;

        var header = rows[0];
        int nameIndex = IndexOf(header, "TaskName");
        int pathIndex = IndexOf(header, "TaskPath");
        int executeIndex = IndexOf(header, "Execute");

        if (nameIndex < 0 || executeIndex < 0)
            return result;

        foreach (var fields in rows.Skip(1))
        {
            var name = Field(fields, nameIndex);
            var path = pathIndex >= 0 ? Field(fields, pathIndex) : "";
            var execute = Field(fields, executeIndex);

            if (string.IsNullOrWhiteSpace(name))
                continue;

            result.Add(new ScheduledTaskEntry(name, path, execute));
        }

        return result;
    }

    public static ResidueItem? Evaluate(ScheduledTaskEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.TaskName)
            || string.IsNullOrWhiteSpace(entry.Execute))
        {
            return null;
        }

        // Tarefas do próprio Windows não são resíduo de terceiros.
        if (entry.TaskPath.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase))
            return null;

        var path = CommandLinePath.Extract(entry.Execute);
        if (!ResiduePaths.IsRooted(path))
            return null;

        if (ResiduePaths.Exists(path))
            return null;

        if (TrustedPaths.IsTrusted(path))
            return null;

        return new ResidueItem(
            ResidueKind.ScheduledTask,
            entry.TaskName,
            path,
            $"tarefa {entry.TaskPath}{entry.TaskName} aponta para arquivo inexistente",
            sizeBytes: 0,
            safeToDelete: false,
            note: "remova com taskschd.msc ou Unregister-ScheduledTask");
    }

    private static int IndexOf(List<string> header, string name)
    {
        for (int i = 0; i < header.Count; i++)
        {
            if (string.Equals(header[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private static string Field(List<string> fields, int index) =>
        index >= 0 && index < fields.Count ? fields[index].Trim() : "";
}
