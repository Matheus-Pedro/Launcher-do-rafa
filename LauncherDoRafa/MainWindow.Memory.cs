using Avalonia.Controls;
using Avalonia.Threading;

namespace LauncherDoRafa;

/// <summary>
/// A RAM do launcher parado. Medido num PC com placa Intel (a memória de vídeo é a RAM): aberto, o launcher ocupa uns
/// 400 MB de "RAM em uso", mas o que ele usa de verdade parado na tela é uns 60 MB. O resto é o que sobrou de abrir
/// (a abertura animada, as páginas já vistas, o desenho da tela guardado pela placa) e fica na RAM até o Windows pedir.
/// Aqui ele devolve isso sozinho: uma vez logo depois de abrir e sempre que fica sem uso (minimizado, escondido perto
/// do relógio, ou com outra janela na frente há 1 minuto). Nada some da tela: o que for preciso volta na hora, e o que
/// não for fica livre para o jogo e para os outros programas (nos PCs de 16 GB, falta de RAM é a queda mais comum).
/// O modo jogo (QuietMode) já faz o mesmo ao esconder para o jogo; aqui é o resto do tempo.
/// </summary>
public partial class MainWindow
{
    /// <summary>Com outra janela na frente há esse tempo, o launcher está sem uso.</summary>
    private static readonly TimeSpan RamIdleAfter = TimeSpan.FromMinutes(1);
    /// <summary>Depois da abertura: a animação, a primeira busca no GitHub e as imagens já passaram.</summary>
    private static readonly TimeSpan RamAfterOpen = TimeSpan.FromSeconds(25);

    private DispatcherTimer? _ramTimer;
    private DateTime _ramLeftAt = DateTime.Now;
    /// <summary>Já devolveu desde a última vez que a pessoa voltou para a janela (não repete à toa).</summary>
    private bool _ramGivenBack;
    private int _ramBusy;

    private void StartRamGiveBack()
    {
        if (_ramTimer is not null) return;
        Activated += (_, _) => _ramGivenBack = false;
        Deactivated += (_, _) => _ramLeftAt = DateTime.Now;
        _ramTimer = new DispatcherTimer(TimeSpan.FromSeconds(20), DispatcherPriority.Background, (_, _) => RamTick());
        _ramTimer.Start();
        DispatcherTimer.RunOnce(() => { if (!_introRunning && !UpdateBusy) GiveBackRam(); }, RamAfterOpen, DispatcherPriority.Background);
    }

    private void RamTick()
    {
        // o modo jogo já devolveu (e não mexe de novo enquanto o jogo roda); baixando ou instalando, deixa trabalhar
        if (_ramGivenBack || QuietMode.Active || UpdateBusy || _closed) return;
        var idle = _inBackground || WindowState == WindowState.Minimized || (!IsActive && DateTime.Now - _ramLeftAt >= RamIdleAfter);
        if (!idle) return;
        _ramGivenBack = true;
        GiveBackRam();
    }

    /// <summary>Junta o lixo e devolve as páginas ao Windows, fora da thread da tela.</summary>
    private void GiveBackRam()
    {
        if (Interlocked.Exchange(ref _ramBusy, 1) == 1) return;
        _ = Task.Run(() =>
        {
            try { QuietMode.Trim(); }
            finally { Volatile.Write(ref _ramBusy, 0); }
        });
    }
}
