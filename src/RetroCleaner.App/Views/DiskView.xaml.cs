using System.Windows;
using System.Windows.Controls;
using RetroCleaner.App.ViewModels;

namespace RetroCleaner.App.Views;

public partial class DiskView : UserControl
{
    private readonly DiskViewModel _viewModel = new();

    public DiskView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e) => await _viewModel.AnalyzeAsync();
}
