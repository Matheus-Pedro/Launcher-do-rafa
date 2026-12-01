using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// ScarlettPort (github.com/ZigZagBoi1/ScarlettPort): runtime próprio, com a engine baseada no Victory NVIDIA desde a
/// v0.6.0, para NVIDIA e AMD (shader model 6.6 e mesh shaders). Código aberto (GPL). Publica releases prontas: o zip
/// tem o ScarlettPort.exe (o launcher deles) e a pasta runtime com o ScarlettPort-Runtime.exe (a engine), e fica em
/// &lt;pasta do jogo&gt;\scarlettport.
///
/// O Launcher do Rafa abre a engine direto, como o launcher deles faz:
///   play "&lt;jogo&gt;\game_scarlett_master.exe" [--series-s] --res R --dlss D --fps N [--framegen N] --fg-type auto
///   [--set SCARLETT_MNK=1] (mouse e teclado), shaders / warm (o PRÉ-COMPILAR).
/// Os dados (saves, cache, logs, o bindings.ini no mesmo formato do Victory) ficam em %LOCALAPPDATA%\scarlett.
/// </summary>
public static class Scarlett
{
    public const string Folder = "scarlettport";
    public const string RuntimeExe = "ScarlettPort-Runtime.exe";

    /// <summary>A pasta da engine: %LOCALAPPDATA%\scarlett (ou SCARLETT_HOME, se a pessoa pôs no Windows).</summary>
    public static string Home =>
        Environment.GetEnvironmentVariable("SCARLETT_HOME") is { Length: > 0 } h ? h
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "scarlett");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    public static string LogDir => Path.Combine(Home, "logs");

    /// <summary>A engine instalada (o .exe que o launcher guardou ao instalar, ou procurada na pasta).</summary>
    public static string? Exe(string game, string? installedExe)
    {
        if (installedExe is { Length: > 0 } && File.Exists(Path.Combine(game, installedExe))) return Path.Combine(game, installedExe);
        var root = Path.Combine(game, Folder);
        try
        {
            if (!Directory.Exists(root)) return null;
            return Directory.EnumerateFiles(root, RuntimeExe, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .OrderBy(f => f.Length).FirstOrDefault();
        }
        catch { return null; }
    }

    /// <summary>Onde a engine procura o Streamline da NVIDIA sozinha: nvidia-sdk\Streamline\bin\x64 ao lado dela.</summary>
    public static string StreamlineDir(string runtimeDir) => Path.Combine(runtimeDir, "nvidia-sdk", "Streamline", "bin", "x64");

    // ---- as opções do CONFIGURAR (guardadas no launcher; viram os parâmetros do "play" a cada JOGAR)

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static readonly VictoryOption[] Options =
    [
        new("SCARLETT_CONSOLE", "Perfil do console", "Series S (o padrão dele) é mais leve e mais firme. Series X tem mais detalhe e é bem mais pesado.",
            [("", "Series S (padrão)"), ("X", "Series X (mais pesado)")], Section: "IMAGEM"),
        new("SCARLETT_RES", "Resolução", "O tamanho da imagem. 1080 a 1440: o próprio jogo escolhe pela cena.",
            [("", "1440p (padrão)"), ("1080to1440", "1080p a 1440p"), ("4k", "4K")]),
        new("SCARLETT_DLSS", "DLSS", "Placas NVIDIA RTX, com o Streamline da NVIDIA (o launcher oferece baixar). Desligado: o upscaler do próprio jogo. Equilibrado e Desempenho ainda deixam cabelo e plantas pontilhados.",
            [("", "Desligado (o do jogo)"), ("quality", "Qualidade"), ("balanced", "Equilibrado"), ("performance", "Desempenho"), ("dlaa", "DLAA (cena inteira)")]),
        new("SCARLETT_FRAMEGEN", "Geração de quadros", "DLSS Frame Generation: RTX 40 ou mais nova, com o Streamline. Mostra mais quadros; o jogo responde no ritmo de antes. Liga o DLSS Qualidade se estiver desligado.",
            [("", "Desligada"), ("2", "2x"), ("3", "3x (RTX 50)"), ("4", "4x (RTX 50)")]),
        new("SCARLETT_FPS", "Limite de FPS", "Sem limite é o padrão dele. 30 é o ritmo original do jogo e o mais firme.",
            [("", "Sem limite (padrão)"), ("30", "30"), ("60", "60"), ("120", "120")]),
        new("SCARLETT_MNK", "Mouse e teclado", "Automático: liga quando não tem controle conectado na hora de jogar (e mostra as teclas nos avisos do jogo).",
            [("", "Automático"), ("1", "Sempre ligado"), ("0", "Desligado")], Section: "CONTROLE"),
        new("SCARLETT_RT", "Ray tracing do jogo", "A luz do próprio jogo: mais bonita e bem mais lenta.", OffOn, Section: "OUTROS"),
        new("SCARLETT_OVERLAY", "Painel de FPS ao abrir", "Mostra o painel com o FPS e os números desde o começo.", OffOn),
    ];

    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.ScarlettOptions.GetValueOrDefault(o.Var, ""));

    /// <summary>Os parâmetros do "play" para as escolhas (como o engine.rs do launcher deles monta).</summary>
    public static List<string> PlayArgs(string game, IReadOnlyDictionary<string, string> o, int pads)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var seriesS = V("SCARLETT_CONSOLE") != "X";
        var fg = V("SCARLETT_FRAMEGEN") is "2" or "3" or "4" ? V("SCARLETT_FRAMEGEN") : null;
        var dlss = V("SCARLETT_DLSS") is { Length: > 0 } d ? d : "off";
        if (dlss == "dlaa" && seriesS) dlss = "quality"; // no Series S o DLAA vira Qualidade (dlss_mode_for)
        if (fg is not null && dlss is "off" or "dlaa") dlss = "quality"; // a geração de quadros roda sobre o DLSS
        var a = new List<string> { "play", Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe") };
        if (seriesS) a.Add("--series-s");
        a.AddRange(["--res", V("SCARLETT_RES") is { Length: > 0 } r ? r : "1440"]);
        a.AddRange(["--dlss", dlss]);
        a.AddRange(["--fps", V("SCARLETT_FPS") is { Length: > 0 } f ? f : "1000"]);
        if (fg is not null) a.AddRange(["--framegen", fg]);
        a.AddRange(["--fg-type", "auto"]);
        var mnk = V("SCARLETT_MNK") switch { "1" => true, "0" => false, _ => pads == 0 };
        if (mnk) a.AddRange(["--set", "SCARLETT_MNK=1"]);
        if (V("SCARLETT_RT") == "1") a.AddRange(["--set", "SCARLETT_BVH_BUILDER=1"]);
        if (V("SCARLETT_OVERLAY") == "1") a.AddRange(["--set", "SCARLETT_PANEL=1"]);
        return a;
    }

    /// <summary>JOGAR: a engine com as opções (sem janela de console; o jogo abre a dele).</summary>
    public static ProcessStartInfo PlayInfo(string exe, string game, IReadOnlyDictionary<string, string> options, int pads)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in PlayArgs(game, options, pads)) psi.ArgumentList.Add(a);
        PortEnv.Clean(psi, "scarlett");
        return psi;
    }

    /// <summary>PRÉ-COMPILAR: "shaders" (traduz os shaders do jogo) e "warm" (monta os pipelines das partidas
    /// anteriores) da engine, numa janela que mostra o progresso e espera o Enter no fim.</summary>
    public static ProcessStartInfo PrepareInfo(string exe, string game)
    {
        static string Q(string v) => "'" + v.Replace("'", "''") + "'";
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
        var g = game.TrimEnd('\\', '/');
        var psi = new ProcessStartInfo("powershell.exe") { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command",
                     $"& {Q(exe)} shaders {Q(g)} --jobs {jobs}; & {Q(exe)} warm {Q(g)} --jobs {jobs}; Write-Host ''; " +
                     "Write-Host 'Shaders prontos! Pode fechar esta janela e jogar pelo launcher.' -ForegroundColor Green; Read-Host 'Aperte Enter para fechar' | Out-Null" })
            psi.ArgumentList.Add(a);
        PortEnv.Clean(psi, "scarlett");
        return psi;
    }

    /// <summary>
    /// PRÉ-COMPILAR dentro do launcher: o "shaders" e o "warm" da engine, um depois do outro, sem janela. Escrevem o
    /// progresso no formato do Victory (o launcher mostra etapa e porcentagem, e guarda o log).
    /// </summary>
    /// <remarks>
    /// Da v0.6.0 em diante: o "preload" da engine, que faz as três etapas (traduzir, montar os pipelines e guardar na
    /// biblioteca), como o PRELOAD SHADERS do F1 dele. Antes: "shaders &lt;pasta&gt;" e "warm" (o warm não aceita a pasta:
    /// com ela, saía com "For more information, try '--help'", código 2).
    /// </remarks>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game, string? tag)
    {
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
        var g = game.TrimEnd('\\', '/');
        ProcessStartInfo Step(params string[] args)
        {
            var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
            foreach (var a in args) psi.ArgumentList.Add(a);
            PortEnv.Clean(psi, "scarlett");
            return psi;
        }
        return HasPreload(tag) ? [Step("preload", g, "--jobs", jobs)] : [Step("shaders", g, "--jobs", jobs), Step("warm", "--jobs", jobs)];
    }

    /// <summary>A versão tem o comando "preload" (v0.6.0 ou mais nova; sem saber a versão, supõe que sim).</summary>
    public static bool HasPreload(string? tag)
    {
        var m = System.Text.RegularExpressions.Regex.Match(tag ?? "", @"(\d+)\.(\d+)(?:\.(\d+))?");
        if (!m.Success) return true;
        var v = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
        return v >= new Version(0, 6, 0);
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(Settings s) =>
        Current(s).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}
