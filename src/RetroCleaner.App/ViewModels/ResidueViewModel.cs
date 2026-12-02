using System.Collections.ObjectModel;
using RetroCleaner.App.Utilities;
using RetroCleaner.Core.Residuals;
using RetroCleaner.Core.Utilities;

namespace RetroCleaner.App.ViewModels;

public sealed class ResidueKindOption : ObservableObject
{
    private bool _isSelected;

    public ResidueKindOption(ResidueKind kind, string label, bool isSelected = true)
    {
        Kind = kind;
        Label = label;
        _isSelected = isSelected;
    }

    public ResidueKind Kind { get; }
    public string Label { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class ResidueRow
{
    public ResidueRow(ResidueItem item)
    {
        KindLabel = item.KindLabel;
        Name = item.Name;
        Path = item.Path;
        Detail = item.Detail;
        Note = item.Note;
        SafeToDelete = item.SafeToDelete;
        SizeText = item.SizeBytes > 0
            ? BytesFormatter.Format(item.SizeBytes)
            : "—";
    }

    public string KindLabel { get; }
    public string Name { get; }
    public string Path { get; }
    public string Detail { get; }
    public string Note { get; }
    public bool SafeToDelete { get; }
    public string SizeText { get; }
}

public sealed class ResidueViewModel : ObservableObject
{
    private bool _isBusy;
    private string _statusLine = "PRONTO";
    private string _scannedLine = "";
    private bool _hasReport;
    private string _totalBytes = "—";
    private int _totalItems;
    private int _folderCount;
    private int _registryCount;
    private int _serviceCount;
    private int _taskCount;
    private int _safeCount;
    private CancellationTokenSource? _cts;

    public ResidueViewModel()
    {
        Kinds = new[]
        {
            new ResidueKindOption(ResidueKind.Folder, "PASTAS"),
            new ResidueKindOption(ResidueKind.UninstallEntry, "REGISTRO"),
            new ResidueKindOption(ResidueKind.Service, "SERVIÇOS"),
            new ResidueKindOption(ResidueKind.ScheduledTask, "TAREFAS")
        };
    }

    public IReadOnlyList<ResidueKindOption> Kinds { get; }
    public ObservableCollection<ResidueRow> Items { get; } = new();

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

    public int TotalItems
    {
        get => _totalItems;
        private set => SetProperty(ref _totalItems, value);
    }

    public string TotalBytes
    {
        get => _totalBytes;
        private set => SetProperty(ref _totalBytes, value);
    }

    public int FolderCount
    {
        get => _folderCount;
        private set => SetProperty(ref _folderCount, value);
    }

    public int RegistryCount
    {
        get => _registryCount;
        private set => SetProperty(ref _registryCount, value);
    }

    public int ServiceCount
    {
        get => _serviceCount;
        private set => SetProperty(ref _serviceCount, value);
    }

    public int TaskCount
    {
        get => _taskCount;
        private set => SetProperty(ref _taskCount, value);
    }

    public int SafeCount
    {
        get => _safeCount;
        private set => SetProperty(ref _safeCount, value);
    }

    public void Cancel() => _cts?.Cancel();

    public async Task ScanAsync()
    {
        if (IsBusy)
            return;

        var only = Kinds.Where(k => k.IsSelected).Select(k => k.Kind).ToHashSet();
        if (only.Count == 0)
        {
            StatusLine = "SELECIONE AO MENOS UMA CATEGORIA";
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        IsBusy = true;
        Items.Clear();
        HasReport = false;
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
        StatusLine = "VARRENDO... ISSO PODE LEVAR ALGUNS MINUTOS";
        TotalItems = 0;
        TotalBytes = "—";
        FolderCount = RegistryCount = ServiceCount = TaskCount = SafeCount = 0;
        ScannedLine = "";

        try
        {
            var report = await Task.Run(
                () => ResidueScanner.Scan(new ResidueScanOptions { Only = only }, token),
                token);

            foreach (var item in report.Items)
                Items.Add(new ResidueRow(item));

            TotalItems = report.Items.Count;
            TotalBytes = BytesFormatter.Format(report.TotalBytes);
            FolderCount = report.Items.Count(i => i.Kind == ResidueKind.Folder);
            RegistryCount = report.Items.Count(i => i.Kind == ResidueKind.UninstallEntry);
            ServiceCount = report.Items.Count(i => i.Kind == ResidueKind.Service);
            TaskCount = report.Items.Count(i => i.Kind == ResidueKind.ScheduledTask);
            SafeCount = report.Items.Count(i => i.SafeToDelete);
            ScannedLine = BuildScannedLine(report, only);

            HasReport = true;
            OnPropertyChanged(nameof(HasItems));
            OnPropertyChanged(nameof(IsEmpty));

            StatusLine = report.Errors.Count > 0
                ? $"CONCLUÍDO COM {report.Errors.Count} AVISO(S)"
                : report.Items.Count == 0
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

    private static string BuildScannedLine(ResidueReport report, ISet<ResidueKind> only)
    {
        var parts = new List<string>();

        if (only.Contains(ResidueKind.Folder))
            parts.Add($"{report.ScannedFolders} PASTAS");
        if (only.Contains(ResidueKind.UninstallEntry))
            parts.Add($"{report.ScannedEntries} ENTRADAS");
        if (only.Contains(ResidueKind.Service))
            parts.Add($"{report.ScannedServices} SERVIÇOS");
        if (only.Contains(ResidueKind.ScheduledTask))
            parts.Add($"{report.ScannedTasks} TAREFAS");

        return parts.Count == 0 ? "" : "VARRIDO: " + string.Join(" · ", parts);
    }
}
