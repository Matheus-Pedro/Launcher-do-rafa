using Avalonia.Controls;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// Depois da partida e em volta da instalação:
/// - SUA ÚLTIMA PARTIDA (no card NA SUA PLACA): quanto jogou, o FPS médio e o mínimo típico, como terminou e a
///   comparação com a versão de antes. Fica só no PC (settings), as últimas partidas de cada port.
/// - VOLTAR PARA A ANTERIOR: no ⋯ da biblioteca e, se o jogo caiu ou não abriu logo depois de trocar de versão, no aviso.
/// - Caiu por falta de memória ou com a placa parando de responder: oferece o preset Desempenho (um clique).
/// </summary>
public partial class MainWindow
{
    /// <summary>Quantas partidas o launcher guarda (de todos os ports juntos).</summary>
    private const int KeepSessions = 60;
    /// <summary>Até quantos dias depois de trocar de versão uma queda oferece voltar para a anterior.</summary>
    private static readonly TimeSpan RollbackWindow = TimeSpan.FromDays(3);

    private FixAction _statusFix2;

    /// <summary>O segundo botão do aviso (quando o erro já tem um, como AJUSTAR A MEMÓRIA VIRTUAL).</summary>
    private void ShowStatusAction2(FixAction fix, string label)
    {
        _statusFix2 = fix;
        StatusAction2Btn.Content = label;
        StatusAction2Btn.IsVisible = fix != FixAction.None && label.Length > 0;
    }

    // ------------------------------------------------------------------ voltar para a versão anterior

    /// <summary>A versão de antes da instalada neste port (vazio = não tem).</summary>
    private string PreviousOf(string port) =>
        HasFolder && _settings.InstalledFor(_settings.GamePath, port) is { Previous: { Length: > 0 } p } rec && p != rec.Tag ? p : "";

    /// <summary>
    /// Instala a versão anterior e fixa nela (senão o launcher trocaria pela mais nova de novo no próximo abrir). Para
    /// voltar a atualizar sozinho: o ⋯ ou VERSÕES.
    /// </summary>
    private async Task RollbackAsync(string port)
    {
        var prev = PreviousOf(port);
        if (prev.Length == 0) return;
        if (UpdateBusy) { SetStatus(T("Espere terminar o que está rodando para trocar."), Yellow); return; }
        if (SaveBackups.GameRunning()) { SetStatus(T("Feche o jogo antes de trocar de versão."), Yellow); return; }
        if (port == PortKey)
        {
            ShowPortView();
            await ChooseVersionAsync(prev);
            return;
        }
        _settings.PinnedVersion[port] = prev; // escolher o port já instala a fixada
        _settings.Save();
        ShowPortView();
        await SwitchVendorAsync(port);
    }

    // ------------------------------------------------------------------ depois de uma queda

    /// <summary>O preset mais leve do port escolhido (o terceiro: Desempenho, ou o Modo seguro do XEN). null = sem presets.</summary>
    private (string Name, string Detail, Dictionary<string, string> Values)? LightPreset => Presets.Length >= 3 ? Presets[2] : null;

    private bool LightPresetOn => LightPreset is { } p && SelectedSettings() is var sel && p.Values.All(v => sel.GetValueOrDefault(v.Key) == v.Value);

    /// <summary>
    /// O jogo caiu ou não abriu (com a janela aberta, no port escolhido): o segundo botão do aviso. Falta de memória ou
    /// placa que parou de responder: o preset mais leve, se ainda não está nele. Senão, se a versão foi trocada há
    /// pouco: VOLTAR PARA A ANTERIOR (o problema pode ser a versão nova).
    /// </summary>
    private void OfferAfterCrash(KnownProblem? known, string version, bool opened, string diagnostic)
    {
        if (Progress.IsVisible || _gameWatch is not null) return; // outra coisa na tela (instalando, jogo aberto de novo)
        _diagnostic = diagnostic;
        try { OfferAfterCrashButtons(known, version, opened); }
        finally { CopyDiagBtn.IsVisible = true; } // depois do SetStatus de lá (que esconde os botões)
    }

    private void OfferAfterCrashButtons(KnownProblem? known, string version, bool opened)
    {
        if (known is null) SetStatus(opened ? F("O jogo caiu ({0} {1}).", EngineName, version).Replace(" )", ")") : T("O jogo não abriu. Tente de novo."), Yellow);
        if (known?.Code is "sem_memoria" or "driver_caiu" && LightPreset is { } light && !LightPresetOn)
        {
            StatusText.Text += "\n" + F("Dica: o preset {0} pesa menos na memória e na placa.", T(light.Name));
            ShowStatusAction2(FixAction.PresetPerformance, F("USAR O PRESET {0}", T(light.Name).ToUpper(Tr.Culture)));
            return;
        }
        if (Installed is { } rec && rec.Tag == version && PreviousOf(PortKey) is { Length: > 0 } prev
            && rec.When is { } when && DateTime.Now - when < RollbackWindow)
        {
            StatusText.Text += "\n" + F("Você está na {0} desde {1}. Se piorou, dá para voltar para a {2} (o save fica).",
                version, when.ToString("g", Tr.Culture), prev);
            ShowStatusAction2(FixAction.Rollback, F("VOLTAR PARA A {0}", prev));
        }
    }

    private void ApplyLightPreset()
    {
        if (LightPreset is not { } light) return;
        if (_settingsCombos.Count == 0) BuildSettingsPanel();
        ApplyPreset(light.Values);
        SetStatus(F("✓ Preset {0} aplicado. Vale no próximo JOGAR (dá para mudar em CONFIGURAR).", T(light.Name)), Green);
    }

    // ------------------------------------------------------------------ fechou cedo: por quê?

    private (string Port, string Version, double Minutes)? _shortAsk;

    /// <summary>
    /// A partida fechou em menos de 3 minutos, sem erro no log: três botões no status (tela preta, travou, só testando).
    /// A resposta vai para o painel como "O jogo fechou logo depois de abrir: &lt;motivo&gt;" (não conta como erro).
    /// Tela preta já sugere o PRÉ-COMPILAR.
    /// </summary>
    private void AskShortReason(string port, string version, TimeSpan played)
    {
        if (Progress.IsVisible || _gameWatch is not null) return;
        _shortAsk = (port, version, played.TotalMinutes);
        SetStatus(T("Fechou rapidinho. O que aconteceu? (ajuda a melhorar o launcher)"), Yellow);
        ShortReasonBox.IsVisible = true;
    }

    private void AnswerShortReason(string reason, string label)
    {
        ShortReasonBox.IsVisible = false;
        if (_shortAsk is not { } a) return;
        _shortAsk = null;
        var report = new ErrorReport("O jogo fechou logo depois de abrir: " + reason, $"{a.Minutes:0.0} min", PortName(a.Port) + " " + a.Version,
                                     Signature: $"fechoucedo|{a.Port}|{reason}") { PortKey = a.Port, Version = a.Version, Minutes = a.Minutes };
        _ = Task.Run(() => ErrorReports.SendAsync(_settings, _cfg, report));
        if (reason == "tela preta" && PreloadRec is null && !PortPreparesOnPlay)
        {
            SetStatus(T("Valeu! Tela preta no começo costuma ser o jogo montando os shaders: o PRÉ-COMPILAR faz isso antes, com a barra."), Green);
            ShowStatusAction(FixAction.ShowPreload, T("PRÉ-COMPILAR"));
        }
        else if (reason == "não deu para começar")
        {
            // a tela de início só ouve o controle e o teclado com a janela do jogo na frente (com o foco)
            SetStatus(T("Valeu! Na próxima vez, se a tela de início não aceitar o botão, clique uma vez na janela do jogo e aperte A (ou Enter). Se mesmo assim não for, mande o terminal: VER O TERMINAL, COPIAR."), Green);
            ConsoleJumpBtn.IsVisible = true;
        }
        else SetStatus(F("Valeu! Anotado: {0}.", label), Green);
    }

    // ------------------------------------------------------------------ copiar diagnóstico

    private string _diagnostic = "";

    /// <summary>
    /// O resumo da queda, em texto para colar no Discord ou numa issue: o que aconteceu, a versão, o PC, as
    /// configurações do port e a linha do erro. Nada da pessoa (sem nome, sem pastas do usuário).
    /// </summary>
    private string BuildDiagnostic(string port, string version, string result, double minutes, double? avg, double? low,
                                   string? crash, KnownProblem? known, IReadOnlyDictionary<string, string> settings, string? log)
    {
        var ramBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        var b = new System.Text.StringBuilder();
        b.AppendLine($"**{PortName(port)} {version}** · Launcher do Rafa v{AppInfo.Version.ToString(3)}");
        b.AppendLine("Resultado: " + (result == "nao_abriu" ? "não abriu" : result == "caiu" ? $"caiu depois de {minutes:0} min" : $"fechou depois de {minutes:0} min")
                     + (avg is { } a ? $" · {a:0} FPS (mín. {low ?? a:0})" : ""));
        b.AppendLine($"Placa: {ErrorReports.MainGpu()}" + (GpuInfo.VideoMemory > 0 ? $" · {GpuInfo.VideoMemory / (double)(1UL << 30):0} GB" : ""));
        b.AppendLine($"PC: {ErrorReports.CpuName()} · {(ramBytes > 0 ? $"{ramBytes / (double)(1L << 30):0} GB de RAM" : "RAM ?")} · {Environment.OSVersion.VersionString}");
        if (settings.Count > 0) b.AppendLine("Configurações: " + string.Join(", ", settings.Select(p => $"{p.Key}={p.Value}")));
        if (known is not null) b.AppendLine("Problema conhecido: " + known.Code);
        if (crash is { Length: > 0 })
        {
            b.AppendLine("Erro:");
            b.AppendLine("```");
            b.AppendLine(crash.Length > 1500 ? crash[..1500] : crash);
            b.AppendLine("```");
        }
        if (log is not null) b.AppendLine("Log: " + System.IO.Path.GetFileName(log) + " (em PASTAS → logs do port)");
        // sem o nome da pessoa: as pastas do usuário viram %USERPROFILE%
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var text = b.ToString();
        return profile.Length > 3 ? text.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase) : text;
    }

    private async Task CopyDiagnosticAsync()
    {
        if (_diagnostic.Length == 0) return;
        try
        {
            if (Clipboard is { } cb) await cb.SetTextAsync(_diagnostic);
            CopyDiagBtn.Content = T("✓ COPIADO");
            await Task.Delay(2500);
        }
        catch { CopyDiagBtn.Content = T("NÃO DEU PARA COPIAR"); await Task.Delay(2500); }
        CopyDiagBtn.Content = T("COPIAR DIAGNÓSTICO");
    }

    // ------------------------------------------------------------------ sua última partida

    /// <summary>Guarda a partida (só neste PC) e atualiza o card.</summary>
    private void RecordSession(SessionLog s)
    {
        _settings.Sessions.Add(s);
        if (_settings.Sessions.Count > KeepSessions) _settings.Sessions.RemoveRange(0, _settings.Sessions.Count - KeepSessions);
        _settings.Save();
        ShowLastSession();
    }

    /// <summary>SUA ÚLTIMA PARTIDA do port escolhido, no card NA SUA PLACA. Sem partida nesse port: escondido.</summary>
    private void ShowLastSession()
    {
        var port = PortKey;
        var mine = _settings.Sessions.Where(x => x.Port == port).ToList();
        if (mine.Count == 0) { SetLastSessionVisible(false); return; }
        var last = mine[^1];
        var parts = new List<string> { When(last.When) };
        if (last.Result != "nao_abriu") parts.Add(Duration(last.Minutes));
        if (last.Avg is { } avg)
            parts.Add(last.Low is { } low ? F("{0} FPS (mín. {1})", Math.Round(avg), Math.Round(low)) : F("{0} FPS", Math.Round(avg)));
        parts.Add(last.Result switch
        {
            "caiu" => T("o jogo caiu"),
            "nao_abriu" => T("não abriu"),
            _ => T("fechou normal"),
        });
        LastSessionText.Text = string.Join("  ·  ", parts);
        LastSessionText.Foreground = last.Result == "ok" ? new SolidColorBrush(Color.Parse("#D9FFFFFF")) : Yellow;
        ToolTip.SetTip(LastSessionText, LastSessionText.Text + "\n\n" + F("Versão {0}. O FPS é medido com o jogo na frente e você jogando (sem menus e telas de carregamento); o mínimo é a média dos 10% piores momentos. Fica só no seu PC.",
            last.Version.Length > 0 ? last.Version : "?"));

        // comparação com a versão de antes: a média das partidas medidas de cada uma (as 5 últimas)
        LastSessionCompare.IsVisible = false;
        if (last.Avg is null || last.Version.Length == 0) { SetLastSessionVisible(true); return; }
        var prevVersion = mine.LastOrDefault(x => x.Version != last.Version && x.Version.Length > 0 && x.Avg is not null)?.Version;
        if (prevVersion is not null)
        {
            double Mean(string v) => mine.Where(x => x.Version == v && x.Avg is not null).TakeLast(5).Average(x => x.Avg!.Value);
            var diff = Mean(last.Version) - Mean(prevVersion);
            var crashesNow = Crashes(mine, last.Version);
            var crashesBefore = Crashes(mine, prevVersion);
            LastSessionCompare.Text = Math.Abs(diff) < 2
                ? F("Igual à {0} no FPS", prevVersion)
                : diff > 0 ? F("▲ {0} FPS a mais que na {1}", Math.Round(diff), prevVersion)
                           : F("▼ {0} FPS a menos que na {1}", Math.Round(-diff), prevVersion);
            // cai mais: só com 3 partidas ou mais de cada versão (com uma só, uma queda vira "100%")
            var crashesMore = crashesNow.Sessions >= 3 && crashesBefore.Sessions >= 3 && crashesNow.Rate > crashesBefore.Rate + 0.2;
            if (crashesMore) LastSessionCompare.Text += "  ·  " + F("cai mais que a {0}", prevVersion);
            LastSessionCompare.Foreground = diff <= -2 || crashesMore ? Yellow : new SolidColorBrush(Color.Parse("#993DDC97"));
            ToolTip.SetTip(LastSessionCompare, LastSessionCompare.Text + "\n" + T("A média das últimas partidas de cada versão, neste PC."));
            LastSessionCompare.IsVisible = true;
        }
        SetLastSessionVisible(true);
    }

    /// <summary>
    /// Com a última partida no card, sai o "Sempre na última versão." de baixo (na janela pequena não cabe tudo; a versão
    /// fixada já aparece na linha da versão, com o 📌).
    /// </summary>
    private void SetLastSessionVisible(bool on)
    {
        LastSessionBox.IsVisible = on;
        HeroTagline.IsVisible = !on;
    }

    private static (int Sessions, double Rate) Crashes(List<SessionLog> list, string version)
    {
        var of = list.Where(x => x.Version == version).TakeLast(10).ToList();
        return (of.Count, of.Count == 0 ? 0 : of.Count(x => x.Result != "ok") / (double)of.Count);
    }

    private static string When(DateTime t) =>
        t.Date == DateTime.Today ? F("hoje {0}", t.ToString("t", Tr.Culture))
        : t.Date == DateTime.Today.AddDays(-1) ? F("ontem {0}", t.ToString("t", Tr.Culture))
        : t.ToString("d", Tr.Culture);

    private static string Duration(double minutes) =>
        minutes < 1 ? T("menos de 1 min")
        : minutes < 60 ? F("{0} min", Math.Round(minutes))
        : F("{0} h {1} min", (int)(minutes / 60), Math.Round(minutes % 60));

    /// <summary>A prévia: as telas desta parte com dados de exemplo.</summary>
    private void DemoAfterGame(string state)
    {
        var v1 = _latest?.Tag + "-antes";
        var v2 = _latest?.Tag ?? "v2";
        var now = DateTime.Now;
        _settings.Sessions =
        [
            new() { Port = PortKey, Version = v1, When = now.AddDays(-3), Minutes = 64, Avg = 51, Low = 37, Result = "ok" },
            new() { Port = PortKey, Version = v1, When = now.AddDays(-2), Minutes = 40, Avg = 53, Low = 39, Result = "ok" },
            new() { Port = PortKey, Version = v2, When = now.AddHours(-2), Minutes = 87, Avg = 58, Low = 41, Result = state == "aftercrash" ? "caiu" : "ok" },
        ];
        _settings.SetInstalled(@"D:\Jogos\MeuBuild", new InstallRecord { Tag = v2, Previous = v1, When = now.AddHours(-20) }, PortKey);
        ShowLastSession();
        Progress.IsVisible = false;
        SetPrimary(T("JOGAR"), PlayIcon, null);
        switch (state)
        {
            case "aftercrash":
                var known = ErrorReports.Classify("memory allocation of 268435456 bytes failed")!;
                SetStatus("⚠ " + known.Advice, Yellow);
                ShowStatusAction(known.Fix, known.FixLabel);
                OfferAfterCrashDemo(known);
                break;
            case "rollback":
                SetStatus(F("O jogo caiu ({0} {1}).", EngineName, v2), Yellow);
                StatusText.Text += "\n" + F("Você está na {0} desde {1}. Se piorou, dá para voltar para a {2} (o save fica).", v2, now.AddHours(-20).ToString("g", Tr.Culture), v1);
                ShowStatusAction2(FixAction.Rollback, F("VOLTAR PARA A {0}", v1));
                break;
            case "saveguard":
                SetError(F("Não deu para fazer o backup do seu save antes de trocar para {0} (disco cheio ou pasta sem permissão?). Nada foi trocado: a sua versão continua a mesma.", v2), () => Task.CompletedTask);
                ShowStatusAction(FixAction.SkipSaveBackup, T("ATUALIZAR SEM BACKUP"));
                break;
            default:
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                break;
        }
    }

    private void OfferAfterCrashDemo(KnownProblem known)
    {
        _diagnostic = BuildDiagnostic(PortKey, _latest?.Tag ?? "", "caiu", 87, 58, 41, "memory allocation of 268435456 bytes failed", known, new Dictionary<string, string>(), null);
        CopyDiagBtn.IsVisible = true;
        if (LightPreset is not { } light) return;
        StatusText.Text += "\n" + F("Dica: o preset {0} pesa menos na memória e na placa.", T(light.Name));
        ShowStatusAction2(FixAction.PresetPerformance, F("USAR O PRESET {0}", T(light.Name).ToUpper(Tr.Culture)));
    }

    private void InitAfterGame()
    {
        StatusAction2Btn.Click += async (_, _) =>
        {
            var fix = _statusFix2;
            StatusAction2Btn.IsVisible = false;
            if (fix == FixAction.PresetPerformance) ApplyLightPreset();
            else if (fix == FixAction.Rollback) await RollbackAsync(PortKey);
        };
        CopyDiagBtn.Click += async (_, _) => await CopyDiagnosticAsync();
        ShortBlackBtn.Click += (_, _) => AnswerShortReason("tela preta", T("tela preta"));
        ShortFrozeBtn.Click += (_, _) => AnswerShortReason("travou ou lento", T("travou ou lento"));
        ShortTestBtn.Click += (_, _) => AnswerShortReason("só testando", T("só testando"));
        ShortStartBtn.Click += (_, _) => AnswerShortReason("não deu para começar", T("não deu para começar"));
    }
}
