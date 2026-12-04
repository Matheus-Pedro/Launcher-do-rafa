using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Donnie (github.com/RParagon/Donnie): o port do próprio Launcher do Rafa, GPL-3.0. É o sixmoon 1.1.7 (srmooon/sixmoon)
/// com outro nome: tudo o que era sixmoon virou donnie. O donnie.exe fica em &lt;pasta do jogo&gt;\donnie e abre o jogo
/// com "donnie.exe play &lt;game_scarlett_master.exe&gt;" (os mesmos comandos do sixmoon: play, warm, preload...). Saves,
/// logs, cache e configurações ficam em %DONNIE_HOME% ou %LOCALAPPDATA%\donnie, e as opções são as DONNIE_* (as
/// SIXMOON_* com o nome novo). Ele só abre pelo launcher: sem LAUNCHERDORAFA_DONNIE=1 no ambiente, recusa começar.
/// As releases saem no repositório dele como "donnie-v&lt;versão&gt;" (donnie-&lt;versão&gt;-windows.zip, o mesmo pacote do
/// sixmoon com o .exe renomeado).
/// </summary>
public static class Donnie
{
    public const string Key = "donnie";
    public const string Folder = "donnie";
    public const string ExeName = "donnie.exe";

    /// <summary>
    /// Donnie AMD (03/12/2026): o pacote do Donnie para placas AMD (a pasta amd/ do repositório: o jaxe AMD com o nome
    /// do Donnie). Para quem joga é o mesmo port Donnie, com a escolha NVIDIA ou AMD; por dentro funciona como o
    /// VIctory AMD (o donnie.ps1 com -NoGui e -Warm, o donnie.ini e as pastas data, cache e logs ao lado dele, em
    /// &lt;pasta do jogo&gt;\donnie-amd). As releases são "donnieamd-v&lt;versão&gt;" (sem o "donnie-" do começo das do
    /// NVIDIA, para uma nunca aparecer como versão da outra).
    /// </summary>
    public const string AmdKey = "donnieamd";
    public const string AmdFolder = "donnie-amd";

    /// <summary>A variável que deixa o donnie.exe abrir: o launcher põe em tudo o que abre com ele (JOGAR, pré-compilar).</summary>
    public const string Gate = "LAUNCHERDORAFA_DONNIE";

    /// <summary>A pasta do Donnie: %DONNIE_HOME% ou %LOCALAPPDATA%\donnie (o home() do sixmoon, com o nome novo).</summary>
    public static string Home
    {
        get
        {
            var home = Environment.GetEnvironmentVariable("DONNIE_HOME");
            return !string.IsNullOrWhiteSpace(home)
                ? home
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "donnie");
        }
    }

    /// <summary>Onde ficam os saves (data\&lt;id do jogo&gt;\saves).</summary>
    public static string DataDir => Path.Combine(Home, "data");

    public static string LogDir => Path.Combine(Home, "logs");

    /// <summary>Libera o donnie.exe neste processo (ele recusa abrir sem a variável). Depois do PortEnv.Clean.</summary>
    public static void Allow(ProcessStartInfo psi) => psi.Environment[Gate] = "1";
}

/// <summary>
/// Lê e grava o mesmo arquivo que o menu F1 do Donnie usa: donnie-settings.txt na pasta do Donnie. As opções e os
/// valores são os do F1: a lista vem do próprio donnie.exe (DonnieMenu), com todas as abas do F1; a lista fixa abaixo
/// só vale enquanto o Donnie não deu a dele (ainda não instalado, ou uma versão antiga).
/// </summary>
public static class DonnieSettings
{
    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static string FilePath => Path.Combine(Donnie.Home, "donnie-settings.txt");

    private static readonly SettingsFile File = new(() => FilePath, "DONNIE_");

    /// <summary>As opções do CONFIGURAR: as do F1 do donnie.exe instalado, ou a lista fixa.</summary>
    public static VictoryOption[] Options => DonnieMenu.Options ?? Fixed;

    private static readonly VictoryOption[] Fixed =
    [
        new("DONNIE_MENU_DLSS", "DLSS", "Qualidade do upscaling da NVIDIA. OFF usa o do próprio jogo.",
            [("quality", "Quality"), ("balanced", "Balanced"), ("performance", "Performance"), ("ultraperformance", "Ultra Performance"),
             ("dlaa", "DLAA (nativo)"), ("off", "Desligado")], Section: "IMAGEM"),
        new("DONNIE_DLSS_PRESET", "Modelo do DLSS", "Padrão: a NVIDIA escolhe. K: bom em qualquer RTX. M: mais nítido (Performance, RTX 40/50). L: para Ultra Performance (RTX 50). Imagem estranha? Volte ao Padrão.",
            [("", "Padrão"), ("k", "K"), ("j", "J"), ("m", "M"), ("l", "L")]),
        new("DONNIE_MENU_FRAMEGEN", "Geração de quadros", "Acima de 2x precisa de RTX 50. Dinâmico: a placa escolhe quantos gerar para chegar na taxa do monitor (RTX 50).",
            [("0", "Desligada"), ("2", "2x"), ("3", "3x"), ("4", "4x"), ("5", "5x"), ("6", "6x (máximo)"), ("7", "Dinâmico (RTX 50)")]),
        new("DONNIE_MENU_FG_TYPE", "Tipo de geração de quadros", "AUTO: DLSS se a placa tiver, senão FSR 3.",
            [("auto", "Automático"), ("dlss", "DLSS"), ("fsr", "FSR 3 (placas antigas)")]),
        new("DONNIE_MENU_FPS", "Limite de FPS", "30 é o limite original do jogo.",
            [("1000", "Sem limite"), ("120", "120"), ("60", "60"), ("30", "30 (do jogo)")]),
        new("DONNIE_MENU_CONSOLE", "Perfil de console", "Series S é mais leve e mais suave na imagem.",
            [("series-x", "Series X"), ("series-s", "Series S (mais rápido)")]),
        new("DONNIE_MENU_RES", "Resolução (Series X)", "Tamanho da imagem no perfil Series X.",
            [("1440", "2560x1440"), ("1080to1440", "1080p → 1440p"), ("4k", "3840x2160")],
            OnlyWhenVar: "DONNIE_MENU_CONSOLE", OnlyWhenValue: "series-x"),
        new("DONNIE_MFG_UNLOCKER", "MFG Unlocker (mod, RTX 20/30)", "Mod de terceiros, não suportado pela NVIDIA. Se o jogo falhar, desligue.", OffOn),
        // os níveis do Donnie 0.1.9 (antes desta lista do donnie.exe chegar: Donnie ainda não instalado)
        new("DONNIE_LEAN", "Economizar memória", "Menos RAM para o jogo. Automático (o padrão) escolhe pelo PC: nada com 48 GB de RAM ou mais, Baixo com placa de menos de 10 GB, Alto no resto.",
            [("", "Automático (padrão)"), ("0", "Desligado"), ("low", "Baixo"), ("1", "Médio"), ("high", "Alto")], Section: "DESEMPENHO"),
        new("DONNIE_MOUSE_LOOK", "Mouse na câmera", "O mouse gira a câmera; botão esquerdo atira e o direito mira. As teclas mudam no F1, CONTROLES.",
            [("", "Desligado"), ("1", "Normal"), ("0.5", "Lento"), ("2", "Rápido")], Section: "CONTROLES"),
        new("DONNIE_MNK", "Mouse e teclado", "O jogo também aceita mouse e teclado; o controle continua funcionando junto.", OffOn),
        new("DONNIE_MOUSE_CAPTURE", "Prender o mouse na janela", "", OffOn),
        new("DONNIE_FULLSCREEN", "Tela cheia (sem borda)", "", OffOn, Section: "SISTEMA"),
        new("DONNIE_FPS_LINE", "FPS no topo da tela", "", [("0", "Desligado"), ("1", "Ligado")]),
        new("DONNIE_PANEL", "Painel de estatísticas (F3)", "Também abre e fecha com F3 no jogo.", [("0", "Desligado"), ("1", "Ligado")]),
        new("DONNIE_NOTICE", "Aviso no início", "O texto sobre a placa e a geração de quadros nos primeiros 30 segundos do jogo.",
            [("", "Ligado"), ("0", "Desligado")]),
        new("DONNIE_IME_ENGLISH", "Teclado em inglês", "", OffOn),
    ];

    /// <summary>Valor atual de cada opção, como o Donnie vai usar ao iniciar: o do arquivo ou o padrão dele.</summary>
    public static Dictionary<string, string> Current()
    {
        var file = File.Read().ToDictionary(p => p.Key, p => p.Value);
        return Options.ToDictionary(o => o.Var,
            o => file.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : o.Values[0].Value);
    }

    /// <summary>
    /// Grava só o que mudou, mantendo as opções avançadas do F1. Uma opção das abas que o modo do F1 trava (imagem,
    /// luz, velocidade) mudada aqui volta o modo a Personalizado, como no F1: senão o F1 seguiria dizendo
    /// "Equilibrado" com valores que não são os dele.
    /// </summary>
    public static void Save(IReadOnlyDictionary<string, string> changed)
    {
        if (changed.Keys.Any(DonnieMenu.LockedByMode) && File.Read().LastOrDefault(p => p.Key == DonnieMenu.ModeVar).Value is { Length: > 0 })
            changed = new Dictionary<string, string>(changed) { [DonnieMenu.ModeVar] = "" };
        File.Save(changed);
    }

    /// <summary>Volta tudo ao padrão do Donnie (apaga o arquivo; a configuração recomendada dele pergunta de novo).</summary>
    public static void Reset() => File.Reset();

    /// <summary>O DONNIE_MNK gravado agora ("1" = mouse e teclado ligado).</summary>
    public static string Mnk() => File.Read().LastOrDefault(p => p.Key == "DONNIE_MNK").Value ?? "";
}
