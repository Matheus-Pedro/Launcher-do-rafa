using Avalonia.Controls;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// Depois da partida e em volta da instalação:
/// - SUA ÚLTIMA PARTIDA (no card NA SUA PLACA): quanto jogou, o FPS médio e o mínimo típico, como terminou e a
///   comparação com a versão de antes. Fica só no PC (settings), as últimas partidas de cada port.
/// - VOLTAR PARA A ANTERIOR: no ⋯ da biblioteca e, se o jogo caiu ou não abriu logo depois de trocar de versão, no aviso.
/// - Caiu por falta de memória ou com a placa parando de responder: oferece o preset Desempenho (um clique).
/// - Port EM TESTE na primeira instalação: diz de onde vem o código e pede para confirmar.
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
    private void OfferAfterCrash(KnownProblem? known, string version, bool opened)
    {
        if (Progress.IsVisible || _gameWatch is not null) return; // outra coisa na tela (instalando, jogo aberto de novo)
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

    // ------------------------------------------------------------------ port em teste: de onde vem o código

    private TaskCompletionSource<bool>? _trustAnswer;

    /// <summary>
    /// Antes da primeira instalação de um port EM TESTE: de quem é o código, que ninguém revisa, e pede para confirmar.
    /// Confirmou uma vez: não pergunta de novo para esse port. false = a pessoa não quis.
    /// </summary>
    private async Task<bool> ConfirmTrustAsync(string port)
    {
        var info = InfoOf(port);
        if (!info.Tags.Contains(T("EM TESTE")) || _settings.TrustedPorts.Contains(port) || PreviewMode) return true;
        FillTrust(port);
        _trustAnswer = new TaskCompletionSource<bool>();
        TrustOverlay.IsVisible = true;
        var yes = await _trustAnswer.Task;
        TrustOverlay.IsVisible = false;
        _trustAnswer = null;
        if (yes)
        {
            _settings.TrustedPorts.Add(port);
            _settings.Save();
        }
        return yes;
    }

    private void FillTrust(string port)
    {
        var info = InfoOf(port);
        TrustTitle.Text = F("{0} ESTÁ EM TESTE", info.Name.ToUpper(Tr.Culture));
        TrustText.Text = port == "mandy"
            ? F("O {0} é feito por {1} (github.com/{1}/{2}). Eles não publicam o programa pronto: o launcher compila o código deles no GitHub, sem mudar nada, e instala.", info.Name, info.Owner, info.Repo)
            : F("O {0} é feito por {1} (github.com/{1}/{2}). O launcher baixa o programa direto de lá (ou do backup da mesma versão), sem mudar nada, e instala.", info.Name, info.Owner, info.Repo);
        TrustDetail.Text = T("Ninguém revisa esse código antes: é um port novo, ainda em teste. Ele roda no seu PC como qualquer programa. Instale se confia no autor. Os seus saves ficam separados dos outros ports.");
        TrustRepoBtn.Tag = $"https://github.com/{info.Owner}/{info.Repo}";
    }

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
            case "trust":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                FillTrust(PortKey);
                TrustOverlay.IsVisible = true;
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
        if (LightPreset is not { } light) return;
        StatusText.Text += "\n" + F("Dica: o preset {0} pesa menos na memória e na placa.", T(light.Name));
        ShowStatusAction2(FixAction.PresetPerformance, F("USAR O PRESET {0}", T(light.Name).ToUpper(Tr.Culture)));
    }

    private void AnswerTrust(bool yes) => _trustAnswer?.TrySetResult(yes);

    private void InitAfterGame()
    {
        StatusAction2Btn.Click += async (_, _) =>
        {
            var fix = _statusFix2;
            StatusAction2Btn.IsVisible = false;
            if (fix == FixAction.PresetPerformance) ApplyLightPreset();
            else if (fix == FixAction.Rollback) await RollbackAsync(PortKey);
        };
        TrustYesBtn.Click += (_, _) => AnswerTrust(true);
        TrustNoBtn.Click += (_, _) => AnswerTrust(false);
        TrustCloseBtn.Click += (_, _) => AnswerTrust(false);
        TrustRepoBtn.Click += (_, _) => { if (TrustRepoBtn.Tag is string url) OpenUrl(url); };
    }
}
