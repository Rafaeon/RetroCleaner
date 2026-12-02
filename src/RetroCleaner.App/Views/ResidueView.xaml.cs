using System.Windows;
using System.Windows.Controls;
using RetroCleaner.App.ViewModels;

namespace RetroCleaner.App.Views;

public partial class ResidueView : UserControl
{
    private readonly ResidueViewModel _viewModel = new();

    public ResidueView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await _viewModel.ScanAsync();

    private void Cancel_Click(object sender, RoutedEventArgs e) => _viewModel.Cancel();
}
