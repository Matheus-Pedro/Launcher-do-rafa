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

    private static readonly (string, string)[] OnRecommended = [("", "Ligado (recomendado)"), ("0", "Desligado")];

    /// <summary>As mesmas abas da janela dele (GRAPHICS e PERFORMANCE, e o pular abertura de GAME &amp; TOOLS).</summary>
    public static readonly VictoryOption[] Options =
    [
        new("REV_FSR", "FSR da AMD", "O upscaler da AMD no lugar do do jogo, até 4K. Qualidade parte de 1440p, Desempenho de 1080p. Os perfis mais baixos aliviam a placa, não o processador. No perfil Series S fica desligado.",
            [("", "Desligado (o do jogo)"), ("quality", "Qualidade"), ("balanced", "Equilibrado"), ("performance", "Desempenho")], Section: "IMAGEM"),
        new("REV_FSR_VERSION", "Versão do FSR", "FSR 4 nas placas que têm (RX 9000); nas outras, o FSR 3.1. Dá para trocar no jogo (F1).",
            [("", "FSR 4 (padrão)"), ("3", "FSR 3.1")]),
        new("REV_FRAMEGEN", "Geração de quadros", "Um quadro feito entre cada dois do jogo. Precisa do FSR ligado. Dá para trocar no jogo (F1).", OffOn),
        new("REV_FRAMEGEN_3", "Geração de quadros feita pelo", "A do FSR 4 deixa menos rastro; a do FSR 3.1 é para placas sem o FSR 4.",
            [("", "FSR 4 (padrão)"), ("1", "FSR 3.1")]),
        new("REV_CAP", "Limite de FPS", "O ritmo do jogo. 30 é o original e o mais firme (o padrão dele). Dá para trocar no jogo (F1).",
            [("", "30 (padrão)"), ("25.000", "40"), ("16.667", "60"), ("0.000", "Sem limite")]),
        new("REV_SERIES_S", "Perfil do console", "O console que o jogo acha que é: ele escolhe a resolução e a memória por isso. Series X (o padrão) tem mais detalhe; Series S é mais leve.",
            [("", "Series X (padrão)"), ("1", "Series S (mais leve)")]),
        new("REV_BORDERLESS", "Tela cheia sem borda", "A imagem na tela inteira, sem a moldura da janela.", OffOn),
        new("REV_RT", "Ray tracing do jogo", "A luz indireta do próprio jogo, com ray tracing: interiores mais bem iluminados, uns um terço mais lento.", OffOn),
        new("REV_SKIP_INTRO", "Pular a abertura", "Pula só o vídeo de abertura em 4K (as cenas do jogo, as TVs, as ligações e os fundos do menu continuam).", OffOn),
        new("REV_FAST", "Renderizador rápido", "As opções do renderizador medidas para ganhar tempo. Recomendado.", OnRecommended, Section: "DESEMPENHO"),
        new("REV_STREAM", "Limites de streaming maiores", "Os limites de streaming do jogo acima dos do console. Recomendado.", OnRecommended),
        new("REV_SOFT", "Tabela de páginas por software", "O streaming por uma tabela de páginas dele: sem travadas dirigindo. Recomendado.", OnRecommended),
        new("REV_GPU_OPT", "Otimizações extras da placa", "Preparo na hora de enviar, junta mais barreiras, buffers de 256 KB na memória da placa e shaders mais rápidos. Experimental: pede PRÉ-COMPILAR de novo.", OffOn),
        new("REV_INPLACE", "Memória no lugar", "Mostra a memória do jogo direto para a placa em vez de copiar. Reserva até 4 GB de RAM logo na abertura. Não precisa pré-compilar de novo.",
            [("", "Desligada (padrão)"), ("1", "Janelas"), ("2", "Janelas e buffers")]),
        new("REV_THREADS", "Linhas de trabalho", "Quantas linhas traduzem os comandos para a placa e atualizam as cópias. Automático escolhe pelos núcleos do processador.",
            [("", "Automático"), ("low", "Poucas"), ("medium", "Médio"), ("high", "Muitas"), ("max", "Máximo")]),
        new("REV_SAFE", "Modo seguro", "Desliga os jeitos novos e mais rápidos (o SAFE SETTINGS da janela dele): a primeira coisa a tentar quando algo dá errado.", OffOn),
        new("REV_KBM", "Mouse e teclado", "Mouse e teclado do jeito do PC: F2 liga e desliga a câmera no mouse. Desligado, só o controle mexe no jogo.", OffOn, Section: "CONTROLE"),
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

    private static readonly (string, string)[] GpuOpt =
    [
        ("VICTORY_JOIN_BARRIERS_MORE", "1"), ("VICTORY_JOIN_CLAMP_BARRIERS", "1"), ("VICTORY_TARGET_BARRIERS", "1"),
        ("VICTORY_CARD_BUFFERS_MIN_KB", "256"), ("VICTORY_LEGACY_MUL", "data"), ("VICTORY_SUBMIT_PREP", "full"),
    ];

    /// <summary>As linhas de trabalho (thin, wide) de cada perfil pelo número de núcleos (o threads_for do launcher dele).</summary>
    public static (int Thin, int Wide) Threads(int logical, string profile = "")
    {
        var n = Math.Max(logical, 2);
        return profile switch
        {
            "low" => (Math.Clamp(n * 3 / 8, 2, 8), Math.Clamp(n / 5, 1, 4)),
            "medium" => (Math.Clamp(n / 2, 3, 12), Math.Clamp(n / 4, 2, 6)),
            "high" => (Math.Clamp(n * 3 / 4, 4, 16), Math.Clamp(n * 3 / 8, 2, 10)),
            "max" => (Math.Clamp(n, 4, 20), Math.Clamp(n / 2, 2, 12)),
            _ => (Math.Clamp(n * 3 / 4, 4, 16), Math.Clamp(n / 3, 2, 10)),
        };
    }

    /// <summary>
    /// As variáveis de uma partida (e do PRÉ-COMPILAR, que leva as mesmas: a chave do cache depende delas), na mesma
    /// ordem do Choices::settings do launcher dele. Rápido, streaming e páginas por software vêm ligados (o padrão dele).
    /// </summary>
    public static Dictionary<string, string> Env(IReadOnlyDictionary<string, string> o)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var forceSafe = V("REV_SAFE") == "1"; // o SAFE SETTINGS dele: desliga os quatro
        var fast = !forceSafe && V("REV_FAST") != "0";
        var stream = !forceSafe && V("REV_STREAM") != "0";
        var soft = !forceSafe && V("REV_SOFT") != "0";
        var gpuOpt = !forceSafe && V("REV_GPU_OPT") == "1";
        var safe = !fast && !stream && !soft && !gpuOpt;
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Put((string, string)[] set) { foreach (var (k, v) in set) env[k] = v; }
        Put(Base);
        Put(safe ? Safe : NotSafe);
        if (V("REV_RT") == "1") env["VICTORY_BVH_BUILDER"] = "1";
        if (V("REV_BORDERLESS") == "1") env["VICTORY_BORDERLESS"] = "1";
        if (V("REV_SKIP_INTRO") == "1") env["VICTORY_SKIP_BINK"] = "intro";
        if (fast) { Put(Fast); if (soft) Put(FastSoft); }
        if (stream) Put(Stream);
        if (soft) Put(Soft);
        if (gpuOpt) Put(GpuOpt);
        var seriesS = V("REV_SERIES_S") == "1";
        var fsr = V("REV_FSR") is "quality" or "balanced" or "performance" && !seriesS ? V("REV_FSR") : null;
        var framegen = fsr is not null && V("REV_FRAMEGEN") == "1";
        if (framegen) env["VICTORY_FSR_FRAMEGEN"] = "1";
        if (gpuOpt) env.Remove("VICTORY_CARD_BUFFERS_MIN_MB");
        if (fast)
        {
            var (thin, wide) = Threads(Environment.ProcessorCount, V("REV_THREADS"));
            env["VICTORY_THIN_THREADS"] = thin.ToString();
            env["VICTORY_WIDE_THREADS"] = wide.ToString();
        }
        if (V("REV_INPLACE") is "1" or "2") env["VICTORY_INPLACE"] = V("REV_INPLACE");
        env["VICTORY_FSR_4K"] = fsr ?? "0";
        env["VICTORY_FSR_VERSION"] = V("REV_FSR_VERSION") == "3" ? "3" : "4";
        if (!framegen) env["VICTORY_FSR_FRAMEGEN"] = "0";
        if (V("REV_FRAMEGEN_3") == "1") env["VICTORY_FRAMEGEN_VERSION"] = "3";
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
        // O "warm" desta versão do ReVIctory abre os arquivos de <cache>\pipelines sem criar a pasta: num PC que nunca
        // jogou, ela não existe e ele para com "os error 3" (o caminho não existe) depois de traduzir tudo. As versões
        // mais novas da família criam ("a first preload on a PC no run has written pipelines down on yet").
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
