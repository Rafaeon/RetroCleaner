using RetroCleaner.Core.Residuals.Support;
using RetroCleaner.Core.Support;

namespace RetroCleaner.Core.Startup.Collectors;

/// <summary>
/// Tarefas agendadas com gatilho de logon/boot. Ignora as tarefas internas
/// do Windows (\Microsoft\) para não afogar o relatório em ruído.
/// </summary>
public static class StartupTaskCollector
{
    private const string QueryScript = """
        Get-ScheduledTask | Where-Object {
          $_.State -ne 'Disabled' -and
          ($_.Triggers | Where-Object {
            $_.CimClass.CimClassName -in @('MSFT_TaskLogonTrigger','MSFT_TaskBootTrigger')
          })
        } | ForEach-Object {
          $a = $_.Actions | Select-Object -First 1
          [PSCustomObject]@{
            TaskName  = $_.TaskName
            TaskPath  = $_.TaskPath
            Execute   = $a.Execute
            Arguments = $a.Arguments
          }
        } | ConvertTo-Csv -NoTypeInformation
        """;

    public static (List<StartupCandidate> Entries, List<string> Errors) Collect(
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
            errors.Add($"não foi possível enumerar tarefas de logon: {ex.Message}");
            return (new List<StartupCandidate>(), errors);
        }

        var entries = Parse(output);
        if (entries.Count == 0 && string.IsNullOrWhiteSpace(output))
            errors.Add("não foi possível enumerar tarefas de logon");

        return (entries, errors);
    }

    public static List<StartupCandidate> Parse(string? csv)
    {
        var entries = new List<StartupCandidate>();
        var rows = CsvTable.Parse(csv);
        if (rows.Count < 2)
            return entries;

        var header = rows[0];
        int nameIndex = IndexOf(header, "TaskName");
        int pathIndex = IndexOf(header, "TaskPath");
        int executeIndex = IndexOf(header, "Execute");
        int argumentsIndex = IndexOf(header, "Arguments");

        if (nameIndex < 0 || executeIndex < 0)
            return entries;

        foreach (var fields in rows.Skip(1))
        {
            var name = Field(fields, nameIndex);
            var path = Field(fields, pathIndex);
            var execute = Field(fields, executeIndex);
            var arguments = Field(fields, argumentsIndex);

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(execute))
                continue;

            if (path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase))
                continue;

            var command = string.IsNullOrWhiteSpace(arguments)
                ? execute
                : $"{execute} {arguments}";

            entries.Add(new StartupCandidate(
                name,
                command,
                StartupSource.ScheduledTask,
                path + name));
        }

        return entries;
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
