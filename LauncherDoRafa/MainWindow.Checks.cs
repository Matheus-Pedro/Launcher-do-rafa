using System.Diagnostics;
using System.Net.Http.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// "Seu PC está pronto?" (PcCheck) na tela: o botão ao lado de "Sua placa" (verde, amarelo ou vermelho), a janela com
/// cada item e o que fazer, e o aviso antes do JOGAR quando tem algo vermelho ("JOGAR MESMO ASSIM" não pergunta de novo
/// sobre aqueles avisos nesta placa e neste port). E os botões que resolvem: os mesmos dos erros conhecidos.
/// </summary>
public partial class MainWindow
{
    private List<PcItem> _pcItems = new();
    private int _pcCheckRun;
    private FixAction _statusFix, _preloadFix;

    private void SetupChecks()
    {
        PcCheckBtn.Click += (_, _) => OpenPcCheck(beforePlay: false);
        PcCheckCloseBtn.Click += (_, _) => PcCheckOverlay.IsVisible = false;
        PcCheckRecheckBtn.Click += async (_, _) => { _settings.MeshShaderChecks.Remove(GpuInfo.Current); await RunPcCheckAsync(); };
        PcCheckPlayBtn.Click += async (_, _) =>
        {
            foreach (var item in PcBlockers()) _settings.PcCheckIgnored.Add(PcIgnoreKey(item.Code));
            _settings.Save();
            PcCheckOverlay.IsVisible = false;
            await LaunchAsync();
        };
        StatusActionBtn.Click += async (_, _) => await DoFixAsync(_statusFix);
        PreloadFixBtn.Click += async (_, _) => await DoFixAsync(_preloadFix);
    }

    private string PcIgnoreKey(string code) => $"{GpuInfo.Current}|{PortKey}|{code}";

    /// <summary>Os vermelhos que a pessoa ainda não mandou ignorar: param o JOGAR com o aviso.</summary>
    private List<PcItem> PcBlockers() =>
        _pcItems.Where(i => i.Level == PcItem.Bad && !_settings.PcCheckIgnored.Contains(PcIgnoreKey(i.Code))).ToList();

    /// <summary>A pasta onde o port escolhido grava (shaders, saves): é o disco que precisa de espaço.</summary>
    private string? PortDataDir() => IsAmd ? XenDir : IsCoolFox ? CoolFox.Home : IsFoxhound ? Foxhound.Home : IsVamdLike ? VamdDir : IsMandy ? Mandy.Home : IsJaxeNv ? JaxeNvidia.Home : IsScarlett ? Scarlett.Home : IsOldWolf ? OldWolf.Home : IsBelobug ? Belobug.Home : IsLarpAny ? CurLarp.Home : IsSandBar ? SandBar.Home : IsMiniVi ? MiniVi.Home : IsTuring ? Turing.Home : IsReVictory ? ReVictory.Home : IsLeila ? Leila.Home : IsWhiplash ? Whiplash.Home(PortKey) : IsXmem ? Xmem.Root : IsSixmoon ? Sixmoon.Home : IsDonnie ? Donnie.Home : IsDarner ? Darner.Home : VictorySettings.Home;

    /// <summary>RAM e memória da placa de quem joga bem cada port (do servidor; uma vez por port nesta abertura).</summary>
    private readonly Dictionary<string, (double? RamLow, double? RamMid, double? VramLow, double? VramMid, int Pcs)?> _requirements = new();

    /// <summary>
    /// Compara o PC com o de quem joga bem o port (pelo launcher, nos últimos 30 dias): abaixo de 3 de cada 4 deles na
    /// RAM ou na placa, amarelo com o preset mais leve; parecido, verde. Sem servidor ou com poucos PCs: nada.
    /// </summary>
    private async Task<PcItem?> RequirementItemAsync(string port)
    {
        if (!Online.Enabled(_cfg)) return null;
        if (!_requirements.TryGetValue(port, out var req))
        {
            try
            {
                using var doc = await GitHub.Http.GetFromJsonAsync<System.Text.Json.JsonDocument>(
                    $"{_cfg.OnlineUrl.TrimEnd('/')}/requisitos?port={Uri.EscapeDataString(port)}", _cts.Token);
                static double? Stat(System.Text.Json.JsonElement e, string key, string which) =>
                    e.TryGetProperty(key, out var o) && o.ValueKind == System.Text.Json.JsonValueKind.Object
                    && o.TryGetProperty(which, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Number ? v.GetDouble() : null;
                var root = doc!.RootElement;
                req = (Stat(root, "ram", "p25"), Stat(root, "ram", "median"), Stat(root, "vram", "p25"), Stat(root, "vram", "median"),
                       root.TryGetProperty("pcs", out var n) ? n.GetInt32() : 0);
            }
            catch { req = null; } // servidor antigo ou fora do ar: tenta na próxima abertura
            _requirements[port] = req;
        }
        if (req is not { Pcs: >= 5 } r || r.RamLow is null && r.VramLow is null) return null;
        var ramBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        double? ram = ramBytes > 0 ? Math.Round(ramBytes / (double)(1L << 30)) : null;
        double? vram = GpuInfo.VideoMemory > 0 ? Math.Round(GpuInfo.VideoMemory / (double)(1UL << 30)) : null;
        var lowRam = ram is { } a && r.RamLow is { } la && a < la;
        var lowVram = vram is { } b && r.VramLow is { } lb && b < lb;
        string Gb(double? v) => v is { } x ? x.ToString("0", Tr.Culture) : "?";
        var name = PortName(port);
        // numa RTX 20 de até 6 GB com até 24 GB de RAM: só uma frase lembrando que o Turing é feito para esse PC
        var turingHint = lowVram && port != Turing.Key && Turing.LowSpecPc && FrameGenCard.RtxSeries(GpuName()) == 20
            ? " " + Tr.T("O Turing (na lista de ports) é feito para PCs assim: RTX 20, placa de 6 GB e 16 GB de RAM.") : "";
        if (lowRam || lowVram)
            return new PcItem("req", PcItem.Warn, Tr.T("Abaixo de quem joga bem este port"),
                Tr.F("3 de cada 4 PCs que jogam bem o {0} têm {1} GB de RAM ou mais e {2} GB na placa ou mais. O seu: {3} GB de RAM e {4} GB na placa. Pode rodar, mas com mais quedas: o preset mais leve ajuda.",
                     name, Gb(r.RamLow), Gb(r.VramLow), Gb(ram), Gb(vram)) + turingHint,
                LightPreset is not null ? FixAction.PresetPerformance : FixAction.None,
                LightPreset is { } lp ? Tr.F("USAR O PRESET {0}", Tr.T(lp.Name).ToUpper(Tr.Culture)) : "");
        return new PcItem("req", PcItem.Ok, Tr.T("Parecido com quem joga bem este port"),
            Tr.F("Quem joga bem o {0} costuma ter {1} GB de RAM e {2} GB na placa ({3} PCs pelo launcher). O seu: {4} GB e {5} GB.",
                 name, Gb(r.RamMid), Gb(r.VramMid), r.Pcs, Gb(ram), Gb(vram)));
    }

    private async Task RunPcCheckAsync()
    {
        if (PreviewMode) return; // a prévia mostra os itens de exemplo (DemoPcItems)
        var run = ++_pcCheckRun;
        var full = GpuInfo.Current;
        var gpu = GpuName();
        bool? mesh = _settings.MeshShaderChecks.TryGetValue(full, out var cached) ? cached : null;
        if (mesh is null && full.Length > 0 && OperatingSystem.IsWindows())
        {
            mesh = await Task.Run(PcCheck.MeshShaders); // uns 100 ms, uma vez por placa e driver
            if (mesh is { } v) { _settings.MeshShaderChecks[full] = v; _settings.Save(); }
        }
        ErrorReports.GpuMeshChecked = mesh is null ? null : mesh.Value ? "1" : "0";
        var port = PortKey;
        var game = HasFolder ? _settings.GamePath : null;
        var data = PortDataDir();
        List<PcItem> items;
        var frameGen = FrameGenOn();
        try { items = await Task.Run(() => PcCheck.Run(port, game, data, gpu, mesh, frameGen)); }
        catch { return; }
        if (await RequirementItemAsync(port) is { } req) items.Add(req); // o seu PC x quem joga bem este port
        if (run != _pcCheckRun) return; // trocou de port ou de pasta enquanto isso
        _pcItems = items;
        ShowPcCheckButton();
        if (PcCheckOverlay.IsVisible) FillPcCheck();
    }

    /// <summary>O Frame Generation está ligado nas opções do port escolhido (um FRAMEGEN/FRAME_GEN com valor de ligado)?</summary>
    private bool FrameGenOn()
    {
        try
        {
            return PortSettingsNow().Any(kv =>
                (kv.Key.Contains("FRAMEGEN", StringComparison.OrdinalIgnoreCase) || kv.Key.Contains("FRAME_GEN", StringComparison.OrdinalIgnoreCase))
                && kv.Value.Trim().ToLowerInvariant() is { Length: > 0 } v && v is not ("0" or "off" or "false" or "no" or "auto" or "none" or "desligado"));
        }
        catch { return false; }
    }

    private void ShowPcCheckButton()
    {
        var bad = _pcItems.Count(i => i.Level == PcItem.Bad);
        var warn = _pcItems.Count(i => i.Level == PcItem.Warn);
        PcCheckBtn.Content = bad > 0 ? (bad == 1 ? T("✕ 1 PROBLEMA") : F("✕ {0} PROBLEMAS", bad))
            : warn > 0 ? (warn == 1 ? T("⚠ 1 AVISO") : F("⚠ {0} AVISOS", warn))
            : T("✓ PC PRONTO");
        PcCheckBtn.Foreground = bad > 0 ? Red : warn > 0 ? Yellow : Green;
        PcCheckBtn.IsVisible = _pcItems.Count > 0;
    }

    private void OpenPcCheck(bool beforePlay)
    {
        PcCheckTitle.Text = beforePlay ? T("ANTES DE JOGAR") : T("SEU PC ESTÁ PRONTO?");
        PcCheckSub.Text = beforePlay
            ? T("Achamos algo que costuma impedir o jogo de rodar. Dá para resolver aqui, ou jogar mesmo assim.")
            : F("O que mais derruba o jogo, conferido no seu PC para o {0}.", PortDisplayName);
        PcCheckPlayBtn.IsVisible = beforePlay;
        FillPcCheck();
        PcCheckOverlay.IsVisible = true;
    }

    private void FillPcCheck()
    {
        PcCheckList.Children.Clear();
        foreach (var item in _pcItems.OrderByDescending(i => i.Level))
        {
            var (icon, brush) = item.Level switch { PcItem.Bad => ("✕", Red), PcItem.Warn => ("⚠", Yellow), _ => ("✓", Green) };
            var text = new StackPanel { Spacing = 2 };
            text.Children.Add(new TextBlock { Text = item.Title, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
            if (item.Detail.Length > 0)
                text.Children.Add(new TextBlock { Text = item.Detail, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#B3FFFFFF")), TextWrapping = TextWrapping.Wrap });
            if (item.Fix != FixAction.None && item.Level > PcItem.Ok)
            {
                var fix = item.Fix;
                var btn = new Button { Content = item.FixLabel, Classes = { "ghost" }, FontSize = 10, Padding = new Thickness(10, 4), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                btn.Click += async (_, _) => await DoFixAsync(fix);
                text.Children.Add(btn);
            }
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("26,*") };
            row.Children.Add(new TextBlock { Text = icon, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = brush, Margin = new Thickness(0, 1, 0, 0) });
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            PcCheckList.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse(item.Level == PcItem.Bad ? "#1FFF5C5C" : item.Level == PcItem.Warn ? "#14FFD166" : "#0FFFFFFF")),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 9), Child = row,
            });
        }
    }

    // ------------------------------------------------------------------ recomendado para a sua placa (do servidor)

    /// <summary>Uma versão caindo muito (a instalada) e uma bem melhor do mesmo port.</summary>
    private sealed record VersionAdvice(string Bad, double BadRate, string Best, double BestRate);

    /// <summary>A configuração que mais rende na placa da pessoa (pelo menos 2 PCs com FPS em jogo).</summary>
    private sealed record RecommendedConfig(string Port, string Label, double Fps, int Pcs, Dictionary<string, string> Settings);

    private VersionAdvice? _versionAdvice;

    /// <summary>
    /// A versão do port em que o mod menu está mais estável pelos dados do servidor (mod_best_version): quedas e "não
    /// abriu" de todas as partidas, entre as versões em que o mod menu liga. Rate = taxa de falha; Sessions = partidas.
    /// Mine* = a instalada (Sessions 0 = sem dados).
    /// </summary>
    private sealed record ModVersionAdvice(string Port, string Best, double BestRate, int BestSessions, double MineRate, int MineSessions);
    private ModVersionAdvice? _modVersion;
    private RecommendedConfig? _recommended;

    /// <summary>
    /// Pergunta ao servidor (/recomenda) como estão as versões do port escolhido e qual configuração rende mais na
    /// placa. Versão instalada com 30% ou mais de quedas (10 partidas ou mais) e outra com no máximo metade disso: avisa
    /// lá em cima, com o botão que troca (menos no Donnie, o nosso port). Sem servidor: nada.
    /// </summary>
    private async Task LoadRecommendAsync()
    {
        if (!Online.Enabled(_cfg)) return;
        var port = PortKey;
        try
        {
            var url = $"{_cfg.OnlineUrl.TrimEnd('/')}/recomenda?gpu={Uri.EscapeDataString(GpuName())}&port={port}";
            using var doc = await GitHub.Http.GetFromJsonAsync<System.Text.Json.JsonDocument>(url, _cts.Token);
            if (doc is null || port != PortKey) return;
            var root = doc.RootElement;
            var versions = root.GetProperty("versions").EnumerateArray()
                .Select(v => (Version: v.GetProperty("version").GetString() ?? "", Sessions: v.GetProperty("sessions").GetInt32(),
                              Rate: v.TryGetProperty("fail_rate", out var r) && r.ValueKind == System.Text.Json.JsonValueKind.Number ? r.GetDouble() : 0))
                .ToList();
            var best = root.TryGetProperty("best_version", out var b) ? b.GetString() : null;
            _modVersion = null;
            if (port is not (Donnie.Key or Donnie.AmdKey) // no Donnie, nenhum aviso puxa para versão antiga (ver abaixo)
                && root.TryGetProperty("mod_best_version", out var mb) && mb.GetString() is { Length: > 0 } modBest
                && versions.FirstOrDefault(v => v.Version == modBest) is { Sessions: > 0 } mbv)
            {
                var cur = versions.FirstOrDefault(v => v.Version == Installed?.Tag);
                _modVersion = new ModVersionAdvice(port, modBest, mbv.Rate, mbv.Sessions, cur.Rate, cur.Sessions);
            }
            _versionAdvice = null;
            // No Donnie (NVIDIA e AMD), o nosso port, nunca: a versão nova precisa de gente jogando para o painel dizer
            // como ela está, e o aviso mandava todo mundo para uma antiga. E a conta engana nele: até a 0.1.5 a queda
            // não ia para o log da partida, então as versões de antes "caem" menos só por não contarem (a v0.1.1 com
            // 6% contra 31% da v0.2.0, em 04/12/2026). VERSÕES continua aí para quem quiser voltar.
            if (port is not (Donnie.Key or Donnie.AmdKey)
                && Installed?.Tag is { Length: > 0 } mine && best is not null && best != mine
                && versions.FirstOrDefault(v => v.Version == mine) is { Sessions: >= 10 } bad && bad.Rate >= 0.30
                && versions.FirstOrDefault(v => v.Version == best) is { } good && good.Rate <= bad.Rate / 2
                && !_settings.AdviceDismissed.Contains($"{port}|{mine}"))
                _versionAdvice = new VersionAdvice(mine, bad.Rate, best, good.Rate);
            _recommended = null;
            if (root.TryGetProperty("config", out var c) && c.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                var values = c.GetProperty("settings").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "");
                if (values.Remove("COOLFOX_PROFILE_RESOLVED", out var profile)) values[CoolFoxSettings.ProfileVar] = profile; // "auto" vira o perfil
                _recommended = new RecommendedConfig(port, c.GetProperty("label").GetString() ?? "", c.GetProperty("fps").GetDouble(), c.GetProperty("pcs").GetInt32(), values);
            }
            ShowUpdateBanner();
            // o cartão "recomendado" entra (o painel foi montado antes de a resposta chegar); aberto, recarrega os valores
            BuildSettingsPanel();
            if (SettingsOverlay.IsVisible) OpenSettings();
        }
        catch { /* sem servidor ou sem dados: sem recomendação */ }
    }

    /// <summary>As opções com os nomes das listas do CONFIGURAR ("Series S · 540p · Performance · 2x"). null = não deu.</summary>
    private string? FriendlySettings(Dictionary<string, string> values)
    {
        var parts = new List<string>();
        foreach (var (key, value) in values)
        {
            if (!_settingsCombos.TryGetValue(key, out var combo) || combo.Tag is not VictoryOption opt) continue;
            var label = opt.Values.FirstOrDefault(v => v.Value == value).Label;
            if (!string.IsNullOrEmpty(label)) parts.Add(T(label));
        }
        return parts.Count > 0 ? string.Join("  ·  ", parts) : null;
    }

    /// <summary>O cartão "RECOMENDADO PARA A SUA PLACA" em cima dos presets, com APLICAR. null = sem recomendação.</summary>
    private Control? BuildRecommendedRow()
    {
        if (_recommended is not { } rec || rec.Port != PortKey || rec.Settings.Count == 0) return null;
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = T("RECOMENDADO PARA A SUA PLACA"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2, Foreground = new SolidColorBrush(Color.Parse("#3DDC97")) });
        text.Children.Add(new TextBlock { Text = FriendlySettings(rec.Settings) ?? rec.Label.Replace(" · ", "  ·  "), FontSize = 12, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock
        {
            Text = F("Uns {0} FPS em jogo, de {1} PCs com a {2} pelo launcher.", Math.Round(rec.Fps), rec.Pcs, GpuName() is { Length: > 0 } g ? g : T("essa placa")),
            FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF")), TextWrapping = TextWrapping.Wrap,
        });
        var apply = new Button { Content = T("APLICAR"), Classes = { "ghost" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        apply.Click += (_, _) =>
        {
            ApplyPreset(rec.Settings);
            if (SettingsNote.Foreground == Green) SettingsNote.Text = T("✓ Recomendado aplicado, vale no JOGAR");
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(text);
        Grid.SetColumn(apply, 1);
        row.Children.Add(apply);
        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#143DDC97")), BorderBrush = new SolidColorBrush(Color.Parse("#553DDC97")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9), Margin = new Thickness(0, 0, 0, 10), Child = row,
        };
    }

    /// <summary>Itens de exemplo para a prévia (um de cada cor).</summary>
    private List<PcItem> DemoPcItems() =>
    [
        new("mesh", PcItem.Ok, T("Placa compatível"), F("A {0} tem mesh shaders.", "NVIDIA GeForce RTX 4070")),
        new("memory", PcItem.Bad, T("Memória virtual pequena"),
            F("{0} GB de RAM + {1} GB de memória virtual: pouco para o jogo, que cai por falta de memória. Deixe em \"Gerenciado pelo sistema\" (ou pelo menos {2} GB).", 16, 4, 24),
            FixAction.VirtualMemory, T("AJUSTAR A MEMÓRIA VIRTUAL")),
        new("marker", PcItem.Bad, T("Código-fonte de um port na pasta do jogo"),
            F("Tem um arquivo .victory-root em {0} (vem do código-fonte de um port extraído ali). Os ports se recusam a gravar shaders e saves nessa pasta. Apagar esse arquivo é seguro: ele é vazio.", @"D:\Jogos\MeuBuild"),
            FixAction.RemoveSourceMarker, T("APAGAR O ARQUIVO")),
        new("disk", PcItem.Warn, T("Espaço em disco apertado"), F("{0} GB livres em {1}. O cache de shaders cresce com o tempo: o ideal é ter 25 GB ou mais.", 18, @"D:\"), FixAction.ChangeFolder, T("ABRIR PASTAS")),
        new("req", PcItem.Warn, T("Abaixo de quem joga bem este port"),
            F("3 de cada 4 PCs que jogam bem o {0} têm {1} GB de RAM ou mais e {2} GB na placa ou mais. O seu: {3} GB de RAM e {4} GB na placa. Pode rodar, mas com mais quedas: o preset mais leve ajuda.", "Victory NVIDIA", 32, 8, 16, 12),
            FixAction.PresetPerformance, F("USAR O PRESET {0}", T("Desempenho").ToUpper(Tr.Culture))),
    ];

    // ------------------------------------------------------------------ os botões que resolvem

    private void ShowStatusAction(FixAction fix, string label)
    {
        _statusFix = fix;
        StatusActionBtn.Content = label;
        StatusActionBtn.IsVisible = fix != FixAction.None && label.Length > 0;
    }

    /// <summary>O aviso do pré-compilar: se é um erro conhecido, o botão que resolve aparece embaixo dele.</summary>
    private void ShowPreloadFix(string? error)
    {
        var known = ErrorReports.Classify(error);
        _preloadFix = known?.Fix ?? FixAction.None;
        PreloadFixBtn.Content = known?.FixLabel ?? "";
        PreloadFixBtn.IsVisible = _preloadFix != FixAction.None;
        if (known is not null) PreloadErrorText.Text = (error ?? "") + "\n\n" + known.Advice;
    }

    private async Task DoFixAsync(FixAction fix)
    {
        switch (fix)
        {
            case FixAction.VirtualMemory:
                // Opções de desempenho do Windows: aba Avançado → Memória virtual → Alterar
                StartTool("SystemPropertiesPerformance.exe");
                SetStatus(IsTuring
                    // o README do Turing: fixa em 32 GB ou mais, no SSD mais rápido (num HD, 0,05 fps)
                    ? T("Na janela que abriu: aba Avançado → Memória virtual → Alterar → desmarque \"Gerenciar automaticamente\", escolha o SSD mais rápido, \"Tamanho personalizado\" com 32768 no inicial e no máximo → Definir. Depois reinicie o PC.")
                    : T("Na janela que abriu: aba Avançado → Memória virtual → Alterar → \"Gerenciar automaticamente\". Depois reinicie o PC."), Yellow);
                break;
            case FixAction.Hags:
                StartTool("ms-settings:display-advancedgraphics");
                SetStatus(T("Ligue \"Agendamento de GPU acelerado por hardware\" e reinicie o PC. Depois o Frame Generation liga."), Yellow);
                break;
            case FixAction.SmartAppControl:
                StartTool("windowsdefender://appbrowser");
                SetStatus(T("Em \"Controle de aplicativos e do navegador\" → \"Controle Inteligente de Aplicativos\". Atenção: desligado, o Windows só deixa ligar de novo reinstalando o Windows."), Yellow);
                break;
            case FixAction.Antivirus:
                StartTool("windowsdefender://threatsettings");
                SetStatus(T("Em \"Configurações de proteção contra vírus e ameaças\" → Exclusões → Adicionar: a pasta do jogo e a pasta Temp\\LauncherDoRafa."), Yellow);
                break;
            case FixAction.Driver:
                StartTool(GpuName().Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || GpuName().Contains("GeForce", StringComparison.OrdinalIgnoreCase)
                    ? "https://www.nvidia.com/Download/index.aspx" : "https://www.amd.com/en/support/download/drivers.html");
                break;
            case FixAction.Versions:
                PcCheckOverlay.IsVisible = false;
                await OpenVersionsAsync();
                break;
            case FixAction.RemoveSourceMarker:
                if (!HasFolder) break;
                var removed = await Task.Run(() => PcCheck.RemoveSourceMarkers(_settings.GamePath));
                SetStatus(removed > 0 ? T("Pronto: o arquivo .victory-root foi apagado. Pode pré-compilar e jogar.")
                                      : T("Não deu para apagar o .victory-root (sem permissão?). Apague à mão: ele fica na pasta do jogo, oculto."),
                          removed > 0 ? Green : Yellow);
                PreloadErrorBox.IsVisible = PreloadErrorBox.IsVisible && removed == 0;
                await RunPcCheckAsync();
                break;
            case FixAction.ChangeFolder:
                PcCheckOverlay.IsVisible = false;
                if (_pcItems.Any(i => i.Code == "folder" && i.Fix == FixAction.ChangeFolder) && !_pcItems.Any(i => i.Code == "disk" && i.Level > PcItem.Ok))
                    await PickFolderAsync();
                else OpenFolders();
                break;
            case FixAction.ShowPreload:
                OpenPreload();
                return;
            case FixAction.Rollback:
                await RollbackAsync(PortKey);
                return;
            case FixAction.SceneSize:
                PcCheckOverlay.IsVisible = false;
                FixSceneSize();
                return;
            case FixAction.PresetPerformance:
                PcCheckOverlay.IsVisible = false;
                ApplyLightPreset();
                return;
            case FixAction.SkipSaveBackup:
                _skipSaveGuard = true;
                await InstallAsync();
                return;
            case FixAction.ChangePort:
                PcCheckOverlay.IsVisible = false;
                // o port da marca da placa que menos cai: VIctory AMD nas AMD, Victory NVIDIA nas NVIDIA (painel de 02/12:
                // 98% e 92% sem cair; o XEN tinha muitos "não abriu" e o cool_fox cai em quase metade das partidas)
                // pela placa do PC, não pela marca do port: no Whiplash AMD numa placa AMD (sem RAM, Windows 10) o botão
                // "TROCAR PARA AMD" ia para o Victory NVIDIA, porque o port já era "de AMD"
                await SwitchVendorAsync(ChangePortTarget());
                break;
        }
        StatusActionBtn.IsVisible = false;
    }

    /// <summary>
    /// A queda de +0x2219650 (o perfil de console não aguenta o tamanho de imagem): no arquivo do menu F1 do port, a
    /// imagem do Series S de 1080 (DLAA) volta a 720, que é o que o docs/crash-addresses.md manda; sem essa linha, as
    /// configurações do port voltam ao padrão.
    /// </summary>
    private void FixSceneSize()
    {
        var file = IsSixmoon ? SixmoonSettings.FilePath : IsDonnie ? DonnieSettings.FilePath : IsDarner ? DarnerSettings.FilePath
            : IsLeila ? (File.Exists(System.IO.Path.Combine(Leila.VictoryHome, "leila-settings.txt")) ? System.IO.Path.Combine(Leila.VictoryHome, "leila-settings.txt") : System.IO.Path.Combine(Leila.VictoryHome, "victory-settings.txt")) : IsMiniVi ? MiniVi.SettingsFilePath : IsTuring ? Turing.SettingsFilePath : IsVictory ? VictorySettings.FilePath : null;
        var changed = false;
        try
        {
            if (file is not null && File.Exists(file))
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                    if (System.Text.RegularExpressions.Regex.IsMatch(lines[i], @"^[A-Z]+_MENU_S_RES=1080\s*$"))
                    {
                        lines[i] = lines[i][..lines[i].IndexOf('=')] + "=720";
                        changed = true;
                    }
                if (changed) File.WriteAllLines(file, lines);
            }
        }
        catch { /* sem acesso: vai para o padrão */ }
        if (!changed)
        {
            if (IsLeila && file is not null) try { File.Delete(file); } catch { /* fica o do launcher */ }
            ResetSettings();
            SettingsOverlay.IsVisible = false;
        }
        SetStatus(changed ? T("Pronto: a imagem do Series S voltou para 720p. Pode jogar.") : F("Pronto: as configurações do {0} voltaram ao padrão. Pode jogar.", EngineName), Green);
    }

    /// <summary>
    /// Para onde o "TROCAR" de um aviso leva: o port que menos cai na marca da placa do PC (VIctory AMD nas AMD, Victory
    /// NVIDIA nas NVIDIA). Sem saber a placa, o da outra marca do port escolhido.
    /// </summary>
    private string ChangePortTarget() => PortKey != OldWolf.Key && _settings.MeshShaderChecks.TryGetValue(GpuInfo.Current, out var hasMesh) && !hasMesh
        ? OldWolf.Key // placa sem mesh shaders (RX 580, GTX 10): o único port feito para ela
        : SuggestedGpu() switch
    {
        // o Donnie e o larp trocam de pacote (NVIDIA <-> AMD), os outros vão para o port da marca que menos cai
        "amd" => PortKey == Donnie.Key ? Donnie.AmdKey : PortKey == Larp.Key ? Larp.AmdKey : PortKey == "vamd" ? "amd" : "vamd",
        "nvidia" => PortKey == Donnie.AmdKey ? Donnie.Key : PortKey == Larp.AmdKey ? Larp.Key : PortKey == "nvidia" ? Donnie.Key : "nvidia",
        _ => PortVendor == "amd" ? "nvidia" : "vamd",
    };

    private static void StartTool(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch { /* sem o programa (Windows diferente): o texto do status explica */ }
    }
}
