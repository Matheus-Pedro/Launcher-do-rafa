namespace LauncherDoRafa;

/// <summary>
/// As opções do VIctory AMD e do foxhound no CONFIGURAR do launcher (antes abria a janela de cada um, a do VIctory AMD
/// junto com um terminal). Os valores são exatamente os que os launchers deles gravam (jaxe.ini do jaxe.ps1, antes victory.ini do VIctory.ps1;
/// launcher.ini do Foxhound.exe), então as duas janelas continuam lendo o mesmo e a do port segue para o avançado.
/// </summary>
public static class VamdSettings
{
    private static readonly (string, string)[] OffOn = [("Off", "Desligado"), ("On", "Ligado")];

    /// <summary>Os padrões do jaxe.ps1 ($Defaults, os mesmos do VIctory.ps1).</summary>
    public static readonly Dictionary<string, string> Defaults = new()
    {
        ["Quality"] = "Auto", ["Resolution"] = "Auto", ["Console"] = "Auto", ["FrameRate"] = "Locked 30", ["RayTracing"] = "Off",
        ["Window"] = "Borderless", ["Overlay"] = "Off", ["Mouse"] = "On", ["Performance"] = "Off", ["Upscaler"] = "Auto",
        ["UpscaleQuality"] = "Performance", ["FrameGen"] = "Off", ["Precompile"] = "On", ["Ultrawide"] = "Off", ["SkipIntro"] = "Off",
        ["WorldDetail"] = "Performance",
    };

    public static readonly VictoryOption[] Options =
    [
        new("Quality", "Qualidade", "Automática escolhe pela sua placa, pela memória de vídeo e pela RAM.",
            [("Auto", "Automática (pela placa)"), ("High", "Alta"), ("Medium", "Média"), ("Low", "Baixa")], Section: "IMAGEM"),
        new("Console", "Perfil do console", "Series S (o Automático escolhe): recomendado, FPS mais firme e menos memória. Series X: mais detalhe, bem mais pesado (muitas vezes ~20 FPS).",
            [("Auto", "Automático"), ("Series S", "Series S"), ("Series X (heavier)", "Series X (mais pesado)")]),
        new("Resolution", "Resolução", "Automática: a do perfil (Series S 1080p, Series X 4K). Outro tamanho usa o mod VI-Ultrawide (baixado uma vez).",
            [("Auto", "Automática"), ("1080p", "1080p"), ("1440p", "1440p"), ("4K", "4K")]),
        new("Upscaler", "Upscaler", "FSR 4 / FSR 3: o do PC (mais nítido, precisa para a geração de quadros). Desligado: o do próprio jogo, que pode deixar rastros.",
            [("Auto", "Automático"), ("FSR 4", "FSR 4"), ("FSR 3", "FSR 3"), ("Off", "Desligado (o do jogo)")]),
        new("UpscaleQuality", "Qualidade do FSR", "De que tamanho a cena sai antes do FSR. No VIctory AMD vale também no Series S: Qualidade é o 720p do próprio jogo (o de antes), Equilibrado ~635p e Desempenho 540p (mais borrado, mais FPS). No Series X: Qualidade 1440p, Desempenho 1080p.",
            [("Performance", "Desempenho"), ("Balanced", "Equilibrado"), ("Quality", "Qualidade")]),
        new("WorldDetail", "Detalhe do mundo", "Até que distância prédios, árvores e chão ficam com o detalhe inteiro. Alto: como era antes desta opção existir. Desempenho: o detalhe cai mais perto, uns 10% mais FPS.",
            [("Performance", "Desempenho"), ("Balanced", "Equilibrado"), ("High", "Alto (o de antes)")]),
        new("FrameGen", "Geração de quadros", "Precisa do upscaler ligado. Dobra os quadros na tela, não a velocidade do jogo. Abaixo de uns 25 FPS de verdade borra o que se mexe.",
            [("Off", "Desligada"), ("Auto (newest for this card)", "Automática (a mais nova para a placa)"), ("FSR 3 FG", "FSR 3"), ("FSR 4 FG", "FSR 4")]),
        new("FrameRate", "Limite de FPS", "Travado em 30 é o ritmo do jogo e o mais estável.",
            [("Locked 30", "Travado em 30"), ("Uncapped (unstable)", "Sem limite (instável)")]),
        new("RayTracing", "Ray tracing", "Software: a luz do jogo calculada sem o ray tracing da placa. Mais pesado.",
            [("Off", "Desligado"), ("Software", "Software")]),
        new("Window", "Janela", "Sem borda ocupa a tela toda; janela com a barra de título.",
            [("Borderless", "Sem borda (tela cheia)"), ("Windowed", "Janela")], Section: "TELA"),
        new("Ultrawide", "Ultrawide", "Monitor mais largo que 16:9 (21:9, 32:9): o jogo no tamanho do monitor, com o FOV e o HUD certos (mod VI-Ultrawide). Pode quebrar o mapa do pause.", OffOn),
        new("Overlay", "Painel F3 ao abrir", "Mostra o painel de FPS e números já no começo (F3 liga e desliga no jogo).", OffOn),
        new("Mouse", "Mouse e teclado", "Mouse e teclado no jogo, inclusive no carro.", [("On", "Ligado"), ("Off", "Desligado")], Section: "OUTROS"),
        new("Performance", "Modo desempenho", "Menos memória de vídeo e RAM (texturas de no máximo 512 px). No Series X também desliga o FSR e a geração de quadros. Deixe desligado em placas de 16 GB e PCs com 32 GB.", OffOn),
        new("Precompile", "Compilar os shaders antes", "Antes de cada partida compila os shaders das partidas anteriores, para o jogo não travar. Um segundo quando nada mudou; minutos depois de uma atualização.",
            [("On", "Ligado"), ("Off", "Desligado")]),
        new("SkipIntro", "Pular os vídeos de abertura", "Passa rápido os vídeos do começo. As cenas do jogo continuam.", OffOn),
    ];

    public static Dictionary<string, string> Current(string dir)
    {
        var ini = VictoryAmd.ReadIni(dir);
        return Options.ToDictionary(o => o.Var, o => ini.TryGetValue(o.Var, out var v) && v.Length > 0
            ? Normalize(o, v) : Defaults.GetValueOrDefault(o.Var, o.Values[0].Value));
    }

    /// <summary>Como a janela dele: "FSR 4 (algo)" vale como "FSR 4" (o que vem antes do parêntese).</summary>
    private static string Normalize(VictoryOption o, string v)
    {
        if (o.Values.Any(x => x.Value == v)) return v;
        var bare = v.Split(" (")[0];
        return o.Values.FirstOrDefault(x => x.Value.Split(" (")[0] == bare).Value ?? v;
    }

    public static void Save(string dir, IReadOnlyDictionary<string, string> changed) => VictoryAmd.SetValues(dir, changed);

    public static void Reset(string dir) => VictoryAmd.SetValues(dir, Options.ToDictionary(o => o.Var, o => Defaults[o.Var]));

    /// <summary>
    /// A imagem de antes, uma vez. O VIctory AMD mudou dois padrões sem perguntar: a v2026.12.03 trouxe o "World detail"
    /// já em Desempenho (o detalhe do mundo cai mais perto) e a v2026.12.03.1 passou a usar a qualidade do FSR também no
    /// Series S, onde o padrão Desempenho renderiza de 540p (antes, os 720p do próprio jogo). O preset padrão do launcher
    /// ainda gravava Desempenho no FSR. Quem atualizou viu a imagem piorar ("cagou literal a qualidade", Discord 04/12).
    /// Aqui, quem está no padrão (as duas em Desempenho e o modo desempenho desligado) volta para Qualidade e Alto, como
    /// era. Quem ligou o modo desempenho, ou escolheu outra coisa, fica como está. Devolve se mudou.
    /// </summary>
    public static bool RestoreLook(string dir)
    {
        var now = Current(dir);
        if (now["Performance"] == "On" || now["UpscaleQuality"] != "Performance" || now["WorldDetail"] != "Performance") return false;
        Save(dir, new Dictionary<string, string> { ["UpscaleQuality"] = "Quality", ["WorldDetail"] = "High" });
        return true;
    }
}

public static class FoxhoundSettings
{
    public static readonly Dictionary<string, string> Defaults = new()
    {
        ["resolution"] = "1440", ["dlss"] = "balanced", ["framegen"] = "0", ["display"] = "fullscreen", ["vram"] = "auto",
        ["textures"] = "auto", ["water"] = "light", ["ambient"] = "0.8", ["fps"] = "title", ["profile"] = "1",
    };

    public static readonly VictoryOption[] Options =
    [
        new("resolution", "Resolução", "O perfil do console e o tamanho da imagem. 1440p no perfil Series X é o testado; para placas com menos de 12 GB, o Series S.",
            [("1080", "1080p (perfil Series S, mais leve)"), ("1440", "1440p (perfil Series X, testado)"), ("4k", "4K (perfil Series X)")], Section: "IMAGEM"),
        new("dlss", "DLSS", "Placas NVIDIA RTX. Precisa do Streamline da NVIDIA (o launcher oferece baixar). Cena menor = menos trabalho para a placa.",
            [("off", "Desligado (o do jogo)"), ("dlaa", "DLAA (cena inteira)"), ("quality", "Qualidade (67%)"), ("balanced", "Equilibrado (58%)"), ("performance", "Desempenho (50%)")]),
        new("framegen", "Geração de quadros", "DLSS Frame Generation: RTX 40 ou mais nova, com o DLSS ligado, o agendamento de GPU do Windows e tela cheia. 3x e 4x só nas RTX 50 (sem teste). FSR 3: qualquer placa.",
            [("0", "Desligada"), ("1", "Ligada (2x, precisa do DLSS)"), ("3", "3x (só RTX 50, sem teste)"), ("4", "4x (só RTX 50, sem teste)"), ("fsr", "AMD FSR 3 (2x)"), ("lossless", "Lossless Scaling (você abre)")]),
        new("fps", "Limite de FPS", "30 é o do jogo. 40 e 60 deixam mais suave, mas 60 ainda não é alcançado e já fez o jogo parar no primeiro carregamento com DLSS.",
            [("title", "30 (do jogo)"), ("40", "40 (experimental)"), ("60", "60 (irregular nas cenas pesadas)")]),
        new("display", "Tela", "Como a janela do jogo aparece.",
            [("fullscreen", "Tela cheia (sem borda)"), ("borderless", "Janela sem borda"), ("windowed", "Janela com barra de título")], Section: "TELA"),
        new("vram", "Limite de VRAM", "O máximo da memória da placa que ele usa. Automático: o que o Windows dá. Menos deixa memória para outros programas.",
            [("auto", "Automático"), ("6", "6 GB"), ("8", "8 GB"), ("10", "10 GB"), ("12", "12 GB"), ("16", "16 GB"), ("20", "20 GB"), ("24", "24 GB")], Section: "MEMÓRIA"),
        new("textures", "Texturas", "Tudo carregado: mais nítido. Sob demanda: menos memória, mas numa placa cheia as texturas ficam borradas ou somem.",
            [("auto", "Automático (tudo)"), ("sharp", "Tudo carregado (nítido)"), ("ondemand", "Sob demanda (menos VRAM)")]),
        new("water", "Água", "Com a luz da água podem aparecer manchas escuras perto de barcos e pessoas. Sem as manchas: água mais escura e mais rápida.",
            [("light", "Com a luz (pode ter manchas)"), ("nopatches", "Sem manchas (mais escura, mais rápida)")], Section: "LUZ"),
        new("ambient", "Áreas escuras", "Sem ray tracing, uma estimativa faz a luz indireta. Mais alto clareia salas e sombras.",
            [("0.6", "Mais escuras (0,6)"), ("0.8", "Como testado (0,8)"), ("1.0", "Mais claras (1,0)"), ("1.3", "Claras (1,3)"), ("1.6", "Bem claras (1,6)")]),
        new("profile", "Perfil", "Jogadores separados no mesmo PC: cada perfil tem os seus saves e as suas opções do jogo.",
            [("1", "Perfil 1 (os saves até agora)"), ("2", "Perfil 2"), ("3", "Perfil 3"), ("4", "Perfil 4")], Section: "OUTROS"),
    ];

    public static Dictionary<string, string> Current()
    {
        var ini = Foxhound.ReadIni();
        return Options.ToDictionary(o => o.Var, o => ini.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : Defaults[o.Var]);
    }

    public static void Save(IReadOnlyDictionary<string, string> changed) => Foxhound.SetValues(changed);

    public static void Reset() => Foxhound.SetValues(Defaults);

    /// <summary>A geração de quadros do DLSS (1, 3x, 4x): só roda com o DLSS ligado (Launcher.cs do foxhound).</summary>
    public static bool DlssFrameGen(string fg) => fg is "1" or "3" or "4";

    /// <summary>
    /// O que precisa mudar junto para a escolha valer (como a janela do foxhound faz): a geração de quadros do DLSS
    /// com o DLSS desligado liga o DLSS (Equilibrado); desligar o DLSS com ela ligada a desliga (senão ela ficava
    /// marcada e não rodava, sem aviso). null = nada a mudar; senão as mudanças e o porquê.
    /// </summary>
    public static (Dictionary<string, string> Also, string Why)? Fix(IReadOnlyDictionary<string, string> selected, IReadOnlyDictionary<string, string> changed)
    {
        var fg = selected.GetValueOrDefault("framegen", "0");
        var dlss = selected.GetValueOrDefault("dlss", "balanced");
        if (!DlssFrameGen(fg) || dlss != "off") return null;
        return changed.ContainsKey("dlss")
            ? (new() { ["framegen"] = "0" }, Tr.T("A geração de quadros do DLSS só roda com o DLSS ligado: ela foi desligada junto. Para gerar quadros sem DLSS, escolha AMD FSR 3."))
            : (new() { ["dlss"] = "balanced" }, Tr.T("A geração de quadros do DLSS precisa do DLSS: ele foi ligado no Equilibrado."));
    }
}
