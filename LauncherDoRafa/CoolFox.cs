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
        ("16gb", "Play-VIctory-16GB.cmd"),        // era o Play-VIctory-RTX5070Ti.cmd até a v2026.11.29.02
    ];

    /// <summary>
    /// "auto": pela placa, como o README do cool_fox recomenda. AMD com 16 GB ou mais: o perfil AMD (o script diz
    /// "RX 7000+, 16 GB+ VRAM"; AMD menor fica no padrão); até 4 GB: o de 4 GB; RTX 5070 Ti: o dela; senão o padrão.
    /// </summary>
    public static string Resolve(string profile, string gpuName, ulong vram)
    {
        if (profile == "rtx5070ti") return "16gb"; // o perfil virou "16 GB ou mais" (o script antigo não vem mais no zip)
        if (profile != "auto" && Profiles.Any(p => p.Value == profile)) return profile;
        const ulong GB = 1UL << 30;
        var amd = gpuName.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || gpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase);
        if (vram > 0 && vram <= 4 * GB + GB / 2) return "4gb";
        if (amd && vram >= 15 * GB) return "amd";
        if (gpuName.Contains("5070 Ti", StringComparison.OrdinalIgnoreCase)) return "16gb";
        return "default";
    }

    public static string ScriptFor(string resolved) => Profiles.FirstOrDefault(p => p.Value == resolved).Script ?? "Play-VIctory.cmd";

    /// <summary>
    /// O script do perfil que existe nesta instalação: o de 16 GB numa versão antiga (até a v2026.11.29.02) ainda se
    /// chamava Play-VIctory-RTX5070Ti.cmd.
    /// </summary>
    public static string ScriptIn(string installDir, string resolved)
    {
        var script = ScriptFor(resolved);
        if (resolved == "16gb" && !File.Exists(Path.Combine(installDir, script)) && File.Exists(Path.Combine(installDir, "Play-VIctory-RTX5070Ti.cmd")))
            return "Play-VIctory-RTX5070Ti.cmd";
        return script;
    }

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
                // só as linhas do nível de cima: as indentadas estão dentro de um bloco (ex.: o modo "fast"), que a
                // partida normal não roda. Pegá-las fazia a pré-compilação usar opções diferentes das do jogo
                // (PORT_CBV etc. entram na chave do cache), e o que ela preparava não servia.
                if (raw.Length > 0 && char.IsWhiteSpace(raw[0])) continue;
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
        {
            if (v.Length == 0) continue; // vazio = o que o perfil liga
            if (k.StartsWith("VICTORY_", StringComparison.Ordinal)) psi.Environment[k] = v;
            else if (CoolFoxSettings.Groups.TryGetValue((k, v), out var group))
                foreach (var (gk, gv) in group) psi.Environment[gk] = gv;
        }
    }

    /// <summary>
    /// As teclas do cool_fox: fixas no código dele (crates/victory-hle/src/modules/gameinput.rs, FALLBACK_BUTTONS e os
    /// analógicos). O teclado vira um controle de Xbox; o mouse ele não lê (a função do mouse é "nothing"). Sem arquivo
    /// de teclas: a tela só mostra.
    /// </summary>
    public static readonly (string Group, string Label, string Hint, string[] Keys)[] Keys =
    [
        ("Movimento (analógico esquerdo)", "Andar", "", ["W", "A", "S", "D"]),
        ("Movimento (analógico esquerdo)", "Câmera (analógico direito)", "O cool_fox não lê o mouse: a câmera é no teclado ou no controle", ["I", "J", "K", "L"]),
        ("Gatilhos e ombros", "Gatilho direito (RT)", "", ["C"]),
        ("Gatilhos e ombros", "Gatilho esquerdo (LT)", "", ["Z"]),
        ("Gatilhos e ombros", "Ombro direito (RB)", "", ["E"]),
        ("Gatilhos e ombros", "Ombro esquerdo (LB)", "", ["Q"]),
        ("Botões", "Botão A", "", ["Enter"]),
        ("Botões", "Botão B", "", ["Backspace"]),
        ("Botões", "Botão X", "", ["X"]),
        ("Botões", "Botão Y", "", ["Y"]),
        ("Botões", "Apertar analógico esquerdo (LS)", "", ["F"]),
        ("Botões", "Apertar analógico direito (RS)", "", ["H"]),
        ("Botões", "Menu (☰)", "", ["Esc"]),
        ("Botões", "View (⧉)", "", ["Tab"]),
        ("Direcional", "Direcional para cima", "", ["Up"]),
        ("Direcional", "Direcional para baixo", "", ["Down"]),
        ("Direcional", "Direcional para a esquerda", "", ["Left"]),
        ("Direcional", "Direcional para a direita", "", ["Right"]),
        ("Sistema", "Painel de estatísticas", "Mostra e esconde os números (FPS, memória) no canto", ["F3"]),
    ];

    /// <summary>
    /// Pré-compilar como o README do cool_fox ensina: "victory.exe shaders" (traduz os shaders da pasta do jogo) e
    /// "victory.exe warm --used" (monta os pipelines das partidas anteriores), com as opções do perfil. Escrevem o
    /// progresso no mesmo formato do Victory (translate.rs, warm.rs), lido pelo ShaderPreload.
    ///
    /// "--used" monta só os pipelines da lista early-pipelines.txt, que a partida grava quando salva a biblioteca de
    /// pipelines. Sem essa lista (o jogo fechou antes de salvar, ou foi derrubado), o "warm --used" monta zero e acaba
    /// como se estivesse pronto: aí vai sem o --used, com todos os pipelines anotados (warm.rs: "leave out --used").
    /// </summary>
    public static ProcessStartInfo PreloadStartInfo(string installDir, string exe, string gameDir, string script, IReadOnlyDictionary<string, string> options)
    {
        var warm = (HasEarlyList() ? "warm --used" : "warm") + $" --jobs {PreloadGuard.Jobs()}"; // pela RAM: sem isso, 2/3 dos núcleos de uma vez
        var psi = new ProcessStartInfo("cmd.exe")
        {
            // "&" e não "&&": se a tradução dos shaders sair com erro, os pipelines anotados ainda dão para montar
            Arguments = $"/c \"\"{exe}\" shaders \"{gameDir.TrimEnd('\\', '/')}\" & \"{exe}\" {warm}\"",
            WorkingDirectory = installDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        PortEnv.Clean(psi, "coolfox"); // nenhuma VICTORY_* de fora (do Victory NVIDIA ou do Windows): só as do perfil e as do launcher
        foreach (var (k, v) in ProfileEnv(installDir, script)) psi.Environment[k] = v;
        PutEnvironment(psi, gameDir, options);
        return psi;
    }

    /// <summary>A lista dos pipelines que as partidas usaram (warm.rs: &lt;cache&gt;\pipelines\early-pipelines.txt), com algo dentro.</summary>
    public static bool HasEarlyList()
    {
        try
        {
            var f = new FileInfo(Path.Combine(CacheDir, "pipelines", "early-pipelines.txt"));
            return f.Exists && f.Length > 0;
        }
        catch { return false; }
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
        PortEnv.Clean(psi, "coolfox"); // os scripts só preenchem o que não veio de fora ("if not defined"): nada de fora
        PutEnvironment(psi, gameDir, options);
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

    /// <summary>Opções que ligam várias variáveis de uma vez (os -Safe e afins do scripts\play.ps1 do cool_fox).</summary>
    public static readonly Dictionary<(string Key, string Value), (string, string)[]> Groups = new()
    {
        // -Safe: "sem os jeitos mais novos e rápidos (a primeira coisa a tentar quando algo dá errado)"
        [("COOLFOX_SAFE", "1")] = [("VICTORY_UNDER_WIDE", "0"), ("VICTORY_LAND_ECHO", "0"), ("VICTORY_PORT_GUARD", "0"),
                                   ("VICTORY_PORT_JOURNAL", "0"), ("VICTORY_THIN", "0"), ("VICTORY_JOIN_PARTS", "0")],
        // portas 1 e 5 (README: ~6 ms e ~4,7 ms; opcionais por estabilidade em NVIDIA de 8 GB; o perfil AMD já liga)
        [("COOLFOX_EXTRA_PORTS", "1")] = [("VICTORY_PORT_CONSTANTS", "1"), ("VICTORY_PORT_CBV", "1")],
        [("COOLFOX_EXTRA_PORTS", "0")] = [("VICTORY_PORT_CONSTANTS", "0"), ("VICTORY_PORT_CBV", "0")],
        // ray tracing do jogo, com a porta que tira as travadas dele (README: VICTORY_PORT_RT, 15 a 61 ms a menos)
        [("COOLFOX_RAY_TRACING", "1")] = [("VICTORY_BVH_BUILDER", "1"), ("VICTORY_PORT_RT", "1")],
    };

    private static readonly (string, string)[] ProfileOff = [("", "Padrão do perfil"), ("1", "Ligado"), ("0", "Desligado")];

    public static readonly VictoryOption[] Options =
    [
        new(ProfileVar, "Perfil", "Automático escolhe pela sua placa. Cada perfil liga as opções que o cool_fox recomenda para ela.",
            [("auto", "Automático (pela placa)"), ("default", "Padrão (NVIDIA e placas de 8 GB)"), ("amd", "AMD (RX 7000+, 16 GB ou mais)"),
             ("4gb", "Placas de 4 GB"), ("16gb", "Placas de 16 GB ou mais")], Section: "PERFIL"),
        new("VICTORY_FRAME_INTERVAL_MS", "Limite de FPS", "30 é o ritmo original do jogo. Acima disso, a simulação continua na velocidade certa.",
            [("", "30 (do jogo)"), ("16.667", "60"), ("8.333", "120")], Section: "IMAGEM"),
        new("VICTORY_OUTPUT", "Resolução de saída", "O tamanho da imagem final.",
            [("", "Padrão do perfil"), ("1920x1080", "1920x1080"), ("2560x1440", "2560x1440")]),
        new("VICTORY_RENDER_SCALE", "Escala de renderização", "Renderiza menor e amplia: menos peso na placa, imagem um pouco mais mole.",
            [("", "100%"), ("0.85", "85%"), ("0.75", "75%"), ("0.667", "67% (mais leve)")]),
        new("VICTORY_WINDOW_MAX", "Tamanho da janela", "Limite da janela do jogo. Não muda a resolução em que ele renderiza.",
            [("", "Automático (cabe na tela)"), ("1280x720", "1280x720"), ("1600x900", "1600x900"), ("1920x1080", "1920x1080"), ("2560x1440", "2560x1440")]),
        new("VICTORY_TEXTURE_DROP_MIPS", "Qualidade das texturas", "Tira os níveis mais detalhados das texturas grandes: bem menos memória de vídeo, texturas um pouco mais moles de perto.",
            [("", "Padrão do perfil"), ("0", "Máxima"), ("1", "Alta (menos memória)"), ("2", "Média (bem menos memória)")]),
        new("VICTORY_AMBIENT", "Luz indireta estimada", "O jogo calcula a luz indireta por ray tracing; sem ele, isto estima essa luz. Mais forte = ambientes mais claros.",
            [("", "Padrão do perfil"), ("constant:0.6", "Mais escura"), ("constant:1.0", "Mais clara")], Section: "LUZ"),
        new("VICTORY_AMBIENT_AIR", "Limite da neblina", "Sem ray tracing a neblina dos ambientes fica clara demais. Isto limita quanto o ar espalha de luz.",
            [("", "Padrão do perfil"), ("1", "1 (menos neblina)"), ("2", "2 (mais neblina)")]),
        new("COOLFOX_RAY_TRACING", "Ray tracing do jogo", "A luz indireta do próprio jogo: interiores iluminados de verdade, mas cerca de um terço mais lento.",
            [("", "Desligado"), ("1", "Ligado (mais lento)")]),
        new("COOLFOX_EXTRA_PORTS", "Otimizações extras", "Duas otimizações a mais (uns 10 ms por quadro). Em NVIDIA de 8 GB podem sumir ruas ou o jogo pode cair; o perfil AMD já liga.",
            ProfileOff, Section: "DESEMPENHO"),
        new("COOLFOX_SAFE", "Modo seguro", "Sem os jeitos mais novos e rápidos. É a primeira coisa a tentar quando o jogo cai ou a imagem quebra.",
            [("", "Desligado"), ("1", "Ligado")]),
        new("VICTORY_ONE_PAD", "Um controle só", "O jogo vê um controle só, alimentado pelo teclado e por todos os controles (evita a tela de controle desconectado).",
            [("", "Ligado"), ("0", "Desligado (cada controle separado)")], Section: "CONTROLES"),
        new("VICTORY_PANEL", "Painel de estatísticas (F3)", "Números (FPS, memória) no canto da tela desde o começo. F3 também mostra e esconde.",
            [("", "Desligado"), ("1", "Ligado")], Section: "SISTEMA"),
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
