using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using OfficeInstall.ViewModels;
using OfficeInstall.Views;

namespace OfficeInstall;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var vm = new MainWindowViewModel();
            desktop.MainWindow = new MainWindow
            {
                DataContext = vm
            };

            // Erst wenn das Fenster steht: Der Dialog gehoert zu ihm, und die
            // Suche laeuft dahinter schon.
            desktop.MainWindow.Opened += async (_, _) => await vm.ZeigeNeuerungenNachUpdate();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
