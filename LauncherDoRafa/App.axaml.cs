using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace LauncherDoRafa;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
            // Alguém abriu o launcher de novo (talvez escondido na bandeja baixando): mostra a janela que já está aberta.
            SingleInstance.ListenForShow(() => Dispatcher.UIThread.Post(() => (desktop.MainWindow as MainWindow)?.ShowFromTray()));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
