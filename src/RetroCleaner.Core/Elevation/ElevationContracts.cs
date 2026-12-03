namespace RetroCleaner.Core.Elevation;

using System.Text.Json;
using RetroCleaner.Core.Cleaning;

/// <summary>
/// Protocolo entre o app (processo normal) e o worker elevado (o mesmo executável
/// iniciado com <c>--elevated-worker</c> via UAC). A comunicação é por arquivos:
/// o app grava o pedido, o worker grava um journal NDJSON e o app lê o journal
/// enquanto o worker limpa.
/// </summary>
public static class ElevationProtocol
{
    public const string WorkerSwitch = "--elevated-worker";

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static bool IsWorkerInvocation(IReadOnlyList<string> args) =>
        args.Count > 0 && string.Equals(args[0], WorkerSwitch, StringComparison.Ordinal);

    internal static string Quote(string path) => "\"" + path + "\"";
}

/// <summary>Pedido enviado ao worker: apenas ids de alvos conhecidos e o modo.</summary>
public sealed record CleanWorkerRequest(string[] Ids, bool DryRun);

/// <summary>
/// Linha do journal NDJSON. O worker grava progresso por lote, resultado por alvo,
/// um evento final e, se algo der errado antes disso, uma linha de erro.
/// </summary>
public sealed class CleanJournalLine
{
    public string Type { get; init; } = "progress";
    public string? TargetId { get; init; }
    public string? TargetName { get; init; }
    public int Processed { get; init; }
    public int Total { get; init; }
    public long FreedBytes { get; init; }
    public int Deleted { get; init; }
    public int Items { get; init; }
    public long TotalBytes { get; init; }
    public string[]? Errors { get; init; }
    public string? SkippedReason { get; init; }
    public bool Cancelled { get; init; }
    public string? Error { get; init; }
}

/// <summary>IProgress que chama o handler na thread do worker (sem dispatcher).</summary>
internal sealed class InlineProgress<T> : IProgress<T>
{
    private readonly Action<T> _handler;

    public InlineProgress(Action<T> handler) => _handler = handler;

    public void Report(T value) => _handler(value);
}

/// <summary>Escrita incremental do journal com flush por linha (o app lê em paralelo).</summary>
internal sealed class JournalWriter : IDisposable
{
    private readonly object _gate = new();
    private readonly StreamWriter _writer;

    public JournalWriter(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        _writer = new StreamWriter(stream) { AutoFlush = true };
    }

    public void Progress(CleanProgress progress) => Write(new CleanJournalLine
    {
        Type = "progress",
        TargetId = progress.Target.Id,
        TargetName = progress.Target.Name,
        Processed = progress.Processed,
        Total = progress.Total,
        FreedBytes = progress.FreedBytes
    });

    public void Result(TargetResult result) => Write(new CleanJournalLine
    {
        Type = "result",
        TargetId = result.Target.Id,
        TargetName = result.Target.Name,
        Deleted = result.Deleted,
        FreedBytes = result.FreedBytes,
        Items = result.Items.Count,
        TotalBytes = result.TotalBytes,
        Errors = result.Errors.Count == 0 ? null : result.Errors.ToArray(),
        SkippedReason = result.SkippedReason
    });

    public void Done(bool cancelled) => Write(new CleanJournalLine
    {
        Type = "done",
        Cancelled = cancelled
    });

    public void Error(string message) => Write(new CleanJournalLine
    {
        Type = "error",
        Error = message
    });

    private void Write(CleanJournalLine line)
    {
        lock (_gate)
        {
            _writer.WriteLine(JsonSerializer.Serialize(line, ElevationProtocol.JsonOptions));
        }
    }

    public void Dispose() => _writer.Dispose();
}

/// <summary>
/// Leitor incremental do journal. Só entrega linhas completas (terminadas em '\n'):
/// uma linha parcialmente gravada fica para a próxima leitura.
/// </summary>
internal sealed class JournalReader
{
    private readonly string _path;
    private int _seen;

    public JournalReader(string path) => _path = path;

    public IReadOnlyList<CleanJournalLine> Drain()
    {
        string text;
        try
        {
            if (!File.Exists(_path))
                return Array.Empty<CleanJournalLine>();

            using var stream = new FileStream(
                _path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            text = reader.ReadToEnd();
        }
        catch (IOException)
        {
            return Array.Empty<CleanJournalLine>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<CleanJournalLine>();
        }

        if (text.Length == 0)
            return Array.Empty<CleanJournalLine>();

        var lines = text.Split('\n');
        var complete = text.EndsWith('\n') ? lines.Length : lines.Length - 1;
        var parsed = new List<CleanJournalLine>(Math.Max(0, complete - _seen));

        for (int i = Math.Min(_seen, complete); i < complete; i++)
        {
            var raw = lines[i].TrimEnd('\r');
            if (raw.Length == 0)
                continue;

            try
            {
                var line = JsonSerializer.Deserialize<CleanJournalLine>(raw, ElevationProtocol.JsonOptions);
                if (line is not null)
                    parsed.Add(line);
            }
            catch (JsonException)
            {
                // linha corrompida: ignora e continua (o journal nunca deve corromper)
            }
        }

        _seen = complete;
        return parsed;
    }
}
