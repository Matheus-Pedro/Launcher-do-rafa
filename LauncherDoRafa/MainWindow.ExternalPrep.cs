using System.Diagnostics;
using Avalonia.Media;
using Avalonia.Threading;

namespace LauncherDoRafa;

/// <summary>
/// PRÉ-COMPILAR feito pela janela do próprio port (foxhound, VIctory AMD, mandy, ScarlettPort). Antes, o launcher
/// escrevia "está preparando os shaders" uma vez e nunca mais mexia: a frase ficava lá depois da janela fechar e a
/// linha SHADERS continuava "Não pré-compilados" (parecia travado). Agora ele acompanha a janela: mostra há quanto tempo
/// está preparando, avisa quando ela fecha (pronto, ou fechou antes de terminar) e, no foxhound e no VIctory AMD (que
/// fecham sozinhos quando terminam), marca os shaders como prontos para esta versão.
/// </summary>
public partial class MainWindow
{
    private Process? _prepProc;
    private string _prepPort = "", _prepName = "", _prepKey = "", _prepTag = "";
    private DateTime _prepStarted;
    private DispatcherTimer? _prepTimer;
    /// <summary>O texto de status que o acompanhamento escreveu por último (só atualiza se ninguém escreveu outro por cima).</summary>
    private string? _prepStatusText;

    /// <summary>A janela de preparação deste port está aberta agora?</summary>
    private bool ExternalPrepRunning(string port)
    {
        if (_prepProc is null || _prepPort != port) return false;
        try { return !_prepProc.HasExited; } catch { return false; }
    }

    private string PrepElapsed => (DateTime.Now - _prepStarted).ToString(DateTime.Now - _prepStarted >= TimeSpan.FromHours(1) ? @"h\:mm\:ss" : @"m\:ss");

    /// <summary>Começa a acompanhar a janela que acabou de abrir.</summary>
    private void WatchExternalPrep(Process? p)
    {
        if (p is null) return;
        try { _prepProc?.Dispose(); } catch { /* já foi */ }
        _prepProc = p;
        _prepPort = PortKey;
        _prepName = EngineName;
        _prepKey = HasFolder ? PreloadRecKey : "";
        _prepTag = Installed?.Tag ?? "";
        _prepStarted = DateTime.Now;
        if (_prepPort == "foxhound") StartConsole("foxhound", T("PRÉ-COMPILAR"), [Foxhound.PrepareLog]);
        _prepTimer ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => TickPrep());
        _prepTimer.Start();
        SetPrepStatus();
        RefreshPreloadStatus();
    }

    private void SetPrepStatus()
    {
        // foxhound: a etapa e quanto falta, lidos do log dele; os outros: há quanto tempo a janela está preparando
        var p = _prepPort == "foxhound" ? Foxhound.ReadProgress(_prepStarted) : null;
        _prepStatusText = p is not null
            ? F("O {0} está preparando os shaders · {1}", _prepName, ProgressText(p))
            : F("O {0} está preparando os shaders na janela dele · {1}. Quando acabar, o launcher avisa aqui.", _prepName, PrepElapsed);
        SetStatus(_prepStatusText, Pink);
        ShowPrepBar(p);
    }

    /// <summary>A barra da tela principal: com o número de verdade quando o port diz quanto falta, animada quando não.</summary>
    private void ShowPrepBar(PrepLog.Progress? p)
    {
        _prepBar = true;
        Progress.IsVisible = true;
        Progress.IsIndeterminate = p is not { Total: > 0 };
        if (p is { Total: > 0 }) Progress.Value = p.Done * 100.0 / p.Total;
    }

    /// <summary>A preparação antes do JOGAR está na tela (para voltar ao "jogo aberto" quando ela acaba).</summary>
    private bool _portLoadingShown;

    /// <summary>A barra é da preparação (para sumir com ela, e para não contar como "outra coisa rodando").</summary>
    private bool _prepBar;
    private int _progStep;
    private DateTime _progStepAt;
    private long _progStepDone;

    /// <summary>"Etapa 2 de 2 · montando os pipelines · 1.200 de 3.400 · faltam uns 4 min".</summary>
    private string ProgressText(PrepLog.Progress p)
    {
        if (p.Step != _progStep) { _progStep = p.Step; _progStepAt = DateTime.Now; _progStepDone = p.Done; }
        var left = "";
        var spent = (DateTime.Now - _progStepAt).TotalSeconds;
        if (p.Total > 0 && p.Done - _progStepDone >= 20 && spent >= 10)
        {
            var secs = spent * (p.Total - p.Done) / (p.Done - _progStepDone);
            left = secs >= 90 ? " · " + F("faltam uns {0} min", Math.Ceiling(secs / 60)) : secs >= 5 ? " · " + F("faltam uns {0} s", Math.Ceiling(secs / 10) * 10) : "";
        }
        if (p.Step == 1)
            return F("etapa 1 de 2 · traduzindo os shaders · {0}%", p.Total > 0 ? (int)(p.Done * 100 / p.Total) : 0) + left;
        return p.Total > 0
            ? F("etapa 2 de 2 · montando os pipelines · {0} de {1}", p.Done.ToString("N0", Tr.Culture), p.Total.ToString("N0", Tr.Culture)) + left
            : T("etapa 2 de 2 · montando os pipelines");
    }

    /// <summary>
    /// JOGAR no foxhound: antes de abrir o jogo ele prepara os shaders na tela de espera dele (minutos depois de uma
    /// atualização). Enquanto o jogo não aparece, o launcher mostra a mesma etapa e o quanto falta, em vez de só
    /// "Abrindo o jogo...".
    /// </summary>
    private void UpdatePortLoading()
    {
        // mandy: o script dele prepara antes do jogo (o leonida.exe do "warm" já aparece como jogo aberto); o que
        // ele escreve vai para o arquivo na hora (Tee-Object). foxhound: o prepare.log dele.
        // jaxe NVIDIA: o mesmo jeito do mandy (o play-nvidia.ps1 escreve as mesmas linhas, e o Tee-Object vai para StartOutput)
        // VIctory AMD e Donnie AMD: o .cmd da preparação que o script deles abre escreve no arquivo "-preparo" (o
        // jaxe.exe/donnie.exe dela aparecia como jogo aberto, e quem esperava minutos depois de trocar de versão
        // fechava achando que tinha travado: report de 04/12/2026, Donnie AMD v0.1.1 numa RX 6600)
        var output = IsJaxeNv ? JaxeNvidia.StartOutput : IsDonnieAmd ? GameLogFile(PortKey + "-preparo") : Mandy.StartOutput;
        var p = IsFoxhound ? Foxhound.ReadProgress(_gameStarted) : IsMandy || IsJaxeNv || IsDonnieAmd ? PrepLog.Read(output, _gameStarted, 25758) : null;
        var active = p is { Ended: false } && (IsFoxhound ? !_gameSeen
            : StarterAlive() && DateTime.Now - File.GetLastWriteTime(output) < TimeSpan.FromSeconds(90));
        if (!active || p is null)
        {
            if (_portLoadingShown) { _portLoadingShown = false; if (_gameSeen) SetGameRunning(); }
            return;
        }
        _portLoadingShown = true;
        StatusText.Text = F("Preparando antes de abrir o jogo · {0}", ProgressText(p));
        Progress.IsVisible = true;
        Progress.IsIndeterminate = p.Total <= 0;
        if (p.Total > 0) Progress.Value = p.Done * 100.0 / p.Total;
    }

    private void TickPrep()
    {
        if (_prepProc is null) { _prepTimer?.Stop(); return; }
        bool exited;
        int code;
        try { exited = _prepProc.HasExited; code = exited ? _prepProc.ExitCode : 0; }
        catch { exited = true; code = -1; }
        var mine = _prepPort == PortKey;
        if (!exited)
        {
            if (!mine) return;
            if (StatusText.Text == _prepStatusText) SetPrepStatus(); // o relógio anda; se outro aviso entrou, não passa por cima
            RefreshPreloadStatus();
            return;
        }

        _prepTimer?.Stop();
        StopConsoleSoon(_prepPort);
        if (_prepBar) { Progress.IsVisible = false; _prepBar = false; }
        _progStep = 0;
        var took = DateTime.Now - _prepStarted;
        var port = _prepPort;
        try { _prepProc.Dispose(); } catch { /* já foi */ }
        _prepProc = null;
        // foxhound e VIctory AMD fecham sozinhos quando terminam: código 0 = pronto. mandy e ScarlettPort esperam o
        // Enter da pessoa (a janela deles já disse se ficou pronto); fechar a janela só encerra o acompanhamento.
        var closesItself = port is "foxhound" or "vamd" or Donnie.AmdKey;
        var ok = code == 0;
        if (closesItself && ok && _prepKey.Length > 0 && _prepTag.Length > 0)
        {
            _settings.Preloads[_prepKey] = new PreloadRecord { Tag = _prepTag, When = DateTimeOffset.UtcNow, Gpu = GpuInfo.Current };
            _settings.Save();
        }
        if (mine)
        {
            RefreshPreloadStatus();
            var busy = Progress.IsVisible || _gameWatch is not null; // instalando ou jogando: esse aviso manda
            if (!busy && (StatusText.Text == _prepStatusText || ok))
            {
                if (!closesItself) SetStatus(F("A janela de preparação do {0} fechou ({1}). Se ela disse que os shaders ficaram prontos, é só jogar.", _prepName, Took(took)), Green);
                else if (ok) SetStatus(F("✓ O {0} terminou de preparar os shaders ({1}). Pode jogar!", _prepName, Took(took)), Green);
                else SetStatus(F("A janela do {0} fechou antes de terminar (código {1}). Clique em PRÉ-COMPILAR de novo: o que já ficou pronto não se perde.", _prepName, code), Yellow);
            }
        }
        _prepStatusText = null;
    }

    private static string Took(TimeSpan t) =>
        t.TotalMinutes < 1 ? F("{0} s", Math.Max(1, (int)t.TotalSeconds)) : t.TotalHours < 1 ? F("{0} min", (int)t.TotalMinutes) : F("{0} h {1} min", (int)t.TotalHours, t.Minutes);

    /// <summary>A linha SHADERS enquanto a janela do port prepara. true = mostrou (quem chamou não mexe mais).</summary>
    private bool ShowExternalPrepRow()
    {
        if (!ExternalPrepRunning(PortKey)) return false;
        var p = _prepPort == "foxhound" ? Foxhound.ReadProgress(_prepStarted) : null;
        PreloadStatus.Text = p is { Total: > 0 }
            ? F("Preparando · etapa {0} de 2 · {1}%", p.Step, (int)(p.Done * 100 / p.Total))
            : F("Preparando na janela do {0} · {1}", _prepName, PrepElapsed);
        PreloadStatus.Foreground = Pink;
        PreloadOpenBtn.Content = T("PRÉ-COMPILAR");
        return true;
    }
}
