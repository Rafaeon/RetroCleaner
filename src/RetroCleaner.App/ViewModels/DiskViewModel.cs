using System.Collections.ObjectModel;
using RetroCleaner.App.Utilities;
using RetroCleaner.Core.Disk;
using RetroCleaner.Core.Utilities;

namespace RetroCleaner.App.ViewModels;

public sealed class DiskRow
{
    public DiskRow(string sizeText, string path)
    {
        SizeText = sizeText;
        Path = path;
    }

    public string SizeText { get; }
    public string Path { get; }
}

public sealed class DiskViewModel : ObservableObject
{
    private string _root = @"C:\";
    private string _depth = "2";
    private bool _isBusy;
    private string _statusLine = "PRONTO";
    private string _totalText = "—";
    private string _usedText = "—";
    private string _freeText = "—";
    private double _usedRatio;
    private bool _hasReport;

    public string Root
    {
        get => _root;
        set => SetProperty(ref _root, value);
    }

    public string Depth
    {
        get => _depth;
        set => SetProperty(ref _depth, value);
    }

    public ObservableCollection<DiskRow> TopDirs { get; } = new();
    public ObservableCollection<DiskRow> LargeFiles { get; } = new();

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

    public string StatusLine
    {
        get => _statusLine;
        private set => SetProperty(ref _statusLine, value);
    }

    public string TotalText
    {
        get => _totalText;
        private set => SetProperty(ref _totalText, value);
    }

    public string UsedText
    {
        get => _usedText;
        private set => SetProperty(ref _usedText, value);
    }

    public string FreeText
    {
        get => _freeText;
        private set => SetProperty(ref _freeText, value);
    }

    public double UsedRatio
    {
        get => _usedRatio;
        private set => SetProperty(ref _usedRatio, value);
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

    public bool HasNoReport => !HasReport;

    public async Task AnalyzeAsync()
    {
        if (IsBusy)
            return;

        if (!int.TryParse(Depth, out var depth) || depth < 1)
            depth = 2;

        IsBusy = true;
        StatusLine = "ANALISANDO... (pode levar alguns minutos)";

        try
        {
            var root = Root;
            var report = await Task.Run(() =>
                DiskAnalyzer.Analyze(root, depth: depth, topN: 20, largeFileMb: 200));

            TotalText = BytesFormatter.Format(report.TotalBytes);
            UsedText = BytesFormatter.Format(report.UsedBytes);
            FreeText = BytesFormatter.Format(report.FreeBytes);
            UsedRatio = report.TotalBytes > 0
                ? Math.Clamp((double)report.UsedBytes / report.TotalBytes, 0, 1)
                : 0;

            TopDirs.Clear();
            foreach (var dir in report.TopDirs)
                TopDirs.Add(new DiskRow(BytesFormatter.Format(dir.SizeBytes), dir.Path));

            LargeFiles.Clear();
            foreach (var file in report.LargeFiles)
                LargeFiles.Add(new DiskRow(BytesFormatter.Format(file.SizeBytes), file.Path));

            HasReport = true;
            StatusLine = report.Errors.Count > 0
                ? $"CONCLUÍDO COM {report.Errors.Count} AVISO(S)"
                : "CONCLUÍDO";
        }
        catch (Exception ex)
        {
            StatusLine = $"ERRO: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
