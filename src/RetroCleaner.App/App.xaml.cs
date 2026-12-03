using System.Windows;
using RetroCleaner.App.Theme;
using RetroCleaner.Core.Elevation;

namespace RetroCleaner.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Modo worker: o app foi iniciado pelo próprio app via UAC para limpar
        // apenas os alvos administrativos. Não cria janela nem carrega o tema.
        if (ElevationProtocol.IsWorkerInvocation(e.Args))
        {
            Shutdown(ElevationWorker.Run(e.Args));
            return;
        }

        base.OnStartup(e);

        ThemeService.Initialize();

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
}
