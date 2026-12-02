using System.Windows;
using RetroCleaner.App.Theme;

namespace RetroCleaner.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ThemeService.Initialize();

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
}
