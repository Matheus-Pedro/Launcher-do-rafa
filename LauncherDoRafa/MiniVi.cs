using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// MiniVI (github.com/Androtim/MiniVI): fork do VIctory NVIDIA (o de trustno1-coder, sobre o foxhound e o cool_fox) feito
/// para placas de 8 GB e PCs de 16 a 32 GB de RAM: controla de perto a memória de vídeo (limites que crescem com a placa,
/// texturas carregadas nível a nível e devolvidas quando sobra pouca memória). Código aberto (GPL-3.0-or-later). Serve para
/// NVIDIA e AMD: nas RTX, DLSS e geração de quadros de 2x a 6x (FSR 3 nas RTX 20 e 30); na AMD, o upscaler do próprio jogo.
/// Pede mesh shaders (Direct3D 12 nível 12_2) e AVX2.
///
/// Eles publicam o MiniVI.exe pronto em cada tag (umas 10 por dia): o workflow build-minivi.yml compila o MiniVI.exe do
/// código publicado (a tag mais nova deles, como o README ensina: cargo build --release --locked --bin MiniVI) e publica
/// aqui como "minivi-&lt;tag deles&gt;", com o D3D12Core.dll do Agility SDK 1.614.1 (pasta D3D12, para o Windows 10) e as
/// DLLs do FSR 3 da AMD (pasta fidelityfx), os mesmos arquivos e hashes que os scripts deles baixam. Fica em
/// &lt;pasta do jogo&gt;\minivi.
///
/// O launcher abre o MiniVI.exe direto, como o "MiniVI.exe play" que o README deles ensina:
///   play "&lt;jogo&gt;\game_scarlett_master.exe"     (JOGAR)
///   preload "&lt;jogo&gt;" --jobs N                 (PRÉ-COMPILAR: o mesmo do "PRELOAD SHADERS" do F1 dele)
/// O "play" apaga as VICTORY_* do ambiente (menos as de pasta e poucas outras) e lê as escolhas do victory-settings.txt,
/// o arquivo do menu F1 dele, que vale mais que a linha de comando. O CONFIGURAR do launcher edita esse mesmo arquivo:
/// os dois ficam sempre iguais (como no SandBar). O "play" também olha a memória da placa e liga sozinho os limites das
/// placas de 8 GB (até 9 GB): os presets do launcher só escolhem console, resolução e DLSS, como o launcher deles.
///
/// Saves, cache, logs e o Streamline ficam em %LOCALAPPDATA%\victory-minivi (VICTORY_HOME): o padrão dele,
/// %LOCALAPPDATA%\victory, é o mesmo do Victory NVIDIA (o próprio README pede uma VICTORY_HOME por fork).
/// </summary>
public static class MiniVi
{
    public const string Key = "minivi";
    public const string Folder = "minivi";
    public const string ExeName = "MiniVI.exe";

    /// <summary>A pasta dele: %LOCALAPPDATA%\victory-minivi (VICTORY_HOME).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory-minivi");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    /// <summary>O log de cada partida (minivi-play-&lt;hora&gt;-&lt;pid&gt;.log; ele guarda os dez mais novos).</summary>
    public static string LogDir => Path.Combine(Home, "logs");
    public const string LogPattern = "minivi-play-*.log";

    /// <summary>O MiniVI.exe instalado (o que o launcher guardou ao instalar, ou procurado na pasta).</summary>
    public static string? Exe(string game, string? installedExe)
    {
        if (installedExe is { Length: > 0 } && File.Exists(Path.Combine(game, installedExe))) return Path.Combine(game, installedExe);
        var root = Path.Combine(game, Folder);
        try
        {
            if (!Directory.Exists(root)) return null;
            return Directory.EnumerateFiles(root, ExeName, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, MatchCasing = MatchCasing.CaseInsensitive })
                .OrderBy(f => f.Length).FirstOrDefault();
        }
        catch { return null; }
    }

    // ---- as opções do CONFIGURAR (as linhas do F1 dele, no victory-settings.txt)

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    /// <summary>
    /// O ray tracing é uma linha só aqui; no arquivo são as duas do F1 dele: VICTORY_BVH_BUILDER (por software) e
    /// VICTORY_HW_RT (por hardware, DXR 1.1). Este nome não vai para o arquivo.
    /// </summary>
    public const string RtVar = "VICTORY_MENU_RT";

    public static readonly VictoryOption[] Options =
    [
        new("VICTORY_MENU_DLSS", "DLSS", "O upscaler da NVIDIA no lugar do do jogo, só nas placas RTX (o launcher baixa os arquivos da NVIDIA quando precisa). Numa AMD ele fica desligado sozinho e vale o do jogo. DLAA é a melhor imagem; Desempenho, o mais leve.",
            [("", "Qualidade (padrão)"), ("balanced", "Equilibrado"), ("performance", "Desempenho"), ("dlaa", "DLAA"), ("off", "Desligado (o do jogo)")], Section: "IMAGEM"),
        new("VICTORY_MENU_CONSOLE", "Perfil do console", "O Series X tem mais detalhe; numa placa de 8 GB o MiniVI liga sozinho os limites de memória. O Series S desenha menor: o mais firme nas placas de 8 GB.",
            [("", "Series X (padrão)"), ("series-s", "Series S (mais leve)")]),
        new("VICTORY_MENU_RES", "Resolução", "Só no Series X: o tamanho que o jogo desenha. 1080p → 1440p desenha em 1080p e mostra em 1440p (mais leve). 4K pesa bem mais e usa muito mais memória de vídeo.",
            [("", "1440p (padrão)"), ("1080to1440", "1080p → 1440p"), ("4k", "4K")], OnlyWhenVar: "VICTORY_MENU_CONSOLE", OnlyWhenValue: ""),
        new(RtVar, "Ray tracing", "A luz, as sombras e os reflexos do próprio jogo. Pesa muito na placa; desligado, uma luz estimada faz o papel dele. O próprio F1 dele chama o por software de lento e com defeitos; o por hardware ainda está em teste.",
            [("", "Desligado (padrão)"), ("software", "Por software (pesado)"), ("hardware", "Por hardware (em teste)")]),
        new("VICTORY_MENU_FRAMEGEN", "Geração de quadros", "Quadros gerados entre os do jogo: mostra mais quadros, o jogo responde no ritmo de antes. Precisa do DLSS ligado (só nas RTX). Nas RTX 20 e 30 usa o FSR 3 da AMD (2x); 3x a 6x, só nas RTX 50.",
            [("", "Desligada (padrão)"), ("2", "2x"), ("3", "3x (RTX 50)"), ("4", "4x (RTX 50)"), ("5", "5x (RTX 50)"), ("6", "6x (RTX 50)")], Section: "DESEMPENHO"),
        new("VICTORY_MENU_FG_TYPE", "Geração de quadros feita pelo", "Automático usa a do DLSS nas RTX 40 e mais novas e a do FSR 3 da AMD nas outras (no máximo 2x; precisa do DLSS ligado).",
            [("", "Automático (padrão)"), ("dlss", "DLSS"), ("fsr", "FSR 3 da AMD")]),
        new("VICTORY_MENU_FPS", "Limite de FPS", "30 é o ritmo do jogo. Um limite que o PC sempre alcança deixa o ritmo mais estável. Sem limite é o padrão do MiniVI.",
            [("", "Sem limite (padrão)"), ("120", "120"), ("60", "60"), ("30", "30 (o do jogo)")]),
        new("VICTORY_FULLSCREEN", "Tela cheia sem borda", "Uma janela sem borda do tamanho da tela no lugar da janela comum.", OffOn, Section: "TELA"),
        new("VICTORY_MNK", "Mouse e teclado", "Joga no mouse e teclado, com as teclas na tela. As teclas ficam no bindings.ini dele. Ligado, o controle não é lido.",
            OffOn, Section: "CONTROLES"),
    ];

    public static string SettingsFilePath => Path.Combine(Home, "victory-settings.txt");
    private static readonly SettingsFile File_ = new(() => SettingsFilePath, "VICTORY_");

    /// <summary>Os padrões dele por extenso (o arquivo vale mais que a linha de comando): na tela contam como o padrão (vazio).</summary>
    private static readonly Dictionary<string, string> Defaults = new()
    {
        ["VICTORY_MENU_DLSS"] = "quality", ["VICTORY_MENU_CONSOLE"] = "series-x", ["VICTORY_MENU_RES"] = "1440",
        ["VICTORY_MENU_FRAMEGEN"] = "0", ["VICTORY_MENU_FG_TYPE"] = "auto", ["VICTORY_MENU_FPS"] = "1000",
    };

    public static Dictionary<string, string> Current()
    {
        var saved = File_.Read().ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        var cur = Options.ToDictionary(o => o.Var, o => saved.GetValueOrDefault(o.Var, ""));
        foreach (var (k, v) in Defaults) if (cur[k] == v) cur[k] = "";
        if (cur["VICTORY_MENU_FRAMEGEN"] == "1") cur["VICTORY_MENU_FRAMEGEN"] = "2"; // um arquivo antigo: 1 = 2x
        // o por hardware vale mais (com os dois ligados, ele desliga o construtor por software)
        cur[RtVar] = saved.GetValueOrDefault("VICTORY_HW_RT") == "1" ? "hardware" : saved.GetValueOrDefault("VICTORY_BVH_BUILDER") == "1" ? "software" : "";
        return cur;
    }

    public static void Save(IReadOnlyDictionary<string, string> changed)
    {
        var c = changed.ToDictionary(p => p.Key, p => p.Value);
        foreach (var (k, v) in Defaults) if (c.TryGetValue(k, out var x) && x == "") c[k] = v;
        if (c.Remove(RtVar, out var rt))
        {
            // as duas linhas do F1 (vazio: desligado)
            c["VICTORY_BVH_BUILDER"] = rt == "software" ? "1" : "";
            c["VICTORY_HW_RT"] = rt == "hardware" ? "1" : "";
        }
        if (c.TryGetValue("VICTORY_MENU_DLSS", out var dlss))
            // no Series S quem manda no DLSS é o tamanho da imagem (VICTORY_MENU_S_RES): o F1 dele troca os dois juntos
            c["VICTORY_MENU_S_RES"] = dlss switch { "dlaa" => "1080", "balanced" => "626", "performance" => "540", _ => "720" };
        Directory.CreateDirectory(Home);
        File_.Save(c);
    }

    public static void Reset() => File_.Reset();

    /// <summary>O MFG Unlocker (o mod de outra pessoa que o F1 dele liga) faz a geração de quadros do DLSS nas RTX 20 e 30.</summary>
    public static bool MfgUnlocker() => File_.Read().LastOrDefault(p => p.Key == "VICTORY_MFG_UNLOCKER").Value == "1";

    /// <summary>Onde o launcher põe o Streamline da NVIDIA: o mesmo lugar onde o "MiniVI.exe get-dlss" dele põe.</summary>
    public static string StreamlineDir => Path.Combine(Home, "nvidia-sdk", "Streamline", "bin", "x64");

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

    /// <summary>JOGAR: "play &lt;jogo&gt;\game_scarlett_master.exe" (as escolhas vêm do victory-settings.txt).</summary>
    public static ProcessStartInfo PlayInfo(string exe, string game)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        return With(psi, exe, game);
    }

    /// <summary>
    /// As opções do "play" que mudam a tradução dos shaders (a chave do cache: o TRANSLATOR_ENV_KEYS do shader_cache.rs
    /// e a profundidade antecipada), como o SETTINGS do play.rs deles (v2026.12.04.10). O "PRELOAD SHADERS" do F1 roda o
    /// preload de dentro do play, com elas no ambiente; sem elas, o cache pré-compilado não serviria para o JOGAR.
    /// </summary>
    private static readonly (string, string)[] TranslatorSettings =
    [
        ("VICTORY_NAN_SCRUB", "1"), ("VICTORY_BVH_MISS", "1"), ("VICTORY_EARLY_DEPTH", "1"),
        ("VICTORY_EXACT64", "71883e40620a567a+7168dd781ca7efb9"), ("VICTORY_LEAVE_OUT", "02384a60fda6f2d0,731a39171b568298"),
    ];

    /// <summary>PRÉ-COMPILAR: "preload &lt;jogo&gt;" (o mesmo do "PRELOAD SHADERS" do F1 dele; parado, continua de onde estava).</summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game)
    {
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
        var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
        psi.ArgumentList.Add("preload");
        psi.ArgumentList.Add(game.TrimEnd('\\', '/'));
        psi.ArgumentList.Add("--jobs");
        psi.ArgumentList.Add(jobs);
        With(psi, exe, game);
        foreach (var (k, v) in TranslatorSettings) psi.Environment[k] = v;
        // e o que o F1 gravou por cima (ray tracing, profundidade antecipada...), como o play faz: vazio tira
        foreach (var (k, v) in File_.Read().Where(p => !p.Key.StartsWith("VICTORY_MENU_", StringComparison.Ordinal) && p.Key != "VICTORY_MFG_UNLOCKER"))
            if (v.Length == 0) psi.Environment.Remove(k);
            else psi.Environment[k] = v;
        return [psi];
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings() =>
        Current().ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}
