namespace LauncherDoRafa;

/// <summary>
/// Um launcher aberto por vez. Importa principalmente quando o download do Presente de Natal continua
/// escondido na bandeja: abrir o launcher de novo só mostra a janela que já está baixando
/// (dois baixando a mesma coisa brigariam pelos mesmos arquivos).
/// </summary>
public static class SingleInstance
{
    /// <summary>Passado quando o próprio launcher se reabre (atualização, administrador): espera o anterior fechar.</summary>
    public const string RelaunchArg = "--relaunch";

    private const string MutexName = @"Local\LauncherDoRafa.SingleInstance";
    private const string ShowEventName = @"Local\LauncherDoRafa.Show";

    private static Mutex? _mutex;
    private static EventWaitHandle? _showEvent;

    /// <summary>
    /// true = este é o único aberto (segue normal). false = já tem um aberto: pede para ele aparecer e este fecha.
    /// Se algo der errado aqui, abre normal (melhor dois do que nenhum).
    /// </summary>
    public static bool TryAcquire(bool waitForPrevious)
    {
        if (!OperatingSystem.IsWindows()) return true;
        try
        {
            _mutex = new Mutex(false, MutexName);
            bool owned;
            try { owned = _mutex.WaitOne(waitForPrevious ? TimeSpan.FromSeconds(15) : TimeSpan.Zero); }
            catch (AbandonedMutexException) { owned = true; } // o anterior caiu sem soltar
            if (owned)
            {
                _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
                return true;
            }
            try
            {
                using var ev = EventWaitHandle.OpenExisting(ShowEventName);
                ev.Set();
            }
            catch { /* o outro ainda está abrindo: só fecha este */ }
            _mutex.Dispose();
            _mutex = null;
            return false;
        }
        catch { return true; }
    }

    /// <summary>Chama <paramref name="onShow"/> (fora da thread da tela) sempre que alguém tentar abrir outro launcher.</summary>
    public static void ListenForShow(Action onShow)
    {
        var ev = _showEvent;
        if (ev is null) return;
        new Thread(() =>
        {
            try { while (ev.WaitOne()) onShow(); }
            catch { /* fechando */ }
        }) { IsBackground = true, Name = "SingleInstance" }.Start();
    }
}
