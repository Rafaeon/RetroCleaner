using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using RetroCleaner.App.Theme;
using RetroCleaner.App.Views;
using RetroCleaner.Core.Cleaning;

namespace RetroCleaner.App;

public partial class MainWindow : Window
{
    private const int DwmUseImmersiveDarkMode = 20;

    private readonly Dictionary<string, FrameworkElement> _views = new();
    private ThemeSettings _theme;

    public MainWindow()
    {
        InitializeComponent();

        _theme = ThemeService.Current;

        _views["clean"] = new CleanView();
        _views["disk"] = new DiskView();
        _views["residuals"] = new ComingSoonView(
            "03",
            "RESÍDUOS",
            "Caça-fantasmas de instalações antigas: pastas órfãs, entradas de registro, serviços e tarefas agendadas quebradas.",
            new[]
            {
                "Pastas órfãs em Program Files / AppData",
                "Chaves de desinstalação inválidas",
                "Serviços apontando para executáveis ausentes",
                "Tarefas agendadas órfãs"
            });
        _views["startup"] = new ComingSoonView(
            "04",
            "STARTUP",
            "Auditoria de tudo que inicia com o Windows: registro Run/RunOnce, pasta Startup e tarefas de logon.",
            new[]
            {
                "HKCU/HKLM Run e RunOnce",
                "Pasta Startup do usuário e do sistema",
                "Tarefas agendadas de logon",
                "Origem, impacto e assinatura de cada entrada"
            });

        NavClean.IsChecked = true;
        RefreshChrome();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            int enabled = 1;
            DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref enabled, sizeof(int));
        }
        catch
        {
            // título claro em versões sem suporte — cosmético apenas
        }
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string key } && _views.TryGetValue(key, out var view))
            ChannelHost.Content = view;
    }

    private void RefreshChrome()
    {
        bool isAdmin = Cleaner.IsAdmin();

        ThemeButton.Content = $"TEMA: {_theme.Name}";
        AdminLabel.Text = isAdmin ? "ADMINISTRADOR" : "USUÁRIO PADRÃO";
        AdminLabel.Foreground = (Brush)FindResource(isAdmin ? "AccentBrush" : "TextBrush");
        ElevateButton.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;

        ScanlinesToggle.IsChecked = _theme.Scanlines;
        ScanlineOverlay.Visibility = _theme.Scanlines ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        var presets = ThemeService.Presets;
        int next = 0;

        for (int i = 0; i < presets.Count; i++)
        {
            if (string.Equals(presets[i].Name, _theme.Name, StringComparison.OrdinalIgnoreCase))
            {
                next = (i + 1) % presets.Count;
                break;
            }
        }

        _theme = presets[next].Clone();
        ThemeService.Set(_theme);
        RefreshChrome();
    }

    private void Scanlines_Click(object sender, RoutedEventArgs e)
    {
        _theme.Scanlines = ScanlinesToggle.IsChecked == true;
        ThemeService.Set(_theme);
        RefreshChrome();
    }

    private void Elevate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrEmpty(executable))
                return;

            Process.Start(new ProcessStartInfo(executable)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory
            });

            Close();
        }
        catch (Win32Exception)
        {
            // UAC cancelado pelo usuário
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int value, int size);
}
