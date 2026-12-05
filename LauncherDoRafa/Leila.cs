using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>
/// Leila (github.com/tshadofr/Leila, de tshado). GPL-3.0. Duas gerações:
///   v1 (até a v1.0.0): o VIctory NVIDIA com os patches do Leila por cima; o motor é um victory.exe ("run").
///   v2 (desde a v2.0.0, 04/12/2026): o motor próprio dele, leila.exe ("play"), que roda também em placas AMD (FSR e a
///     geração de quadros do FSR). As variáveis são LEILA_*; as opções vão como argumentos e "--set K=V".
/// O launcher olha qual .exe a versão instalada trouxe e abre do jeito dela (IsV2). Ele sai como um launcher próprio
/// (leila.exe, com o motor dentro); o Launcher do Rafa usa só o motor: o workflow build-leila.yml roda o engine\build.ps1
/// dele e publica aqui como "leila-v&lt;versão&gt;" (victory.exe, engine.txt, a pasta amd com as DLLs de geração de quadros
/// da AMD e o leila.ico). Fica em &lt;pasta do jogo&gt;\leila (o victory.exe dele não encosta no do Victory NVIDIA).
///
/// Como o launcher dele abre o jogo (launcher/src-tauri/src/launch.rs):
///   victory.exe preload "&lt;jogo&gt;"                                                   (PRÉ-COMPILAR)
///   victory.exe run "&lt;jogo&gt;\game_scarlett_master.exe" --console series-s --execute   (JOGAR)
/// com as variáveis VICTORY_* de environment() (uma base fixa e as das escolhas), e as opções gráficas gravadas no
/// settings.xml do jogo antes de cada partida (game_settings.rs). Aqui é o mesmo, com as mesmas escolhas e os mesmos
/// padrões. Os dados (saves, cache, logs, o Streamline) ficam em %LOCALAPPDATA%\Leila, as mesmas pastas do launcher dele.
/// </summary>
public static class Leila
{
    public const string Key = "leila";
    public const string Folder = "leila";
    /// <summary>O .exe do motor no pacote: leila.exe (v2) ou victory.exe (v1). Para o instalador: o primeiro que tiver.</summary>
    public const string ExeName = "leila.exe|victory.exe";
    private static readonly string[] ExeNames = ["leila.exe", "victory.exe"];

    /// <summary>O motor da v2 (leila.exe, LEILA_*), e não o victory.exe da v1.</summary>
    public static bool IsV2(string exe) => Path.GetFileName(exe).Equals("leila.exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>A pasta dele: %LOCALAPPDATA%\Leila (a instalação padrão do launcher dele).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Leila");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    public static string VictoryHome => Path.Combine(Home, "home");
    public static string LogDir => Path.Combine(Home, "logs");
    /// <summary>Onde o Streamline da NVIDIA (DLSS) fica: o mesmo lugar do launcher dele.</summary>
    public static string StreamlineDir => Path.Combine(Home, "nvidia");

    /// <summary>O motor instalado (o que o launcher guardou ao instalar, ou procurado na pasta: o leila.exe antes).</summary>
    public static string? Exe(string game, string? installedExe)
    {
        if (installedExe is { Length: > 0 } && File.Exists(Path.Combine(game, installedExe))) return Path.Combine(game, installedExe);
        var root = Path.Combine(game, Folder);
        try
        {
            if (!Directory.Exists(root)) return null;
            foreach (var name in ExeNames)
                if (Directory.EnumerateFiles(root, name, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                        .OrderBy(f => f.Length).FirstOrDefault() is { } found)
                    return found;
            return null;
        }
        catch { return null; }
    }

    // ---- as opções do CONFIGURAR (as da janela dele, com os mesmos padrões: config.rs, Options::default)

    private static readonly (string, string)[] OnOff = [("", "Ligado (padrão)"), ("0", "Desligado")];
    private static readonly (string, string)[] OffOn = [("", "Desligado (padrão)"), ("1", "Ligado")];

    public static readonly VictoryOption[] Options =
    [
        new("LEILA_PRESET", "Qualidade gráfica", "As predefinições do Leila, gravadas no settings.xml do jogo antes de cada partida: distância de detalhe, grama, sombras, reflexos na água.",
            [("", "Média (padrão)"), ("max", "Mínima (o mais rápido, só na v2)"), ("low", "Baixa"), ("high", "Alta")], Section: "IMAGEM"),
        new("LEILA_CONSOLE", "Perfil do console", "Series S é mais rápido (o padrão do Leila). Series X é mais nítido.",
            [("", "Series S (padrão)"), ("series-x", "Series X")]),
        new("LEILA_RESOLUTION", "Resolução de saída", "No Series X: 1440p fixo (o padrão), de 1080p a 1440p pela resolução automática, ou 4K.",
            [("", "1440p (padrão)"), ("1080to1440", "1080p a 1440p"), ("4k", "4K")], OnlyWhenVar: "LEILA_CONSOLE", OnlyWhenValue: "series-x"),
        new("LEILA_DLSS", "DLSS", "Só nas placas NVIDIA RTX (precisa do Streamline da NVIDIA, que o launcher baixa). Qualidade é o melhor equilíbrio.",
            [("", "Qualidade (padrão)"), ("off", "Desligado"), ("dlaa", "DLAA"), ("balanced", "Equilibrado"), ("performance", "Desempenho")]),
        new("LEILA_FRAMEGEN", "Geração de quadros", "A do DLSS precisa de uma RTX 40 ou 50; a do FSR 3 vale para as outras RTX. As duas precisam do DLSS ligado. Na v2, em placas AMD e outras sem RTX, qualquer uma liga a geração de quadros do FSR (2x).",
            [("", "Desligada (padrão)"), ("dlss", "DLSS"), ("fsr", "FSR 3")]),
        new("LEILA_FRAMEGEN_X", "Quadros gerados", "Com a geração do DLSS: de 3x para cima precisa de uma RTX 50 (a v1 aceita até 6x, a v2 até 4x; o motor usa no máximo o que a placa gera). Mais quadros gerados deixa a imagem mais fluida, mas não aumenta o FPS de verdade do jogo.",
            [("", "2x (padrão)"), ("3", "3x"), ("4", "4x"), ("5", "5x"), ("6", "6x")], OnlyWhenVar: "LEILA_FRAMEGEN", OnlyWhenValue: "dlss"),
        new("LEILA_FPS", "Ritmo dos quadros", "O jogo roda a no máximo 30 fps. 30 firmes segura o ritmo; sem limite deixa o motor ir o mais rápido que der (o padrão do Leila).",
            [("", "Sem limite (padrão)"), ("30", "30 firmes")]),
        new("LEILA_RT", "Luz com ray tracing", "O ray tracing do próprio jogo: luz de verdade nos ambientes e nas sombras. Bem mais lento e uns 3 GB a mais de memória; para PCs rápidos com 32 GB.", OffOn, Section: "LUZ"),
        new("LEILA_WATER", "Luz na água", "Desligada fica um pouco mais rápido.", OnOff),
        new("LEILA_MENU", "Mod menu do Leila (F4)", "O menu de trainer do próprio Leila: vida, procurado, veículos, hora, clima, teleporte. Desligado, nada dele entra no jogo. Com o MOD MENU do launcher ligado, ele fica de fora (os dois usam o F4).", OnOff, Section: "JOGO"),
        new("LEILA_WATCHDOG", "Não fechar em carga longa", "O jogo se fecha quando fica 30 s parado carregando; o Leila desliga isso por padrão. Na v2 o próprio motor cuida disso.", OnOff),
        new("LEILA_FULLSCREEN", "Tela cheia", "Sem borda, na tela inteira (Alt+Enter troca com o jogo aberto).", OnOff, Section: "CONTROLE"),
        new("LEILA_MNK", "Mouse e teclado", "Jogar sem controle: o mouse fica preso na janela. As teclas ficam no bindings.ini e mudam no jogo em F1, Key bindings.", OnOff),
        new("LEILA_ENGLISH_KB", "Teclado em inglês no jogo", "Troca para o layout americano enquanto o jogo está aberto, se o Windows tiver (as teclas do jogo esperam ele).", OnOff),
    ];

    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.LeilaOptions.GetValueOrDefault(o.Var, ""));

    // ---- as variáveis (launch.rs: BASE e environment())

    private static readonly (string, string)[] Base =
    [
        ("VICTORY_THIN", "1"), ("VICTORY_JOIN_PARTS", "8"), ("VICTORY_RELAY", "2"), ("VICTORY_RELAY_COPY", "1"), ("VICTORY_WIDE_BACK", "1"),
        ("VICTORY_CARD_REHASH_RUNS", "1"), ("VICTORY_JOIN_COPIES", "1"), ("VICTORY_CARD_STEPS", "2"), ("VICTORY_CARD_AWAKE", "1"),
        ("VICTORY_CARD_BUFFERS_MIN_KB", "64"), ("VICTORY_INDIRECT_WINDOW", "1"), ("VICTORY_INDIRECT_BATCH", "2"), ("VICTORY_UPLOAD_AHEAD", "1"),
        ("VICTORY_SHOW_AFTER", "1"), ("VICTORY_MAP_THREADS", "1"), ("VICTORY_WC_NO_BACK", "1"), ("VICTORY_WC_NO_BACK_MIN_KB", "1024"),
        ("VICTORY_SOFT_VIEWS", "copies"), ("VICTORY_TEXTURE_POOL", "1"), ("VICTORY_RIPE_BLOCKS", "0"), ("VICTORY_TEXTURE_NO_WAIT", "1"),
        ("VICTORY_TEXTURE_CATCHUP", "0"), ("VICTORY_TEXTURE_STAGE_MS", "16"), ("VICTORY_LEVELS_ON_DEMAND", "0"), ("VICTORY_PRELUDE_UPLOADS", "1"),
        ("VICTORY_SHOW_NEW_LATER", "1"), ("VICTORY_POOL_SMALL", "0"), ("VICTORY_TABLED_REREAD", "1"), ("VICTORY_QUEUE_HOST_TEXTURES", "0"),
        ("VICTORY_HEAP_SYNC_FIRST", "1"), ("VICTORY_SYNC_IN_PLACE", "1"), ("VICTORY_SPANS_QUICK", "1"), ("VICTORY_SYNC_FINE", "1"),
        ("VICTORY_HEAP_SYNC_AT_SUBMIT", "1"), ("VICTORY_AMBIENT_AIR", "1.5"), ("VICTORY_AMBIENT_SPECULAR", "1"), ("VICTORY_EARLY_DEPTH", "1"),
        ("VICTORY_LEAVE_OUT", "02384a60fda6f2d0,731a39171b568298"), ("VICTORY_PIPELINE_BOOK", "1"), ("VICTORY_DYNAMIC_WAIT", "1"),
        ("VICTORY_HELPER_PRIORITY", "1"), ("VICTORY_TEXSPK_PASS_MS", "8"), ("VICTORY_PASSES_HOT", "1"), ("VICTORY_FILL_TITLE", "1"),
        ("VICTORY_PLACED_TITLE", "1"),
    ];

    /// <summary>"series-s" ou "series-x".</summary>
    public static string Console(IReadOnlyDictionary<string, string> o) => o.GetValueOrDefault("LEILA_CONSOLE", "") == "series-x" ? "series-x" : "series-s";

    /// <summary>
    /// As variáveis de uma partida (e do PRÉ-COMPILAR: o mesmo command() do launcher dele), na ordem do environment()
    /// dele. nvidia: a placa é NVIDIA (o DLSS só vale nelas); withModMenu: o MOD MENU do launcher vai junto (o F4 é dele).
    /// </summary>
    public static Dictionary<string, string> Env(IReadOnlyDictionary<string, string> o, string exeDir, bool nvidia, bool withModMenu = false)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in Base) env[k] = v;
        env["VICTORY_AMBIENT"] = "0.80";
        env["VICTORY_WATER_LIGHT"] = V("LEILA_WATER") == "0" ? "0" : "1";
        if (V("LEILA_WATCHDOG") != "0") env["VICTORY_TITLE_WATCHDOG"] = "0";
        if (V("LEILA_MENU") != "0" && !withModMenu) env["VICTORY_LEILA_MENU"] = "1";
        if (V("LEILA_RT") == "1") env["VICTORY_BVH_BUILDER"] = "1";
        // o F1 do motor mostra só o que vale de lá (saves, teclas, a linha de FPS): o resto vem daqui, como do launcher dele
        env["VICTORY_LEILA_LAUNCHER"] = "1";
        if (V("LEILA_FULLSCREEN") != "0") env["VICTORY_FULLSCREEN"] = "1";
        if (V("LEILA_MNK") != "0")
        {
            env["VICTORY_MNK"] = "1";
            env["VICTORY_MNK_BINDINGS"] = Path.Combine(Home, "bindings.ini"); // o motor escreve com as teclas padrão na 1ª vez
            env["VICTORY_MOUSE_CAPTURE"] = "1";
        }
        if (V("LEILA_ENGLISH_KB") != "0") env["VICTORY_IME_ENGLISH"] = "1";
        env["VICTORY_SAVE_CAPTURE"] = Path.Combine(Home, "saves-json"); // os saves da história também em JSON
        if (Console(o) == "series-x")
        {
            if (V("LEILA_RESOLUTION") == "") env["VICTORY_NATIVE_1440P"] = "1";
            else if (V("LEILA_RESOLUTION") == "1080to1440") env["VICTORY_RENDER_1080P"] = "1";
        }
        var dlssMode = V("LEILA_DLSS") is "" ? "quality" : V("LEILA_DLSS");
        var dlss = dlssMode != "off" && nvidia && Streamline.InstalledIn(StreamlineDir);
        if (dlss)
        {
            env["VICTORY_DLSS"] = "1";
            env["VICTORY_DLSS_MODE"] = dlssMode;
            env["VICTORY_STREAMLINE_DIR"] = StreamlineDir;
        }
        if (dlss && V("LEILA_FRAMEGEN") == "dlss")
        {
            env["VICTORY_FRAMEGEN"] = "1";
            env["VICTORY_FRAMEGEN_X"] = V("LEILA_FRAMEGEN_X") is "3" or "4" or "5" or "6" ? V("LEILA_FRAMEGEN_X") : "2";
            env["VICTORY_TEXTURE_ROOM_PERCENT"] = "80";
        }
        else if (dlss && V("LEILA_FRAMEGEN") == "fsr")
        {
            env["VICTORY_FSR_FRAMEGEN"] = "1";
            env["VICTORY_FIDELITYFX_DIR"] = Path.Combine(exeDir, "amd");
            env["VICTORY_FRAMEGEN_X"] = "2";
            env["VICTORY_TEXTURE_ROOM_PERCENT"] = "80";
        }
        env["VICTORY_FRAME_INTERVAL_US"] = (1_000_000 / (V("LEILA_FPS") == "30" ? 30 : 1000)).ToString(CultureInfo.InvariantCulture);
        env["VICTORY_DATA_DIR"] = DataDir;
        env["VICTORY_CACHE_DIR"] = CacheDir;
        env["VICTORY_HOME"] = VictoryHome;
        return env;
    }

    // ---- a v2 (launch.rs da v2.0.0: environment(), switches() e play_args())

    /// <summary>A série da RTX pela placa principal (RTX 3060 = 3, RTX 4070 = 4); null sem RTX (system.rs: rtx_series).</summary>
    public static int? RtxSeries()
    {
        var gpu = ErrorReports.MainGpu();
        if (!gpu.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return null;
        var m = Regex.Match(gpu.ToUpperInvariant(), @"RTX\D{0,3}(\d{4})");
        return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) / 1000 : null;
    }

    private static bool AmdCard() => ErrorReports.MainGpu() is var g && (g.Contains("AMD", StringComparison.OrdinalIgnoreCase) || g.Contains("Radeon", StringComparison.OrdinalIgnoreCase));

    /// <summary>As três da v2 que valem só em placas AMD (amd_switches): vão no ambiente e no --set.</summary>
    private static readonly (string, string)[] AmdSwitches = [("LEILA_VIEW_START_REMAINDER", "0"), ("LEILA_SIZE_FROM_TABLE", "1"), ("LEILA_RELAY_COPY", "0")];

    /// <summary>O ambiente da v2 (environment()): as pastas, o FidelityFX ao lado do motor e o Streamline.</summary>
    public static Dictionary<string, string> EnvV2(IReadOnlyDictionary<string, string> o, string exeDir)
    {
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LEILA_HOME"] = VictoryHome, ["LEILA_CACHE_DIR"] = CacheDir, ["LEILA_CACHE_DIR_PICKED"] = "1", ["LEILA_DATA_DIR"] = DataDir,
            ["LEILA_FIDELITYFX_DIR"] = Path.Combine(exeDir, "amd"),
        };
        if (AmdCard()) foreach (var (k, v) in AmdSwitches) env[k] = v;
        if (WantsStreamline(o, NvidiaCard()) && Streamline.InstalledIn(StreamlineDir)) env["LEILA_STREAMLINE_DIR"] = StreamlineDir;
        return env;
    }

    /// <summary>Os argumentos do JOGAR na v2 (play_args() e switches()).</summary>
    public static List<string> PlayArgsV2(string game, IReadOnlyDictionary<string, string> o, bool withModMenu)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var args = new List<string> { "play", Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe") };
        if (Console(o) == "series-s") args.Add("--series-s");
        args.AddRange(["--res", V("LEILA_RESOLUTION") is "1080to1440" or "4k" ? V("LEILA_RESOLUTION") : "1440"]);
        var rtx = RtxSeries();
        var dlss = WantsStreamline(o, NvidiaCard()) && Streamline.InstalledIn(StreamlineDir);
        var mode = V("LEILA_DLSS") is "" ? "quality" : V("LEILA_DLSS");
        if (!dlss || mode is not ("dlaa" or "quality" or "balanced" or "performance" or "ultraperformance")) mode = "off";
        args.AddRange(["--dlss", mode]);
        var fg = V("LEILA_FRAMEGEN");
        var times = V("LEILA_FRAMEGEN_X") is "3" or "4" ? V("LEILA_FRAMEGEN_X") : V("LEILA_FRAMEGEN_X") is "5" or "6" ? "4" : "2";
        (string Kind, string? Framegen) pick = rtx is null ? ("fsr4", fg is "dlss" or "fsr" ? "2" : null)
            : mode != "off" && fg == "dlss" && rtx >= 4 ? ("dlss", times)          // o MFG Unlocker (RTX 30) o launcher não baixa
            : mode is not ("off" or "dlaa") && fg is "dlss" or "fsr" ? ("fsr", "2")
            : ("auto", null);
        args.AddRange(["--fg-type", pick.Kind]);
        if (pick.Framegen is { } n) args.AddRange(["--framegen", n]);
        args.AddRange(["--fps", V("LEILA_FPS") == "30" ? "30" : "1000"]);
        var set = new List<(string, string)>
        {
            ("LEILA_LAUNCHER", "1"), ("LEILA_FIRST_START_PRELOAD", "0"), ("LEILA_FILL_TITLE", "1"), ("LEILA_AMBIENT", "0.80"),
            ("LEILA_WATER_LIGHT", V("LEILA_WATER") == "0" ? "0" : "1"),
        };
        if (V("LEILA_PRESET") == "low") set.AddRange([("LEILA_LOD_SCALE", "0.500"), ("LEILA_SMALL_CULL", "2.000")]);
        else if (V("LEILA_PRESET") == "max") set.AddRange([("LEILA_LOD_SCALE", "0.300"), ("LEILA_SMALL_CULL", "3.000")]);
        set.Add(("LEILA_MOD_MENU", V("LEILA_MENU") != "0" && !withModMenu ? "1" : "0"));
        set.Add(("LEILA_RT_HARDWARE", "0"));
        if (AmdCard()) set.AddRange(AmdSwitches);
        if (V("LEILA_RT") == "1") set.Add(("LEILA_BVH_BUILDER", "1"));
        if (V("LEILA_FULLSCREEN") != "0") set.Add(("LEILA_FULLSCREEN", "1"));
        if (V("LEILA_MNK") != "0")
            set.AddRange([("LEILA_MNK", "1"), ("LEILA_MNK_BINDINGS", Path.Combine(Home, "bindings.ini")), ("LEILA_MOUSE_CAPTURE", "1")]);
        if (V("LEILA_ENGLISH_KB") != "0") set.Add(("LEILA_IME_ENGLISH", "1"));
        set.Add(("LEILA_SAVE_CAPTURE", Path.Combine(Home, "saves-json")));
        foreach (var (k, v) in set) args.AddRange(["--set", $"{k}={v}"]);
        return args;
    }

    /// <summary>
    /// v2: as escolhas que o launcher manda (LEILA_MENU_*) saem do leila-settings.txt antes de jogar
    /// (leave_ours_to_us): senão o que ficou gravado do menu F1 passaria por cima.
    /// </summary>
    private static void LeaveOursToUs()
    {
        var file = Path.Combine(VictoryHome, "leila-settings.txt");
        try
        {
            if (!File.Exists(file)) return;
            string[] ours = ["LEILA_MENU_CONSOLE", "LEILA_MENU_DLSS", "LEILA_MENU_FG_TYPE", "LEILA_MENU_FPS", "LEILA_MENU_FRAMEGEN", "LEILA_MENU_RES"];
            var lines = File.ReadAllLines(file);
            var kept = lines.Where(l => !ours.Contains(l.Split('=')[0].Trim(), StringComparer.OrdinalIgnoreCase)).ToArray();
            if (kept.Length != lines.Length) File.WriteAllLines(file, kept);
        }
        catch { /* fica o arquivo como está */ }
    }

    /// <summary>Precisa do Streamline: placa NVIDIA e o DLSS ligado (o padrão é o DLSS em Qualidade).</summary>
    public static bool WantsStreamline(IReadOnlyDictionary<string, string> o, bool nvidia) => nvidia && o.GetValueOrDefault("LEILA_DLSS", "") != "off";

    /// <summary>Placa NVIDIA (pelo nome da principal).</summary>
    public static bool NvidiaCard() => ErrorReports.MainGpu().Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);

    private static ProcessStartInfo With(ProcessStartInfo psi, string exe, IReadOnlyDictionary<string, string> o, bool withModMenu)
    {
        PortEnv.Clean(psi, Key); // nada de VICTORY_* nem LEILA_* de fora (nem a VICTORY_HOME do Victory NVIDIA)
        var env = IsV2(exe) ? EnvV2(o, Path.GetDirectoryName(exe)!) : Env(o, Path.GetDirectoryName(exe)!, NvidiaCard(), withModMenu);
        foreach (var (k, v) in env) psi.Environment[k] = v;
        return psi;
    }

    /// <summary>
    /// A marca de "esta versão do motor já foi aquecida": %LOCALAPPDATA%\Leila\home\warmed\&lt;16 primeiros do SHA-256 do
    /// victory.exe&gt;.txt (o engine.txt ao lado dele traz o SHA-256 na segunda linha), a mesma do launcher dele. null = sem
    /// o engine.txt (não dá para saber a versão: não aquece).
    /// </summary>
    public static string? WarmupMark(string exe)
    {
        if (IsV2(exe)) return null; // a v2 não tem o aquecimento (o play() dela abre uma vez só)
        try
        {
            var lines = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(exe)!, "engine.txt"));
            var sha = lines.Length > 1 ? lines[1].Trim() : "";
            return sha.Length >= 16 ? Path.Combine(VictoryHome, "warmed", sha[..16] + ".txt") : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// JOGAR: "run" com as escolhas; antes, as opções gráficas no settings.xml do jogo (como o launcher dele).
    /// warmupMark: a primeira abertura desta versão do motor (play() do launcher dele, launch.rs): o jogo joga uns
    /// segundos depois de entrar no mundo, grava a marca e fecha (VICTORY_WARMUP_RESTART), e o launcher abre de novo. A
    /// primeira partida de um victory.exe novo fica em uns 14 fps com o DLSS e a geração de quadros (o cache do driver,
    /// menu.rs do VIctory); a segunda já é normal.
    /// </summary>
    public static ProcessStartInfo PlayInfo(string exe, string game, IReadOnlyDictionary<string, string> o, bool withModMenu, string? warmupMark = null)
    {
        var v2 = IsV2(exe);
        try { GameSettings.Apply(DataDir, o, v2); } catch { /* sem o settings.xml (o jogo ainda não rodou), fica o do jogo */ }
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        if (v2)
        {
            LeaveOursToUs();
            foreach (var a in PlayArgsV2(game, o, withModMenu)) psi.ArgumentList.Add(a);
            With(psi, exe, o, withModMenu);
            Directory.CreateDirectory(LogDir);
            psi.Environment["LEILA_LOG_FILE"] = Path.Combine(LogDir, $"game-{DateTimeOffset.Now.ToUnixTimeSeconds()}.log");
            return psi;
        }
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        psi.ArgumentList.Add("--console");
        psi.ArgumentList.Add(Console(o));
        psi.ArgumentList.Add("--execute");
        With(psi, exe, o, withModMenu);
        if (warmupMark is not null)
        {
            // como o launcher dele: o "reinício" do aquecimento só fecha o jogo (cmd /c exit); quem abre de novo é o launcher
            psi.Environment["VICTORY_WARMUP_RESTART"] = "10";
            psi.Environment["VICTORY_WARMUP_MARK"] = warmupMark;
            psi.Environment["VICTORY_MENU_PLAY"] = "cmd.exe";
            psi.Environment["VICTORY_MENU_ARGS"] = "/c exit";
        }
        Directory.CreateDirectory(LogDir);
        psi.Environment["VICTORY_LOG_FILE"] = Path.Combine(LogDir, $"game-{DateTimeOffset.Now.ToUnixTimeSeconds()}.log");
        return psi;
    }

    /// <summary>Windows 10: "get-d3d12" baixa o Direct3D 12 novo da Microsoft para a pasta D3D12 ao lado do motor.</summary>
    public static ProcessStartInfo GetD3d12Info(string exe, IReadOnlyDictionary<string, string> o)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("get-d3d12");
        return With(psi, exe, o, withModMenu: false);
    }

    /// <summary>PRÉ-COMPILAR dentro do launcher: "preload &lt;jogo&gt;" (traduz os shaders e monta os pipelines das partidas).</summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        try { Directory.CreateDirectory(Path.Combine(CacheDir, "pipelines")); } catch { /* sem a pasta, o motor diz por quê */ }
        var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
        psi.ArgumentList.Add("preload");
        psi.ArgumentList.Add(game.TrimEnd('\\', '/'));
        With(psi, exe, o, withModMenu: false);
        if (IsV2(exe)) psi.Environment["NO_COLOR"] = "1"; // como o launcher dele: o progresso sai sem cores
        return [psi];
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(Settings s) =>
        Current(s).Where(p => p.Key is "LEILA_PRESET" or "LEILA_CONSOLE" or "LEILA_DLSS" or "LEILA_FRAMEGEN" or "LEILA_RT")
            .ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");

    /// <summary>
    /// As opções gráficas no settings.xml do jogo (game_settings.rs do Leila): o jogo grava os padrões dele ao fechar,
    /// então vão de novo antes de cada partida. Só os valores que o arquivo já tem mudam; o primeiro original fica em
    /// settings.xml.original.
    /// </summary>
    public static class GameSettings
    {
        private sealed record Graphics(double DetailDistance, double Grass, double SmallObjects, int Decorations, double TextureSharpness, string Fog,
            bool LongShadows, bool ParticleShadows, int AmbientOcclusion, string WaterReflections, bool ScreenReflections, bool Sharpen);

        private static Graphics Preset(string name, bool v2 = false) => name switch
        {
            "max" when v2 => new(0.3, 0.0, 3.0, 3, 1.0, "standard", false, false, 1, "lowest", false, false),
            "low" => new(0.5, 0.2, 2.0, 2, 0.0, "standard", false, false, 1, "low", false, false),
            "high" => new(1.0, 0.8, 1.0, 1, -1.5, "high", true, true, 2, "medium", true, true),
            _ when v2 => new(1.0, 0.45, 1.0, 1, -0.5, "standard", false, false, 2, "medium", false, true), // a média da v2
            _ => new(0.7, 0.45, 1.5, 1, -0.5, "standard", false, false, 2, "medium", false, true),
        };

        private static string F(double v) => v.ToString("0.000000", CultureInfo.InvariantCulture);
        private static string B(bool v) => v ? "true" : "false";

        /// <summary>Os pares caminho/valor (values() do Leila, com os padrões dele para o que não tem opção aqui).</summary>
        public static List<(string Path, string Value)> Values(IReadOnlyDictionary<string, string> o, bool v2 = false)
        {
            var preset = o.GetValueOrDefault("LEILA_PRESET", "");
            var g = Preset(preset, v2);
            var (uiW, uiH) = Console(o) == "series-x" ? (o.GetValueOrDefault("LEILA_RESOLUTION", "") == "4k" ? (3840, 2160) : (2560, 1440)) : (1920, 1080);
            var (wx, wy) = g.WaterReflections switch { "lowest" => (128, 64), "low" => (256, 128), "high" => (1024, 512), _ => (512, 256) };
            List<(string Path, string Value)> list =
            [
                ("video/uiResolution/width", uiW.ToString(CultureInfo.InvariantCulture)),
                ("video/uiResolution/height", uiH.ToString(CultureInfo.InvariantCulture)),
                ("graphics/hdr", "false"),
                ("graphics/gamma", "15"),
                ("advancedGraphics/lodScale", F(g.DetailDistance)),
                ("advancedGraphics/grassLod", F(g.Grass)),
                ("advancedGraphics/smallCullThreshold", F(g.SmallObjects)),
                ("advancedGraphics/decorationResolutionShift", g.Decorations.ToString(CultureInfo.InvariantCulture)),
                ("advancedGraphics/manualMipBias", F(g.TextureSharpness)),
                ("advancedGraphics/volumetricsRaymarchResolutionUnclamped", B(g.Fog == "high")),
                ("advancedGraphics/rtDynamicShadows", "false"),
                ("advancedGraphics/shadowLongShadows", B(g.LongShadows)),
                ("advancedGraphics/shadowParticleShadows", B(g.ParticleShadows)),
                ("advancedGraphics/shadowAlphaTintedShadows", "false"),
                ("advancedGraphics/ssroSampleCount", g.AmbientOcclusion.ToString(CultureInfo.InvariantCulture)),
                ("advancedGraphics/waterReflectionResX", wx.ToString(CultureInfo.InvariantCulture)),
                ("advancedGraphics/waterReflectionResY", wy.ToString(CultureInfo.InvariantCulture)),
                ("advancedGraphics/waterReflectionSSR", B(g.ScreenReflections)),
                ("advancedGraphics/motionBlur", "false"),
                ("advancedGraphics/motionBlurScale", F(1.0)),
                ("advancedGraphics/sharpenEnabled", B(g.Sharpen)),
                ("advancedGraphics/sharpenIntensity", F(1.0)),
                ("advancedGraphics/fsrSharpen", F(0.2)),
                ("advancedGraphics/treeTessellationEnabled", "false"),
                ("advancedGraphics/damageModelsEnabled", B(!(v2 && preset == "max"))),
            ];
            if (v2)
            {
                list.Add(("advancedGraphics/texLodScale_Global", F(preset == "max" ? 2.0 : 1.0)));
                list.Add(("advancedGraphics/lensFlaresScreenResDivExponent", preset == "max" ? "3" : "2"));
            }
            return list;
        }

        /// <summary>Troca o value="..." de um caminho como "advancedGraphics/lodScale" (as tags dentro uma da outra).</summary>
        public static bool Set(ref string xml, string path, string value)
        {
            var parts = path.Split('/');
            int from = 0, to = xml.Length;
            foreach (var part in parts[..^1])
            {
                var m = Regex.Match(xml[from..to], $"<{Regex.Escape(part)}[ >]");
                if (!m.Success) return false;
                var start = from + m.Index;
                var close = xml.IndexOf($"</{part}>", start, to - start, StringComparison.Ordinal);
                if (close < 0) return false;
                (from, to) = (start, close);
            }
            var pattern = $"<{parts[^1]} value=\"";
            var at = xml.IndexOf(pattern, from, to - from, StringComparison.Ordinal);
            if (at < 0) return false;
            var v0 = at + pattern.Length;
            var v1 = xml.IndexOf('"', v0, to - v0);
            if (v1 < 0) return false;
            xml = xml[..v0] + value + xml[v1..];
            return true;
        }

        public static int Apply(string dataDir, IReadOnlyDictionary<string, string> o, bool v2 = false)
        {
            if (!Directory.Exists(dataDir)) return 0;
            var written = 0;
            foreach (var title in Directory.EnumerateDirectories(dataDir))
            {
                var file = Path.Combine(title, "storage", "settings", "settings.xml");
                if (!File.Exists(file)) continue;
                var xml = File.ReadAllText(file);
                var backup = Path.ChangeExtension(file, ".xml.original");
                if (!File.Exists(backup)) File.WriteAllText(backup, xml);
                foreach (var (path, value) in Values(o, v2))
                    if (Set(ref xml, path, value)) written++;
                File.WriteAllText(file, xml);
            }
            return written;
        }
    }
}
