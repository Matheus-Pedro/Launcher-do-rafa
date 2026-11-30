using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace LauncherDoRafa;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Installer.CleanupOld(desktop.Args ?? []); // recém-instalado: apaga o .exe de onde foi copiado
            desktop.MainWindow = new MainWindow();
        }
        base.OnFrameworkInitializationCompleted();
        Program.UiReady.Set(); // a interface existe: o "abriram de novo" já pode chamar a janela
    }
}
