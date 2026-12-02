using System.Windows;
using System.Windows.Controls;
using RetroCleaner.App.ViewModels;

namespace RetroCleaner.App.Views;

public partial class StartupView : UserControl
{
    private readonly StartupViewModel _viewModel = new();

    public StartupView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await _viewModel.ScanAsync();

    private void Cancel_Click(object sender, RoutedEventArgs e) => _viewModel.Cancel();
}
