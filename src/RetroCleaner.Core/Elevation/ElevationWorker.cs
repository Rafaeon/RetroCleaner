namespace RetroCleaner.Core.Elevation;

using System.Text.Json;
using RetroCleaner.Core.Cleaning;
using RetroCleaner.Core.Targets;

/// <summary>
/// Executa a limpeza dentro do processo elevado. O app inicia o próprio executável
/// com <see cref="ElevationProtocol.WorkerSwitch"/> e UAC; o worker não cria janela,
/// limpa os alvos pedidos e grava tudo no journal.
/// </summary>
public static class ElevationWorker
{
    public static int Run(string[] args)
    {
        string? journalPath = args.Length > 2 ? args[2] : null;

        if (args.Length < 4)
        {
            AppendError(journalPath, "Argumentos do worker de elevação inválidos.");
            return 1;
        }

        string requestPath = args[1];
        string cancelPath = args[3];

        try
        {
            var json = File.ReadAllText(requestPath);
            var request = JsonSerializer.Deserialize<CleanWorkerRequest>(
                json, ElevationProtocol.JsonOptions);

            if (request is null || request.Ids.Length == 0)
            {
                AppendError(journalPath, "Pedido de limpeza vazio.");
                return 1;
            }

            using var journal = new JournalWriter(journalPath!);
            return RunCore(request, journal, cancelPath, CleanTargets.Build(), Cleaner.IsAdmin());
        }
        catch (Exception ex)
        {
            AppendError(journalPath, ex.ToString());
            return 1;
        }
    }

    /// <summary>Núcleo testável: recebe os alvos disponíveis e o estado de elevação.</summary>
    internal static int RunCore(
        CleanWorkerRequest request,
        JournalWriter journal,
        string cancelPath,
        IReadOnlyList<CleanTarget> available,
        bool isAdmin)
    {
        var byId = available.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        var selected = request.Ids
            .Where(byId.ContainsKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(id => byId[id])
            .ToList();

        if (selected.Count == 0)
        {
            journal.Error("Nenhum alvo conhecido no pedido.");
            journal.Done(cancelled: false);
            return 1;
        }

        using var cts = new CancellationTokenSource();
        using var watcher = new Timer(_ =>
        {
            try
            {
                if (File.Exists(cancelPath))
                    cts.Cancel();
            }
            catch
            {
                // sem acesso ao flag: segue limpando
            }
        }, null, 100, 150);

        try
        {
            var report = Cleaner.RunClean(
                selected,
                dryRun: request.DryRun,
                admin: isAdmin,
                cancellationToken: cts.Token,
                progress: new InlineProgress<CleanProgress>(journal.Progress));

            foreach (var result in report.Results)
                journal.Result(result);

            journal.Done(cancelled: false);
            return 0;
        }
        catch (OperationCanceledException)
        {
            // O app usa a última linha de progresso para mostrar o resultado parcial.
            journal.Done(cancelled: true);
            return 0;
        }
    }

    private static void AppendError(string? journalPath, string message)
    {
        if (string.IsNullOrEmpty(journalPath))
            return;

        try
        {
            var directory = Path.GetDirectoryName(journalPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var line = JsonSerializer.Serialize(
                new CleanJournalLine { Type = "error", Error = message },
                ElevationProtocol.JsonOptions);

            File.AppendAllText(journalPath, line + Environment.NewLine);
        }
        catch
        {
            // último recurso: não há como reportar
        }
    }
}
