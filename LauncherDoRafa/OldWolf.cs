using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Old Wolf (github.com/bymsec/victory-rx580): fork do VIctory (sobre o de Simo, @Nharzallah) feito para placas sem
/// mesh shaders, como a AMD RX 580 8 GB (emula os mesh shaders). 10 a 18 fps numa RX 580, pede 32 GB de RAM. Código
/// aberto (GPL-3.0). O zip deles traz um victory.exe compilado no PC do autor, um launcher .NET, um mod menu .NET e um
/// ScriptHook: o workflow build-oldwolf.yml compila só o victory.exe, do código publicado, e publica aqui como
/// "oldwolf-&lt;tag deles&gt;", com as listas de passes (rx580\skip) e o D3D12Core.dll do Agility SDK 1.620.2 da Microsoft
/// (pasta D3D12). Fica em &lt;pasta do jogo&gt;\oldwolf.
///
/// O launcher abre o victory.exe direto, com os mesmos ajustes do rx580\run_rx580.ps1 deles (placa de 8 GB, CPU de 6
/// núcleos), as trocas de bytes do jogo na memória (VICTORY_PATCH: só onde os bytes esperados batem; o arquivo do jogo
/// não muda) e o perfil Series S:
///   run "&lt;jogo&gt;\game_scarlett_master.exe" --execute --console series-s   (JOGAR)
///   shaders / warm --used                                                   (PRÉ-COMPILAR)
/// Saves, cache e logs ficam em %LOCALAPPDATA%\victory-rx580 (a pasta deles; o padrão do VIctory, %LOCALAPPDATA%\victory,
/// é o mesmo do Victory NVIDIA, então o launcher aponta VICTORY_CACHE_DIR e VICTORY_DATA_DIR para a deles).
/// </summary>
public static class OldWolf
{
    public const string Key = "oldwolf";
    public const string Folder = "oldwolf";
    public const string ExeName = "victory.exe";

    /// <summary>A pasta dele: %LOCALAPPDATA%\victory-rx580 (a do launcher e do mod menu deles).</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory-rx580");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    /// <summary>O crashes.log e o que o VIctory dele guarda (o log da partida vai para a saída, que o launcher grava).</summary>
    public static string LogDir => DataDir;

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

    // ---- as opções do CONFIGURAR (as da janela dele: Basic e Advanced)

    private static readonly (string, string)[] OnRecommended = [("", "Ligado (padrão)"), ("0", "Desligado")];

    public static readonly VictoryOption[] Options =
    [
        new("OW_OUTPUT", "Tamanho da janela", "O tamanho da imagem. 1280x720 é o padrão do Old Wolf; maior fica mais nítido e mais lento.",
            [("", "1280x720 (padrão)"), ("1664x936", "1664x936"), ("1920x1080", "1920x1080")], Section: "IMAGEM"),
        new("OW_SUN", "Sombras do sol", "Desligar dá um pouco mais de fps na rua, mas o jogo fica sem sombra do sol.", OnRecommended),
        new("OW_CUTS", "Cortes de qualidade", "Menos detalhe longe, menos objetos pequenos, árvores, água e reflexos mais leves (as trocas do Old Wolf). Desligar deixa o jogo como no console, bem mais lento numa RX 580.", OnRecommended, Section: "DESEMPENHO"),
        new("OW_SOUND", "Som", "O som do jogo. Desligar alivia o processador (o padrão do script do Old Wolf é sem som).", OnRecommended),
    ];

    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.OldWolfOptions.GetValueOrDefault(o.Var, ""));

    // ---- os ajustes do rx580\run_rx580.ps1 deles (placa de 8 GB, envio, CPU de 6 núcleos)

    private static readonly string[] PatchAlways =
    [
        "0x28d0d60=31c0c3:ffc9f7c1f7ffffff0f94c0c3",
    ];

    private static readonly string[] PatchQuality =
    [
        "0x1c9bea0=31c085c9b980000000c605c48b8b0601909090c4e279f7c9890582578b0683c007890d61578b0689055f578b06c3:31c085c9b980000000c605c48b8b06010f9fc0c4e279f7c9890582578b0683c007890d61578b0689055f578b06c3",
        "0x224360a=b8cdcc4c3d8905ebabf107c5f96ec090:c5fa1086d4000000c5fa1105e6abf107",
        "0x2243651=c705f161600400006040909090909090:c5fa10860c010000c5fa1105eb616004",
        "0x2243720=c70526d1d9060000c03f909090:c5fa108684010000e813bcca03",
        "0x1df504d=c5f81105af913608:c5f81105ab913608",
        "0x22436ff=31c990909090:8b8e78010000",
        "0x2243715=31c990909090:8b8e78010000",
        "0x22436e9=31c990909090:8a8e7c010000",
        "0x224370a=31c990909090:8b8e80010000",
        "0x2243738=31c931d29090909090909090:8b8e800000008b96b8000000",
        "0x224375c=31c990909090:8b8e6c010000",
        "0x2243751=31c990909090:8b8ea8000000",
        "0x22436c7=31c990909090:8b8e94010000",
        "0x22436d5=31c990909090:8b8e90010000",
        "0x2243602=31c990:8b4e74",
        "0x5702764=39c09090:83797400",
        "0x5b830cf=b80001000090894604b89000000090894608:8b87a00100008946048b87a4010000894608",
        "0x5b83101=31c990909090:8b8fbc010000",
        "0x2243767=31c931d29090909090:8b4e608b96d0000000",
        "0x224361f=31c931d29090909090:8b4e708b9628010000",
        "0x2243639=31c090909090:8b86b0000000",
        "0x1a66060=41b90100000090:448b8f8c010000",
        "0x45f48b=9090909090909090:c5fa5f05457ab605",
    ];

    private static readonly string[] PatchNoSun =
    [
        "0x5705b63=c705cb72dd0200000000:c705cb72dd0204000000",
        "0x97dc50=b90000000083f800:b90400000083f804",
        "0xcc146b=c70000004842:c7003d8d3043",
        "0x1ce8bb7=be0002000083fa03eb0d:be0004000083fa03770d",
        "0x5ad0b19=31c090909090:8b805c010000",
        "0x22436f4=31c990909090:8b8e54010000",
        "0x5ad0a73=31c990909090:8a8e50010000",
        "0x5ad0a87=31c090909090:8a8659010000",
        "0x5ad0a66=c5f857c090909090:c5fa1086bc000000",
        "0x5ad09fd=c5f857c090909090:c5fa1086c4010000",
        "0xcc1a8c=31c990:8b4868",
        "0x2243775=31c99090909090:837e68030f9dc1",
    ];

    private static readonly (string, string)[] Base =
    [
        ("VICTORY_UPSCALER", "6"), ("VICTORY_PANEL", "1"), ("VICTORY_AMBIENT", "1"), ("VICTORY_AMBIENT_FLOOR", "0.15"), ("VICTORY_SKIP_CLEAR", "1"), ("VICTORY_SKIP_MOVIES", "1"), ("VICTORY_PROCESS_PRIORITY", "normal"), ("VICTORY_RESIDENCY", "1"), ("VICTORY_RESIDENCY_LIMITED", "1"), ("VICTORY_LEVELS_ON_DEMAND", "0"), ("VICTORY_TEXTURE_POOL", "1"), ("VICTORY_POOL_BLOCK_MB", "16"), ("VICTORY_POOL_SPARE_BLOCKS", "4"), ("VICTORY_POOL_STAGING_BLOCKS", "2"), ("VICTORY_RIPE_BLOCKS", "2"), ("VICTORY_TEXTURE_KEEP", "2"), ("VICTORY_TEXTURE_OVERFLOW_L0", "1"), ("VICTORY_L0_MAX_MB", "4096"), ("VICTORY_CARD_ROOM_FOR_TARGETS_MB", "384"), ("VICTORY_CARD_ROOM_FOR_BUFFERS", "0"), ("VICTORY_CARD_BUFFERS_MIN_MB", "1"), ("VICTORY_BAKE_TEXTURES_MS", "8000"), ("VICTORY_TEXTURE_NO_WAIT", "1"), ("VICTORY_RELAY", "1"), ("VICTORY_CARD_STEPS", "2"), ("VICTORY_FILL_TITLE", "1"), ("VICTORY_WIDE_BACK", "1"), ("VICTORY_CARD_REHASH_RUNS", "1"), ("VICTORY_JOIN_COPIES", "1"), ("VICTORY_INDIRECT_WINDOW", "1"), ("VICTORY_RELAY_COPY", "1"), ("VICTORY_PLACED_ORDER", "1"), ("VICTORY_INDIRECT_BATCH", "2"), ("VICTORY_MESH_BATCH", "8"), ("VICTORY_MESH_SLOT_MB", "32"), ("VICTORY_JOIN_PARTS", "16"), ("VICTORY_CARD_AWAKE", "0"), ("VICTORY_MAP_THREADS", "1"), ("VICTORY_TITLE_HIGHEST", "-1"), ("VICTORY_THIN", "1"), ("VICTORY_THIN_THREADS", "4"), ("VICTORY_LAND_THREADS", "2"), ("VICTORY_PIPELINE_BOOK", "1")
    ];

    /// <summary>As listas de passes que o script deles deixa de fora na primeira vez (o padrão do mod menu deles).</summary>
    private static readonly string[] FirstSkips = ["bvhskin", "sptrace", "sprays", "spfilter", "spinject", "killfx"];

    /// <summary>
    /// O skip.txt em %LOCALAPPDATA%\victory-rx580 (VICTORY_SKIP_FILE): o mesmo que o script deles escreve na primeira vez
    /// ("%0" e a lista de cada passe). Não mexe num que já existe (o mod menu deles guarda as escolhas da pessoa nele).
    /// </summary>
    private static string SkipFile(string exe)
    {
        Directory.CreateDirectory(Home);
        var file = Path.Combine(Home, "skip.txt");
        if (File.Exists(file) || File.Exists(Path.Combine(Home, "modmenu.json"))) return file;
        var dir = Path.Combine(Path.GetDirectoryName(exe)!, "rx580", "skip");
        var lines = new List<string>();
        foreach (var k in FirstSkips)
        {
            var list = Path.Combine(dir, $"skip_{k}.txt");
            if (!File.Exists(list)) continue;
            lines.Add("%0");
            lines.AddRange(File.ReadAllLines(list));
        }
        if (lines.Count > 0) File.WriteAllLines(file, lines);
        return file;
    }

    /// <summary>As variáveis de uma partida e do PRÉ-COMPILAR (as mesmas, como no script deles).</summary>
    public static Dictionary<string, string> Env(IReadOnlyDictionary<string, string> o)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in Base) env[k] = v;
        env["VICTORY_OUTPUT"] = V("OW_OUTPUT") is "1664x936" or "1920x1080" ? V("OW_OUTPUT") : "1280x720";
        if (V("OW_SOUND") == "0") env["VICTORY_AUDIO"] = "off";
        var patches = new List<string>(PatchAlways);
        if (V("OW_CUTS") != "0")
        {
            patches.AddRange(PatchQuality);
            if (V("OW_SUN") == "0") patches.AddRange(PatchNoSun);
        }
        env["VICTORY_PATCH"] = string.Join(',', patches);
        return env;
    }

    /// <summary>As variáveis de sempre (pastas) e as das escolhas, num processo do victory.exe dele.</summary>
    private static ProcessStartInfo With(ProcessStartInfo psi, string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        PortEnv.Clean(psi, Key); // nada de VICTORY_* de fora (nem a VICTORY_HOME do Victory NVIDIA)
        psi.Environment["VICTORY_GAME_DIR"] = game.TrimEnd('\\', '/');
        psi.Environment["VICTORY_CACHE_DIR"] = CacheDir;
        psi.Environment["VICTORY_DATA_DIR"] = DataDir;
        foreach (var (k, v) in Env(o)) psi.Environment[k] = v;
        try { psi.Environment["VICTORY_SKIP_FILE"] = SkipFile(exe); } catch { /* sem o arquivo: os passes todos rodam */ }
        return psi;
    }

    /// <summary>JOGAR: "run" no perfil Series S (o do script deles).</summary>
    public static ProcessStartInfo PlayInfo(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add("--execute");
        psi.ArgumentList.Add("--console");
        psi.ArgumentList.Add("series-s");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        // o log vai para a saída do processo (o VIctory dele não escreve arquivo): o launcher guarda em jogo-oldwolf.log
        return With(psi, exe, game, o);
    }

    /// <summary>PRÉ-COMPILAR: "shaders" e "warm --used", com as mesmas variáveis do JOGAR.</summary>
    public static ProcessStartInfo[] PreloadSteps(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        var jobs = Math.Min(Math.Max(1, Environment.ProcessorCount / 2), PreloadGuard.Jobs()).ToString(); // pela RAM também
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
