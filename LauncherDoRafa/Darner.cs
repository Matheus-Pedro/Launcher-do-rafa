using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Darner (github.com/tyr0nsur/Darner, GPL-3.0; a origem é codeberg.org/TrustNo1-Coder/Darner): o VIctory NVIDIA (o port
/// "nvidia" do launcher, do trustno1-coder) com o nome novo e o trabalho mais recente. A release traz um darner.exe só
/// (aceita também um zip com ele), que o launcher põe em &lt;pasta do jogo&gt;\darner e abre com
/// "darner.exe play &lt;game_scarlett_master.exe&gt;": o jogo roda dentro do darner.exe (janela da classe "Darner").
///
/// Tudo o que era VICTORY_ virou DARNER_. O "play" apaga todas as DARNER_* do ambiente, menos as de pasta, placa, log e
/// mouse (KEPT no play.rs): as opções vão pelo darner-settings.txt (o mesmo do F1) ou pelo --set, nunca pelo ambiente.
/// O launcher só grava no darner-settings.txt as escolhas do jogador (players_own no play.rs: MENU_*, DLSS_PRESET,
/// texturas, memória de vídeo, mouse, painel...): na troca de versão do arquivo o Darner tira as outras linhas DARNER_
/// (as chaves do motor) depois de uma pergunta numa janela do Windows.
///
/// A PASTA DELE NÃO É A %LOCALAPPDATA%\darner. Na primeira abertura, sem DARNER_HOME, o Darner MOVE a
/// %LOCALAPPDATA%\victory inteira para %LOCALAPPDATA%\darner e deixa um link no nome antigo (renamed::carry_over em
/// crates\darner-core\src\renamed.rs): os saves, o cache e as configurações do Victory NVIDIA, que o launcher continua
/// tendo como outro port, passariam a ser do Darner. Com DARNER_HOME (config::home_override) ele não mexe em nada: só
/// copia um victory-settings.txt que esteja na pasta DELE. Por isso o launcher sempre abre o Darner com DARNER_HOME
/// apontando para a pasta que ele cuida: %LOCALAPPDATA%\darner-ldr, ou a escolhida em PASTAS (PortData). As VICTORY_*
/// também saem do ambiente (PortEnv): o Darner copiaria a VICTORY_HOME do Victory para a DARNER_HOME que faltasse.
///
/// Sem um terminal na entrada, o Darner pula calado o download do DLSS e do FSR 3 (offer_dlss/offer_fsr): o launcher
/// roda "darner.exe get-dlss" (e "get-fsr" quando o FSR 3 vai ser usado) antes do JOGAR, uma vez.
/// </summary>
public static class Darner
{
    public const string Key = "darner";
    public const string Folder = "darner";
    public const string ExeName = "darner.exe";

    /// <summary>A pasta padrão do Darner pelo launcher: não a %LOCALAPPDATA%\darner (veja acima).</summary>
    public const string DefaultFolder = "darner-ldr";

    public static string DefaultHome =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DefaultFolder);

    /// <summary>A pasta do Darner: a DARNER_HOME (a escolhida em PASTAS) ou %LOCALAPPDATA%\darner-ldr.</summary>
    public static string Home
    {
        get
        {
            var home = Environment.GetEnvironmentVariable("DARNER_HOME");
            return !string.IsNullOrWhiteSpace(home) ? home : DefaultHome;
        }
    }

    /// <summary>Onde ficam os saves (data\&lt;id do jogo&gt;\saves) e o crashes.log.</summary>
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    /// <summary>darner-play-&lt;data&gt;-&lt;hora&gt;-&lt;pid&gt;.log (os dez mais novos).</summary>
    public static string LogDir => Path.Combine(Home, "logs");

    /// <summary>Onde o "get-dlss" põe os arquivos da NVIDIA (nvidia_home no play.rs) e onde o "play" procura.</summary>
    public static string StreamlineDir => Path.Combine(Home, "nvidia-sdk", "Streamline", "bin", "x64");
    /// <summary>Onde o "get-fsr" põe o FSR 3 da AMD (amd_home no play.rs).</summary>
    public static string FidelityFxDir => Path.Combine(Home, "amd-fidelityfx");

    public static bool HasDlss => File.Exists(Path.Combine(StreamlineDir, "sl.interposer.dll"));
    public static bool HasFsr =>
        File.Exists(Path.Combine(FidelityFxDir, "amd_fidelityfx_loader_dx12.dll"))
        && File.Exists(Path.Combine(FidelityFxDir, "amd_fidelityfx_framegeneration_dx12.dll"));

    /// <summary>O darner.exe instalado (o que o launcher guardou ao instalar, ou procurado na pasta dele).</summary>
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

    /// <summary>
    /// As variáveis de sempre: nada das VICTORY_*, SIXMOON_*... dos outros ports e sempre a DARNER_HOME (a pasta do
    /// launcher), para o Darner nunca levar a %LOCALAPPDATA%\victory do Victory NVIDIA.
    /// </summary>
    public static ProcessStartInfo With(ProcessStartInfo psi)
    {
        PortEnv.Clean(psi, Key);
        var home = Home;
        Directory.CreateDirectory(home);
        psi.Environment["DARNER_HOME"] = home;
        return psi;
    }

    /// <summary>JOGAR: "darner.exe play &lt;game_scarlett_master.exe&gt;" (as escolhas vêm do darner-settings.txt).</summary>
    public static ProcessStartInfo PlayInfo(string exe, string gameExe)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(gameExe);
        return With(psi);
    }

    /// <summary>
    /// PRÉ-COMPILAR: "darner.exe preload &lt;jogo&gt; --all --jobs N", o mesmo que o PRELOAD SHADERS do F1 dele roda por
    /// baixo da janela dele (preload_ui.rs): traduz os shaders, monta todos os pipelines que as partidas anteriores
    /// criaram e guarda na biblioteca. Sozinho ele lê o darner-settings.txt (apply_defaults), então a chave do cache é a
    /// mesma do JOGAR. Parado, continua de onde estava.
    /// </summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game)
    {
        var jobs = PreloadGuard.Jobs().ToString(); // pela RAM do PC
        var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
        psi.ArgumentList.Add("preload");
        psi.ArgumentList.Add(game.TrimEnd('\\', '/'));
        psi.ArgumentList.Add("--all");
        psi.ArgumentList.Add("--jobs");
        psi.ArgumentList.Add(jobs);
        return [With(psi)];
    }

    /// <summary>"darner.exe get-dlss" ou "get-fsr": baixa da NVIDIA / da AMD para a pasta dele (o PowerShell dele, sem janela).</summary>
    public static ProcessStartInfo FetchInfo(string exe, string command)
    {
        var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
        psi.ArgumentList.Add(command);
        return With(psi);
    }

    /// <summary>
    /// Precisa do DLSS da NVIDIA: o DLSS ou a geração de quadros do DLSS ligados (o padrão do Darner é o DLSS em Quality).
    /// Sem nenhum arquivo, o Darner roda com o upscaling do próprio jogo.
    /// </summary>
    public static bool NeedsDlss(IReadOnlyDictionary<string, string> c) =>
        c.GetValueOrDefault("DARNER_MENU_DLSS") != "off"
        || (c.GetValueOrDefault("DARNER_MENU_FRAMEGEN", "0") != "0" && c.GetValueOrDefault("DARNER_MENU_FG_TYPE") is not ("fsr" or "fsr4"));

    /// <summary>
    /// Precisa do FSR 3 da AMD: geração de quadros ligada e o FSR escolhido, ou uma placa sem a geração de quadros do DLSS
    /// (ela precisa de RTX 40 ou mais nova; nas outras o Darner usa a do FSR 3, como offer_fsr pergunta).
    /// </summary>
    public static bool NeedsFsr(IReadOnlyDictionary<string, string> c, string gpu)
    {
        if (c.GetValueOrDefault("DARNER_MENU_FRAMEGEN", "0") == "0") return false;
        if (c.GetValueOrDefault("DARNER_MENU_FG_TYPE") is "fsr" or "fsr4") return true;
        return !System.Text.RegularExpressions.Regex.IsMatch(gpu, @"RTX\s*(PRO\s*)?[4-9]\d{2,3}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
}

/// <summary>
/// Lê e grava o mesmo arquivo que o menu F1 do Darner usa: darner-settings.txt na pasta do Darner. Só as escolhas do
/// jogador (as que a pergunta de versão do Darner nunca tira); as opções e os valores são os do F1 dele
/// (ITEMS em crates\darner-gpu\src\host\menu.rs), e o primeiro valor de cada uma é o padrão dele. As outras (luz,
/// painel por partes, teclas, as chaves avançadas) continuam só no F1, dentro do jogo.
/// </summary>
public static class DarnerSettings
{
    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static string FilePath => Path.Combine(Darner.Home, "darner-settings.txt");

    private static readonly SettingsFile File = new(() => FilePath, "DARNER_");

    public static readonly VictoryOption[] Options =
    [
        new("DARNER_MENU_CONSOLE", "Perfil de console", "Series S é mais leve e mais suave na imagem.",
            [("series-x", "Series X"), ("series-s", "Series S (mais rápido)")], Section: "IMAGEM"),
        new("DARNER_MENU_RES", "Resolução (Series X)", "Tamanho da imagem no perfil Series X.",
            [("1440", "2560x1440"), ("1080to1440", "1080p → 1440p"), ("4k", "3840x2160")],
            OnlyWhenVar: "DARNER_MENU_CONSOLE", OnlyWhenValue: "series-x"),
        // sem 1080 no Series S: com a cena em 1920x1080 o jogo fecha nas telas de abertura (S_MODES no menu.rs)
        new("DARNER_MENU_S_RES", "Resolução (Series S)", "Fora de 720 precisa de DLSS ligado.",
            [("720", "1280x720 (do jogo)"), ("626", "1113x626"), ("540", "960x540"), ("360", "640x360 (mais rápido)")],
            OnlyWhenVar: "DARNER_MENU_CONSOLE", OnlyWhenValue: "series-s"),
        new("DARNER_MENU_DLSS", "DLSS", "Qualidade do upscaling da NVIDIA. Desligado usa o do próprio jogo. No Series S, o DLAA fecha o jogo: use outro modo.",
            [("quality", "Quality"), ("balanced", "Balanced"), ("performance", "Performance"), ("ultraperformance", "Ultra Performance"),
             ("dlaa", "DLAA (nativo)"), ("off", "Desligado")]),
        new("DARNER_DLSS_PRESET", "Modelo do DLSS", "Padrão: o que vem com o jogo. Automático: o que a NVIDIA recomenda para cada modo (M no Performance, L no Ultra Performance, K nos outros). Imagem estranha? Volte ao Padrão.",
            [("", "Padrão"), ("auto", "Automático (pelo modo)"), ("k", "K"), ("j", "J"), ("m", "M"), ("l", "L")]),
        new("DARNER_MENU_RT", "Ray tracing", "Desligado é o padrão e o mais rápido. Software: o do próprio jogo, nos shaders. Hardware: os núcleos de ray tracing da placa (em teste).",
            [("off", "Desligado"), ("software", "Software"), ("hardware", "Hardware (em teste)")]),
        new("DARNER_MENU_FRAMEGEN", "Geração de quadros", "Acima de 2x precisa de RTX 50. RTX 20/30 e outras: no máximo 2x (FSR 3).",
            [("0", "Desligada"), ("2", "2x"), ("3", "3x"), ("4", "4x"), ("5", "5x"), ("6", "6x (máximo)")], Section: "DESEMPENHO"),
        new("DARNER_MENU_FG_TYPE", "Tipo de geração de quadros", "AUTO: DLSS se a placa tiver, senão FSR 3.",
            [("auto", "Automático"), ("dlss", "DLSS"), ("fsr", "FSR 3 (placas antigas)"), ("fsr4", "FSR 4 (experimental)")]),
        new("DARNER_MFG_UNLOCKER", "MFG Unlocker (mod, RTX 20/30)", "Mod de terceiros, não suportado pela NVIDIA. Se o jogo falhar, desligue.", OffOn),
        new("DARNER_MENU_FPS", "Limite de FPS", "30 é o limite original do jogo.",
            [("1000", "Sem limite"), ("120", "120"), ("60", "60"), ("30", "30 (do jogo)")]),
        new("DARNER_TEXTURE_QUALITY", "Qualidade das texturas", "Abaixo de Completa, as texturas grandes perdem o maior nível: usam menos memória de vídeo.",
            [("", "Completa"), ("high", "Alta"), ("medium", "Média"), ("half", "Metade"), ("low", "Baixa (um quarto)")]),
        new("DARNER_VRAM_BUDGET_MB", "Limite de memória de vídeo", "Automático serve para quase todos. Um limite menor ajuda placas com pouca memória de vídeo a não travar.",
            [("", "Automático"), ("4096", "4 GB"), ("6144", "6 GB"), ("8192", "8 GB"), ("10240", "10 GB"), ("12288", "12 GB")]),
        new("DARNER_CONTROLS", "Controles", "Automático: controle e teclado juntos. Teclado: só mouse e teclado. Controle: só o controle. DualSense: o controle do PS5 direto.",
            [("", "Automático"), ("keyboard", "Teclado"), ("gamepad", "Controle"), ("dualsense", "DualSense (nativo)")], Section: "CONTROLES"),
        new("DARNER_MNK", "Mouse e teclado", "Teclas e sensibilidade no bindings.ini (na mesma pasta das configurações).", OffOn),
        new("DARNER_MOUSE_CAPTURE", "Prender o mouse na janela", "", OffOn),
        new("DARNER_IME_ENGLISH", "Teclado em inglês", "", OffOn),
        new("DARNER_FULLSCREEN", "Tela cheia (sem borda)", "", OffOn, Section: "SISTEMA"),
        new("DARNER_FPS_LINE", "FPS no topo da tela", "", [("1", "Ligado"), ("0", "Desligado")]),
        new("DARNER_PANEL", "Painel de estatísticas (F3)", "Também abre e fecha com F3 no jogo.", [("0", "Desligado"), ("1", "Ligado")]),
    ];

    /// <summary>Valor atual de cada opção, como o Darner vai usar ao iniciar: o do arquivo ou o padrão dele.</summary>
    public static Dictionary<string, string> Current()
    {
        var file = File.Read().ToDictionary(p => p.Key, p => p.Value);
        return Options.ToDictionary(o => o.Var,
            o => file.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : o.Values[0].Value);
    }

    /// <summary>Grava só o que mudou, mantendo as opções avançadas do F1 (e a linha da versão do arquivo).</summary>
    public static void Save(IReadOnlyDictionary<string, string> changed) => File.Save(changed);

    /// <summary>Volta tudo ao padrão do Darner (apaga o arquivo, como diz o README dele).</summary>
    public static void Reset() => File.Reset();
}
