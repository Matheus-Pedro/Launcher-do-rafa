using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Belobug (VIctory-Belobug-AMD): fork do VIctory feito numa AMD RX 7900 XTX, com patches no renderizador do jogo
/// ("portar, não emular"): uns 22 fps na rua no perfil Series S, pede 64 GB de RAM por enquanto. Código aberto
/// (GPL-3.0-or-later). O repositório saiu do GitHub (github.com/Belobug/VIctory-Belobug-AMD); a cópia congelada em
/// 27/11/2026 está em git.gtahub.st/github/Belobug--VIctory-Belobug-AMD. Ele nunca publicou um executável: o
/// build-belobug.yml compila o victory.exe da branch a-publier e publica aqui como "belobug-v&lt;data&gt;-&lt;commit&gt;", com o
/// upscaler do FidelityFX (pasta fidelityfx) e um backup do repositório inteiro. Fica em &lt;pasta do jogo&gt;\belobug.
///
/// O launcher abre o victory.exe direto, com os mesmos ajustes do scripts\play.ps1 deles:
///   run "&lt;jogo&gt;\game_scarlett_master.exe" --execute [--console series-s]   (JOGAR)
///   shaders / warm --used                                                   (PRÉ-COMPILAR)
/// Saves e cache ficam em %LOCALAPPDATA%\victory-belobug (o padrão do VIctory, %LOCALAPPDATA%\victory, é o mesmo do
/// Victory NVIDIA; o launcher aponta VICTORY_CACHE_DIR e VICTORY_DATA_DIR para a pasta própria dele).
/// </summary>
public static class Belobug
{
    public const string Key = "belobug";
    public const string Folder = "belobug";
    public const string ExeName = "victory.exe";

    /// <summary>A pasta dele: %LOCALAPPDATA%\victory-belobug (só deste port).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory-belobug");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    /// <summary>O crashes.log (em data\&lt;id do jogo&gt;); o log da partida vai para a saída, que o launcher grava.</summary>
    public static string LogDir => DataDir;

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

    // ---- as opções do CONFIGURAR (as chaves do scripts\play.ps1 deles e as variáveis do README)

    private static readonly (string, string)[] OffDefault = [("", "Desligado (padrão)"), ("1", "Ligado")];

    public static readonly VictoryOption[] Options =
    [
        new("BB_CONSOLE", "Perfil do console", "O Series S sai em 1080p e é uns 5 ms mais rápido por quadro, com a imagem mais suave. O Series X é o perfil do console mais forte: mais nítido e mais lento.",
            [("", "Series S (padrão)"), ("x", "Series X")], Section: "IMAGEM"),
        new("BB_FSR", "FSR 4K", "O FSR da AMD no PC, saindo em 3840x2160 (o -Fsr4K do Belobug): FSR 4.1.2 nas placas em que a AMD oferece, FSR 3.1 nas outras. Usa o perfil Series X.",
            [("", "Desligado (padrão)"), ("quality", "Qualidade (entra 2560x1440)"), ("balanced", "Equilibrado (entra 2258x1270)"), ("performance", "Desempenho (entra 1920x1080)")]),
        new("BB_RT", "Ray tracing", "A luz indireta com ray tracing do próprio jogo: interiores bem iluminados, mas cerca de um terço mais lento.", OffDefault),
        new("BB_PORTS", "Patches do renderizador", "Os 5 patches do Belobug que fazem o jogo funcionar como um jogo de PC (de 13 a 17 fps para uns 22 numa RX 7900 XTX). Ainda em teste: o próprio autor deixa desligado por padrão.",
            [("", "Desligados (padrão)"), ("1", "Ligados (mais fps, em teste)")], Section: "DESEMPENHO"),
        new("BB_FPS", "Acima de 30 fps", "Deixa o jogo passar de 30 fps (menus e vídeos chegam a 60; o relógio do jogo continua certo).", OffDefault),
        new("BB_SAFE", "Modo seguro", "Sem os jeitos mais novos e mais rápidos do Belobug (o -Safe dele). É a primeira coisa a tentar quando algo dá errado.", OffDefault),
        new("BB_KBM", "Teclado e mouse estilo GTA V", "As teclas do GTA V de PC no controle virtual: F2 ou ' prende o mouse para mirar, botão esquerdo e direito são os gatilhos, Shift corre, Espaço pula.", OffDefault, Section: "CONTROLES"),
    ];

    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.BelobugOptions.GetValueOrDefault(o.Var, ""));

    /// <summary>Os ajustes de sempre do scripts\play.ps1 deles.</summary>
    private static readonly (string, string)[] Base =
    [
        ("VICTORY_TEXTURE_NO_WAIT", "1"), ("VICTORY_RELAY", "2"), ("VICTORY_WIDE_BACK", "1"), ("VICTORY_CARD_REHASH_RUNS", "1"),
        ("VICTORY_JOIN_COPIES", "1"), ("VICTORY_INDIRECT_WINDOW", "1"), ("VICTORY_RELAY_COPY", "1"), ("VICTORY_CARD_STEPS", "2"),
        ("VICTORY_INDIRECT_BATCH", "2"), ("VICTORY_MAP_THREADS", "1"), ("VICTORY_TITLE_PRIORITIES", "0"), ("VICTORY_CARD_AWAKE", "1"),
        ("VICTORY_SHOW_AFTER", "1"), ("VICTORY_AMBIENT", "0.8"),
    ];

    /// <summary>Os 5 patches do renderizador (README: "Renderer patches", 1, 2, 5, 6 e 7).</summary>
    private static readonly string[] Ports = ["VICTORY_PORT_CONSTANTS", "VICTORY_PORT_DESCRIPTORS", "VICTORY_PORT_CBV", "VICTORY_PORT_GUARD", "VICTORY_PORT_JOURNAL"];

    /// <summary>As variáveis de uma partida e do PRÉ-COMPILAR (as mesmas, como no play.ps1 deles).</summary>
    public static Dictionary<string, string> Env(IReadOnlyDictionary<string, string> o, string exeDir)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in Base) env[k] = v;
        if (V("BB_SAFE") == "1")
        {
            env["VICTORY_UNDER_WIDE"] = "0";
            env["VICTORY_LAND_ECHO"] = "0";
        }
        else
        {
            env["VICTORY_THIN"] = "1";
            env["VICTORY_JOIN_PARTS"] = "8";
            env["VICTORY_UPLOAD_AHEAD"] = "1";
        }
        if (V("BB_RT") == "1") env["VICTORY_BVH_BUILDER"] = "1";
        if (V("BB_FSR") is "quality" or "balanced" or "performance")
        {
            env["VICTORY_FSR_4K"] = V("BB_FSR");
            env["VICTORY_FIDELITYFX_DIR"] = Path.Combine(exeDir, "fidelityfx");
        }
        if (V("BB_PORTS") == "1") foreach (var p in Ports) env[p] = "1";
        if (V("BB_FPS") == "1") env["VICTORY_FRAME_INTERVAL_MS"] = "16.667";
        if (V("BB_KBM") == "1") env["VICTORY_KBM_GTA"] = "1";
        return env;
    }

    /// <summary>O perfil do console: Series S, menos com o FSR 4K (o perfil 4K do Series X) ou o Series X escolhido.</summary>
    private static bool SeriesS(IReadOnlyDictionary<string, string> o) =>
        o.GetValueOrDefault("BB_CONSOLE", "") != "x" && o.GetValueOrDefault("BB_FSR", "") is not ("quality" or "balanced" or "performance");

    /// <summary>As variáveis de sempre (pastas) e as das escolhas, num processo do victory.exe dele.</summary>
    private static ProcessStartInfo With(ProcessStartInfo psi, string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        PortEnv.Clean(psi, Key); // nada de VICTORY_* de fora (nem a VICTORY_HOME do Victory NVIDIA)
        psi.Environment["VICTORY_GAME_DIR"] = game.TrimEnd('\\', '/');
        psi.Environment["VICTORY_CACHE_DIR"] = CacheDir;
        psi.Environment["VICTORY_DATA_DIR"] = DataDir;
        foreach (var (k, v) in Env(o, Path.GetDirectoryName(exe)!)) psi.Environment[k] = v;
        return psi;
    }

    /// <summary>JOGAR: "run --execute", no perfil escolhido.</summary>
    public static ProcessStartInfo PlayInfo(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add("--execute");
        if (SeriesS(o))
        {
            psi.ArgumentList.Add("--console");
            psi.ArgumentList.Add("series-s");
        }
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        // o log vai para a saída do processo: o launcher guarda em jogo-belobug.log
        return With(psi, exe, game, o);
    }

    /// <summary>PRÉ-COMPILAR: "shaders" e "warm --used", com as mesmas variáveis do JOGAR.</summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
        try { Directory.CreateDirectory(Path.Combine(CacheDir, "pipelines")); } catch { /* sem a pasta, o warm diz por quê */ }
        ProcessStartInfo Step(params string[] args)
        {
            var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
            foreach (var a in args) psi.ArgumentList.Add(a);
            return With(psi, exe, game, o);
        }
        return [Step("shaders", "--jobs", jobs), Step("warm", "--used", "--jobs", jobs)];
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(Settings s) =>
        Current(s).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}
