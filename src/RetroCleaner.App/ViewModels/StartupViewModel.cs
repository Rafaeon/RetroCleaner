using System.Collections.ObjectModel;
using RetroCleaner.App.Utilities;
using RetroCleaner.Core.Startup;

namespace RetroCleaner.App.ViewModels;

public sealed class StartupSourceOption : ObservableObject
{
    private bool _isSelected;

    public StartupSourceOption(StartupSource source, string label, bool isSelected = true)
    {
        Source = source;
        Label = label;
        _isSelected = isSelected;
    }

    public StartupSource Source { get; }
    public string Label { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class StartupRow
{
    public StartupRow(StartupEntry entry)
    {
        Name = entry.Name;
        SourceLabel = entry.SourceLabel;
        RiskLabel = entry.RiskLabel;
        RiskBadge = $"[{entry.RiskLabel}]";
        CommandText = entry.Command;
        TargetText = entry.TargetPath.Length == 0 ? "NÃO RESOLVIDO" : entry.TargetPath;
        TargetStatus = entry.TargetExists == false
            ? "NÃO EXISTE"
            : entry.TargetExists is null
                ? "NÃO VERIFICÁVEL"
                : entry.Signer.Length > 0
                    ? $"ASSINADO: {entry.Signer}"
                    : "SEM ASSINATURA EMBUTIDA";
        Origin = $"ORIGEM: {entry.Origin}";
        Detail = entry.Detail;
        IsMissing = entry.TargetExists == false;
        ShowCommand = !string.IsNullOrWhiteSpace(CommandText)
            && !string.Equals(CommandText, entry.TargetPath, StringComparison.OrdinalIgnoreCase);
    }

    public string Name { get; }
    public string SourceLabel { get; }
    public string RiskLabel { get; }
    public string RiskBadge { get; }
    public string CommandText { get; }
    public string TargetText { get; }
    public string TargetStatus { get; }
    public string Origin { get; }
    public string Detail { get; }
    public bool IsMissing { get; }
    public bool ShowCommand { get; }
}

public sealed class StartupViewModel : ObservableObject
{
    private bool _isBusy;
    private string _statusLine = "PRONTO";
    private string _scannedLine = "";
    private bool _hasReport;
    private int _totalCount;
    private int _highCount;
    private int _mediumCount;
    private int _lowCount;
    private CancellationTokenSource? _cts;

    public StartupViewModel()
    {
        Sources = new[]
        {
            new StartupSourceOption(StartupSource.RegistryRun, "RUN"),
            new StartupSourceOption(StartupSource.RegistryRunOnce, "RUNONCE"),
            new StartupSourceOption(StartupSource.StartupFolder, "STARTUP"),
            new StartupSourceOption(StartupSource.ScheduledTask, "TAREFAS"),
            new StartupSourceOption(StartupSource.Winlogon, "WINLOGON")
        };
    }

    public IReadOnlyList<StartupSourceOption> Sources { get; }
    public ObservableCollection<StartupRow> Items { get; } = new();

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsIdle));
                OnPropertyChanged(nameof(HasNoReport));
            }
        }
    }

    public bool IsIdle => !IsBusy;

    public string StatusLine
    {
        get => _statusLine;
        private set => SetProperty(ref _statusLine, value);
    }

    public string ScannedLine
    {
        get => _scannedLine;
        private set => SetProperty(ref _scannedLine, value);
    }

    public bool HasReport
    {
        get => _hasReport;
        private set
        {
            if (SetProperty(ref _hasReport, value))
                OnPropertyChanged(nameof(HasNoReport));
        }
    }

    public bool HasNoReport => !HasReport && !IsBusy;
    public bool IsEmpty => HasReport && Items.Count == 0;
    public bool HasItems => Items.Count > 0;

    public int TotalCount
    {
        get => _totalCount;
        private set => SetProperty(ref _totalCount, value);
    }

    public int HighCount
    {
        get => _highCount;
        private set => SetProperty(ref _highCount, value);
    }

    public int MediumCount
    {
        get => _mediumCount;
        private set => SetProperty(ref _mediumCount, value);
    }

    public int LowCount
    {
        get => _lowCount;
        private set => SetProperty(ref _lowCount, value);
    }

    public void Cancel() => _cts?.Cancel();

    public async Task ScanAsync()
    {
        if (IsBusy)
            return;

        var only = Sources.Where(s => s.IsSelected).Select(s => s.Source).ToHashSet();
        if (only.Count == 0)
        {
            StatusLine = "SELECIONE AO MENOS UMA ORIGEM";
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        IsBusy = true;
        Items.Clear();
        HasReport = false;
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
        StatusLine = "VARRENDO... REGISTRO, PASTAS E TAREFAS";
        TotalCount = HighCount = MediumCount = LowCount = 0;
        ScannedLine = "";

        try
        {
            var report = await Task.Run(
                () => StartupScanner.Scan(new StartupScanOptions { Only = only }, token),
                token);

            foreach (var entry in report.Entries)
                Items.Add(new StartupRow(entry));

            TotalCount = report.Entries.Count;
            HighCount = report.HighRiskCount;
            MediumCount = report.MediumRiskCount;
            LowCount = report.LowRiskCount;
            ScannedLine = $"VARRIDO: {report.Scanned} ENTRADAS";

            HasReport = true;
            OnPropertyChanged(nameof(HasItems));
            OnPropertyChanged(nameof(IsEmpty));

            StatusLine = report.Errors.Count > 0
                ? $"CONCLUÍDO COM {report.Errors.Count} AVISO(S)"
                : report.Entries.Count == 0
                    ? "NADA ENCONTRADO"
                    : "CONCLUÍDO";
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
}
