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
        if (_viewModel.IsBusy)
            return;

        if (_viewModel.SelectedCount == 0)
        {
            _viewModel.ReportSelectionRequired();
            return;
        }

        var details = new List<ConfirmDetail>
        {
            new("ALVOS", _viewModel.SelectedSummary)
        };

        if (_viewModel.HasPotential)
            details.Add(new ConfirmDetail("POTENCIAL", _viewModel.TotalValue));

        details.Add(new ConfirmDetail("DESTINO", "LIXEIRA"));

        var confirmed = ConfirmDialog.Ask(Window.GetWindow(this), new ConfirmRequest
        {
            Kicker = "CONFIRMAR LIMPEZA",
            Title = "ENVIAR PARA A LIXEIRA?",
            Message = "O conteúdo elegível dos alvos selecionados será movido para a Lixeira. " +
                      "Os arquivos continuam recuperáveis.",
            Note = "Alvos que exigem administrador são pulados quando o app não está elevado.",
            ConfirmText = "LIMPAR",
            CancelText = "VOLTAR",
            Details = details
        });

        if (confirmed)
            await _viewModel.ApplyAsync();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.IsBusy)
            return;

        bool applying = _viewModel.IsApplying;

        var details = new List<ConfirmDetail>();

        if (_viewModel.Progress > 0)
            details.Add(new ConfirmDetail("PROGRESSO", $"{_viewModel.Progress * 100:0}%"));

        details.Add(new ConfirmDetail("AGORA", _viewModel.StatusLine));

        var confirmed = ConfirmDialog.Ask(Window.GetWindow(this), new ConfirmRequest
        {
            Kicker = applying ? "CANCELAR LIMPEZA" : "CANCELAR VARREDURA",
            Title = applying ? "INTERROMPER A LIMPEZA?" : "INTERROMPER A VARREDURA?",
            Message = applying
                ? "A limpeza será interrompida. O lote em andamento termina de ser enviado à Lixeira; o restante não é processado."
                : "A varredura será interrompida e os resultados parciais serão descartados.",
            Note = applying
                ? "Arquivos já enviados para a Lixeira continuam recuperáveis."
                : "Nada é alterado no sistema durante a varredura.",
            ConfirmText = "INTERROMPER",
            CancelText = "CONTINUAR",
            Details = details
        });

        if (confirmed && _viewModel.IsBusy)
            _viewModel.Cancel();
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e) => _viewModel.SelectAll();

    private void SelectNone_Click(object sender, RoutedEventArgs e) => _viewModel.SelectNone();
}
