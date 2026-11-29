using Avalonia;

namespace LauncherDoRafa;

internal static class Program
{
    private const string InstanceName = "LauncherDoRafa-instancia";
    private const string ShowSignal = "LauncherDoRafa-mostrar";

    /// <summary>Chamado (na thread da interface) quando alguém abre o launcher de novo enquanto este roda.</summary>
    public static Action? BringBack;

    [STAThread]
    public static void Main(string[] args)
    {
        // Uma instância só. Abrir de novo com uma rodando (ex.: escondida perto do relógio, terminando um
        // download) avisa a que está rodando para aparecer, e esta sai. Espera um pouco antes de desistir:
        // na auto-atualização, no "abrir como administrador" e na troca de idioma a anterior está fechando.
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal);
        using var mutex = new Mutex(false, InstanceName);
        var mine = false;
        try { mine = mutex.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
        if (!mine)
        {
            show.Set();
            try { mine = mutex.WaitOne(TimeSpan.FromSeconds(4)); } catch (AbandonedMutexException) { mine = true; }
            if (!mine) return; // a outra está viva e já apareceu
        }
        var listener = new Thread(() =>
        {
            while (show.WaitOne()) Avalonia.Threading.Dispatcher.UIThread.Post(() => BringBack?.Invoke());
        }) { IsBackground = true, Name = "mostrar" };
        listener.Start();
        try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        finally { try { mutex.ReleaseMutex(); } catch { /* já liberado */ } }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
