namespace RetroCleaner.Core.Elevation;

using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

/// <summary>Resultado de uma execução no processo elevado.</summary>
public sealed class ElevatedRunResult
{
    /// <summary>O processo chegou a ser iniciado (UAC aceito).</summary>
    public bool Started { get; internal set; }

    /// <summary>O usuário cancelou o UAC; nada foi executado.</summary>
    public bool ElevationCancelled { get; internal set; }

    /// <summary>O worker gravou a linha final do journal.</summary>
    public bool Finished { get; internal set; }

    /// <summary>A limpeza foi interrompida pelo cancelamento do app.</summary>
    public bool Cancelled { get; internal set; }

    /// <summary>Erro de inicialização ou do próprio worker.</summary>
    public string? Error { get; internal set; }

    /// <summary>Resultado por alvo concluído.</summary>
    public List<CleanJournalLine> Results { get; } = new();

    /// <summary>Último progresso recebido (usado para o resultado parcial ao cancelar).</summary>
    public CleanJournalLine? LastProgress { get; internal set; }
}

/// <summary>
/// Inicia o worker elevado via UAC (um único pedido), acompanha o journal em tempo
/// real e devolve progresso/resultado para a UI. Os alvos de usuário continuam sendo
/// limpos no processo normal; só os alvos administrativos passam por aqui.
/// </summary>
public static class ElevatedCleanClient
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>Tempo que o worker tem para terminar depois de receber o cancelamento.</summary>
    private static readonly TimeSpan CancelGrace = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Executa os alvos no processo elevado. <paramref name="onLine"/> recebe cada
    /// linha do journal (progresso, resultado, etc.) na thread de leitura; a UI deve
    /// despachar para o seu próprio contexto.
    /// </summary>
    public static Task<ElevatedRunResult> RunAsync(
        string? executablePath,
        IReadOnlyList<string> ids,
        bool dryRun,
        Action<CleanJournalLine>? onLine,
        CancellationToken cancellationToken) =>
        RunAsync(executablePath, ids, dryRun, onLine, cancellationToken, workDir: null, DefaultLaunch);

    /// <summary>Seam de teste: permite trocar o diretório de trabalho e o launcher.</summary>
    internal static Task<ElevatedRunResult> RunAsync(
        string? executablePath,
        IReadOnlyList<string> ids,
        bool dryRun,
        Action<CleanJournalLine>? onLine,
        CancellationToken cancellationToken,
        string? workDir,
        Func<ProcessStartInfo, Process?> launcher) =>
        Task.Run(() => RunCoreAsync(
            executablePath, ids, dryRun, onLine, cancellationToken, workDir, launcher));

    private static Process? DefaultLaunch(ProcessStartInfo info) => Process.Start(info);

    private static async Task<ElevatedRunResult> RunCoreAsync(
        string? executablePath,
        IReadOnlyList<string> ids,
        bool dryRun,
        Action<CleanJournalLine>? onLine,
        CancellationToken cancellationToken,
        string? workDir,
        Func<ProcessStartInfo, Process?> launcher)
    {
        var run = new ElevatedRunResult();

        if (string.IsNullOrEmpty(executablePath))
        {
            run.Error = "Não foi possível localizar o executável do app.";
            return run;
        }

        workDir ??= Path.Combine(
            Path.GetTempPath(), "RetroCleaner", "elevation", Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(workDir);
            string requestPath = Path.Combine(workDir, "request.json");
            string journalPath = Path.Combine(workDir, "journal.ndjson");
            string cancelPath = Path.Combine(workDir, "cancel.flag");

            var request = new CleanWorkerRequest(ids.ToArray(), dryRun);
            File.WriteAllText(
                requestPath, JsonSerializer.Serialize(request, ElevationProtocol.JsonOptions));

            Process process;
            try
            {
                process = launcher(new ProcessStartInfo(executablePath)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WorkingDirectory = AppContext.BaseDirectory,
                    Arguments = string.Join(
                        ' ',
                        ElevationProtocol.WorkerSwitch,
                        ElevationProtocol.Quote(requestPath),
                        ElevationProtocol.Quote(journalPath),
                        ElevationProtocol.Quote(cancelPath))
                }) ?? throw new InvalidOperationException("O Windows não iniciou o processo elevado.");
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                run.ElevationCancelled = true;
                return run;
            }
            catch (Exception ex)
            {
                run.Error = ex.Message;
                return run;
            }

            using (process)
            {
                run.Started = true;
                var reader = new JournalReader(journalPath);
                DateTime? cancelAt = null;

                using var registration = cancellationToken.Register(() =>
                {
                    try
                    {
                        File.WriteAllText(cancelPath, "1");
                    }
                    catch
                    {
                        // o worker termina o lote atual e o app segue esperando
                    }
                });

                while (true)
                {
                    Apply(reader.Drain(), run, onLine);

                    if (process.HasExited)
                    {
                        Apply(reader.Drain(), run, onLine);
                        break;
                    }

                    if (cancellationToken.IsCancellationRequested)
                    {
                        cancelAt ??= DateTime.UtcNow;
                        if (DateTime.UtcNow - cancelAt >= CancelGrace)
                        {
                            try
                            {
                                process.Kill(entireProcessTree: true);
                            }
                            catch
                            {
                                // já saiu
                            }

                            break;
                        }
                    }

                    await Task.Delay(PollInterval).ConfigureAwait(false);
                }

                if (cancellationToken.IsCancellationRequested && !run.Finished)
                    run.Cancelled = true;

                if (!run.Finished && run.Error is null && !run.Cancelled)
                    run.Error = $"O processo elevado terminou sem concluir (código {process.ExitCode}).";
            }

            return run;
        }
        catch (Exception ex)
        {
            run.Error = ex.Message;
            return run;
        }
        finally
        {
            try
            {
                if (Directory.Exists(workDir))
                    Directory.Delete(workDir, recursive: true);
            }
            catch
            {
                // pasta temporária: o Windows limpa depois
            }
        }
    }

    private static void Apply(
        IReadOnlyList<CleanJournalLine> lines,
        ElevatedRunResult run,
        Action<CleanJournalLine>? onLine)
    {
        foreach (var line in lines)
        {
            switch (line.Type)
            {
                case "progress":
                    run.LastProgress = line;
                    break;
                case "result":
                    run.Results.Add(line);
                    break;
                case "done":
                    run.Finished = true;
                    run.Cancelled = line.Cancelled;
                    break;
                case "error":
                    run.Error = line.Error ?? "Erro no processo elevado.";
                    break;
            }

            onLine?.Invoke(line);
        }
    }
}
