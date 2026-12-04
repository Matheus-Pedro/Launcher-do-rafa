using System.Diagnostics;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>
/// VIctory-Turing (github.com/AirKyzzZ/VIctory-Turing): o VIctory NVIDIA (o de trustno1-coder) mantido em dia com ele e
/// ajustado para os PCs mais comuns: GeForce RTX 20 (feito numa RTX 2060), placa de 6 GB e 16 GB de RAM, Windows 10 ou
/// 11. Código aberto (GPL-3.0-or-later). DLSS e, nas RTX 20, a geração de quadros do FSR 3 da AMD (2x). O README deles
/// pede a memória virtual no SSD mais rápido, fixa em 32 GB ou mais: num HD o mesmo build rodou a 0,05 fps.
///
/// Eles não têm tags nem releases (só o código): o workflow build-turing.yml compila o victory.exe do commit mais novo
/// do branch principal deles (cargo build --release --locked -p victory, como o README ensina) e publica aqui como
/// "turing-v&lt;AAAA.MM.DD&gt;-&lt;commit&gt;", com o D3D12Core.dll do Agility SDK 1.614.1 (pasta D3D12, para o Windows 10) e as
/// DLLs do FSR 3 da AMD (pasta fidelityfx), os mesmos arquivos e hashes que os scripts deles baixam. Fica em
/// &lt;pasta do jogo&gt;\turing.
///
/// O launcher abre o victory.exe direto, como o "victory.exe play" do código deles (o play.rs):
///   play "&lt;jogo&gt;\game_scarlett_master.exe" [--set ...]   (JOGAR)
///   preload "&lt;jogo&gt;" --jobs N                         (PRÉ-COMPILAR: o mesmo do "PRELOAD SHADERS" do F1 dele)
/// O "play" apaga as VICTORY_* do ambiente (menos as de pasta e poucas outras) e lê as escolhas do victory-settings.txt,
/// o arquivo do menu F1 dele, que vale mais que a linha de comando (e o --set vale mais que o arquivo). O CONFIGURAR do
/// launcher edita esse mesmo arquivo: os dois ficam sempre iguais (como no SandBar e no MiniVI).
///
/// O que o play.rs NÃO faz e o script deles (scripts\play-nvidia.ps1) faz: num PC de até 24 GB de RAM com placa de até
/// 6 GB, liga o conjunto ajustado na RTX 2060 (a tabela "What's tuned" do README) e baixa os gráficos do próprio jogo
/// (settings.xml). O launcher faz o mesmo ("Ajustes de 6 GB" e "Gráficos do jogo" no CONFIGURAR, os dois em Automático):
/// o conjunto vai pelo --set (o play apaga as variáveis de fora), menos o que o F1 dele gravou (como no script, onde o
/// arquivo do F1 vale mais que o conjunto). Nenhuma delas muda a chave do cache de shaders (o KEYED do shader_cache.rs):
/// o "preload" sozinho aplica os padrões do play e o que o F1 gravou (apply_defaults), então o PRÉ-COMPILAR serve.
///
/// Saves, cache, logs e o Streamline ficam em %LOCALAPPDATA%\victory-turing (VICTORY_HOME): o padrão dele,
/// %LOCALAPPDATA%\victory, é o mesmo do Victory NVIDIA, e um apagaria o cache (e mexeria nos saves) do outro.
/// </summary>
public static class Turing
{
    public const string Key = "turing";
    public const string Folder = "turing";
    public const string ExeName = "victory.exe";

    /// <summary>A pasta dele: %LOCALAPPDATA%\victory-turing (VICTORY_HOME).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory-turing");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    /// <summary>O log de cada partida do "play" (victory-nvidia-play-&lt;hora&gt;-&lt;pid&gt;.log; ele guarda os dez mais novos).</summary>
    public static string LogDir => Path.Combine(Home, "logs");
    public const string LogPattern = "victory-nvidia-play-*.log";

    /// <summary>O victory.exe instalado (o que o launcher guardou ao instalar, ou procurado na pasta).</summary>
    public static string? Exe(string game, string? installedExe)
    {
        if (installedExe is { Length: > 0 } && File.Exists(Path.Combine(game, installedExe))) return Path.Combine(game, installedExe);
        var root = Path.Combine(game, Folder);
        try
        {
            if (!Directory.Exists(root)) return null;
            return Directory.EnumerateFiles(root, ExeName, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .OrderBy(f => f.Length).FirstOrDefault();
        }
        catch { return null; }
    }

    // ---- o PC: os mesmos limites do play-nvidia.ps1 deles

    /// <summary>RAM em GB (GiB, como o script deles conta), ou 0 sem saber.</summary>
    private static double RamGb => PreloadGuard.TotalRamGb() ?? 0;
    /// <summary>Memória da placa em MB, ou 0 sem saber.</summary>
    private static double VramMb => GpuInfo.VideoMemory / 1048576.0;

    /// <summary>O PC para o qual ele foi feito: até 24 GB de RAM e placa de até 6 GB (o "-le 24.5" e "-le 6200" do script).</summary>
    public static bool LowSpecPc => RamGb is > 0 and <= 24.5 && VramMb is > 0 and <= 6200;

    // ---- as opções do CONFIGURAR (as linhas do F1 dele, no victory-settings.txt, e duas só do launcher)

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    /// <summary>O ray tracing é uma linha só aqui; no arquivo são as duas do F1 dele (VICTORY_BVH_BUILDER e VICTORY_HW_RT).</summary>
    public const string RtVar = "VICTORY_MENU_RT";
    /// <summary>
    /// Rostos e onda de calor: uma linha só aqui; no arquivo é o VICTORY_LEAVE_OUT do F1 ("FACE RELOCATION AND HEAT HAZE").
    /// O padrão deixa os dois passos do jogo de fora; a correção dos rostos (o PLAY_FACES_FIX.cmd deles) roda o dos rostos
    /// e deixa só a onda de calor de fora (personagens só com olhos e dentes, sem o rosto).
    /// </summary>
    public const string FacesVar = "VICTORY_MENU_FACES";
    /// <summary>Só do launcher (fica nas configurações do launcher): o conjunto ajustado para placas de 6 GB.</summary>
    public const string LowSpecVar = "TURING_LOWSPEC";
    /// <summary>Só do launcher: os gráficos do próprio jogo (settings.xml), como o -GameSettings do script deles.</summary>
    public const string GameGfxVar = "TURING_GAME_GFX";

    private const string FaceHash = "02384a60fda6f2d0", HeatHash = "731a39171b568298";

    public static readonly VictoryOption[] Options =
    [
        new("VICTORY_MENU_DLSS", "DLSS", "O upscaler da NVIDIA no lugar do do jogo (o launcher baixa os arquivos da NVIDIA quando precisa). Desempenho é o que o autor usa na RTX 2060; Ultra desempenho é ainda mais leve, com a imagem mais mole.",
            [("", "Qualidade (padrão)"), ("balanced", "Equilibrado"), ("performance", "Desempenho"), ("ultraperformance", "Ultra desempenho"), ("dlaa", "DLAA"), ("off", "Desligado (o do jogo)")], Section: "IMAGEM"),
        new("VICTORY_MENU_CONSOLE", "Perfil do console", "O Series S desenha menor: é o que o Turing usa nas placas de 6 GB. O Series X tem mais detalhe e pesa bem mais.",
            [("", "Series X"), ("series-s", "Series S (mais leve)")]),
        new("VICTORY_MENU_RES", "Resolução", "Só no Series X: o tamanho que o jogo desenha. 1080p → 1440p desenha em 1080p e mostra em 1440p (mais leve). 4K pesa bem mais e usa muito mais memória de vídeo.",
            [("", "1440p (padrão)"), ("1080to1440", "1080p → 1440p"), ("4k", "4K")], OnlyWhenVar: "VICTORY_MENU_CONSOLE", OnlyWhenValue: ""),
        new(RtVar, "Ray tracing", "A luz, as sombras e os reflexos do próprio jogo. Pesa demais numa placa de 6 GB; desligado, uma luz estimada faz o papel dele.",
            [("", "Desligado (padrão)"), ("software", "Por software (pesado)"), ("hardware", "Por hardware (em teste)")]),
        new(FacesVar, "Rostos e onda de calor", "Dois passos do jogo que o Turing deixa de fora por velocidade. Se os personagens aparecem só com os olhos e os dentes, sem o rosto, use a correção dos rostos (o PLAY_FACES_FIX deles): o rosto volta e a onda de calor continua de fora.",
            [("", "Deixados de fora (padrão)"), ("faces", "Correção dos rostos"), ("both", "Os dois rodam (mais lento)")]),
        new("VICTORY_MENU_FRAMEGEN", "Geração de quadros", "Quadros gerados entre os do jogo: mostra mais quadros, o jogo responde no ritmo de antes. Precisa do DLSS ligado. Nas RTX 20 e 30 usa o FSR 3 da AMD (2x). Com poucos quadros (12 a 15) aparecem rastros nas bordas em movimento.",
            [("", "Desligada (padrão)"), ("2", "2x"), ("3", "3x (RTX 50)"), ("4", "4x (RTX 50)"), ("5", "5x (RTX 50)"), ("6", "6x (RTX 50)")], Section: "DESEMPENHO"),
        new("VICTORY_MENU_FG_TYPE", "Geração de quadros feita pelo", "Automático usa a do DLSS nas RTX 40 e mais novas e a do FSR 3 da AMD nas outras (no máximo 2x; precisa do DLSS ligado).",
            [("", "Automático (padrão)"), ("dlss", "DLSS"), ("fsr", "FSR 3 da AMD")]),
        new("VICTORY_MENU_FPS", "Limite de FPS", "30 é o ritmo do jogo e o que o autor usa na RTX 2060. Um limite que o PC sempre alcança deixa o ritmo mais estável.",
            [("", "Sem limite (padrão)"), ("120", "120"), ("60", "60"), ("30", "30 (o do jogo)")]),
        new(LowSpecVar, "Ajustes de 6 GB", "O que o Turing tem de diferente: limites de texturas, a memória do jogo lida no lugar e outros ajustes medidos na RTX 2060 (sem eles o mundo não carregava em 16 GB de RAM). Automático liga num PC de até 24 GB de RAM com placa de até 6 GB, como o script deles.",
            [("", "Automático (padrão)"), ("on", "Sempre"), ("off", "Nunca")]),
        new(GameGfxVar, "Gráficos do próprio jogo", "Antes de cada JOGAR, distância de desenho, grama, sombras de partículas, reflexos da água e desfoque de movimento mais baixos: uns 10% mais rápido na RTX 2060, com a mesma cara. Automático usa o Baixo com os ajustes de 6 GB ligados. O original fica guardado como settings.xml.original.",
            [("", "Automático (padrão)"), ("low", "Baixo"), ("medium", "Médio"), ("keep", "Não mexer")]),
        new("VICTORY_FULLSCREEN", "Tela cheia sem borda", "Uma janela sem borda do tamanho da tela no lugar da janela comum.", OffOn, Section: "TELA"),
        new("VICTORY_MNK", "Mouse e teclado", "Joga no mouse e teclado, com as teclas na tela. As teclas ficam no bindings.ini dele. Ligado, o controle não é lido.",
            OffOn, Section: "CONTROLES"),
    ];

    public static string SettingsFilePath => Path.Combine(Home, "victory-settings.txt");
    private static readonly SettingsFile File_ = new(() => SettingsFilePath, "VICTORY_");

    /// <summary>Os padrões dele por extenso (o arquivo vale mais que a linha de comando): na tela contam como o padrão (vazio).</summary>
    private static readonly Dictionary<string, string> Defaults = new()
    {
        ["VICTORY_MENU_DLSS"] = "quality", ["VICTORY_MENU_RES"] = "1440",
        ["VICTORY_MENU_FRAMEGEN"] = "0", ["VICTORY_MENU_FG_TYPE"] = "auto", ["VICTORY_MENU_FPS"] = "1000",
    };

    /// <summary>As opções que não vão para o arquivo do F1 (ficam nas configurações do launcher).</summary>
    private static bool LauncherOnly(string var) => var is LowSpecVar or GameGfxVar;

    /// <summary>
    /// A primeira vez numa placa de até 8 GB: começa como o README deles manda jogar (Series S, DLSS Desempenho, 30 FPS),
    /// em vez do padrão do play (Series X 1440p, DLSS Qualidade, pesado demais para uma placa de 6 GB). Só sem arquivo.
    /// </summary>
    public static void SeedDefaults()
    {
        try
        {
            if (File.Exists(SettingsFilePath) || VramMb is <= 0 or > 8704) return;
            Directory.CreateDirectory(Home);
            File_.Save(new Dictionary<string, string>
            {
                ["VICTORY_MENU_CONSOLE"] = "series-s", ["VICTORY_MENU_DLSS"] = "performance", ["VICTORY_MENU_S_RES"] = "540", ["VICTORY_MENU_FPS"] = "30",
            });
        }
        catch { /* sem acesso: fica o padrão do play */ }
    }

    public static Dictionary<string, string> Current(Settings s)
    {
        SeedDefaults();
        var saved = File_.Read().ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        var cur = Options.ToDictionary(o => o.Var, o => LauncherOnly(o.Var) ? s.TuringOptions.GetValueOrDefault(o.Var, "") : saved.GetValueOrDefault(o.Var, ""));
        foreach (var (k, v) in Defaults) if (cur[k] == v) cur[k] = "";
        if (cur["VICTORY_MENU_CONSOLE"] == "series-x") cur["VICTORY_MENU_CONSOLE"] = "";
        if (cur["VICTORY_MENU_FRAMEGEN"] == "1") cur["VICTORY_MENU_FRAMEGEN"] = "2"; // um arquivo antigo: 1 = 2x
        if (cur["VICTORY_MENU_FG_TYPE"] == "fsr4") cur["VICTORY_MENU_FG_TYPE"] = ""; // o FSR 4 experimental do F1 (só para AMD): conta como o automático aqui
        // o por hardware vale mais (com os dois ligados, ele desliga o construtor por software)
        cur[RtVar] = saved.GetValueOrDefault("VICTORY_HW_RT") == "1" ? "hardware" : saved.GetValueOrDefault("VICTORY_BVH_BUILDER") == "1" ? "software" : "";
        cur[FacesVar] = !saved.TryGetValue("VICTORY_LEAVE_OUT", out var leave) ? ""
            : leave.Length == 0 ? "both" : leave.Contains(FaceHash, StringComparison.OrdinalIgnoreCase) ? "" : "faces";
        return cur;
    }

    public static void Save(IReadOnlyDictionary<string, string> changed, Settings s)
    {
        var c = changed.ToDictionary(p => p.Key, p => p.Value);
        var own = false;
        foreach (var k in c.Keys.Where(LauncherOnly).ToList())
        {
            if (c[k].Length == 0) s.TuringOptions.Remove(k); else s.TuringOptions[k] = c[k];
            c.Remove(k);
            own = true;
        }
        if (own) s.Save();
        foreach (var (k, v) in Defaults) if (c.TryGetValue(k, out var x) && x == "") c[k] = v;
        if (c.TryGetValue("VICTORY_MENU_CONSOLE", out var console) && console == "") c["VICTORY_MENU_CONSOLE"] = "series-x";
        if (c.Remove(RtVar, out var rt))
        {
            // as duas linhas do F1 (vazio: desligado)
            c["VICTORY_BVH_BUILDER"] = rt == "software" ? "1" : "";
            c["VICTORY_HW_RT"] = rt == "hardware" ? "1" : "";
        }
        if (c.Remove(FacesVar, out var faces))
            // vazio no arquivo = os dois rodam (o "RUN" do F1)
            c["VICTORY_LEAVE_OUT"] = faces switch { "faces" => HeatHash, "both" => "", _ => $"{FaceHash},{HeatHash}" };
        if (c.TryGetValue("VICTORY_MENU_DLSS", out var dlss))
            // no Series S quem manda no DLSS é o tamanho da imagem (VICTORY_MENU_S_RES): o F1 dele troca os dois juntos
            // (o DLAA não existe no Series S: vira o 720 da Qualidade, como no play.rs)
            c["VICTORY_MENU_S_RES"] = dlss switch { "balanced" => "626", "performance" => "540", "ultraperformance" => "360", _ => "720" };
        if (c.Count == 0) return;
        Directory.CreateDirectory(Home);
        File_.Save(c);
    }

    public static void Reset(Settings s)
    {
        File_.Reset();
        s.TuringOptions.Clear();
        s.Save();
    }

    /// <summary>O MFG Unlocker (o mod de outra pessoa que o F1 dele liga) faz a geração de quadros do DLSS nas RTX 20 e 30.</summary>
    public static bool MfgUnlocker() => File_.Read().LastOrDefault(p => p.Key == "VICTORY_MFG_UNLOCKER").Value == "1";

    /// <summary>Onde o launcher põe o Streamline da NVIDIA: o mesmo lugar onde o "victory.exe get-dlss" dele põe.</summary>
    public static string StreamlineDir => Path.Combine(Home, "nvidia-sdk", "Streamline", "bin", "x64");

    // ---- os ajustes de 6 GB (o play-nvidia.ps1 deles, de 02/12/2026)

    /// <summary>Os ajustes de 6 GB ligados nesta partida (Automático: pelo PC).</summary>
    public static bool LowSpecOn(Settings s) => s.TuringOptions.GetValueOrDefault(LowSpecVar, "") switch { "on" => true, "off" => false, _ => LowSpecPc };

    /// <summary>
    /// O que o script deles liga além do play: num PC de até 16 GB de RAM, as cópias da memória do jogo num grão de 1 MB e
    /// menos montadores de pipelines; com os ajustes de 6 GB, a tabela "What's tuned" do README (janelas de 64 KB, limite
    /// de 1500 MB das texturas, a memória lida no lugar, o "renderer port 1" desligado, que na RTX 2060 foi de 133 para 77
    /// ms de placa por quadro, e o resto medido lá).
    /// </summary>
    public static List<(string Key, string Value)> TunedSet(Settings s)
    {
        var set = new List<(string, string)>();
        if (RamGb is > 0 and <= 16.5) set.AddRange([("VICTORY_WINDOW_KB", "1024"), ("VICTORY_WINDOW_TAILS", "1"), ("VICTORY_PIPELINE_WORKERS", "4")]);
        if (LowSpecOn(s))
        {
            set.RemoveAll(p => p.Item1 == "VICTORY_WINDOW_KB");
            set.AddRange([
                ("VICTORY_TEXTURE_BUDGET_MB", "1500"), ("VICTORY_WINDOW_KB", "64"), ("VICTORY_INPLACE", "3"), ("VICTORY_INPLACE_VIEW", "2"),
                ("VICTORY_PORT_CONSTANTS", "0"), ("VICTORY_WRITTEN_RANGE", "1"), ("VICTORY_CARD_BUFFERS_MB", "1400"),
                ("VICTORY_QUEUE_BATCH_MAX", "1024"), ("VICTORY_RESIDENT_LATER", "1"), ("VICTORY_PROCESS_MEMORY", "0"),
            ]);
        }
        // o que o F1 dele gravou vale mais (como no script); o "play" põe o --set por cima do arquivo, então fica de fora
        var saved = File_.Read().Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return set.Where(p => !saved.Contains(p.Item1)).ToList();
    }

    /// <summary>Os valores do Baixo e do Médio do script deles (o game_settings.rs do launcher do Leila).</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> GamePresets = new()
    {
        ["low"] = new() { ["lodScale"] = "0.500000", ["grassLod"] = "0.200000", ["smallCullThreshold"] = "2.000000", ["decorationResolutionShift"] = "2", ["ssroSampleCount"] = "1", ["shadowParticleShadows"] = "false", ["waterReflectionResX"] = "256", ["waterReflectionSSR"] = "false", ["manualMipBias"] = "0.000000", ["motionBlur"] = "false" },
        ["medium"] = new() { ["lodScale"] = "0.700000", ["grassLod"] = "0.450000", ["smallCullThreshold"] = "1.500000", ["decorationResolutionShift"] = "1", ["ssroSampleCount"] = "2", ["shadowParticleShadows"] = "false", ["waterReflectionResX"] = "512", ["waterReflectionSSR"] = "false", ["manualMipBias"] = "-0.500000", ["motionBlur"] = "false" },
    };

    /// <summary>
    /// Antes do JOGAR: os gráficos do próprio jogo no settings.xml dos saves (o jogo grava os dele de volta, então é a cada
    /// abertura, como no script). O primeiro original fica como settings.xml.original. Devolve quantos arquivos mudou.
    /// </summary>
    public static int ApplyGameSettings(Settings s)
    {
        var want = s.TuringOptions.GetValueOrDefault(GameGfxVar, "");
        if (want == "") want = LowSpecOn(s) ? "low" : "keep";
        if (!GamePresets.TryGetValue(want, out var values) || !Directory.Exists(DataDir)) return 0;
        var n = 0;
        foreach (var dir in Directory.EnumerateDirectories(DataDir))
        {
            var file = Path.Combine(dir, "storage", "settings", "settings.xml");
            try
            {
                if (!File.Exists(file)) continue;
                if (!File.Exists(file + ".original")) File.Copy(file, file + ".original");
                var xml = File.ReadAllText(file);
                var orig = xml;
                foreach (var (k, v) in values)
                    xml = Regex.Replace(xml, "(<" + Regex.Escape(k) + " value=\")[^\"]*(\")", m => m.Groups[1].Value + v + m.Groups[2].Value);
                if (xml == orig) continue;
                File.WriteAllText(file, xml);
                n++;
            }
            catch { /* o jogo aberto ou sem acesso: fica como está */ }
        }
        return n;
    }

    // ---- abrir

    /// <summary>As variáveis de sempre: nada de VICTORY_* de fora, e as pastas só dele (o "play" mantém estas).</summary>
    private static ProcessStartInfo With(ProcessStartInfo psi, string exe, string game)
    {
        PortEnv.Clean(psi, Key); // nem a VICTORY_HOME do Victory NVIDIA
        Directory.CreateDirectory(Home);
        psi.Environment["VICTORY_HOME"] = Home;
        psi.Environment["VICTORY_GAME_DIR"] = game.TrimEnd('\\', '/');
        if (Streamline.InstalledIn(StreamlineDir)) psi.Environment["VICTORY_STREAMLINE_DIR"] = StreamlineDir;
        var ffx = Path.Combine(Path.GetDirectoryName(exe)!, "fidelityfx");
        if (Directory.Exists(ffx)) psi.Environment["VICTORY_FIDELITYFX_DIR"] = ffx;
        return psi;
    }

    /// <summary>JOGAR: "play &lt;jogo&gt;\game_scarlett_master.exe", com os ajustes do PC pelo --set (as escolhas vêm do victory-settings.txt).</summary>
    public static ProcessStartInfo PlayInfo(string exe, string game, Settings s)
    {
        SeedDefaults();
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        // o --set fica guardado no reinício do F1 (SAVE AND RESTART repete as opções da linha de comando)
        foreach (var (k, v) in TunedSet(s))
        {
            psi.ArgumentList.Add("--set");
            psi.ArgumentList.Add($"{k}={v}");
        }
        return With(psi, exe, game);
    }

    /// <summary>PRÉ-COMPILAR: "preload &lt;jogo&gt;" (o mesmo do "PRELOAD SHADERS" do F1 dele; parado, continua de onde estava).</summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game)
    {
        SeedDefaults(); // o preload lê o mesmo arquivo do F1 que o JOGAR (a imagem escolhida muda os shaders)
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
        var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
        psi.ArgumentList.Add("preload");
        psi.ArgumentList.Add(game.TrimEnd('\\', '/'));
        psi.ArgumentList.Add("--jobs");
        psi.ArgumentList.Add(jobs);
        return [With(psi, exe, game)];
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(Settings s)
    {
        var d = Current(s).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
        d[LowSpecVar] = LowSpecOn(s) ? "on" : "off"; // o que valeu de fato (o Automático resolvido pelo PC)
        return d;
    }
}
