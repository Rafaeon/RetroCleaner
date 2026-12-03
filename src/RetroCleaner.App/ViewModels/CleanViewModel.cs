using System.Collections.ObjectModel;
using System.ComponentModel;
using RetroCleaner.App.Utilities;
using RetroCleaner.Core.Cleaning;
using RetroCleaner.Core.Elevation;
using RetroCleaner.Core.Targets;
using RetroCleaner.Core.Utilities;

namespace RetroCleaner.App.ViewModels;

public sealed class TargetRow : ObservableObject
{
    private bool _isSelected;

    public TargetRow(CleanTarget target, bool isSelected)
    {
        Target = target;
        _isSelected = isSelected;
    }

    public CleanTarget Target { get; }
    public string Name => Target.Name;
    public string Description => Target.Description;
    public bool RequiresAdmin => Target.RequiresAdmin;
    public string Meta => BuildMeta();

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    private string BuildMeta()
    {
        var parts = new List<string>();
        if (Target.RequiresAdmin)
            parts.Add("ADMIN");
        if (Target.MinAgeHours > 0)
            parts.Add($">{Target.MinAgeHours:0}h");
        if (parts.Count == 0)
            parts.Add("LIVRE");
        return string.Join(" · ", parts);
    }
}

public sealed class ResultRow
{
    public ResultRow(string name, int items, string sizeText, string status)
    {
        Name = name;
        ItemsText = items.ToString();
        SizeText = sizeText;
        Status = status;
    }

    public string Name { get; }
    public string ItemsText { get; }
    public string SizeText { get; }
    public string Status { get; }
}

public sealed class CleanViewModel : ObservableObject
{
    private sealed record PartialProgress(
        int Index, string TargetName, int Processed, int Total, long FreedBytes);

    private bool _isBusy;
    private double _progress;
    private string _statusLine = "PRONTO";
    private string _totalLabel = "POTENCIAL";
    private string _totalValue = "—";
    private CancellationTokenSource? _cts;
    private long _committedBytes;
    private int _completed;
    private int _runId;
    private string? _currentTargetId;
    private PartialProgress? _partial;

    public CleanViewModel()
    {
        IsAdmin = Cleaner.IsAdmin();

        foreach (var target in CleanTargets.Build())
        {
            var row = new TargetRow(target, isSelected: !target.RequiresAdmin || IsAdmin);
            row.PropertyChanged += OnTargetRowChanged;
            Targets.Add(row);
        }
    }

    public ObservableCollection<TargetRow> Targets { get; } = new();
    public ObservableCollection<ResultRow> Results { get; } = new();

    public bool IsAdmin { get; }
    public string AdminBadge => IsAdmin ? "ADMIN" : "USUÁRIO";

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
                OnPropertyChanged(nameof(IsIdle));
        }
    }

    public bool IsIdle => !IsBusy;

    /// <summary>True enquanto a operação em andamento é uma limpeza (e não uma varredura).</summary>
    public bool IsApplying { get; private set; }

    /// <summary>Quantidade selecionada, já no formato usado no modal de confirmação.</summary>
    public string SelectedSummary => $"{SelectedCount} {(SelectedCount == 1 ? "ALVO" : "ALVOS")}";

    /// <summary>Total estimado pelo último scan, se houver um disponível.</summary>
    public bool HasPotential => TotalLabel == "POTENCIAL" && TotalValue != "—";

    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    public string StatusLine
    {
        get => _statusLine;
        private set => SetProperty(ref _statusLine, value);
    }

    public string TotalLabel
    {
        get => _totalLabel;
        private set => SetProperty(ref _totalLabel, value);
    }

    public string TotalValue
    {
        get => _totalValue;
        private set => SetProperty(ref _totalValue, value);
    }

    public bool HasResults => Results.Count > 0;

    public int SelectedCount => Targets.Count(t => t.IsSelected);

    public void SelectAll()
    {
        foreach (var target in Targets)
            target.IsSelected = true;
    }

    public void SelectNone()
    {
        foreach (var target in Targets)
            target.IsSelected = false;
    }

    public void Cancel() => _cts?.Cancel();

    public void ReportSelectionRequired() => StatusLine = "SELECIONE AO MENOS UM ALVO";

    public Task ScanAsync() => RunAsync(apply: false);

    public Task ApplyAsync() => RunAsync(apply: true);

    private async Task RunAsync(bool apply)
    {
        if (IsBusy)
            return;

        var selected = Targets.Where(t => t.IsSelected).Select(t => t.Target).ToList();
        if (selected.Count == 0)
        {
            StatusLine = "SELECIONE AO MENOS UM ALVO";
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        int runId = ++_runId;

        IsApplying = apply;
        IsBusy = true;
        StatusLine = apply ? "PREPARANDO LIMPEZA..." : "PREPARANDO VARREDURA...";
        Results.Clear();
        OnPropertyChanged(nameof(HasResults));
        Progress = 0;
        TotalLabel = apply ? "LIBERADO" : "POTENCIAL";
        TotalValue = "—";

        long totalBytes = 0;
        string verb = apply ? "LIMPANDO" : "VARRENDO";
        _committedBytes = 0;
        _completed = 0;
        _currentTargetId = null;
        _partial = null;

        var indexById = selected
            .Select((target, index) => (target.Id, index))
            .ToDictionary(x => x.Id, x => x.index, StringComparer.OrdinalIgnoreCase);

        var targetById = selected.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        var rows = new ResultRow?[selected.Count];

        void RefreshResults()
        {
            Results.Clear();
            foreach (var row in rows)
            {
                if (row is not null)
                    Results.Add(row);
            }

            OnPropertyChanged(nameof(HasResults));
        }

        void PlaceRow(int index, ResultRow row)
        {
            rows[index] = row;
            RefreshResults();
        }

        void Advance(long bytes)
        {
            _partial = null;
            totalBytes += bytes;
            _committedBytes = totalBytes;
            _completed++;
            Progress = (double)_completed / selected.Count;
            TotalValue = BytesFormatter.Format(totalBytes);
        }

        void HandleProgress(CleanProgress progress)
        {
            // O Progress<T> entrega via dispatcher: um callback atrasado pode chegar
            // depois de o alvo terminar. Ignora se não é mais o alvo atual.
            if (!IsBusy || runId != _runId || _currentTargetId != progress.Target.Id)
                return;

            _partial = new PartialProgress(
                indexById[progress.Target.Id],
                progress.Target.Name,
                progress.Processed,
                progress.Total,
                progress.FreedBytes);

            Progress = ((double)_completed + progress.Fraction) / selected.Count;
            TotalValue = BytesFormatter.Format(_committedBytes + progress.FreedBytes);
            StatusLine = $"LIMPANDO {progress.Target.Name.ToUpperInvariant()} {progress.Processed}/{progress.Total}";
        }

        var elevatedDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void HandleElevatedLine(CleanJournalLine line)
        {
            if (!IsBusy || runId != _runId || line.TargetId is null
                || !targetById.TryGetValue(line.TargetId, out var target))
            {
                return;
            }

            if (line.Type == "progress")
            {
                double fraction = line.Total > 0 ? (double)line.Processed / line.Total : 0;
                _partial = new PartialProgress(
                    indexById[target.Id],
                    target.Name,
                    line.Processed,
                    line.Total,
                    line.FreedBytes);

                Progress = ((double)_completed + fraction) / selected.Count;
                TotalValue = BytesFormatter.Format(_committedBytes + line.FreedBytes);
                StatusLine = $"{verb} {target.Name.ToUpperInvariant()} {line.Processed}/{line.Total}";
            }
            else if (line.Type == "result")
            {
                elevatedDone.Add(target.Id);

                int count = apply ? line.Deleted : line.Items;
                PlaceRow(indexById[target.Id], new ResultRow(
                    target.Name,
                    count,
                    BytesFormatter.Format(apply ? line.FreedBytes : line.TotalBytes),
                    Describe(line.SkippedReason, line.Errors?.Length ?? 0, count, apply)));

                Advance(apply ? line.FreedBytes : line.TotalBytes);
            }
        }

        void AddPartialRow()
        {
            if (_partial is not { Total: > 0 } partial || partial.Processed >= partial.Total)
                return;

            PlaceRow(partial.Index, new ResultRow(
                partial.TargetName,
                partial.Processed,
                BytesFormatter.Format(partial.FreedBytes),
                "CANCELADO"));

            TotalValue = BytesFormatter.Format(_committedBytes + partial.FreedBytes);
        }

        try
        {
            // Alvos administrativos vão para um worker elevado (um único UAC) antes de
            // qualquer alteração local: se o usuário cancelar o UAC, nada foi tocado.
            var elevatedTargets = IsAdmin
                ? Array.Empty<CleanTarget>()
                : selected.Where(t => t.RequiresAdmin).ToArray();

            var localTargets = IsAdmin
                ? selected
                : selected.Where(t => !t.RequiresAdmin).ToList();

            bool elevatedFailed = false;

            if (elevatedTargets.Length > 0)
            {
                StatusLine = "SOLICITANDO ADMINISTRADOR...";
                IProgress<CleanJournalLine> elevatedLines =
                    new Progress<CleanJournalLine>(HandleElevatedLine);

                var run = await ElevatedCleanClient.RunAsync(
                    Environment.ProcessPath,
                    elevatedTargets.Select(t => t.Id).ToArray(),
                    dryRun: !apply,
                    onLine: line => elevatedLines.Report(line),
                    cancellationToken: token);

                if (!IsBusy || runId != _runId)
                    return;

                if (run.ElevationCancelled)
                {
                    StatusLine = "ELEVAÇÃO CANCELADA";
                    return;
                }

                if (run.Cancelled || token.IsCancellationRequested)
                {
                    AddPartialRow();
                    StatusLine = "CANCELADO";
                    return;
                }

                if (run.Error is not null)
                    elevatedFailed = true;

                // Alvos elevados sem resultado ficam explícitos em vez de sumirem da lista.
                foreach (var target in elevatedTargets)
                {
                    if (elevatedDone.Contains(target.Id))
                        continue;

                    PlaceRow(indexById[target.Id], new ResultRow(target.Name, 0, "—", "ELEVAÇÃO FALHOU"));
                    elevatedFailed = true;
                }
            }

            foreach (var target in localTargets)
            {
                token.ThrowIfCancellationRequested();

                int index = indexById[target.Id];
                _currentTargetId = target.Id;
                StatusLine = $"{verb} {target.Name.ToUpperInvariant()}";

                IProgress<CleanProgress>? reporter = apply
                    ? new Progress<CleanProgress>(HandleProgress)
                    : null;

                var result = await Task.Run(
                    () => Cleaner.RunClean(
                        new[] { target },
                        dryRun: !apply,
                        cancellationToken: token,
                        progress: reporter).Results[0],
                    token);

                _currentTargetId = null;

                int count = apply ? result.Deleted : result.Items.Count;
                PlaceRow(index, new ResultRow(
                    result.Target.Name,
                    count,
                    BytesFormatter.Format(apply ? result.FreedBytes : result.TotalBytes),
                    Describe(result.SkippedReason, result.Errors.Count, count, apply)));

                Advance(apply ? result.FreedBytes : result.TotalBytes);
            }

            StatusLine = elevatedFailed
                ? "CONCLUÍDO COM ERROS"
                : apply ? "LIMPEZA CONCLUÍDA" : "VARREDURA CONCLUÍDA";
        }
        catch (OperationCanceledException)
        {
            AddPartialRow();
            StatusLine = "CANCELADO";
        }
        catch (Exception ex)
        {
            StatusLine = $"ERRO: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            _currentTargetId = null;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private static string Describe(string? skippedReason, int errors, int count, bool apply)
    {
        if (skippedReason is not null)
            return skippedReason.Contains("admin", StringComparison.OrdinalIgnoreCase)
                ? "ADMIN NECESSÁRIO"
                : "PULADO";

        if (errors > 0)
            return $"{errors} ERRO(S)";

        if (apply)
            return count == 0 ? "NADA A FAZER" : "OK";

        return count == 0 ? "LIMPO" : "PRONTO";
    }

    private void OnTargetRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TargetRow.IsSelected))
            OnPropertyChanged(nameof(SelectedCount));
    }
}
