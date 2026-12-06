using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Whiplash (Whiplash-AMD e Whiplash-NVIDIA): forks do VIctory, GPL-3.0, de um time que publica só o código-fonte, num
/// torrent. O workflow build-whiplash.yml baixa esse código (conferido peça por peça), compila os dois e publica aqui:
///   whiplash-amd-v&lt;versão&gt;     victory.exe e a pasta fidelityfx (FSR da AMD, MIT)             → &lt;jogo&gt;\whiplash-amd
///   whiplash-nvidia-v&lt;versão&gt;  whiplash-nvidia.exe, D3D12\D3D12Core.dll (Agility SDK) e fidelityfx → &lt;jogo&gt;\whiplash-nvidia
/// Do launcher deles (PowerShell e dois .exe) nada é usado: o Launcher do Rafa faz o papel dele, com as mesmas escolhas.
///
/// Os dois guardam saves, cache e logs numa pasta só deles (%LOCALAPPDATA%\whiplash-amd / whiplash-nvidia): por padrão
/// usariam a %LOCALAPPDATA%\victory, a mesma do Victory NVIDIA, e um apagaria o cache (e mexeria nos saves) do outro.
/// </summary>
public static class Whiplash
{
    public const string AmdKey = "whipamd", NvidiaKey = "whipnv";
    public const string AmdFolder = "whiplash-amd", NvidiaFolder = "whiplash-nvidia";
    public const string AmdExe = "victory.exe", NvidiaExe = "whiplash-nvidia.exe";
    public const string TitleId = "7952987A";

    public static bool IsWhiplash(string port) => port is AmdKey or NvidiaKey;
    public static string Folder(string port) => port == NvidiaKey ? NvidiaFolder : AmdFolder;
    public static string ExeName(string port) => port == NvidiaKey ? NvidiaExe : AmdExe;

    /// <summary>A pasta de cada um: %LOCALAPPDATA%\whiplash-amd ou \whiplash-nvidia.</summary>
    public static string Home(string port) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder(port));
    public static string DataDir(string port) => Path.Combine(Home(port), "data");
    public static string CacheDir(string port) => Path.Combine(Home(port), "cache");
    public static string LogDir(string port) => Path.Combine(Home(port), "logs");
    public static string SaveDir(string port) => Path.Combine(DataDir(port), TitleId, "saves");

    /// <summary>O .exe instalado (o que o launcher guardou ao instalar, ou procurado na pasta dele).</summary>
    public static string? Exe(string port, string game, string? installedExe)
    {
        if (installedExe is { Length: > 0 } && File.Exists(Path.Combine(game, installedExe))) return Path.Combine(game, installedExe);
        var root = Path.Combine(game, Folder(port));
        var v2 = Path.Combine(root, "v2", port == AmdKey ? WhiplashV2.AmdExe : NvidiaExe);
        if (File.Exists(v2) && WhiplashV2.IsV2(v2)) return v2;
        try
        {
            if (!Directory.Exists(root)) return null;
            return Directory.EnumerateFiles(root, ExeName(port), new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .OrderBy(f => f.Length).FirstOrDefault();
        }
        catch { return null; }
    }

    // ------------------------------------------------------------------ AMD

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    /// <summary>
    /// As escolhas do launcher deles para o AMD (Play: preset, ray tracing, resolução, console; README-AMD: FSR 4K,
    /// mouse e teclado, a correção da luz), guardadas no launcher. Viram as VICTORY_* e o --console a cada JOGAR.
    /// </summary>
    public static readonly VictoryOption[] AmdOptions =
    [
        new("WA_MODE", "Modo", "O padrão da equipe é o mais rápido. O modo seguro desliga os caminhos novos: é a primeira coisa a tentar quando algo dá errado (tela preta, travadas, o jogo fechando).",
            [("", "Padrão da equipe"), ("safe", "Modo seguro")], Section: "IMAGEM"),
        new("WA_RT", "Ray tracing", "A luz indireta do próprio jogo (a do Series X): interiores e sombras certos. Desligado fica mais rápido, mas lugares fechados ficam escuros.",
            [("", "Ligado (recomendado)"), ("0", "Desligado (mais rápido)")]),
        new("WA_RES", "Resolução", "Do que o jogo desenha para o que vai na tela. O padrão desenha em 1440p e mostra em 4K, como o console. As nativas desenham na resolução da tela (mais pesadas).",
            [("", "1440p → 4K (padrão)"), ("1080", "720p → 1080p"), ("1440", "960p → 1440p"), ("720", "480p → 720p"),
             ("1080n", "1080p nativo"), ("1440n", "1440p nativo"), ("4kn", "4K nativo")]),
        new("WA_CONSOLE", "Perfil do console", "O Series S usa menos memória e desenha menor: para placas com pouca memória de vídeo ou PCs com menos RAM.",
            [("", "Series X (padrão)"), ("1", "Series S (mais leve)")]),
        new("WA_FSR", "FSR 4K da AMD", "O upscaler da AMD no lugar do do jogo, sempre até 4K. Qualidade parte de 1440p, Desempenho de 1080p.",
            [("", "Desligado (o do jogo)"), ("quality", "Qualidade"), ("balanced", "Equilibrado"), ("performance", "Desempenho")]),
        new("WA_FPS", "Limite de FPS", "30 é o ritmo do jogo. 60 só faz sentido se a placa passa folgado de 30.",
            [("", "30 (o do jogo)"), ("16.667", "60")], Section: "DESEMPENHO"),
        new("WA_LIGHT", "Correção da luz", "As quatro opções que o README do Whiplash-AMD indica quando a luz ou as sombras piscam ou somem.",
            OffOn),
        new("WA_KBM", "Mouse e teclado", "O mouse vira a câmera e o teclado vira o controle (as teclas ficam no input.ini, ao lado dos saves). F1 solta o cursor.",
            OffOn, Section: "CONTROLES"),
    ];

    private static readonly (string, string)[] Team =
    [
        ("VICTORY_TEXTURE_NO_WAIT", "1"), ("VICTORY_RELAY", "2"), ("VICTORY_WIDE_BACK", "1"), ("VICTORY_CARD_REHASH_RUNS", "1"),
        ("VICTORY_JOIN_COPIES", "1"), ("VICTORY_INDIRECT_WINDOW", "1"), ("VICTORY_RELAY_COPY", "1"), ("VICTORY_CARD_STEPS", "2"),
        ("VICTORY_INDIRECT_BATCH", "2"), ("VICTORY_MAP_THREADS", "1"), ("VICTORY_TITLE_PRIORITIES", "0"), ("VICTORY_CARD_AWAKE", "1"),
        ("VICTORY_SHOW_AFTER", "1"), ("VICTORY_AMBIENT", "0.8"),
    ];
    private static readonly (string, string)[] TeamFast = [("VICTORY_THIN", "1"), ("VICTORY_JOIN_PARTS", "8"), ("VICTORY_UPLOAD_AHEAD", "1")];
    private static readonly (string, string)[] TeamSafe = [("VICTORY_UNDER_WIDE", "0"), ("VICTORY_LAND_ECHO", "0")];
    private static readonly (string, string)[] LightFix =
        [("VICTORY_BVH_GEOMETRY", "1"), ("VICTORY_SLOT_COPY_LATE", "1"), ("VICTORY_BVH_BARRIER", "1"), ("VICTORY_FAULT_CAPS", "128,16384")];

    public static Dictionary<string, string> AmdCurrent(Settings s) =>
        AmdOptions.ToDictionary(o => o.Var, o => s.WhipAmdOptions.GetValueOrDefault(o.Var, ""));

    /// <summary>As variáveis de uma partida do AMD (e do PRÉ-COMPILAR: a chave do cache depende delas).</summary>
    public static Dictionary<string, string> AmdEnv(IReadOnlyDictionary<string, string> o, string exe)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in Team) env[k] = v;
        foreach (var (k, v) in V("WA_MODE") == "safe" ? TeamSafe : TeamFast) env[k] = v;
        if (V("WA_RT") != "0") env["VICTORY_BVH_BUILDER"] = "1";
        switch (V("WA_RES"))
        {
            case "1080": env["VICTORY_OUTPUT"] = "1920x1080"; break;
            case "1440": env["VICTORY_OUTPUT"] = "2560x1440"; break;
            case "720": env["VICTORY_OUTPUT"] = "1280x720"; break;
            case "1080n": env["VICTORY_OUTPUT"] = "1920x1080"; env["VICTORY_RENDER_SCALE"] = "1.0"; break;
            case "1440n": env["VICTORY_OUTPUT"] = "2560x1440"; env["VICTORY_RENDER_SCALE"] = "1.0"; break;
            case "4kn": env["VICTORY_OUTPUT"] = "3840x2160"; env["VICTORY_RENDER_SCALE"] = "1.0"; break;
        }
        var ffx = Path.Combine(Path.GetDirectoryName(exe)!, "fidelityfx");
        if (V("WA_FSR") is "quality" or "balanced" or "performance" && File.Exists(Path.Combine(ffx, "amd_fidelityfx_upscaler_dx12.dll")))
            env["VICTORY_FSR_4K"] = V("WA_FSR");
        if (V("WA_FPS") == "16.667") env["VICTORY_FRAME_INTERVAL_MS"] = "16.667";
        if (V("WA_LIGHT") == "1") foreach (var (k, v) in LightFix) env[k] = v;
        if (V("WA_KBM") == "1") env["VICTORY_PC_CONTROLS"] = "1";
        // a linha de FPS no log (o TERMINAL e a conta de desempenho do launcher leem dali)
        env["VICTORY_LOG"] = "info";
        return env;
    }

    // ------------------------------------------------------------------ NVIDIA

    /// <summary>
    /// O NVIDIA tem o menu F1 dele, que guarda as escolhas no victory-settings.txt da pasta dele (e elas valem mais que a
    /// linha de comando). O CONFIGURAR do launcher edita esse mesmo arquivo: os dois ficam sempre iguais.
    /// </summary>
    public static readonly VictoryOption[] NvidiaOptions =
    [
        new("VICTORY_MENU_DLSS", "DLSS", "O upscaler da NVIDIA no lugar do do jogo (o launcher baixa os arquivos da NVIDIA quando precisa). DLAA é a melhor imagem; Desempenho, o mais leve.",
            [("", "Qualidade (padrão)"), ("balanced", "Equilibrado"), ("performance", "Desempenho"), ("dlaa", "DLAA"), ("off", "Desligado (o do jogo)")], Section: "IMAGEM"),
        new("VICTORY_MENU_CONSOLE", "Perfil do console", "O Series S desenha em 1280x720 por dentro: mais rápido e mais suave, para placas de 8 GB.",
            [("", "Series X (padrão)"), ("series-s", "Series S (mais leve)")]),
        new("VICTORY_MENU_S_RES", "Resolução no Series S", "Só no perfil Series S: do que o jogo desenha. Com o DLSS ligado, acompanha o modo dele.",
            [("", "Automático (pelo DLSS)"), ("1080", "1080p"), ("720", "720p"), ("626", "626p"), ("540", "540p")]),
        new("VICTORY_MENU_FRAMEGEN", "Geração de quadros", "Quadros gerados entre os do jogo. A do DLSS precisa de RTX 40 ou mais nova; 3x a 6x, de RTX 50. Abaixo de uns 25 FPS de verdade borra o que se mexe.",
            [("", "Desligada (padrão)"), ("2", "2x"), ("3", "3x (RTX 50)"), ("4", "4x (RTX 50)"), ("6", "6x (RTX 50)")], Section: "DESEMPENHO"),
        new("VICTORY_MENU_FG_TYPE", "Geração de quadros feita pelo", "Automático usa a do DLSS nas RTX 40 e mais novas e a do FSR 3 da AMD nas outras (no máximo 2x).",
            [("", "Automático (padrão)"), ("dlss", "DLSS"), ("fsr", "FSR 3 da AMD")]),
        new("VICTORY_MENU_FPS", "Limite de FPS", "30 é o ritmo do jogo. Sem limite é o padrão do Whiplash.",
            [("", "Sem limite (padrão)"), ("120", "120"), ("60", "60"), ("30", "30 (o do jogo)")]),
        new("VICTORY_FPS_LINE", "Contador de FPS", "Os FPS no canto da tela.", OffOn),
        new("VICTORY_BORDERLESS", "Tela cheia sem borda", "Troca a tela cheia pela janela sem borda do tamanho da tela (alt+tab mais rápido).", OffOn),
        new("VICTORY_KBM_PC", "Mouse e teclado", "As teclas do GTA V de PC (Shift corre, Espaço pula, F entra no carro...). F2 ou ~ liga o mouse na câmera.",
            OffOn, Section: "CONTROLES"),
    ];

    public static string NvidiaSettingsFile => Path.Combine(Home(NvidiaKey), "victory-settings.txt");
    private static readonly SettingsFile NvidiaFile = new(() => NvidiaSettingsFile, "VICTORY_");

    public static Dictionary<string, string> NvidiaCurrent()
    {
        var saved = NvidiaFile.Read().ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        // os padrões deles, escritos no arquivo a cada partida, contam como o padrão (vazio) na tela
        var cur = NvidiaOptions.ToDictionary(o => o.Var, o => saved.GetValueOrDefault(o.Var, ""));
        if (cur["VICTORY_MENU_DLSS"] == "quality") cur["VICTORY_MENU_DLSS"] = "";
        if (cur["VICTORY_MENU_CONSOLE"] == "series-x") cur["VICTORY_MENU_CONSOLE"] = "";
        if (cur["VICTORY_MENU_FPS"] == "1000") cur["VICTORY_MENU_FPS"] = "";
        if (cur["VICTORY_MENU_FG_TYPE"] == "auto") cur["VICTORY_MENU_FG_TYPE"] = "";
        if (cur["VICTORY_MENU_FRAMEGEN"] is "0" or "1") cur["VICTORY_MENU_FRAMEGEN"] = cur["VICTORY_MENU_FRAMEGEN"] == "1" ? "2" : "";
        return cur;
    }

    public static void NvidiaSave(IReadOnlyDictionary<string, string> changed)
    {
        // o vazio da tela: o padrão deles, escrito por extenso (o arquivo vale mais que a linha de comando)
        var c = changed.ToDictionary(p => p.Key, p => p.Value);
        if (c.TryGetValue("VICTORY_MENU_DLSS", out var d) && d == "") c["VICTORY_MENU_DLSS"] = "quality";
        if (c.TryGetValue("VICTORY_MENU_CONSOLE", out var k) && k == "") c["VICTORY_MENU_CONSOLE"] = "series-x";
        if (c.TryGetValue("VICTORY_MENU_FPS", out var f) && f == "") c["VICTORY_MENU_FPS"] = "1000";
        if (c.TryGetValue("VICTORY_MENU_FG_TYPE", out var t) && t == "") c["VICTORY_MENU_FG_TYPE"] = "auto";
        if (c.TryGetValue("VICTORY_MENU_FRAMEGEN", out var g) && g == "") c["VICTORY_MENU_FRAMEGEN"] = "0";
        Directory.CreateDirectory(Home(NvidiaKey));
        NvidiaFile.Save(c);
    }

    public static void NvidiaReset() => NvidiaFile.Reset();

    /// <summary>Onde o launcher põe o Streamline da NVIDIA (o mesmo lugar que o Whiplash procura com a pasta dele).</summary>
    public static string StreamlineDir => Path.Combine(Home(NvidiaKey), "nvidia-sdk", "Streamline", "bin", "x64");

    /// <summary>Precisa do Streamline: o DLSS ou a geração de quadros do DLSS ligados (o padrão é o DLSS em Qualidade).</summary>
    public static bool NeedsStreamline()
    {
        var c = NvidiaCurrent();
        return c["VICTORY_MENU_DLSS"] != "off" || (c["VICTORY_MENU_FRAMEGEN"] != "" && c["VICTORY_MENU_FG_TYPE"] != "fsr");
    }

    // ------------------------------------------------------------------ abrir

    /// <summary>
    /// A janela nítida com a escala do Windows em 125% ou mais (senão o Windows estica e borra): o "~ HIGHDPIAWARE" de
    /// compatibilidade para este .exe, só no usuário (HKCU, sem pedir administrador), como o Whiplash Launcher faz.
    /// </summary>
    public static void EnsureHighDpi(string exe)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
            var now = key.GetValue(exe) as string ?? "";
            if (now.Split(' ').Contains("HIGHDPIAWARE", StringComparer.OrdinalIgnoreCase)) return;
            key.SetValue(exe, now.Length == 0 ? "~ HIGHDPIAWARE" : (now.StartsWith('~') ? now : "~ " + now) + " HIGHDPIAWARE");
        }
        catch { /* sem o ajuste, a janela só fica menos nítida */ }
    }

    /// <summary>As variáveis de sempre: nada de VICTORY_*/WHIPLASH_* de fora, e as pastas só dele.</summary>
    private static ProcessStartInfo With(ProcessStartInfo psi, string port, string exe, string game, IReadOnlyDictionary<string, string>? o)
    {
        PortEnv.Clean(psi, port);
        var gameDir = game.TrimEnd('\\', '/');
        Directory.CreateDirectory(Home(port));
        if (port == NvidiaKey)
        {
            psi.Environment["WHIPLASH_HOME"] = psi.Environment["VICTORY_HOME"] = Home(port);
            psi.Environment["WHIPLASH_GAME_DIR"] = psi.Environment["VICTORY_GAME_DIR"] = gameDir;
            if (Streamline.InstalledIn(StreamlineDir)) psi.Environment["WHIPLASH_STREAMLINE_DIR"] = psi.Environment["VICTORY_STREAMLINE_DIR"] = StreamlineDir;
            var ffx = Path.Combine(Path.GetDirectoryName(exe)!, "fidelityfx");
            if (Directory.Exists(ffx)) psi.Environment["WHIPLASH_FIDELITYFX_DIR"] = psi.Environment["VICTORY_FIDELITYFX_DIR"] = ffx;
        }
        else
        {
            psi.Environment["VICTORY_GAME_DIR"] = gameDir;
            psi.Environment["VICTORY_CACHE_DIR"] = CacheDir(port);
            psi.Environment["VICTORY_DATA_DIR"] = DataDir(port);
            var ffx = Path.Combine(Path.GetDirectoryName(exe)!, "fidelityfx");
            if (File.Exists(Path.Combine(ffx, "amd_fidelityfx_upscaler_dx12.dll"))) psi.Environment["VICTORY_FIDELITYFX_DIR"] = ffx;
            foreach (var (k, v) in AmdEnv(o ?? new Dictionary<string, string>(), exe)) psi.Environment[k] = v;
        }
        return psi;
    }

    /// <summary>
    /// JOGAR. AMD: "run &lt;jogo&gt;\game_scarlett_master.exe --execute [--console series-s]" (o log sai na saída de erro:
    /// o TERMINAL do launcher guarda). NVIDIA: "play &lt;jogo&gt;" (as escolhas vêm do victory-settings.txt; o log fica em
    /// %LOCALAPPDATA%\whiplash-nvidia\logs).
    /// </summary>
    public static ProcessStartInfo PlayInfo(string port, string exe, string game, Settings s)
    {
        if (WhiplashV2.IsV2(exe))
        {
            WhiplashV2.CopySaves(Home(port), WhiplashV2.Home(port), SaveBackups.TitleFolderFor(game));
            Directory.CreateDirectory(Path.Combine(WhiplashV2.Home(port), "cache"));
            return WhiplashV2.PlayInfo(port, exe, game, WhiplashV2.Current(port, s), WhiplashV2.Home(port));
        }
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        if (port == NvidiaKey)
        {
            psi.ArgumentList.Add("play");
            psi.ArgumentList.Add(game.TrimEnd('\\', '/'));
            return With(psi, port, exe, game, null);
        }
        var o = AmdCurrent(s);
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        psi.ArgumentList.Add("--console");
        psi.ArgumentList.Add(o.GetValueOrDefault("WA_CONSOLE") == "1" ? "series-s" : "series-x");
        psi.ArgumentList.Add("--execute");
        return With(psi, port, exe, game, o);
    }

    /// <summary>
    /// PRÉ-COMPILAR dentro do launcher. AMD: "shaders &lt;jogo&gt;" e "warm --used", com as mesmas variáveis do JOGAR.
    /// NVIDIA: "preload &lt;jogo&gt;" (o mesmo do "PRELOAD SHADERS" do F1 dele; parado, continua de onde estava).
    /// </summary>
    public static ProcessStartInfo[] PreloadSteps(string port, string exe, string game, Settings s)
    {
        if (WhiplashV2.IsV2(exe))
        {
            // NVIDIA best compiles its pipelines while playing; it does not implement play/preload/shaders/warm.
            if (port == NvidiaKey) return [];
            Directory.CreateDirectory(Path.Combine(WhiplashV2.Home(port), "cache", "pipelines"));
            ProcessStartInfo V2Step(params string[] args)
            {
                var psi = WhiplashV2.EnvironmentFor(port, exe, game, WhiplashV2.Current(port, s), WhiplashV2.Home(port));
                foreach (var arg in args) psi.ArgumentList.Add(arg);
                return ShaderPreload.Embedded(psi);
            }
            var count = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString();
            return [V2Step("shaders", game.TrimEnd('\\', '/'), "--jobs", count), V2Step("warm", "--used", "--jobs", count)];
        }
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
        var o = port == AmdKey ? AmdCurrent(s) : null;
        // a pasta dos pipelines antes do "warm" (num PC que nunca jogou ela não existe: o ReVIctory parava com "os error 3")
        if (port == AmdKey) try { Directory.CreateDirectory(Path.Combine(CacheDir(port), "pipelines")); } catch { }
        ProcessStartInfo Step(params string[] args)
        {
            var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
            foreach (var a in args) psi.ArgumentList.Add(a);
            return With(psi, port, exe, game, o);
        }
        var g = game.TrimEnd('\\', '/');
        return port == NvidiaKey
            ? [Step("preload", g, "--jobs", jobs)]
            : [Step("shaders", g, "--jobs", jobs), Step("warm", "--used", "--jobs", jobs)];
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(string port, Settings s) =>
        (WhiplashV2.Installed(port, s) ? WhiplashV2.Current(port, s) : port == NvidiaKey ? NvidiaCurrent() : AmdCurrent(s)).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}
