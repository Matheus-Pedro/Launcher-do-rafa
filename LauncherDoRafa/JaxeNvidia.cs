using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// jaxe NVIDIA (github.com/eikkapine/jaxe, GPL-3.0): desde 03/12/2026 a release do jaxe traz dois zips, o jaxe-amd (o
/// VIctory AMD do launcher, "vamd") e o jaxe-nvidia, com DLSS, geração de quadros do DLSS e NVIDIA Reflex para placas
/// NVIDIA RTX (o trabalho NVIDIA é do "toto"). Fica em &lt;pasta do jogo&gt;\jaxe-nvidia:
///   jaxe.ps1                o launcher dele (WinForms): as escolhas e o PLAY, que chama o script abaixo
///   scripts\play-nvidia.ps1 o script que de fato abre o jogo (pré-compila e abre o target\diag\jaxe.exe)
///   Get-NVIDIA-DLSS.cmd     baixa os arquivos do DLSS e do Streamline da NVIDIA para nvidia-sdk\ (uns 70 MB, uma vez)
///   Get-D3D12.cmd           baixa o Direct3D 12 novo da Microsoft para target\diag\D3D12 (só o Windows 10 precisa)
///
/// O Launcher do Rafa faz o papel do jaxe.ps1: as mesmas escolhas (CONFIGURAR) viram os mesmos parâmetros e variáveis
/// do play-nvidia.ps1, rodado sem janela, com -Log (o log do jogo em %LOCALAPPDATA%\jaxe\logs\play-*.log). Os .cmd
/// terminam com "pause": o launcher roda os .ps1 que eles chamam (scripts\get-nvidia-sdks.ps1, scripts\get-d3d12.ps1).
///
/// Saves: JAXE_DATA_DIR = &lt;pasta do port&gt;\data, sempre (o script deixa essa variável passar). O VIctory AMD guarda os
/// dele na pasta dele (victory-amd\data): os dois nunca se misturam. O cache de shaders fica no padrão do script
/// (%LOCALAPPDATA%\jaxe\cache-nvidia-2), que só este port usa.
/// </summary>
public static class JaxeNvidia
{
    public const string Key = "jaxenv";
    public const string Folder = "jaxe-nvidia";
    public const string Script = @"scripts\play-nvidia.ps1";
    public const string ExeName = "jaxe.exe";

    /// <summary>A %LOCALAPPDATA%\jaxe do script: logs, cache de shaders (só deste port; o VIctory AMD guarda tudo na pasta dele).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "jaxe");
    /// <summary>Os logs do play-nvidia.ps1 com -Log: play-MMdd-HHmmss.log (o VIctory AMD grava os dele na pasta dele).</summary>
    public static string LogDir => Path.Combine(Home, "logs");
    public const string LogPattern = "play-*.log";
    /// <summary>O cache de shaders: o padrão do script (só este port usa a %LOCALAPPDATA%\jaxe).</summary>
    public static string CacheDir => Path.Combine(Home, "cache-nvidia-2");

    /// <summary>A pasta do pacote (a que tem o scripts\play-nvidia.ps1): &lt;pasta do jogo&gt;\jaxe-nvidia, ou uma pasta dentro dela.</summary>
    public static string Dir(string game)
    {
        var root = Path.Combine(game, Folder);
        try
        {
            if (File.Exists(Path.Combine(root, Script)) || !Directory.Exists(root)) return root;
            var found = Directory.EnumerateFiles(root, "play-nvidia.ps1", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .Select(f => Path.GetDirectoryName(Path.GetDirectoryName(f))!)
                .FirstOrDefault(d => File.Exists(Path.Combine(d, Script)));
            return found ?? root;
        }
        catch { return root; }
    }

    /// <summary>A pasta do jaxe.exe que o script abre (-Build diag): onde fica o carregador do mod menu.</summary>
    public static string ExeDir(string dir) => Path.Combine(dir, "target", "diag");
    /// <summary>Os saves e as opções do jogo (JAXE_DATA_DIR): data\&lt;id do jogo&gt;\saves e \storage.</summary>
    public static string DataDir(string dir) => Path.Combine(dir, "data");
    /// <summary>O arquivo do menu F1 dele (o script aplica por cima das escolhas que a linha de comando não fixou).</summary>
    public static string MenuFile(string dir) => Path.Combine(dir, "jaxe-settings.txt");

    /// <summary>O que fica na pasta ao desinstalar: os saves (data) e o arquivo do F1.</summary>
    public static bool KeepOnUninstall(string name) =>
        new[] { "data", "jaxe-settings.txt" }.Any(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Os arquivos do DLSS e da geração de quadros já estão lá (o mesmo teste do jaxe.ps1).</summary>
    public static bool HasDlss(string dir) => File.Exists(Path.Combine(dir, "nvidia-sdk", "Streamline", "bin", "x64", "sl.interposer.dll"));

    /// <summary>
    /// Windows 10 sem o Direct3D 12 novo ao lado do jaxe.exe: o play-nvidia.ps1 para antes de abrir ("Windows 10 (build
    /// N): its own Direct3D 12 refuses the game's shaders") até o Get-D3D12.cmd rodar. O Windows 11 não precisa.
    /// </summary>
    public static bool NeedsAgility(string dir) =>
        OperatingSystem.IsWindows() && Environment.OSVersion.Version.Build < 22000
        && !File.Exists(Path.Combine(ExeDir(dir), "D3D12", "D3D12Core.dll"));

    /// <summary>
    /// Um dos scripts de download dele (scripts\get-nvidia-sdks.ps1 ou scripts\get-d3d12.ps1), sem janela, com a saída
    /// redirecionada (o launcher grava num arquivo ao lado). Os .cmd que chamam esses scripts param no "pause".
    /// </summary>
    public static ProcessStartInfo FetchInfo(string dir, string script)
    {
        var psi = new ProcessStartInfo("powershell.exe")
        {
            WorkingDirectory = dir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(dir, "scripts", script) })
            psi.ArgumentList.Add(a);
        PortEnv.Clean(psi, Key);
        return psi;
    }

    // ---- as opções do CONFIGURAR: as do jaxe.ps1, guardadas no launcher e passadas ao play-nvidia.ps1 a cada JOGAR

    public static readonly VictoryOption[] Options =
    [
        new("JNV_CONSOLE", "Perfil do console", "Series S é o perfil leve: o jogo renderiza 720p e o DLSS leva a 1080p (o recomendado). Series X tem mais detalhe, com o upscaler do próprio jogo de 1080 linhas para cima, bem mais lento.",
            [("", "Series S (padrão)"), ("X", "Series X (mais pesado)")], Section: "IMAGEM"),
        new("JNV_PICTURE", "Imagem", "Como o DLSS faz a imagem de 1080p. 720p → 1080p é o mais rápido; 0.7 renderiza 756p, quase tão rápido e mais nítido; DLAA renderiza 1080p inteiro, o mais nítido e bem mais lento.",
            [("", "720p → 1080p (padrão)"), ("0.7", "DLSS 0.7 (mais nítido)"), ("dlaa", "DLAA (o mais nítido)")], OnlyWhenVar: "JNV_CONSOLE", OnlyWhenValue: ""),
        new("JNV_LOD", "Detalhe do mundo", "Até onde prédios, árvores e chão ficam com o detalhe todo. Desempenho tira o detalhe mais cedo e dá mais FPS (o recomendado); Alto deixa tudo no máximo, o mais lento.",
            [("", "Desempenho (padrão)"), ("0.75", "Equilibrado"), ("1.0", "Alto (mais lento)")]),
        new("JNV_FRAMEGEN", "Geração de quadros", "A geração de quadros do DLSS mostra mais quadros (o jogo em si não fica mais rápido). Automática liga a 2x nas RTX 40 e 50; 3x e 4x só nas RTX 50. Com ela ligada, deixe o desfoque de movimento desligado.",
            [("", "Automática (padrão)"), ("2", "Ligada 2x"), ("3", "3x (RTX 50)"), ("4", "4x (RTX 50)"), ("0", "Desligada")]),
        new("JNV_REFLEX", "NVIDIA Reflex", "Menos atraso entre o controle e a imagem, junto com a geração de quadros (que roda com ele).",
            [("", "Ligado (padrão)"), ("0", "Desligado")]),
        new("JNV_MOTIONBLUR", "Desfoque de movimento", "O desfoque do próprio jogo. Desligado por padrão: neste FPS ele borra mais, e com a geração de quadros os quadros gerados mancham.",
            [("", "Desligado (padrão)"), ("1", "Ligado")]),
        new("JNV_WINDOW", "Tela", "Sem borda cobre a tela inteira; Alt+Enter troca durante o jogo.",
            [("", "Sem borda (padrão)"), ("window", "Janela")]),
        new("JNV_RAYTRACING", "Ray tracing do jogo", "A luz do próprio jogo, mais lenta. Software roda nos núcleos de shader; Hardware nos núcleos RTX (em teste). Os shaders demoram minutos na primeira vez e a geração de quadros fica desligada com ele.",
            [("", "Desligado (padrão)"), ("sw", "Software"), ("hw", "Hardware (em teste)")], Section: "LUZ"),
        new("JNV_PRECOMPILE", "Pré-compilar antes de jogar", "Prepara os shaders antes de abrir, para o jogo não engasgar. O padrão prepara os que as partidas anteriores usaram (segundos depois da primeira vez). Tudo é o do launcher do jaxe: todos os do jogo, que na primeira vez pode passar de uma hora e ocupar vários GB.",
            [("", "Os já usados (padrão)"), ("all", "Tudo (pode levar 1 h+)"), ("0", "Desligado")], Section: "AVANÇADO"),
    ];

    /// <summary>As escolhas do CONFIGURAR (vazio = o padrão).</summary>
    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.JaxeNvOptions.GetValueOrDefault(o.Var, ""));

    /// <summary>A placa faz a geração de quadros do DLSS (RTX 40 ou 50)? Sem saber o nome da placa: sim, como o jaxe.ps1.</summary>
    public static bool CardDoesFrameGen(string gpuName) =>
        gpuName.Length == 0 || System.Text.RegularExpressions.Regex.IsMatch(gpuName, @"RTX\s*(40|50)\d\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Os parâmetros do scripts\play-nvidia.ps1 para as escolhas, na ordem e do jeito que o jaxe.ps1 monta (sem o
    /// ultrawide, que o launcher não oferece). -Build diag e -NoSmoothMotion como lá; -Log para o launcher ler o log.
    /// </summary>
    public static List<string> ArgsFor(IReadOnlyDictionary<string, string> o, string gpuName)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var a = new List<string> { "-Build", "diag", "-NoSmoothMotion", "-Log" };
        var fg = V("JNV_FRAMEGEN") switch
        {
            "0" => 0,
            "2" or "3" or "4" => int.Parse(V("JNV_FRAMEGEN")),
            _ => CardDoesFrameGen(gpuName) ? 2 : 0, // automática: a 2x do jaxe.ps1, só onde a placa faz
        };
        if (V("JNV_CONSOLE") == "X")
        {
            // como o jaxe.ps1 abre o Series X: o upscaler do jogo de 1080 linhas para cima, a menos que a geração de
            // quadros peça o DLSS (as escolhas de imagem são as do Series S)
            a.Add("-SeriesX");
            if (fg == 0) a.AddRange(["-Lowest", "1080"]);
        }
        if (fg > 0) a.AddRange(["-FrameGen", fg.ToString()]); else a.Add("-NoFrameGen");
        if (V("JNV_RAYTRACING") == "sw") a.Add("-RayTracing");
        else if (V("JNV_RAYTRACING") == "hw") a.Add("-HardwareRT");
        if (V("JNV_MOTIONBLUR") == "1") a.Add("-MotionBlur");
        if (V("JNV_WINDOW") != "window") a.Add("-Fullscreen");
        // Pré-compilar: o padrão aqui é mais leve que o do jaxe.ps1. Ele liga JAXE_WARM_ALL=1 sempre, que monta todos os
        // pipelines do jogo antes de abrir: o próprio script avisa que a primeira vez pode passar de uma hora e ocupar
        // gigabytes do cache do driver (e o jogo fica "abrindo" esse tempo todo, sem janela). -PrecompileUsed traduz os
        // shaders e monta só os pipelines que as partidas anteriores desenharam: segundos depois da primeira vez. O
        // completo continua em CONFIGURAR ("Tudo"), com a variável que o jaxe.ps1 usa (EnvFor).
        switch (V("JNV_PRECOMPILE"))
        {
            case "0": a.Add("-NoPrecompile"); break;
            case "all": break; // o padrão do script (todos os gravados) + JAXE_WARM_ALL=1
            default: a.Add("-PrecompileUsed"); break;
        }
        return a;
    }

    /// <summary>
    /// As variáveis que o jaxe.ps1 põe antes de chamar o script (o play-nvidia.ps1 apaga as outras JAXE_* que herda, e
    /// deixa estas: JAXE_GAME_DIR, JAXE_DATA_DIR, JAXE_LOD_SCALE, JAXE_TITLE_FPS, JAXE_WARM_ALL, JAXE_RENDER_SCALE e
    /// JAXE_DLSS_QUALITY).
    /// </summary>
    public static Dictionary<string, string> EnvFor(string dir, string game, IReadOnlyDictionary<string, string> o)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var env = new Dictionary<string, string>
        {
            ["JAXE_GAME_DIR"] = game.TrimEnd('\\', '/'),
            // os saves na pasta do port, sempre: nada se mistura com o VIctory AMD nem com outro jaxe do PC
            ["JAXE_DATA_DIR"] = DataDir(dir),
            ["JAXE_LOD_SCALE"] = V("JNV_LOD") is "0.75" or "1.0" ? V("JNV_LOD") : "0.5",
            // o jogo nos 40 quadros por segundo do jaxe.ps1 (o F1 começa com o limite em 40: EnsureMenuFile)
            ["JAXE_TITLE_FPS"] = "40",
        };
        if (V("JNV_PRECOMPILE") == "all") env["JAXE_WARM_ALL"] = "1";
        // as escolhas de imagem são do Series S (no Series X o jaxe.ps1 tira as duas)
        if (V("JNV_CONSOLE") != "X")
        {
            if (V("JNV_PICTURE") == "0.7") env["JAXE_RENDER_SCALE"] = "0.7";
            else if (V("JNV_PICTURE") == "dlaa") { env["JAXE_RENDER_SCALE"] = "1"; env["JAXE_DLSS_QUALITY"] = "5"; }
        }
        return env;
    }

    /// <summary>
    /// As JAXE_* que só entram pelo -More do script. O Reflex desligado: o jaxe.ps1 põe JAXE_FG_REFLEX=0 no ambiente, mas
    /// o play-nvidia.ps1 apaga as JAXE_* que não estão na lista dele antes de abrir o jogo, e ela não está. Pelo -More
    /// ela chega ao jaxe.exe (que lê JAXE_FG_REFLEX).
    /// </summary>
    public static Dictionary<string, string> MoreFor(IReadOnlyDictionary<string, string> o)
    {
        var more = new Dictionary<string, string>();
        if (o.GetValueOrDefault("JNV_REFLEX", "") == "0") more["JAXE_FG_REFLEX"] = "0";
        return more;
    }

    /// <summary>
    /// O arquivo do menu F1 na primeira vez, como o jaxe.ps1 cria: o limite de quadros em 40 (o jogo roda em 40,
    /// JAXE_TITLE_FPS). Depois é do F1: o launcher nunca mexe.
    /// </summary>
    public static void EnsureMenuFile(string dir)
    {
        var file = MenuFile(dir);
        if (File.Exists(file)) return;
        try
        {
            File.WriteAllLines(file, ["# Saved by the F1 menu; play-nvidia.ps1 applies it over its own settings (an empty value: unset).", "JAXE_FPS_CAP=40"],
                new System.Text.ASCIIEncoding());
        }
        catch { /* sem o arquivo o jogo abre sem limite */ }
    }

    /// <summary>
    /// O script deles, sem janela. JOGAR: pré-compila (como escolhido) e abre o jaxe.exe no mesmo console escondido; o
    /// que o script escreve vai para StartOutput linha a linha (o launcher mostra a preparação e, se o jogo não abrir,
    /// o motivo). prepareOnly (PRÉ-COMPILAR): o -WarmOnly do próprio script (prepara e não abre o jogo), com a saída
    /// para o launcher.
    /// </summary>
    /// <param name="extra">As variáveis do AVANÇADO: as JAXE_* vão pelo -More (o script apaga as do ambiente), as MIMALLOC_* pelo ambiente.</param>
    public static ProcessStartInfo StartInfo(string dir, string game, IReadOnlyDictionary<string, string> options, string gpuName, bool prepareOnly = false,
        IReadOnlyDictionary<string, string>? extra = null)
    {
        var psi = new ProcessStartInfo("powershell.exe") { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true };
        static string Q(string v) => "'" + v.Replace("'", "''") + "'";
        var args = new List<string> { "-Exe", Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe") };
        var chosen = ArgsFor(options, gpuName);
        if (prepareOnly)
        {
            // PRÉ-COMPILAR com "Desligado" no CONFIGURAR: prepara o leve (o padrão daqui), não o completo do script
            if (chosen.Remove("-NoPrecompile")) chosen.Add("-PrecompileUsed");
            chosen.Add("-WarmOnly");
        }
        args.AddRange(chosen);
        // os nomes (-Exe) sem aspas: com aspas viram texto
        var play = $"& {Q(Path.Combine(dir, Script))} {string.Join(' ', args.Select(x => x.StartsWith('-') ? x : Q(x)))}";
        var more = MoreFor(options);
        foreach (var (k, v) in extra ?? new Dictionary<string, string>())
            if (k.StartsWith("JAXE_", StringComparison.OrdinalIgnoreCase)) more[k] = v;
        if (more.Count > 0)
            play += " -More @{" + string.Join("; ", more.Select(p => $"{p.Key}={Q(p.Value)}")) + "}";
        psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-ExecutionPolicy"); psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-Command");
        if (prepareOnly)
        {
            ShaderPreload.Embedded(psi);
            psi.ArgumentList.Add($"[Console]::OutputEncoding = [Text.Encoding]::UTF8; & {{ {play} }} *>&1 | ForEach-Object {{ \"$_\" }}");
        }
        else
        {
            // a pasta do arquivo tem que existir antes do Tee-Object (num PC que nunca abriu o jaxe NVIDIA)
            try { Directory.CreateDirectory(Home); } catch { /* o New-Item abaixo tenta de novo */ }
            var output = Q(StartOutput);
            psi.ArgumentList.Add($"New-Item -ItemType Directory -Force -Path {Q(Home)} | Out-Null; Remove-Item -LiteralPath {output} -ErrorAction SilentlyContinue; & {{ {play} }} *>&1 | Tee-Object -FilePath {output}");
        }
        PortEnv.Clean(psi, Key); // nada das JAXE_* do VIctory AMD nem das VICTORY_* que ficaram no Windows
        foreach (var (k, v) in EnvFor(dir, game, options)) psi.Environment[k] = v;
        foreach (var (k, v) in extra ?? new Dictionary<string, string>())
            if (!k.StartsWith("JAXE_", StringComparison.OrdinalIgnoreCase)) psi.Environment[k] = v;
        return psi;
    }

    /// <summary>O que o script escreveu da última vez que o launcher abriu o jogo (não é .log: não se mistura com os do jogo).</summary>
    public static string StartOutput => Path.Combine(Home, "launcher-do-rafa-abrir.out");

    /// <summary>O motivo de o jogo não ter aberto: a última linha que o script escreveu nesta tentativa. null = não tem.</summary>
    public static string? StartProblem(DateTime since)
    {
        try
        {
            if (!File.Exists(StartOutput) || File.GetLastWriteTime(StartOutput) < since.AddSeconds(-5)) return null;
            return File.ReadAllLines(StartOutput).Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) is { } last
                ? (last.Length > 300 ? last[..300] : last) : null;
        }
        catch { return null; }
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(Settings s) =>
        Current(s).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}
