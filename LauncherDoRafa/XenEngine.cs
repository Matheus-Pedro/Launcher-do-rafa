using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>
/// RAZDA4A XEN: a versão para placas AMD (RDNA2+), do mesmo VIctory de onde vem o Victory NVIDIA.
/// Não tem releases no GitHub: a versão pronta é o próprio branch main (WAVE.json diz qual "wave" é).
/// Fica numa pasta própria dentro da pasta do jogo (RAZDA4A-XEN\) e abre o jogo pelo script dele mesmo,
/// "RAZDA4A XEN.bat --no-gui", para seguir sempre os ajustes que o autor coloca lá.
/// </summary>
public static class Xen
{
    public const string Folder = "RAZDA4A-XEN";
    public const string RuntimeExe = "RAZDA4A_XEN.exe";
    public const string LaunchBat = "RAZDA4A XEN.bat";
    public const string WarmBat = "warm_shaders.bat";
    public const string PrefsFile = "launcher_prefs.bat";
    public const string ConfigFile = "config.bat";

    /// <summary>Script de abrir que o launcher monta a partir do do XEN (com as opções avançadas por cima).</summary>
    public const string RafaLaunchBat = "rafa_launch.bat";
    /// <summary>As opções avançadas do CONFIGURAR (VICTORY_*), chamadas pelo rafa_launch.bat logo antes de abrir.</summary>
    public const string OverridesFile = "rafa_overrides.bat";

    /// <summary>Nunca substituídos numa atualização: escolhas da pessoa e o que o XEN já preparou.</summary>
    private static readonly string[] Keep = [ConfigFile, PrefsFile, OverridesFile, "cache", "data", "logs", "saves-backup"];

    public static string Dir(string gameDir) => Path.Combine(gameDir, Folder);

    /// <summary>Caminho do executável do jogo (o mesmo que o launcher usa para reconhecer a pasta).</summary>
    public static string? GameExe(Config cfg, string gameDir) =>
        cfg.GameExeNames.Select(n => Path.Combine(gameDir, n)).FirstOrDefault(File.Exists);

    public static bool KeepOnUpdate(string relPath)
    {
        var first = relPath.Replace('\\', '/').Split('/')[0];
        return Keep.Any(k => k.Equals(first, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Os arquivos sem os quais o XEN não abre (os mesmos que o launcher oficial confere).</summary>
    public static bool LooksComplete(string xenDir) =>
        File.Exists(Path.Combine(xenDir, RuntimeExe))
        && File.Exists(Path.Combine(xenDir, "D3D12", "D3D12Core.dll"))
        && File.Exists(Path.Combine(xenDir, "fidelityfx", "amd_fidelityfx_upscaler_dx12.dll"))
        && File.Exists(Path.Combine(xenDir, LaunchBat));

    // ------------------------------------------------------------------ opções (o CONFIGURAR do AMD)

    private static readonly (string, string)[] ProfileDefault = [("", "Padrão do perfil")];
    private static (string, string)[] Def(params (string, string)[] v) => [.. ProfileDefault, .. v];

    /// <summary>
    /// As do launcher oficial do XEN (tools/launcher: perfil, geração de quadros, pular abertura e o Customizer).
    /// XEN_* vão no launcher_prefs.bat (o mesmo formato do launcher dele); VICTORY_* vão no rafa_overrides.bat,
    /// por cima do que o perfil escolhido define. "Padrão do perfil" = não mexe, vale o que o perfil manda.
    /// Todas conferidas no RAZDA4A_XEN.exe do branch main.
    /// </summary>
    public static readonly VictoryOption[] Options =
    [
        // Wave 14: o XEN só tem dois perfis, o Principal ("balanced") e o Modo seguro. Os antigos (wave13_fps,
        // low_commit, cbv_exp) viram o Principal, aqui (Current) e no próprio .bat dele.
        new("XEN_PROFILE", "Perfil", "Principal: placas de 12 a 16 GB ou mais (recomendado). Modo seguro: placas de 8 GB, ou se o jogo fechar sozinho.",
            [("balanced", "Principal (recomendado)"), ("safe", "Modo seguro (8 a 12 GB)")],
            Section: "GERAL"),
        new("XEN_FRAMEGEN", "Geração de quadros (FSR)", "Coloca um quadro extra entre cada quadro de verdade: dobra o FPS mostrado. Usa uns 300 a 400 MB de vídeo e adiciona um pouco de atraso.",
            [("0", "Desligada (padrão)"), ("1", "Ligada (2x)")]),
        new("XEN_SKIP_INTRO", "Pular vídeos de abertura", "Pula os vídeos do início sem mexer nos arquivos do jogo. Os vídeos durante o jogo continuam.",
            [("0", "Não"), ("1", "Pular")]),

        new("VICTORY_WINDOW_MAX", "Tamanho da janela", "Limite da janela do jogo. Não muda a resolução em que ele renderiza.",
            [("", "Automático (cabe na tela)"), ("1280x720", "1280x720"), ("1600x900", "1600x900"), ("1920x1080", "1920x1080"),
             ("2560x1440", "2560x1440"), ("3840x2160", "3840x2160")],
            Section: "IMAGEM"),
        new("VICTORY_VSYNC", "VSync", "Sincroniza com o monitor: menos tearing, mais atraso. O Modo seguro já liga.",
            Def(("1", "Ligado"), ("0", "Desligado"))),
        new("VICTORY_ALLOW_TEARING", "Permitir tearing", "Com o VSync desligado, deixa a imagem sair na hora: o menor atraso, bom em monitor FreeSync.",
            Def(("1", "Ligado"), ("0", "Desligado"))),
        new("VICTORY_FRAMEGEN_HUDLESS", "Geração de quadros sem HUD", "Gera os quadros extras sem o HUD: minimapa e textos sem fantasma.",
            Def(("1", "Ligado"), ("0", "Desligado")), OnlyWhenVar: "XEN_FRAMEGEN", OnlyWhenValue: "1"),

        new("VICTORY_PANEL", "Painel de desempenho (F3)", "FPS de verdade e com geração de quadros, gráfico de tempo por quadro, uso de vídeo, RAM e processador. Também abre e fecha com F3.",
            Def(("1", "Ligado"), ("0", "Desligado")), Section: "PAINEL E CONTROLES"),
        new("VICTORY_PANEL_POS", "Canto do painel", "Em cima à direita deixa livres os textos de missão, que ficam à esquerda.",
            Def(("top-right", "Em cima à direita"), ("top-left", "Em cima à esquerda"), ("bottom-right", "Embaixo à direita"),
                ("bottom-left", "Embaixo à esquerda"))),
        new("VICTORY_MOUSE_INVERT_Y", "Inverter o mouse (eixo Y)", "Para cima olha para baixo. No jogo, F2 ou ~ liga e desliga o mouse na câmera.",
            [("", "Não"), ("1", "Sim")]),
        // VICTORY_MOUSE_SENS: multiplicador da câmera no mouse (gameinput.rs do XEN, padrão 1.0)
        new("VICTORY_MOUSE_SENS", "Sensibilidade do mouse", "Quanto a câmera gira com o mouse. 1,0 é o padrão do XEN.",
            [("", "Padrão (1,0)"), ("0.5", "0,5"), ("0.75", "0,75"), ("1.25", "1,25"), ("1.5", "1,5"), ("2", "2,0")]),

        new("VICTORY_FILE_PHYSICAL", "Memória do console em arquivo", "Ligado gasta bem menos memória do Windows em PCs com 16 GB de RAM. Evite em SSD SATA lento ou HD.",
            Def(("auto", "Automático"), ("1", "Ligado"), ("0", "Desligado")), Section: "AVANÇADO (DESEMPENHO)"),
        new("VICTORY_PIPELINE_WORKERS", "Processos montando shaders", "4 é o equilíbrio em processador de 6 núcleos. Em vez de baixar, prefira pré-compilar os shaders.",
            Def(("2", "2"), ("4", "4"), ("6", "6"))),
        new("VICTORY_THIN_THREADS", "Threads de tradução", "4 é o padrão em 6 núcleos. 6 pode dar mais FPS em 6 núcleos/12 threads ou 8 núcleos para cima.",
            Def(("4", "4"), ("6", "6"), ("8", "8"))),
        new("VICTORY_JOIN_PARTS", "Divisão do trabalho entre threads", "16 é o padrão; o Modo seguro usa 12.",
            Def(("8", "8"), ("12", "12"), ("16", "16"))),
        new("VICTORY_SUBMIT_FRAMES", "Quadros enviados à frente", "2 rende mais; 1 usa menos vídeo e tem menos atraso.",
            Def(("1", "1"), ("2", "2"))),
        new("VICTORY_HELPER_PRIORITY", "Ajudantes com prioridade baixa", "Deixa o desenho do jogo na frente. Recomendado em 6 núcleos.",
            Def(("1", "Ligado"), ("0", "Desligado"))),
        new("VICTORY_PORT_DESCRIPTORS", "Atalho de descritores", "Economiza bastante processador na cidade cheia. Desligue só para investigar problema.",
            Def(("1", "Ligado"), ("0", "Desligado"))),

        new("VICTORY_HEAP_RECHECK", "Reconferir descritores", "Desligado economiza processador.",
            Def(("1", "Ligado"), ("0", "Desligado")), Section: "EXPERIMENTAL"),
        new("VICTORY_PIPELINE_WAIT_MS", "Espera por shader a cada quadro", "Quanto o quadro espera um shader que ainda não ficou pronto antes de pular o desenho. Com 16 ou 24 ms, pré-compile antes.",
            Def(("16", "16 ms"), ("24", "24 ms"), ("100", "100 ms"))),
        new("VICTORY_LANE_CORE", "Núcleo só para enviar os quadros", "Prende a thread que envia os quadros num núcleo só dela.",
            Def(("1", "Ligado"), ("0", "Desligado"))),
        new("VICTORY_PORT_CBV", "CBV experimental", "Pode dar mais FPS em algumas cenas. Se sumir algo da tela ou o jogo fechar, desligue.",
            Def(("1", "Ligado"), ("0", "Desligado"))),
    ];

    /// <summary>Valores atuais: os salvos no launcher, e o padrão de cada opção no que faltar.</summary>
    public static Dictionary<string, string> Current(Settings settings) =>
        Options.ToDictionary(o => o.Var, o =>
            settings.XenOptions.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : o.Values[0].Value);

    /// <summary>Guarda no launcher e já escreve os arquivos do XEN (se ele estiver instalado).</summary>
    public static void Save(Settings settings, string? xenDir, IReadOnlyDictionary<string, string> changes)
    {
        foreach (var (k, v) in changes) settings.XenOptions[k] = v;
        settings.Save();
        if (xenDir is not null && Directory.Exists(xenDir)) WriteOptionFiles(xenDir, Current(settings));
    }

    public static void Reset(Settings settings, string? xenDir)
    {
        settings.XenOptions.Clear();
        settings.Save();
        if (xenDir is not null && Directory.Exists(xenDir)) WriteOptionFiles(xenDir, Current(settings));
    }

    /// <summary>launcher_prefs.bat (mesmo formato do launcher_ui.ps1 do XEN) e rafa_overrides.bat.</summary>
    public static void WriteOptionFiles(string xenDir, IReadOnlyDictionary<string, string> values)
    {
        Directory.CreateDirectory(xenDir);
        var utf8 = new UTF8Encoding(false);
        var prefs = new StringBuilder("@echo off\r\n");
        foreach (var o in Options.Where(o => o.Var.StartsWith("XEN_", StringComparison.Ordinal)))
            prefs.Append($"set \"{o.Var}={values[o.Var]}\"\r\n");
        File.WriteAllText(Path.Combine(xenDir, PrefsFile), prefs.ToString(), utf8);

        var over = new StringBuilder("@echo off\r\nREM Opções do CONFIGURAR do Launcher do Rafa, por cima do perfil. Vazio = vale o do perfil.\r\n");
        foreach (var o in Options.Where(o => o.Var.StartsWith("VICTORY_", StringComparison.Ordinal)))
        {
            var v = values[o.Var];
            if (v.Length == 0) continue;
            over.Append($"set \"{o.Var}={v}\"\r\n");
            if (o.Var == "VICTORY_PORT_CBV")
            {
                // o CBV experimental são três variáveis juntas (como no perfil cbv_exp e no Customizer do XEN)
                if (v == "1") over.Append("set \"VICTORY_PORT_CBV_PLACE=1\"\r\nset \"VICTORY_PORT_CBV_SHADOW=2\"\r\n");
                else over.Append("set \"VICTORY_PORT_CBV_PLACE=\"\r\nset \"VICTORY_PORT_CBV_SHADOW=\"\r\n");
            }
        }
        File.WriteAllText(Path.Combine(xenDir, OverridesFile), over.ToString(), utf8);
    }

    /// <summary>config.bat: onde está o jogo (o XEN lê isso no JOGAR e no pré-compilar).</summary>
    public static void WriteConfig(string xenDir, string gameDir, string gameExe)
    {
        var text = "@echo off\r\n"
                   + "REM Escrito pelo Launcher do Rafa. Muda sozinho se você trocar a pasta do jogo no launcher.\r\n"
                   + $"set \"GAME_DIR={gameDir.TrimEnd('\\', '/')}\"\r\n"
                   + $"set \"GAME_EXE=%GAME_DIR%\\{Path.GetFileName(gameExe)}\"\r\n";
        File.WriteAllText(Path.Combine(xenDir, ConfigFile), text, new UTF8Encoding(false));
    }

    /// <summary>
    /// Monta o rafa_launch.bat: o "RAZDA4A XEN.bat" do jeito que veio, com uma linha a mais logo antes de abrir
    /// ("call rafa_overrides.bat"), para as opções avançadas valerem por cima do perfil. Assim os ajustes que o
    /// autor muda no script dele continuam valendo. false = não achou onde encaixar: abre com o script original.
    /// </summary>
    public static bool PrepareLaunchBat(string xenDir)
    {
        var original = Path.Combine(xenDir, LaunchBat);
        var lines = File.ReadAllText(original).Replace("\r\n", "\n").Split('\n').ToList();
        var at = lines.FindLastIndex(l => Regex.IsMatch(l, @"^\s*pushd\s+""%ROOT%""\s*$", RegexOptions.IgnoreCase));
        if (at < 0 || !lines.Skip(at).Any(l => l.Contains(RuntimeExe, StringComparison.OrdinalIgnoreCase))) return false;
        lines.Insert(at, $"if exist \"%ROOT%\\{OverridesFile}\" call \"%ROOT%\\{OverridesFile}\"");
        File.WriteAllText(Path.Combine(xenDir, RafaLaunchBat), string.Join("\r\n", lines), new UTF8Encoding(false));
        return true;
    }

    /// <summary>Roda um .bat do XEN numa janela de console própria (o XEN mostra o que está fazendo nela).</summary>
    public static ProcessStartInfo BatStartInfo(string xenDir, string bat, string args = "") => new("cmd.exe")
    {
        Arguments = $"/c \"\"{Path.Combine(xenDir, bat)}\"{(args.Length > 0 ? " " + args : "")}\"",
        WorkingDirectory = xenDir,
        UseShellExecute = false,
    };

    /// <summary>
    /// A pré-compilação (warm_shaders.bat) sem janela, com a saída lida pelo launcher.
    /// O "warm" do XEN grava a lista do que fez em cache\pipelines sem criar a pasta antes (o do Victory cria):
    /// num PC em que o jogo ainda não rodou pelo XEN, ela não existe e ele parava com "os error 3"
    /// (o sistema não pode encontrar o caminho). Aqui ela é criada antes; vazia, não muda nada para o XEN.
    /// </summary>
    public static ProcessStartInfo WarmStartInfo(string xenDir)
    {
        Directory.CreateDirectory(Path.Combine(xenDir, "cache", "pipelines"));
        Directory.CreateDirectory(Path.Combine(xenDir, "cache", "shaders"));
        return WarmProcess(xenDir);
    }

    private static ProcessStartInfo WarmProcess(string xenDir) => new("cmd.exe")
    {
        Arguments = $"/c \"\"{Path.Combine(xenDir, WarmBat)}\"\"",
        WorkingDirectory = xenDir,
        UseShellExecute = false,
        CreateNoWindow = true,
        // entrada fechada: o "pause" do fim do .bat não espera ninguém
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        // o .bat faz "chcp 65001" e o XEN escreve em UTF-8: sem isso "não" aparecia como "nÃ£o"
        StandardOutputEncoding = System.Text.Encoding.UTF8,
        StandardErrorEncoding = System.Text.Encoding.UTF8,
    };

    /// <summary>
    /// As teclas do XEN: fixas no código dele (crates/victory-hle/src/modules/gameinput.rs, PC_BUTTONS, com
    /// VICTORY_KBM_PC=1 que o "RAZDA4A XEN.bat" liga). O XEN não lê arquivo de teclas, então a tela só mostra.
    /// Nomes no formato do Bindings.Display (Mouse1 = clique esquerdo, 0x14 = Caps Lock...).
    /// </summary>
    public static readonly (string Group, string Label, string Hint, string[] Keys)[] Keys =
    [
        ("Movimento (analógico esquerdo)", "Andar", "", ["W", "A", "S", "D"]),
        ("Movimento (analógico esquerdo)", "Câmera (analógico direito)", "F2 ou ~ liga e desliga o mouse na câmera", ["Mouse", "I", "J", "K", "L"]),
        ("Gatilhos e ombros", "Gatilho direito (RT)", "", ["Mouse1"]),
        ("Gatilhos e ombros", "Gatilho esquerdo (LT)", "", ["Mouse2"]),
        ("Gatilhos e ombros", "Ombro direito (RB)", "Cobertura / freio de mão", ["Q"]),
        ("Gatilhos e ombros", "Ombro esquerdo (LB)", "Roda de armas", ["Tab"]),
        ("Botões", "Botão A", "Correr / confirmar", ["Shift", "Enter"]),
        ("Botões", "Botão B", "Recarregar / voltar", ["R", "Backspace"]),
        ("Botões", "Botão X", "Pular / escalar", ["Space", "X"]),
        ("Botões", "Botão Y", "Entrar e sair do veículo", ["F"]),
        ("Botões", "Apertar analógico esquerdo (LS)", "Agachar / buzina", ["Ctrl"]),
        ("Botões", "Apertar analógico direito (RS)", "Olhar para trás", ["C", "0x14", "H"]),
        ("Botões", "Menu (☰)", "Pausa / mapa", ["Esc", "P"]),
        ("Botões", "View (⧉)", "Câmera", ["V"]),
        ("Direcional", "Direcional para cima", "Celular", ["Up", "M"]),
        ("Direcional", "Direcional para baixo", "Minimapa", ["Down", "Z"]),
        ("Direcional", "Direcional para a esquerda", "", ["Left", "G"]),
        ("Direcional", "Direcional para a direita", "Interagir", ["Right", "E"]),
    ];

    public static bool RuntimeRunning() =>
        Process.GetProcessesByName(Path.GetFileNameWithoutExtension(RuntimeExe)).Length > 0;
}

/// <summary>Busca a versão mais recente do RAZDA4A XEN (branch main) e instala na pasta do jogo.</summary>
public sealed class XenUpdater(Config cfg)
{
    /// <summary>Valor de "total" no progresso que avisa: baixou, agora está conferindo e instalando.</summary>
    public const long Installing = -1;

    private string Repo => $"{cfg.AmdOwner}/{cfg.AmdRepo}";

    /// <summary>Origem oficial primeiro; se o GitHub dela falhar, o backup no repositório do launcher (como o Victory).</summary>
    public async Task<ReleaseInfo> GetLatestAsync(CancellationToken ct)
    {
        // a origem saiu do ar (apagada ou bloqueada): direto o backup
        if (await GitHub.UpstreamGoneAsync(cfg.AmdOwner, cfg.AmdRepo, ct))
            return await GetMirrorAsync(ct) ?? throw new HttpRequestException(Tr.F("O repositório do {0} saiu do ar e ainda não tem backup", cfg.AmdRepo));
        try { return await GetUpstreamAsync(ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception upstreamError)
        {
            ReleaseInfo? mirror = null;
            try { mirror = await GetMirrorAsync(ct); }
            catch (OperationCanceledException) { throw; }
            catch { /* backup também falhou: mostra o erro da origem */ }
            if (mirror is not null) return mirror;
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(upstreamError);
            throw; // não chega aqui
        }
    }

    /// <summary>
    /// As versões da tela VERSÕES: uma por wave (a última de cada uma), dos backups do launcher, e a do main de agora.
    /// O workflow backup-xen guarda a última versão de cada wave (da 4 em diante).
    /// </summary>
    public async Task<List<VersionChoice>> ListVersionsAsync(CancellationToken ct)
    {
        var byWave = new Dictionary<string, VersionChoice>(StringComparer.OrdinalIgnoreCase);
        static string WaveOf(string tag) => Regex.Match(tag, @"^Wave (\S+) ·") is { Success: true } m ? m.Groups[1].Value : tag;
        void Add(VersionChoice v)
        {
            var key = WaveOf(v.Tag);
            if (!byWave.TryGetValue(key, out var had)) { byWave[key] = v; return; }
            if (had.Tag.Equals(v.Tag, StringComparison.OrdinalIgnoreCase))
                byWave[key] = had with { Official = had.Official || v.Official, Backup = had.Backup || v.Backup, Published = had.Published ?? v.Published };
            else if (v.Official || (!had.Official && (v.Published ?? DateTimeOffset.MinValue) > (had.Published ?? DateTimeOffset.MinValue)))
                byWave[key] = v; // a mais nova da wave (a do main de agora sempre ganha)
        }

        ReleaseInfo? current = null;
        if (!await GitHub.UpstreamGoneAsync(cfg.AmdOwner, cfg.AmdRepo, ct))
        try { current = await GetUpstreamAsync(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* sem a origem: só os backups */ }
        if (current is not null) Add(new VersionChoice(current.Tag, current.Published, true, false));
        try
        {
            // todas as páginas: os backups do XEN passam das 100 releases mais novas do repositório do launcher
            foreach (var r in await GitHub.ReleasePagesAsync(cfg.LauncherOwner, cfg.LauncherRepo, ct, maxAge: TimeSpan.FromMinutes(10)))
            {
                if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
                if (FromMirror(r) is not { } m) continue;
                var isCurrent = current is not null && m.Tag.Equals(current.Tag, StringComparison.OrdinalIgnoreCase);
                Add(new VersionChoice(m.Tag, m.Published, isCurrent, true));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* sem a lista dos backups: só a de agora */ }
        if (byWave.Count == 0) throw new HttpRequestException("GitHub sem resposta");
        static double Num(string w) => double.TryParse(w, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : -1;
        return byWave.OrderByDescending(p => p.Value.Official).ThenByDescending(p => Num(p.Key))
                     .ThenByDescending(p => p.Value.Published ?? DateTimeOffset.MinValue).Select(p => p.Value).ToList();
    }

    /// <summary>
    /// Uma versão escolhida na tela VERSÕES ("Wave 14 · f4d804c"): a do main de agora vem da origem; as outras do
    /// backup; sem backup, o zip daquele commit direto da origem.
    /// </summary>
    public async Task<ReleaseInfo> GetVersionAsync(string tag, CancellationToken ct)
    {
        var commit = tag.Split(' ').Last();
        if (await GetMirrorOfAsync(tag, ct) is { } mirror) return mirror;
        if (await GitHub.UpstreamGoneAsync(cfg.AmdOwner, cfg.AmdRepo, ct))
            throw new HttpRequestException(Tr.F("A versão {0} não está mais disponível", tag));
        try
        {
            var up = await GetUpstreamAsync(ct);
            if (up.Tag.Split(' ').Last().Equals(commit, StringComparison.OrdinalIgnoreCase)) return up;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* segue para o zip do commit */ }
        return new ReleaseInfo(tag, "RAZDA4A XEN", "", null, new ReleaseAsset("RAZDA4A-XEN.zip", $"https://codeload.github.com/{Repo}/zip/{commit}", 0));
    }

    /// <summary>O backup mais recente do XEN (release "xen-&lt;commit&gt;" do repositório do launcher).</summary>
    public async Task<ReleaseInfo?> GetMirrorAsync(CancellationToken ct)
    {
        var r = await GitHub.LatestWithPrefixAsync(cfg.LauncherOwner, cfg.LauncherRepo, cfg.XenMirrorTagPrefix, ct);
        return r is null ? null : FromMirror(r.Value);
    }

    /// <summary>O backup da mesma versão (para quando o download da origem falha).</summary>
    public async Task<ReleaseInfo?> GetMirrorOfAsync(string tag, CancellationToken ct)
    {
        try
        {
            var commit = tag.Split(' ').Last();
            using var doc = await GitHub.GetJsonAsync(
                $"https://api.github.com/repos/{cfg.LauncherOwner}/{cfg.LauncherRepo}/releases/tags/{cfg.XenMirrorTagPrefix}{commit}", ct);
            return FromMirror(doc.RootElement);
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }

    /// <summary>
    /// Mesmo nome de versão que a origem ("Wave 13 · 30db75c"): o título do backup leva a wave, a tag leva o commit.
    /// Assim, quem instalou pelo backup não baixa de novo quando a origem volta.
    /// </summary>
    private ReleaseInfo? FromMirror(JsonElement r)
    {
        var tagName = GitHub.Str(r, "tag_name");
        if (!tagName.StartsWith(cfg.XenMirrorTagPrefix, StringComparison.OrdinalIgnoreCase)) return null;
        var commit = tagName[cfg.XenMirrorTagPrefix.Length..];
        var wave = Regex.Match(GitHub.Str(r, "name"), @"Wave (\S+)");
        var tag = (wave.Success ? $"Wave {wave.Groups[1].Value} · " : "") + commit;
        var asset = GitHub.Assets(r).FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                                                         && !a.Name.Contains("source", StringComparison.OrdinalIgnoreCase));
        if (asset is null) return null;
        DateTimeOffset? published = DateTimeOffset.TryParse(GitHub.Str(r, "published_at"), out var d) ? d : null;
        return new ReleaseInfo(tag, "RAZDA4A XEN", GitHub.Str(r, "body"), published, asset, FromMirror: true);
    }

    private async Task<ReleaseInfo> GetUpstreamAsync(CancellationToken ct)
    {
        // o commit mais recente do branch: é ele que vai ser baixado (zip daquele commit, não "o main de agora").
        // Pelo commits/main.atom do github.com, que não entra nas 60 consultas por hora da API; a API só se ele falhar.
        string sha;
        DateTimeOffset? date = null;
        if (await GitHub.LatestCommitAsync(Repo, cfg.AmdBranch, ct) is { } last)
            (sha, date) = last;
        else
        {
            using var commit = await GitHub.GetJsonAsync($"https://api.github.com/repos/{Repo}/commits/{cfg.AmdBranch}", ct);
            sha = GitHub.Str(commit.RootElement, "sha");
            if (commit.RootElement.TryGetProperty("commit", out var c) && c.TryGetProperty("committer", out var who)
                && DateTimeOffset.TryParse(GitHub.Str(who, "date"), out var d)) date = d;
        }
        if (sha.Length < 7) throw new InvalidOperationException("Não achei a versão do RAZDA4A XEN.");

        var wave = "";
        var notes = "";
        try
        {
            var json = await GitHub.Http.GetStringAsync($"https://raw.githubusercontent.com/{Repo}/{sha}/WAVE.json", ct);
            using var w = JsonDocument.Parse(json);
            if (w.RootElement.TryGetProperty("wave", out var wv)) wave = wv.ToString();
            notes = GitHub.Str(w.RootElement, "notes");
        }
        catch (OperationCanceledException) { throw; }
        catch { /* sem WAVE.json: fica só com o commit */ }
        try
        {
            // "What's New" do README é o texto para jogadores; as notas do WAVE.json são técnicas
            var readme = await GitHub.Http.GetStringAsync($"https://raw.githubusercontent.com/{Repo}/{sha}/README.md", ct);
            var news = WhatsNew(readme);
            if (news.Length > 0) notes = news;
        }
        catch (OperationCanceledException) { throw; }
        catch { /* fica com as do WAVE.json */ }

        var tag = (wave.Length > 0 ? $"Wave {wave} · " : "") + sha[..7];
        var asset = new ReleaseAsset("RAZDA4A-XEN.zip", $"https://codeload.github.com/{Repo}/zip/{sha}", 0);
        return new ReleaseInfo(tag, "RAZDA4A XEN", notes, date, asset);
    }

    /// <summary>A seção "## What's New..." do README (até a próxima seção de mesmo nível).</summary>
    public static string WhatsNew(string readme)
    {
        var lines = readme.Replace("\r", "").Split('\n');
        var start = Array.FindIndex(lines, l => l.StartsWith("## What", StringComparison.OrdinalIgnoreCase));
        if (start < 0) return "";
        var sb = new StringBuilder();
        for (var i = start + 1; i < lines.Length && !lines[i].StartsWith("## ", StringComparison.Ordinal); i++)
        {
            if (lines[i].StartsWith("### ", StringComparison.Ordinal)) break; // a tabela de desempenho vem depois
            sb.AppendLine(lines[i]);
        }
        return sb.ToString().Trim();
    }

    /// <summary>
    /// Baixa e instala em &lt;pasta do jogo&gt;\RAZDA4A-XEN. Confere os arquivos pelo SHA256SUMS.txt antes de trocar
    /// qualquer coisa, e não mexe no cache, nas escolhas e na config da pessoa. Retorna o runtime relativo à pasta do jogo.
    /// </summary>
    public async Task<string> InstallAsync(ReleaseInfo rel, string gameDir,
        IProgress<(long done, long total)> progress, CancellationToken ct)
    {
        var probe = Path.Combine(gameDir, $".xen_write_test_{Guid.NewGuid():N}");
        File.WriteAllText(probe, "");
        File.Delete(probe);

        var tmpZip = Path.Combine(GitHub.PartialDir, $"xen_{Updater.SafeName(rel.Tag)}.zip"); // continua se parar no meio
        var staging = Path.Combine(Path.GetTempPath(), $"xen_{Guid.NewGuid():N}");
        try
        {
            await GitHub.DownloadAsync(rel.Asset, tmpZip, progress, ct);
            ct.ThrowIfCancellationRequested();
            progress.Report((0, Installing));

            await Task.Run(() =>
            {
                ZipFile.ExtractToDirectory(tmpZip, staging);
                // o zip do GitHub vem com uma pasta "RAZDA4A-XEN-<commit>/" por fora
                var dirs = Directory.GetDirectories(staging);
                var root = dirs.Length == 1 && Directory.GetFiles(staging).Length == 0 ? dirs[0] : staging;
                if (!File.Exists(Path.Combine(root, Xen.RuntimeExe)))
                    throw new InvalidDataException($"O pacote baixado não tem o {Xen.RuntimeExe}.");
                VerifyChecksums(root);

                var dest = Xen.Dir(gameDir);
                Directory.CreateDirectory(dest);
                foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    var rel2 = Path.GetRelativePath(root, file);
                    var target = Path.Combine(dest, rel2);
                    if (Xen.KeepOnUpdate(rel2) && File.Exists(target)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(file, target, overwrite: true);
                }
            }, ct);
            return Path.Combine(Xen.Folder, Xen.RuntimeExe);
        }
        finally
        {
            try { File.Delete(tmpZip); } catch { /* ignora */ }
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); } catch { /* ignora */ }
        }
    }

    /// <summary>Cada arquivo listado no SHA256SUMS.txt precisa bater; senão não instala nada.</summary>
    public static void VerifyChecksums(string root)
    {
        var sums = Path.Combine(root, "SHA256SUMS.txt");
        if (!File.Exists(sums)) return;
        foreach (var raw in File.ReadAllLines(sums))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var m = Regex.Match(line, @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
            if (!m.Success) continue;
            var path = Path.Combine(root, m.Groups[2].Value.Trim().Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));
            if (!File.Exists(path)) continue; // listado mas fora do pacote (ex.: arquivo só de uma versão antiga)
            using var s = File.OpenRead(path);
            var hash = Convert.ToHexString(SHA256.HashData(s));
            if (!hash.Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"O arquivo {m.Groups[2].Value.Trim()} veio diferente do SHA256SUMS.txt. Tente de novo mais tarde.");
        }
    }
}
