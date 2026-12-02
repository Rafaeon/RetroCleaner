using System.Windows;
using System.Windows.Input;

namespace RetroCleaner.App.Views;

/// <summary>Par label/valor exibido como chip no corpo do modal.</summary>
public sealed record ConfirmDetail(string Label, string Value);

/// <summary>Conteúdo de um modal de confirmação.</summary>
public sealed class ConfirmRequest
{
    public string Kicker { get; init; } = "CONFIRMAR";
    public string Title { get; init; } = "";
    public string Message { get; init; } = "";
    public string? Note { get; init; }
    public string ConfirmText { get; init; } = "CONFIRMAR";
    public string CancelText { get; init; } = "CANCELAR";
    public IReadOnlyList<ConfirmDetail> Details { get; init; } = Array.Empty<ConfirmDetail>();

    public bool HasDetails => Details.Count > 0;
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
}

/// <summary>
/// Modal de confirmação no estilo retro-futurista do RetroCleaner.
/// Substitui o MessageBox nativo e acompanha o tema atual do app.
/// </summary>
public partial class ConfirmDialog : Window
{
    private ConfirmDialog(ConfirmRequest request)
    {
        InitializeComponent();
        DataContext = request;
    }

    /// <summary>Mostra o modal e devolve true quando o usuário confirma.</summary>
    public static bool Ask(Window? owner, ConfirmRequest request)
    {
        var dialog = new ConfirmDialog(request);

        if (owner is not null && owner.IsLoaded && !ReferenceEquals(owner, dialog))
            dialog.Owner = owner;

        return dialog.ShowDialog() == true;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }
}
