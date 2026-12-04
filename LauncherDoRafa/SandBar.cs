using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// SandBar (github.com/SandBar-developer/VIctory-SandBar): fork do VIctory NVIDIA (o de trustno1-coder, sobre o foxhound)
/// com outro jeito de guardar a memória do jogo: a memória do console fica direto na memória da placa pela Resizable BAR
/// (os "card pools", heaps de upload da GPU do Direct3D 12), em vez de ser copiada para lá a cada quadro. Código aberto
/// (GPL-3.0-or-later). Pede Windows 11 24H2 ou mais novo, uma GeForce RTX 30 ou mais nova e a Resizable BAR ligada; sem
/// isso ele roda igual, só sem os card pools (um pouco mais lento), e avisa numa janela ao abrir.
///
/// O zip deles traz o victory.exe compilado no PC do autor: o workflow build-sandbar.yml compila o victory.exe do código
/// publicado (a tag mais nova deles) e publica aqui como "sandbar-&lt;tag deles&gt;", com o D3D12Core.dll do Agility SDK
/// 1.614.1 (pasta D3D12, para o Windows 10) e as DLLs do FSR 3 da AMD (pasta fidelityfx, a geração de quadros das RTX 20
/// e 30), os mesmos arquivos e hashes que os scripts deles baixam. Fica em &lt;pasta do jogo&gt;\sandbar.
///
/// O launcher abre o victory.exe direto, como o "victory.exe play" que o README deles ensina:
///   play "&lt;jogo&gt;\game_scarlett_master.exe"     (JOGAR)
///   preload "&lt;jogo&gt;" --jobs N                 (PRÉ-COMPILAR: o mesmo do "PRELOAD SHADERS" do F1 dele)
/// O "play" apaga as VICTORY_* do ambiente (menos as de pasta e poucas outras) e lê as escolhas do sandbar-settings.txt,
/// o arquivo do menu F1 dele, que vale mais que a linha de comando. O CONFIGURAR do launcher edita esse mesmo arquivo:
/// os dois ficam sempre iguais (como no Whiplash NVIDIA).
///
/// Saves, cache, logs e o Streamline ficam em %LOCALAPPDATA%\victory-sandbar (VICTORY_HOME): o padrão dele,
/// %LOCALAPPDATA%\victory, é o mesmo do Victory NVIDIA, e um apagaria o cache (e mexeria nos saves) do outro.
/// </summary>
public static class SandBar
{
    public const string Key = "sandbar";
    public const string Folder = "sandbar";
    public const string ExeName = "victory.exe";

    /// <summary>A pasta dele: %LOCALAPPDATA%\victory-sandbar (VICTORY_HOME).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory-sandbar");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    /// <summary>O log de cada partida (victory-sandbar-play-&lt;hora&gt;-&lt;pid&gt;.log) e o crashes.log, lado a lado.</summary>
    public static string LogDir => Path.Combine(Home, "logs");
    public const string LogPattern = "victory-sandbar-play-*.log";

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

    // ---- as opções do CONFIGURAR (as linhas do F1 dele, no sandbar-settings.txt)

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static readonly VictoryOption[] Options =
    [
        new("VICTORY_MENU_DLSS", "DLSS", "O upscaler da NVIDIA no lugar do do jogo (o launcher baixa os arquivos da NVIDIA quando precisa). DLAA é a melhor imagem; Desempenho, o mais leve.",
            [("", "Qualidade (padrão)"), ("balanced", "Equilibrado"), ("performance", "Desempenho"), ("ultraperformance", "Ultra desempenho"), ("dlaa", "DLAA"), ("off", "Desligado (o do jogo)")], Section: "IMAGEM"),
        new("VICTORY_MENU_CONSOLE", "Perfil do console", "O Series X tem mais detalhe e pede uma placa de 10 GB ou mais. O Series S desenha menor: mais rápido, para placas de 8 GB.",
            [("", "Series X (padrão)"), ("series-s", "Series S (mais leve)")]),
        new("VICTORY_MENU_RES", "Resolução", "Só no Series X: o tamanho que o jogo desenha. 1080p → 1440p desenha em 1080p e mostra em 1440p (mais leve). 4K pesa bem mais e usa muito mais memória de vídeo.",
            [("", "1440p (padrão)"), ("1080to1440", "1080p → 1440p"), ("4k", "4K")], OnlyWhenVar: "VICTORY_MENU_CONSOLE", OnlyWhenValue: ""),
        new("VICTORY_MENU_RT", "Ray tracing", "A luz, as sombras e os reflexos do próprio jogo. Pesa muito na placa; desligado, uma luz estimada faz o papel dele. Por hardware ainda está em teste.",
            [("", "Desligado (padrão)"), ("software", "Por software (pesado)"), ("hardware", "Por hardware (em teste)")]),
        new("VICTORY_MENU_FRAMEGEN", "Geração de quadros", "Quadros gerados entre os do jogo: mostra mais quadros, o jogo responde no ritmo de antes. Nas RTX 20 e 30 usa o FSR 3 da AMD (2x); 3x a 6x, só nas RTX 50.",
            [("", "Desligada (padrão)"), ("2", "2x"), ("3", "3x (RTX 50)"), ("4", "4x (RTX 50)"), ("5", "5x (RTX 50)"), ("6", "6x (RTX 50)")], Section: "DESEMPENHO"),
        new("VICTORY_MENU_FG_TYPE", "Geração de quadros feita pelo", "Automático usa a do DLSS nas RTX 40 e mais novas e a do FSR 3 da AMD nas outras (no máximo 2x; precisa do DLSS ligado).",
            [("", "Automático (padrão)"), ("dlss", "DLSS"), ("fsr", "FSR 3 da AMD")]),
        new("VICTORY_MENU_FPS", "Limite de FPS", "30 é o ritmo do jogo. Um limite que o PC sempre alcança deixa o ritmo mais estável. Sem limite é o padrão do SandBar.",
            [("", "Sem limite (padrão)"), ("120", "120"), ("60", "60"), ("30", "30 (o do jogo)")]),
        new("VICTORY_CARD_POOLS", "Memória do jogo na placa (Resizable BAR)", "O que o SandBar tem de diferente: precisa de Windows 11 24H2, RTX 30 ou mais nova e a Resizable BAR ligada na BIOS. Sem isso ele avisa numa janela a cada abertura e segue sem. Desligar tira o aviso, e é o primeiro teste se o jogo cair.",
            [("", "Automática (padrão)"), ("0", "Desligada")], Section: "MEMÓRIA"),
        new("VICTORY_VRAM_BUDGET_MB", "Limite da memória de vídeo", "O máximo da memória da placa que o jogo tenta usar. Um pouco abaixo do tamanho da placa ajuda se trava ou cai por falta de memória com outros programas abertos.",
            [("", "Automático (padrão)"), ("4096", "4 GB"), ("6144", "6 GB"), ("8192", "8 GB"), ("10240", "10 GB"), ("12288", "12 GB")]),
        new("VICTORY_FULLSCREEN", "Tela cheia sem borda", "Uma janela sem borda do tamanho da tela no lugar da janela comum.", OffOn, Section: "TELA"),
        new("VICTORY_MNK", "Mouse e teclado", "Joga no mouse e teclado, com as teclas na tela. As teclas ficam no bindings.ini dele. Ligado, o controle não é lido.",
            OffOn, Section: "CONTROLES"),
    ];

    public static string SettingsFilePath => Path.Combine(Home, "sandbar-settings.txt");
    private static readonly SettingsFile File_ = new(() => SettingsFilePath, "VICTORY_");

    /// <summary>Os padrões dele por extenso (o arquivo vale mais que a linha de comando): na tela contam como o padrão (vazio).</summary>
    private static readonly Dictionary<string, string> Defaults = new()
    {
        ["VICTORY_MENU_DLSS"] = "quality", ["VICTORY_MENU_CONSOLE"] = "series-x", ["VICTORY_MENU_RES"] = "1440", ["VICTORY_MENU_RT"] = "off",
        ["VICTORY_MENU_FRAMEGEN"] = "0", ["VICTORY_MENU_FG_TYPE"] = "auto", ["VICTORY_MENU_FPS"] = "1000",
    };

    /// <summary>As linhas da imagem: mudar uma pelo launcher tira a predefinição do F1 (como o próprio F1 faz).</summary>
    private static readonly string[] PictureRows = ["VICTORY_MENU_DLSS", "VICTORY_MENU_CONSOLE", "VICTORY_MENU_RES", "VICTORY_MENU_RT"];

    public static Dictionary<string, string> Current()
    {
        var saved = File_.Read().ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        var cur = Options.ToDictionary(o => o.Var, o => saved.GetValueOrDefault(o.Var, ""));
        foreach (var (k, v) in Defaults) if (cur[k] == v) cur[k] = "";
        if (cur["VICTORY_MENU_FRAMEGEN"] == "1") cur["VICTORY_MENU_FRAMEGEN"] = "2"; // um arquivo antigo: 1 = 2x
        return cur;
    }

    public static void Save(IReadOnlyDictionary<string, string> changed)
    {
        var c = changed.ToDictionary(p => p.Key, p => p.Value);
        foreach (var (k, v) in Defaults) if (c.TryGetValue(k, out var x) && x == "") c[k] = v;
        if (PictureRows.Any(c.ContainsKey))
        {
            // a predefinição do F1 (a ULTRA PERFORMANCE passa por cima das linhas) volta a "personalizada"
            c["VICTORY_MENU_PRESET"] = "custom";
            // no Series S quem manda no DLSS é o tamanho da imagem (VICTORY_MENU_S_RES): fica junto com o modo escolhido
            var dlss = c.GetValueOrDefault("VICTORY_MENU_DLSS") ?? File_.Read().LastOrDefault(p => p.Key == "VICTORY_MENU_DLSS").Value ?? "quality";
            c["VICTORY_MENU_S_RES"] = dlss switch { "balanced" => "626", "performance" => "540", "ultraperformance" => "360", _ => "720" };
        }
        Directory.CreateDirectory(Home);
        File_.Save(c);
    }

    public static void Reset() => File_.Reset();

    /// <summary>Onde o launcher põe o Streamline da NVIDIA: o mesmo lugar onde o "victory.exe get-dlss" dele põe.</summary>
    public static string StreamlineDir => Path.Combine(Home, "nvidia-sdk", "Streamline", "bin", "x64");

    // ---- abrir

    /// <summary>As variáveis de sempre: nada de VICTORY_* de fora, e as pastas só dele (o "play" mantém estas).</summary>
    private static ProcessStartInfo With(ProcessStartInfo psi, string exe, string game)
    {
        PortEnv.Clean(psi, Key); // nem a VICTORY_HOME do Victory NVIDIA
        Directory.CreateDirectory(Home);
        psi.Environment["VICTORY_HOME"] = Home;
        psi.Environment["VICTORY_GAME_DIR"] = game.TrimEnd('\\', '/');
        if (Streamline.InstalledIn(StreamlineDir)) psi.Environment["VICTORY_STREAMLINE_DIR"] = StreamlineDir;
        var ffx = Path.Combine(Path.GetDirectoryName(exe)!, "fidelityfx");
        if (Directory.Exists(ffx)) psi.Environment["VICTORY_FIDELITYFX_DIR"] = ffx;
        return psi;
    }

    /// <summary>JOGAR: "play &lt;jogo&gt;\game_scarlett_master.exe" (as escolhas vêm do sandbar-settings.txt).</summary>
    public static ProcessStartInfo PlayInfo(string exe, string game)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        return With(psi, exe, game);
    }

    /// <summary>PRÉ-COMPILAR: "preload &lt;jogo&gt;" (o mesmo do "PRELOAD SHADERS" do F1 dele; parado, continua de onde estava).</summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game)
    {
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
        var psi = ShaderPreload.Embedded(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! });
        psi.ArgumentList.Add("preload");
        psi.ArgumentList.Add(game.TrimEnd('\\', '/'));
        psi.ArgumentList.Add("--jobs");
        psi.ArgumentList.Add(jobs);
        return [With(psi, exe, game)];
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings() =>
        Current().ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}
