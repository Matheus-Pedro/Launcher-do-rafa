namespace LauncherDoRafa;

/// <summary>
/// sixmoon (srmooon/sixmoon): o sixmoon.exe fica em &lt;pasta do jogo&gt;\sixmoon e abre o jogo com
/// "sixmoon.exe play &lt;game_scarlett_master.exe&gt;". Saves, logs, cache e configurações ficam em
/// %SIXMOON_HOME% ou %LOCALAPPDATA%\sixmoon. Vem da mesma base do Victory (foxhound): o arquivo de
/// configurações e a pré-compilação dos shaders funcionam do mesmo jeito.
/// </summary>
public static class Sixmoon
{
    /// <summary>A pasta do sixmoon: %SIXMOON_HOME% ou %LOCALAPPDATA%\sixmoon (home() em play.rs).</summary>
    public static string Home
    {
        get
        {
            var home = Environment.GetEnvironmentVariable("SIXMOON_HOME");
            return !string.IsNullOrWhiteSpace(home)
                ? home
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "sixmoon");
        }
    }

    /// <summary>Onde ficam os saves (data\&lt;id do jogo&gt;\saves).</summary>
    public static string DataDir => Path.Combine(Home, "data");
}

/// <summary>
/// Lê e grava o mesmo arquivo que o menu F1 do sixmoon usa: sixmoon-settings.txt na pasta do sixmoon.
/// As opções e os valores são os do F1 (ITEMS em crates/sixmoon-gpu/src/host/menu.rs); o primeiro valor de
/// cada uma é o padrão dele. As outras (luz, velocidade, teclas) continuam só no F1, dentro do jogo.
/// </summary>
public static class SixmoonSettings
{
    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static string FilePath => Path.Combine(Sixmoon.Home, "sixmoon-settings.txt");

    private static readonly SettingsFile File = new(() => FilePath, "SIXMOON_");

    public static readonly VictoryOption[] Options =
    [
        new("SIXMOON_MENU_DLSS", "DLSS", "Qualidade do upscaling da NVIDIA. OFF usa o do próprio jogo.",
            [("quality", "Quality"), ("balanced", "Balanced"), ("performance", "Performance"), ("ultraperformance", "Ultra Performance"),
             ("dlaa", "DLAA (nativo)"), ("off", "Desligado")], Section: "IMAGEM"),
        new("SIXMOON_DLSS_PRESET", "Modelo do DLSS", "Padrão: a NVIDIA escolhe. K: bom em qualquer RTX. M: mais nítido (Performance, RTX 40/50). L: para Ultra Performance (RTX 50). Imagem estranha? Volte ao Padrão.",
            [("", "Padrão"), ("k", "K"), ("j", "J"), ("m", "M"), ("l", "L")]),
        new("SIXMOON_MENU_FRAMEGEN", "Geração de quadros", "Acima de 2x precisa de RTX 50. Dinâmico: a placa escolhe quantos gerar para chegar na taxa do monitor (RTX 50).",
            [("0", "Desligada"), ("2", "2x"), ("3", "3x"), ("4", "4x"), ("5", "5x"), ("6", "6x (máximo)"), ("7", "Dinâmico (RTX 50)")]),
        new("SIXMOON_MENU_FG_TYPE", "Tipo de geração de quadros", "AUTO: DLSS se a placa tiver, senão FSR 3.",
            [("auto", "Automático"), ("dlss", "DLSS"), ("fsr", "FSR 3 (placas antigas)")]),
        new("SIXMOON_MENU_FPS", "Limite de FPS", "30 é o limite original do jogo.",
            [("1000", "Sem limite"), ("120", "120"), ("60", "60"), ("30", "30 (do jogo)")]),
        new("SIXMOON_MENU_CONSOLE", "Perfil de console", "Series S é mais leve e mais suave na imagem.",
            [("series-x", "Series X"), ("series-s", "Series S (mais rápido)")]),
        new("SIXMOON_MENU_RES", "Resolução (Series X)", "Tamanho da imagem no perfil Series X.",
            [("1440", "2560x1440"), ("1080to1440", "1080p → 1440p"), ("4k", "3840x2160")],
            OnlyWhenVar: "SIXMOON_MENU_CONSOLE", OnlyWhenValue: "series-x"),
        new("SIXMOON_MFG_UNLOCKER", "MFG Unlocker (mod, RTX 20/30)", "Mod de terceiros, não suportado pela NVIDIA. Se o jogo falhar, desligue.", OffOn),
        new("SIXMOON_LEAN", "Economizar memória", "Usa bem menos RAM (de 21 para 16 a 17 GB) com os mesmos fps. Ligue com 16 a 32 GB de RAM. Melhor com o Resizable BAR ligado.",
            OffOn, Section: "DESEMPENHO"),
        new("SIXMOON_MOUSE_LOOK", "Mouse na câmera", "O mouse gira a câmera; botão esquerdo atira e o direito mira. As teclas mudam no F1, CONTROLES.",
            [("", "Desligado"), ("1", "Normal"), ("0.5", "Lento"), ("2", "Rápido")], Section: "CONTROLES"),
        new("SIXMOON_MNK", "Mouse e teclado", "No sixmoon 1.x, com ele ligado o controle só funciona no F1. Com um controle de Xbox conectado, o launcher desliga sozinho.", OffOn),
        new("SIXMOON_MOUSE_CAPTURE", "Prender o mouse na janela", "", OffOn),
        new("SIXMOON_FULLSCREEN", "Tela cheia (sem borda)", "", OffOn, Section: "SISTEMA"),
        new("SIXMOON_FPS_LINE", "FPS no topo da tela", "", [("0", "Desligado"), ("1", "Ligado")]),
        new("SIXMOON_PANEL", "Painel de estatísticas (F3)", "Também abre e fecha com F3 no jogo.", [("0", "Desligado"), ("1", "Ligado")]),
        new("SIXMOON_NOTICE", "Aviso no início", "O texto sobre a placa e a geração de quadros nos primeiros 30 segundos do jogo.",
            [("", "Ligado"), ("0", "Desligado")]),
        new("SIXMOON_IME_ENGLISH", "Teclado em inglês", "", OffOn),
    ];

    /// <summary>Valor atual de cada opção, como o sixmoon vai usar ao iniciar: o do arquivo ou o padrão dele.</summary>
    public static Dictionary<string, string> Current()
    {
        var file = File.Read().ToDictionary(p => p.Key, p => p.Value);
        return Options.ToDictionary(o => o.Var,
            o => file.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : o.Values[0].Value);
    }

    /// <summary>Grava só o que mudou, mantendo as opções avançadas do F1.</summary>
    public static void Save(IReadOnlyDictionary<string, string> changed) => File.Save(changed);

    /// <summary>Volta tudo ao padrão do sixmoon (apaga o arquivo; a configuração recomendada dele pergunta de novo).</summary>
    public static void Reset() => File.Reset();

    /// <summary>O SIXMOON_MNK gravado agora ("1" = mouse e teclado ligado).</summary>
    public static string Mnk() => File.Read().LastOrDefault(p => p.Key == "SIXMOON_MNK").Value ?? "";
}
