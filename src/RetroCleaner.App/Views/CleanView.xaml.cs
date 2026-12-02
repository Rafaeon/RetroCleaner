using System.Windows;
using System.Windows.Controls;
using RetroCleaner.App.ViewModels;

namespace RetroCleaner.App.Views;

public partial class CleanView : UserControl
{
    private readonly CleanViewModel _viewModel = new();

    public CleanView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await _viewModel.ScanAsync();

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        var answer = MessageBox.Show(
            owner!,
            "Enviar os itens encontrados para a Lixeira?\n\nOs arquivos continuam recuperáveis.",
            "RetroCleaner · Limpeza",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (answer == MessageBoxResult.Yes)
            await _viewModel.ApplyAsync();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _viewModel.Cancel();

    private void SelectAll_Click(object sender, RoutedEventArgs e) => _viewModel.SelectAll();

    private void SelectNone_Click(object sender, RoutedEventArgs e) => _viewModel.SelectNone();
}
