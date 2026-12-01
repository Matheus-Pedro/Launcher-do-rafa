using Avalonia;

namespace LauncherDoRafa;

internal static class Program
{
    private const string InstanceName = "LauncherDoRafa-instancia";
    private const string ShowSignal = "LauncherDoRafa-mostrar";

    /// <summary>Chamado (na thread da interface) quando alguém abre o launcher de novo enquanto este roda.</summary>
    public static Action? BringBack;

    /// <summary>
    /// A interface já começou (App.OnFrameworkInitializationCompleted). Antes disso, o aviso "abriram de novo" espera:
    /// tocar no Dispatcher antes de o Avalonia montar o dele cria um dispatcher errado, e a janela caía ao abrir com
    /// "PlatformNotSupportedException" (abrir o launcher duas vezes seguidas, com dois cliques, fazia isso).
    /// </summary>
    public static readonly ManualResetEventSlim UiReady = new(false);

    [STAThread]
    public static void Main(string[] args)
    {
        // Uma instância só. Abrir de novo com uma rodando (ex.: escondida perto do relógio, terminando um
        // download) avisa a que está rodando para aparecer, e esta sai. Espera um pouco antes de desistir:
        // na auto-atualização, no "abrir como administrador" e na troca de idioma a anterior está fechando.
        // o sinal com nome só existe no Windows: no Linux, a segunda abertura só sai (a primeira continua aberta)
        using var show = OperatingSystem.IsWindows() ? new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal) : null;
        using var mutex = new Mutex(false, InstanceName);
        var mine = false;
        try { mine = mutex.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
        if (!mine)
        {
            show?.Set();
            try { mine = mutex.WaitOne(TimeSpan.FromSeconds(4)); } catch (AbandonedMutexException) { mine = true; }
            if (!mine) return; // a outra está viva e já apareceu
        }
        var listener = new Thread(() =>
        {
            while (show?.WaitOne() == true)
            {
                UiReady.Wait();
                Avalonia.Threading.Dispatcher.UIThread.Post(() => BringBack?.Invoke());
            }
        }) { IsBackground = true, Name = "mostrar" };
        listener.Start();
        // Se o launcher cair, guarda o erro: na próxima vez que abrir, ele vai para o canal de erros (ErrorReports)
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            SaveCrash(e.ExceptionObject as Exception);
            if (MissingPart(e.ExceptionObject as Exception)) ShowBrokenLauncher(); // ex.: MonoTorrent faltando ao abrir o presente
        };
        try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception ex) when (MissingPart(ex))
        {
            // uma peça do próprio launcher faltando (download cortado, antivírus): explica e leva para baixar de novo
            SaveCrash(ex);
            ShowBrokenLauncher();
        }
        catch (PlatformNotSupportedException ex)
        {
            // a janela não consegue rodar nesse sistema (Windows antigo, ou Wine/Proton no Linux e no Steam Deck)
            SaveCrash(ex);
            ShowUnsupportedSystem();
        }
        catch (Exception ex) { SaveCrash(ex); throw; }
        finally { try { mutex.ReleaseMutex(); } catch { /* já liberado */ } }
    }

    /// <summary>Faltou um arquivo do próprio launcher (Avalonia, MonoTorrent...): o .exe está incompleto ou foi mexido.</summary>
    private static bool MissingPart(Exception? ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is FileNotFoundException or FileLoadException or BadImageFormatException) return true;
        return false;
    }

    private const string DownloadPage = "https://github.com/RParagon/Launcher-do-rafa/releases/latest";

    /// <summary>Janela do Windows (sem a interface do launcher, que é o que falhou) com o que fazer.</summary>
    private static void ShowBrokenLauncher()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            const uint MB_YESNO = 0x4, MB_ICONWARNING = 0x30, IDYES = 6;
            var answer = MessageBoxW(IntPtr.Zero,
                "O arquivo do Launcher do Rafa está incompleto ou foi bloqueado pelo antivírus, então ele não consegue abrir.\n\n" +
                "Baixe de novo o LauncherDoRafa.exe (a página abre se você clicar em Sim) e, se o antivírus reclamar, " +
                "adicione o launcher nas exclusões dele: é um falso positivo comum em programas novos.\n\n" +
                "Abrir a página para baixar de novo?",
                "Launcher do Rafa", MB_YESNO | MB_ICONWARNING);
            if (answer == IDYES)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(DownloadPage) { UseShellExecute = true });
        }
        catch { /* sem nem isso: o erro fica guardado e vai no próximo relatório */ }
    }

    private static void ShowUnsupportedSystem()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            MessageBoxW(IntPtr.Zero,
                "O Launcher do Rafa não consegue abrir neste sistema.\n\n" +
                "Ele precisa do Windows 10 ou 11 (64 bits). Em Windows mais antigo, ou rodando por Wine/Proton (Linux, " +
                "Steam Deck), a janela do launcher não funciona.",
                "Launcher do Rafa", 0x30 /* MB_ICONWARNING */);
        }
        catch { /* o erro fica guardado e vai no próximo relatório */ }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern uint MessageBoxW(IntPtr owner, string text, string caption, uint type);

    private static void SaveCrash(Exception? ex)
    {
        if (ex is null) return;
        try
        {
            Directory.CreateDirectory(Settings.Dir);
            File.WriteAllText(ErrorReports.PendingCrashFile, $"{DateTimeOffset.Now:O}\nLauncher v{AppInfo.Version.ToString(3)}\n{ex}");
        }
        catch { /* sem como guardar */ }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
