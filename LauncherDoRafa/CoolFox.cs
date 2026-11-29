using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// cool_fox (DoubleGhosty/cool_fox): port da família do Victory, para NVIDIA e AMD, com perfis para cada placa.
/// O zip da release traz target\release\victory.exe e os scripts Play-VIctory*.cmd, que ligam as opções de cada perfil
/// e abrem o jogo da pasta VICTORY_GAME_DIR. Fica em &lt;pasta do jogo&gt;\cool_fox.
///
/// Ele não lê VICTORY_HOME: por padrão grava os saves em %LOCALAPPDATA%\victory\data (a mesma pasta do Victory
/// NVIDIA). Aberto pelo launcher, VICTORY_DATA_DIR e VICTORY_CACHE_DIR apontam para a pasta dele (%LOCALAPPDATA%\cool_fox,
/// ou a escolhida em PASTAS), para não misturar nada com o Victory NVIDIA.
/// </summary>
public static class CoolFox
{
    public const string Folder = "cool_fox";

    /// <summary>A pasta escolhida em PASTAS (PortData), se houver.</summary>
    public static string? HomeOverride { get; set; }

    public static string DefaultHome =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "cool_fox");

    public static string Home => HomeOverride is { Length: > 0 } h ? h : DefaultHome;
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");

    /// <summary>Perfis: o valor guardado e o script do cool_fox.</summary>
    public static readonly (string Value, string Script)[] Profiles =
    [
        ("default", "Play-VIctory.cmd"),
        ("amd", "Play-VIctory-AMD.cmd"),
        ("4gb", "Play-VIctory-4GB.cmd"),
        ("rtx5070ti", "Play-VIctory-RTX5070Ti.cmd"),
    ];

    /// <summary>
    /// "auto": pela placa, como o README do cool_fox recomenda. AMD com 16 GB ou mais: o perfil AMD (o script diz
    /// "RX 7000+, 16 GB+ VRAM"; AMD menor fica no padrão); até 4 GB: o de 4 GB; RTX 5070 Ti: o dela; senão o padrão.
    /// </summary>
    public static string Resolve(string profile, string gpuName, ulong vram)
    {
        if (profile != "auto" && Profiles.Any(p => p.Value == profile)) return profile;
        const ulong GB = 1UL << 30;
        var amd = gpuName.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || gpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase);
        if (vram > 0 && vram <= 4 * GB + GB / 2) return "4gb";
        if (amd && vram >= 15 * GB) return "amd";
        if (gpuName.Contains("5070 Ti", StringComparison.OrdinalIgnoreCase)) return "rtx5070ti";
        return "default";
    }

    public static string ScriptFor(string resolved) => Profiles.FirstOrDefault(p => p.Value == resolved).Script ?? "Play-VIctory.cmd";

    /// <summary>
    /// As opções que o script do perfil liga (as linhas <c>if not defined VICTORY_X set "VICTORY_X=valor"</c>), sem as que
    /// dependem de pastas (%LOCALAPPDATA%, %~dp0). A pré-compilação roda com elas: o README do cool_fox avisa que algumas
    /// fazem parte da chave do cache de shaders, então precisam ser as mesmas da partida.
    /// </summary>
    public static Dictionary<string, string> ProfileEnv(string installDir, string script)
    {
        var env = new Dictionary<string, string>();
        try
        {
            foreach (var raw in File.ReadAllLines(Path.Combine(installDir, script)))
            {
                var line = raw.Trim();
                if (!line.StartsWith("if not defined ", StringComparison.OrdinalIgnoreCase)) continue;
                var m = System.Text.RegularExpressions.Regex.Match(line, @"set ""(VICTORY_[A-Z0-9_]+)=([^""%]*)""\s*$");
                if (m.Success) env.TryAdd(m.Groups[1].Value, m.Groups[2].Value);
            }
        }
        catch { /* sem o script: só as opções do launcher */ }
        return env;
    }

    /// <summary>As pastas e as opções do launcher que valem tanto para jogar quanto para pré-compilar.</summary>
    private static void PutEnvironment(ProcessStartInfo psi, string gameDir, IReadOnlyDictionary<string, string> options)
    {
        psi.Environment["VICTORY_GAME_DIR"] = gameDir.TrimEnd('\\', '/');
        psi.Environment["VICTORY_DATA_DIR"] = DataDir;
        psi.Environment["VICTORY_CACHE_DIR"] = CacheDir;
        // anota os pipelines que o jogo cria: sem isso a pré-compilação ("warm") não tem o que montar
        psi.Environment["VICTORY_PIPELINE_BOOK"] = "1";
        psi.Environment.Remove("VICTORY_HOME"); // é do Victory NVIDIA
        foreach (var (k, v) in options)
            if (k.StartsWith("VICTORY_", StringComparison.Ordinal) && v.Length > 0) psi.Environment[k] = v;
    }

    /// <summary>
    /// Pré-compilar como o README do cool_fox ensina: "victory.exe shaders" (traduz os shaders da pasta do jogo) e
    /// "victory.exe warm --used" (monta os pipelines das partidas anteriores), com as opções do perfil. Escrevem o
    /// progresso no mesmo formato do Victory (translate.rs, warm.rs), lido pelo ShaderPreload.
    /// </summary>
    public static ProcessStartInfo PreloadStartInfo(string installDir, string exe, string gameDir, string script, IReadOnlyDictionary<string, string> options)
    {
        var psi = new ProcessStartInfo("cmd.exe")
        {
            Arguments = $"/c \"\"{exe}\" shaders \"{gameDir.TrimEnd('\\', '/')}\" && \"{exe}\" warm --used\"",
            WorkingDirectory = installDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        foreach (var (k, v) in ProfileEnv(installDir, script)) psi.Environment[k] = v;
        PutEnvironment(psi, gameDir, options);
        return psi;
    }

    /// <summary>O script do perfil, numa janela de console própria (o cool_fox mostra nela o que está fazendo).</summary>
    public static ProcessStartInfo StartInfo(string installDir, string gameDir, string script, IReadOnlyDictionary<string, string> options)
    {
        var psi = new ProcessStartInfo("cmd.exe")
        {
            Arguments = $"/c \"\"{Path.Combine(installDir, script)}\"\"",
            WorkingDirectory = installDir,
            UseShellExecute = false,
        };
        PutEnvironment(psi, gameDir, options); // os scripts só preenchem o que não veio de fora ("if not defined")
        return psi;
    }
}

/// <summary>
/// O que dá para escolher do cool_fox no launcher (ele não tem menu F1): o perfil e as opções do README dele que valem
/// para todo mundo, passadas como variáveis ao abrir (os scripts só preenchem o que não veio de fora).
/// </summary>
public static class CoolFoxSettings
{
    public const string ProfileVar = "COOLFOX_PROFILE";

    public static readonly VictoryOption[] Options =
    [
        new(ProfileVar, "Perfil", "Automático escolhe pela sua placa. Cada perfil liga as opções que o cool_fox recomenda para ela.",
            [("auto", "Automático (pela placa)"), ("default", "Padrão (NVIDIA e placas de 8 GB)"), ("amd", "AMD (RX 7000+, 16 GB ou mais)"),
             ("4gb", "Placas de 4 GB"), ("rtx5070ti", "RTX 5070 Ti")], Section: "PERFIL"),
        new("VICTORY_FRAME_INTERVAL_MS", "Limite de FPS", "30 é o ritmo original do jogo. Acima disso, a simulação continua na velocidade certa.",
            [("", "30 (do jogo)"), ("16.667", "60"), ("8.333", "120")], Section: "IMAGEM"),
        new("VICTORY_OUTPUT", "Resolução de saída", "O tamanho da imagem final.",
            [("", "Padrão do perfil"), ("1920x1080", "1920x1080"), ("2560x1440", "2560x1440")]),
        new("VICTORY_RENDER_SCALE", "Escala de renderização", "Renderiza menor e amplia: menos peso na placa, imagem um pouco mais mole.",
            [("", "100%"), ("0.85", "85%"), ("0.75", "75%"), ("0.667", "67% (mais leve)")]),
    ];

    /// <summary>Os valores atuais (o perfil e as opções guardadas no launcher; o primeiro de cada é o padrão).</summary>
    public static Dictionary<string, string> Current(Settings s)
    {
        var cur = Options.ToDictionary(o => o.Var,
            o => s.CoolFoxOptions.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : o.Values[0].Value);
        cur[ProfileVar] = s.CoolFoxProfile;
        return cur;
    }
}
