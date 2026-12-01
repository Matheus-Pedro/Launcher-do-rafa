using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// ReVIctory (github.com/ReTerryDavis/ReVIctory): fork do VIctory feito para placas AMD RDNA 4 (RX 9070 XT), que mira
/// 30 fps firmes, com FSR 4 ou 3.1, geração de quadros e ray tracing. Código aberto (GPL-3.0). Não publica o programa
/// pronto: o workflow build-revictory.yml compila o victory.exe e publica aqui como "revictory-v&lt;data&gt;-&lt;commit&gt;",
/// com a pasta fidelityfx (as DLLs da AMD, MIT) ao lado. Fica em &lt;pasta do jogo&gt;\revictory (o victory.exe dele não
/// encosta no do Victory NVIDIA).
///
/// O victory.exe sem argumentos abre o launcher dele; com argumentos é a mesma engine do Victory:
///   run "&lt;jogo&gt;\game_scarlett_master.exe" --execute [--console series-s]   (JOGAR)
///   shaders / warm --used                                                   (PRÉ-COMPILAR)
/// As opções são variáveis VICTORY_*: o Launcher do Rafa monta as mesmas que o launcher dele monta para cada escolha
/// (apps/victory/src/launcher/choices.rs, igual ao scripts\play.ps1). Saves, cache e logs ficam em
/// %LOCALAPPDATA%\revictory, os mesmos do launcher dele.
/// </summary>
public static class ReVictory
{
    public const string Folder = "revictory";
    public const string ExeName = "victory.exe";

    /// <summary>A pasta dele: %LOCALAPPDATA%\revictory (a mesma do launcher dele).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "revictory");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    public static string LogDir => Path.Combine(Home, "logs");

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

    // ---- as opções do CONFIGURAR (guardadas no launcher; viram as variáveis VICTORY_* a cada JOGAR)

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static readonly VictoryOption[] Options =
    [
        new("REV_FSR", "FSR da AMD", "Troca o upscaler do jogo pelo FSR do PC, até 4K. Qualidade parte de 1440p, Desempenho de 1080p. No perfil Series S fica desligado.",
            [("", "Desligado (o do jogo)"), ("quality", "Qualidade"), ("balanced", "Equilibrado"), ("performance", "Desempenho")], Section: "IMAGEM"),
        new("REV_FSR_VERSION", "Versão do FSR", "FSR 4 nas placas que têm (RX 9000); nas outras, o FSR 3.1.",
            [("", "FSR 4 (padrão)"), ("3", "FSR 3.1")]),
        new("REV_FRAMEGEN", "Geração de quadros", "A geração de quadros da AMD, por cima do FSR (liga só com o FSR ligado). Mostra mais quadros; o jogo responde no ritmo de antes.", OffOn),
        new("REV_CAP", "Limite de FPS", "30 é o ritmo original do jogo e o mais firme (o padrão dele).",
            [("", "30 (padrão)"), ("25.000", "40"), ("16.667", "60"), ("0.000", "Sem limite")]),
        new("REV_SERIES_S", "Perfil do console", "Series X (o padrão) tem mais detalhe. Series S é mais leve.",
            [("", "Series X (padrão)"), ("1", "Series S (mais leve)")]),
        new("REV_BORDERLESS", "Tela cheia sem borda", "A imagem no tamanho dela, no meio da tela (faixas pretas numa tela mais larga).", OffOn),
        new("REV_SKIP_INTRO", "Pular a abertura", "Pula só o vídeo de abertura em 4K (as cenas do jogo continuam).", OffOn),
        new("REV_KBM", "Mouse e teclado", "Mouse e teclado do jeito do PC: F2 liga e desliga a câmera no mouse.", OffOn, Section: "CONTROLE"),
        new("REV_RT", "Ray tracing do jogo", "A luz do próprio jogo: funciona, mas custa uns metade dos quadros.", OffOn, Section: "OUTROS"),
        new("REV_SAFE", "Modo seguro", "Sem os jeitos novos e mais rápidos dele: a primeira coisa a tentar quando algo dá errado.", OffOn),
    ];

    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.ReVictoryOptions.GetValueOrDefault(o.Var, ""));

    // ---- as variáveis de cada escolha (as mesmas do choices.rs do launcher dele)

    private static readonly (string, string)[] Base =
    [
        ("VICTORY_TEXTURE_NO_WAIT", "1"), ("VICTORY_RELAY", "2"), ("VICTORY_WIDE_BACK", "1"), ("VICTORY_CARD_REHASH_RUNS", "1"),
        ("VICTORY_JOIN_COPIES", "1"), ("VICTORY_INDIRECT_WINDOW", "1"), ("VICTORY_RELAY_COPY", "1"), ("VICTORY_CARD_STEPS", "2"),
        ("VICTORY_INDIRECT_BATCH", "2"), ("VICTORY_MAP_THREADS", "1"), ("VICTORY_TITLE_PRIORITIES", "0"), ("VICTORY_CARD_AWAKE", "1"),
        ("VICTORY_SHOW_AFTER", "1"), ("VICTORY_AMBIENT", "0.8"), ("VICTORY_TABLE_TEMPLATES", "0"), ("VICTORY_FRAME_INTERVAL_MS", "33.333"),
    ];
    private static readonly (string, string)[] Safe = [("VICTORY_UNDER_WIDE", "0"), ("VICTORY_LAND_ECHO", "0")];
    private static readonly (string, string)[] NotSafe = [("VICTORY_THIN", "1"), ("VICTORY_JOIN_PARTS", "8"), ("VICTORY_UPLOAD_AHEAD", "1")];
    private static readonly (string, string)[] Fast =
    [
        ("VICTORY_PORT_GUARD", "1"), ("VICTORY_PORT_JOURNAL", "1"), ("VICTORY_PORT_DESCRIPTORS", "1"), ("VICTORY_PORT_CONSTANTS", "1"),
        ("VICTORY_CARD_BUFFERS_MIN_MB", "1"), ("VICTORY_UP_QUEUE", "1"), ("VICTORY_JOIN_BARRIERS", "1"), ("VICTORY_WIDE_SPIN", "200"),
        ("VICTORY_THIN_THREADS", "12"), ("VICTORY_PLACED_ORDER", "1"), ("VICTORY_GPU_ONLY", "1"), ("VICTORY_ASYNC_ALIAS", "1"),
        ("VICTORY_PIPELINE_WAIT_MS", "50"), ("VICTORY_PIPELINE_BOOK", "1"), ("VICTORY_DSTORAGE_PRIORITY", "below"), ("VICTORY_PICKED_WRITES", "2"),
        ("VICTORY_PRECISE_BARRIERS", "1"), ("VICTORY_TITLE_CBV_ALIGN", "256"), ("VICTORY_TITLE_RING_PAGES", "64"), ("VICTORY_TITLE_PUMP_RETIRE", "1"),
        ("VICTORY_TITLE_PUMP_POLL", "1"), ("VICTORY_TITLE_PUMP_WAIT_US", "1500"), ("VICTORY_TITLE_POLL_MID", "1"), ("VICTORY_SEND_STAGE", "1"),
        ("VICTORY_TITLE_SUBMIT_MERGE", "1"),
    ];
    private static readonly (string, string)[] FastSoft = [("VICTORY_INDIRECT_BATCH_WIDE", "1"), ("VICTORY_CLAMP_SCAN", "1"), ("VICTORY_JOIN_SEND", "1")];
    private static readonly (string, string)[] Stream = [("VICTORY_TITLE_STREAM_RING", "32"), ("VICTORY_TITLE_TEX_JOB_CAPS", "2")];
    private static readonly (string, string)[] Soft = [("VICTORY_SOFT_PAGES", "1"), ("VICTORY_SOFT_TITLE_MAPS", "2"), ("VICTORY_SOFT_WRITE_PAGES", "1")];

    /// <summary>As linhas de trabalho pelo número de núcleos (o "Auto" do launcher dele): (thin, wide).</summary>
    public static (int Thin, int Wide) Threads(int logical)
    {
        var n = Math.Max(logical, 2);
        return (Math.Clamp(n * 3 / 4, 4, 16), Math.Clamp(n / 3, 2, 10));
    }

    /// <summary>
    /// As variáveis de uma partida (e do PRÉ-COMPILAR, que leva as mesmas: a chave do cache depende delas), como o
    /// Choices::settings do launcher dele, com o rápido, o streaming e as páginas por software ligados (o padrão dele).
    /// </summary>
    public static Dictionary<string, string> Env(IReadOnlyDictionary<string, string> o)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var safe = V("REV_SAFE") == "1"; // o "Safe settings" dele: sem o rápido, o streaming e as páginas por software
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Put((string, string)[] set) { foreach (var (k, v) in set) env[k] = v; }
        Put(Base);
        Put(safe ? Safe : NotSafe);
        if (V("REV_RT") == "1") env["VICTORY_BVH_BUILDER"] = "1";
        if (V("REV_BORDERLESS") == "1") env["VICTORY_BORDERLESS"] = "1";
        if (V("REV_SKIP_INTRO") == "1") env["VICTORY_SKIP_BINK"] = "intro";
        if (!safe)
        {
            Put(Fast);
            Put(FastSoft);
            Put(Stream);
            Put(Soft);
            var (thin, wide) = Threads(Environment.ProcessorCount);
            env["VICTORY_THIN_THREADS"] = thin.ToString();
            env["VICTORY_WIDE_THREADS"] = wide.ToString();
        }
        var seriesS = V("REV_SERIES_S") == "1";
        var fsr = V("REV_FSR") is "quality" or "balanced" or "performance" && !seriesS ? V("REV_FSR") : null;
        var framegen = fsr is not null && V("REV_FRAMEGEN") == "1";
        env["VICTORY_FSR_4K"] = fsr ?? "0";
        env["VICTORY_FSR_VERSION"] = V("REV_FSR_VERSION") == "3" ? "3" : "4";
        env["VICTORY_FSR_FRAMEGEN"] = framegen ? "1" : "0";
        env["VICTORY_FRAME_INTERVAL_MS"] = V("REV_CAP") is "25.000" or "16.667" or "0.000" ? V("REV_CAP") : "33.333";
        if (V("REV_KBM") == "1") env["VICTORY_KBM_GTA"] = "1";
        return env;
    }

    /// <summary>As variáveis de sempre (pastas) e as das escolhas, num processo do victory.exe dele.</summary>
    private static ProcessStartInfo With(ProcessStartInfo psi, string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        PortEnv.Clean(psi, "revictory"); // nada de VICTORY_* de fora (nem a VICTORY_HOME do Victory NVIDIA)
        psi.Environment["VICTORY_GAME_DIR"] = game.TrimEnd('\\', '/');
        // as DLLs do FSR (a pasta fidelityfx que o workflow põe ao lado do victory.exe)
        var ffx = Path.Combine(Path.GetDirectoryName(exe)!, "fidelityfx");
        if (File.Exists(Path.Combine(ffx, "amd_fidelityfx_upscaler_dx12.dll"))) psi.Environment["VICTORY_FIDELITYFX_DIR"] = ffx;
        foreach (var (k, v) in Env(o)) psi.Environment[k] = v;
        return psi;
    }

    /// <summary>JOGAR: "run" com as escolhas, o log em %LOCALAPPDATA%\revictory\logs (como o launcher dele).</summary>
    public static ProcessStartInfo PlayInfo(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        psi.ArgumentList.Add("--execute");
        if (o.GetValueOrDefault("REV_SERIES_S") == "1") { psi.ArgumentList.Add("--console"); psi.ArgumentList.Add("series-s"); }
        With(psi, exe, game, o);
        Directory.CreateDirectory(LogDir);
        psi.Environment["VICTORY_LOG_FILE"] = Path.Combine(LogDir, $"play-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        return psi;
    }

    /// <summary>
    /// PRÉ-COMPILAR dentro do launcher: "shaders" (traduz os shaders do jogo) e "warm --used" (monta os pipelines das
    /// partidas anteriores), com as mesmas variáveis do JOGAR. Escrevem o progresso no formato do Victory.
    /// </summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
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
