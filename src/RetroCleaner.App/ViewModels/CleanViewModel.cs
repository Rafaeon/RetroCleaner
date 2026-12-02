using System.Collections.ObjectModel;
using System.ComponentModel;
using RetroCleaner.App.Utilities;
using RetroCleaner.Core.Cleaning;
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
    private bool _isBusy;
    private double _progress;
    private string _statusLine = "PRONTO";
    private string _totalLabel = "POTENCIAL";
    private string _totalValue = "—";
    private CancellationTokenSource? _cts;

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

        IsApplying = apply;
        IsBusy = true;
        StatusLine = apply ? "PREPARANDO LIMPEZA..." : "PREPARANDO VARREDURA...";
        Results.Clear();
        OnPropertyChanged(nameof(HasResults));
        Progress = 0;
        TotalLabel = apply ? "LIBERADO" : "POTENCIAL";
        TotalValue = "—";

        long totalBytes = 0;
        int done = 0;
        string verb = apply ? "LIMPANDO" : "VARRENDO";

        try
        {
            foreach (var target in selected)
            {
                token.ThrowIfCancellationRequested();
                StatusLine = $"{verb} {target.Name.ToUpperInvariant()}";

                var result = await Task.Run(
                    () => Cleaner.RunClean(new[] { target }, dryRun: !apply).Results[0],
                    token);

                totalBytes += apply ? result.FreedBytes : result.TotalBytes;

                Results.Add(new ResultRow(
                    result.Target.Name,
                    apply ? result.Deleted : result.Items.Count,
                    BytesFormatter.Format(apply ? result.FreedBytes : result.TotalBytes),
                    Describe(result, apply)));

                OnPropertyChanged(nameof(HasResults));

                done++;
                Progress = (double)done / selected.Count;
                TotalValue = BytesFormatter.Format(totalBytes);
            }

            StatusLine = apply ? "LIMPEZA CONCLUÍDA" : "VARREDURA CONCLUÍDA";
        }
        catch (OperationCanceledException)
        {
            StatusLine = "CANCELADO";
        }
        catch (Exception ex)
        {
            StatusLine = $"ERRO: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private static string Describe(TargetResult result, bool apply)
    {
        if (result.SkippedReason is not null)
            return result.SkippedReason.Contains("admin", StringComparison.OrdinalIgnoreCase)
                ? "ADMIN NECESSÁRIO"
                : "PULADO";

        if (result.Errors.Count > 0)
            return $"{result.Errors.Count} ERRO(S)";

        if (apply)
            return result.Deleted == 0 ? "NADA A FAZER" : "OK";

        return result.Items.Count == 0 ? "LIMPO" : "PRONTO";
    }

    private void OnTargetRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TargetRow.IsSelected))
            OnPropertyChanged(nameof(SelectedCount));
    }
}
