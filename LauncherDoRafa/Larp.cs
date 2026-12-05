using System.ComponentModel;
using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// larp (github.com/gamingwithhomie/larp, o "Community Enhanced Fork" do larp da CNF): camada de compatibilidade que
/// roda o jogo de Xbox Series no D3D12 do PC, com DLSS, FSR, geração de quadros e o menu F10 deles. Código aberto
/// (GPL-3.0-or-later). Dois pacotes, dois ports: "larp" (o de NVIDIA) e "larpamd" (o de AMD, o mesmo programa compilado
/// para Radeon, ainda marcado como pré-lançamento por eles). O backup-larp.yml guarda cada pacote completo aqui como
/// "larp-&lt;tag&gt;" e "larpamd-&lt;versão&gt;". Ficam em &lt;pasta do jogo&gt;\larp e &lt;pasta do jogo&gt;\larp-amd (o zip traz Larp\bin\larp.exe).
///
/// O launcher abre o larp.exe direto, como o bin\launch.ps1 deles (o series-x.cmd e o series-s.cmd):
///   run "&lt;jogo&gt;\game_scarlett_master.exe" --execute [--console series-s] [--stream-budget N] -- [-skipToIIS]
/// Não tem pré-compilação separada: o larp monta os shaders na primeira vez que o jogo abre (e guarda no cache).
/// Saves, ajustes do F10 e cache ficam em %LOCALAPPDATA%\larp (ou larp-amd), e não na pasta do pacote como no script
/// deles: assim uma versão nova (que entra numa pasta limpa) não leva os saves junto.
///
/// O "shader heap" do driver da NVIDIA (larp.exe nv-profile --mb 1024|2048, o perfil "Larp (shader heap)", que evita o
/// travamento 0x887A0005) só muda com a permissão de administrador que o Windows pede na hora, nunca escondido.
/// </summary>
public sealed class LarpPort
{
    public required string Key { get; init; }
    public required string Folder { get; init; }
    public required string Name { get; init; }
    public required bool Nvidia { get; init; }

    /// <summary>A pasta dele: %LOCALAPPDATA%\larp ou %LOCALAPPDATA%\larp-amd (só deste port).</summary>
    public string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder);
    public string DataDir => Path.Combine(Home, "data");
    public string CacheDir => Path.Combine(Home, "cache");

    /// <summary>O larp.exe instalado (o que o launcher guardou ao instalar, ou procurado na pasta).</summary>
    public string? Exe(string game, string? installedExe)
    {
        if (installedExe is { Length: > 0 } && File.Exists(Path.Combine(game, installedExe))) return Path.Combine(game, installedExe);
        var root = Path.Combine(game, Folder);
        try
        {
            if (!Directory.Exists(root)) return null;
            return Directory.EnumerateFiles(root, Larp.ExeName, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .OrderBy(f => f.Length).FirstOrDefault();
        }
        catch { return null; }
    }

    /// <summary>A pasta do pacote (a "Larp", acima da bin): é onde o script deles roda e onde fica o controls.ini.</summary>
    public static string PackageDir(string exe)
    {
        var bin = Path.GetDirectoryName(exe)!;
        return string.Equals(Path.GetFileName(bin), "bin", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(bin)! : bin;
    }

    public VictoryOption[] Options => Nvidia ? Larp.NvidiaOptions : Larp.AmdOptions;

    public Dictionary<string, string> Store(Settings s) => Nvidia ? s.LarpOptions : s.LarpAmdOptions;

    public Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => Store(s).GetValueOrDefault(o.Var, ""));

    /// <summary>
    /// O game_scarlett_master.exe é de 64 bits (PE32+)? O larp só carrega esse; um de 32 bits (o instalador ou o atalho de
    /// um repack no lugar do jogo) fecha na hora com "unsupported image: expected PE32+, found Pe32". false = 32 bits,
    /// null = não deu para ler (falta o arquivo ou está preso): aí o larp diz o motivo.
    /// </summary>
    public static bool? GameIs64Bit(string game) => Is64BitExe(Path.Combine(game.TrimEnd('\\', '/'), GameExe));

    private const string GameExe = "game_scarlett_master.exe";

    /// <summary>O jogo de verdade tem uns 115 MB; o instalador ou o atalho de um repack, bem menos.</summary>
    private const long MinGameBytes = 50L << 20;

    /// <summary>
    /// A pasta do jogo tem um game_scarlett_master.exe de 32 bits: procura o de 64 bits de verdade perto dela (o repack
    /// que deixa o jogo numa subpasta, ou a pasta escolhida um nível abaixo do jogo). Primeiro dentro da pasta (até 3
    /// níveis), depois nas vizinhas (a pasta de cima, até 2 níveis). Só aceita um com o tamanho do jogo e com as DLLs
    /// dele ao lado. null = não achou.
    /// </summary>
    public static string? FindRealGame(string game)
    {
        var root = game.TrimEnd('\\', '/');
        var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var parent = Path.GetDirectoryName(root);
        foreach (var (dir, depth) in parent is null ? [(root, 3)] : new[] { (root, 3), (parent, 2) })
        {
            IEnumerable<string> found;
            try
            {
                found = Directory.EnumerateFiles(dir, GameExe, new EnumerationOptions
                    { RecurseSubdirectories = true, MaxRecursionDepth = depth, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive });
            }
            catch { continue; }
            string? best = null;
            try
            {
                foreach (var exe in found)
                {
                    if (!tried.Add(exe)) continue;
                    var folder = Path.GetDirectoryName(exe)!;
                    if (new FileInfo(exe).Length < MinGameBytes || Is64BitExe(exe) != true) continue;
                    if (!Directory.EnumerateFiles(folder, "*.dll").Any()) continue; // só o exe solto: não roda
                    // o da versão que os ports rodam (1.0.2.1) primeiro
                    if (new FileInfo(exe).Length == 120181760) return folder;
                    best ??= folder;
                }
            }
            catch { /* pasta sumiu no meio: fica com o que achou */ }
            if (best is not null) return best;
        }
        return null;
    }

    private static bool? Is64BitExe(string path)
    {
        try
        {
            using var f = File.OpenRead(path);
            using var r = new BinaryReader(f);
            if (f.Length < 0x40 || r.ReadUInt16() != 0x5A4D) return null; // "MZ"
            f.Position = 0x3C;
            var pe = r.ReadInt32();
            if (pe <= 0 || pe + 26 > f.Length) return null;
            f.Position = pe;
            if (r.ReadUInt32() != 0x00004550) return null; // "PE\0\0"
            f.Position = pe + 24;
            return r.ReadUInt16() switch { 0x20B => true, 0x10B => false, _ => null };
        }
        catch { return null; }
    }

    /// <summary>JOGAR: "run --execute", como o launch.ps1 deles.</summary>
    public ProcessStartInfo PlayInfo(string exe, string game, IReadOnlyDictionary<string, string> o)
    {
        string V(string k) => o.GetValueOrDefault(k, "");
        var bin = Path.GetDirectoryName(exe)!;
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = PackageDir(exe), UseShellExecute = false, CreateNoWindow = true };
        PortEnv.Clean(psi, Key); // como o script deles: nenhuma LARP_* de fora
        try { Directory.CreateDirectory(CacheDir); Directory.CreateDirectory(DataDir); } catch { /* o larp diz por quê */ }
        psi.Environment["LARP_CACHE_DIR"] = CacheDir;
        psi.Environment["LARP_DATA_DIR"] = DataDir;
        psi.Environment["LARP_FRAME_RATE"] = V("LP_FPS") is "30" or "40" ? V("LP_FPS") : "60";
        psi.Environment["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss");
        psi.Environment["LARP_FSR_PATH"] = Path.Combine(bin, "fsr");
        psi.Environment["LARP_DS_TRIGGERS"] = "1";
        psi.Environment["LARP_PROMPTS"] = "auto";
        psi.Environment["LARP_TRAINER"] = "1";
        if (V("LP_HDR") == "1") psi.Environment["LARP_HDR"] = "1";
        if (V("LP_MOUSE") == "direct") psi.Environment["LARP_MOUSE_CAMERA"] = "direct";

        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        psi.ArgumentList.Add("--execute");
        if (SeriesS(o))
        {
            psi.ArgumentList.Add("--console");
            psi.ArgumentList.Add("series-s");
        }
        if (V("LP_BUDGET") is { Length: > 0 } mb && mb.All(char.IsAsciiDigit))
        {
            psi.ArgumentList.Add("--stream-budget");
            psi.ArgumentList.Add(mb);
        }
        psi.ArgumentList.Add("--");
        if (V("LP_INTRO") != "1") psi.ArgumentList.Add("-skipToIIS");
        // o log vai para a saída do processo: o launcher guarda em jogo-larp.log
        return psi;
    }

    /// <summary>Series S ou X: o escolhido, ou pela memória da placa (o README deles: Series S para placas de 6 a 12 GB).</summary>
    public static bool SeriesS(IReadOnlyDictionary<string, string> o) => o.GetValueOrDefault("LP_CONSOLE", "") switch
    {
        "x" => false,
        "s" => true,
        _ => GpuInfo.VideoMemory < 14UL << 30,
    };

    /// <summary>
    /// O shader heap que o JOGAR deve deixar no driver da NVIDIA: 2048 MB nas placas de 12 GB ou mais e 1024 nas outras
    /// (o docs/nv-profile.md deles), o escolhido, ou null (não mexer, ou o port de AMD, ou uma placa que não é NVIDIA).
    /// </summary>
    /// <summary>O shader substituto que enche a memória no compilador de alguns drivers da NVIDIA (issues #230 e #249 do larp).</summary>
    public const string HeavyShadowShader = "191ecaed66eea3b1";

    /// <summary>
    /// Abrir sem o shader de sombra substituto? Só no larp NVIDIA. "on" = sempre com ele, "off" = sem; no automático,
    /// sem ele nos drivers da NVIDIA antes do 621 (o 616 enche a memória; o 621.47 monta tudo) ou depois de uma partida
    /// que caiu sem memória (<paramref name="crashedOom"/>).
    /// </summary>
    public bool SkipHeavyShadow(IReadOnlyDictionary<string, string> o, bool crashedOom) =>
        Nvidia && o.GetValueOrDefault("LP_SOMBRA", "") switch
        {
            "on" => false,
            "off" => true,
            _ => crashedOom || NvidiaDriver() is { } v && v < 621.00,
        };

    /// <summary>
    /// A versão do driver da NVIDIA como a NVIDIA escreve (621.47), das 5 últimas casas da do Windows (32.0.16.2147).
    /// null = sem NVIDIA ou não deu para ler.
    /// </summary>
    public static double? NvidiaDriver()
    {
        foreach (var card in GpuInfo.Current.Split(" | "))
        {
            if (!card.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) continue;
            var m = System.Text.RegularExpressions.Regex.Match(card, @"\b\d+\.\d+\.(\d+)\.(\d+)\s*$");
            if (!m.Success) continue;
            var digits = m.Groups[1].Value + m.Groups[2].Value.PadLeft(4, '0');
            if (digits.Length < 5) continue;
            digits = digits[^5..];
            return int.Parse(digits[..3]) + int.Parse(digits[3..]) / 100.0;
        }
        return null;
    }

    /// <summary>
    /// Uma cópia da pasta shader-replace do pacote sem o shader de sombra pesado, em %LOCALAPPDATA%\larp (fora do
    /// pacote: o pacote fica igual ao deles). O larp lê dela pelo LARP_SHADER_REPLACE. Atualiza a cópia quando o
    /// pacote muda. null = o pacote não tem a pasta (aí não há o que tirar).
    /// </summary>
    public string? ShadowlessReplaceDir(string exe)
    {
        var src = Path.Combine(Path.GetDirectoryName(exe)!, "shader-replace");
        if (!Directory.Exists(src)) return null;
        var dst = Path.Combine(Home, "shader-replace-sem-sombra");
        Directory.CreateDirectory(dst);
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.EnumerateFiles(src))
        {
            var name = Path.GetFileName(f);
            if (name.StartsWith(HeavyShadowShader, StringComparison.OrdinalIgnoreCase)) continue;
            wanted.Add(name);
            var to = Path.Combine(dst, name);
            var a = new FileInfo(f);
            var b = new FileInfo(to);
            if (!b.Exists || b.Length != a.Length || b.LastWriteTimeUtc != a.LastWriteTimeUtc)
            {
                File.Copy(f, to, overwrite: true);
                File.SetLastWriteTimeUtc(to, a.LastWriteTimeUtc);
            }
        }
        foreach (var f in Directory.EnumerateFiles(dst))
            if (!wanted.Contains(Path.GetFileName(f))) File.Delete(f); // de uma versão anterior do pacote
        return dst;
    }

    public int? HeapWanted(IReadOnlyDictionary<string, string> o)
    {
        if (!Nvidia || !GpuInfo.Current.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return null;
        return o.GetValueOrDefault("LP_HEAP", "") switch
        {
            "off" => null,
            "2048" => 2048,
            "1024" => 1024,
            _ => GpuInfo.VideoMemory >= 12UL << 30 ? 2048 : 1024,
        };
    }

    /// <summary>
    /// "larp.exe nv-profile --mb N" como administrador: o Windows mostra o pedido de permissão (UAC). true = feito;
    /// false = o usuário recusou; exceção = o larp não conseguiu (a mensagem diz o código).
    /// </summary>
    public static async Task<bool> ApplyHeapAsync(string exe, int mb)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = PackageDir(exe),
            Arguments = $"nv-profile --mb {mb}",
        };
        Process? p;
        try { p = await Task.Run(() => Process.Start(psi)); }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return false; } // recusou no UAC
        if (p is null) return false;
        using (p)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await p.WaitForExitAsync(cts.Token);
            if (p.ExitCode != 0) throw new InvalidOperationException(Tr.F("o nv-profile do larp terminou com o código {0}", p.ExitCode));
        }
        return true;
    }

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public Dictionary<string, string> MainSettings(Settings s) =>
        Current(s).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}

public static class Larp
{
    public const string Key = "larp";
    public const string AmdKey = "larpamd";
    public const string ExeName = "larp.exe";

    public static readonly LarpPort NvidiaPort = new() { Key = Key, Folder = "larp", Name = "larp", Nvidia = true };
    public static readonly LarpPort AmdPort = new() { Key = AmdKey, Folder = "larp-amd", Name = "larp AMD", Nvidia = false };

    /// <summary>Uma Radeon RX 6000 (RDNA 2), onde o larp AMD ainda cai ao entrar no mundo (issue #4 deles, aberta na v1.1.2).</summary>
    public static bool Rdna2(string gpu) =>
        System.Text.RegularExpressions.Regex.IsMatch(gpu, @"\bRX\s*6[3-9]\d0\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static bool Is(string? key) => key is Key or AmdKey;
    public static LarpPort Of(string key) => key == AmdKey ? AmdPort : NvidiaPort;

    private static readonly (string, string)[] OffDefault = [("", "Desligado (padrão)"), ("1", "Ligado")];

    private static VictoryOption[] Common(string autoConsole) =>
    [
        new("LP_CONSOLE", "Console que o jogo vê", "O Series S pede menos da placa (1080p, menos memória de vídeo); o Series X é mais nítido e mais pesado. No automático, o launcher escolhe pela memória da sua placa.",
            [("", autoConsole), ("x", "Series X"), ("s", "Series S")], Section: "IMAGEM"),
        new("LP_HDR", "HDR", "Saída em HDR10, quando o HDR do Windows está ligado.", OffDefault),
        new("LP_FPS", "Limite de fps", "Quantos quadros por segundo o jogo busca (o do próprio jogo é 30). O DLSS, o FSR, a geração de quadros e o Reflex ficam no menu do jogo (F10).",
            [("", "60 (padrão)"), ("40", "40"), ("30", "30")], Section: "DESEMPENHO"),
        new("LP_BUDGET", "Memória para texturas", "Quanto da memória da placa o jogo usa para texturas e geometria. Se a linha VRAM do painel (F9) enche e o jogo trava, baixe: ele tira detalhe das texturas para caber.",
            [("", "A do jogo (padrão)"), ("3000", "3000 MB"), ("2000", "2000 MB"), ("1500", "1500 MB")]),
        new("LP_INTRO", "Vídeo de abertura", "Mostra o vídeo de abertura do jogo em vez de pular direto para o menu.",
            [("", "Pular (padrão)"), ("1", "Mostrar")]),
        new("LP_MOUSE", "Câmera no mouse 1:1", "A câmera segue o mouse direto, sem a zona morta e a suavização do analógico.",
            [("", "Desligado (padrão)"), ("direct", "Ligado")], Section: "CONTROLES"),
    ];

    public static readonly VictoryOption[] NvidiaOptions =
    [
        .. Common("Automático (pela placa)"),
        new("LP_HEAP", "Shader heap do driver", "Um ajuste do driver da NVIDIA (o perfil \"Larp (shader heap)\") que evita o travamento 0x887A0005 (device lost). Ao clicar em JOGAR, o Windows pede permissão de administrador uma vez para o larp gravar. No automático: 2048 MB nas placas de 12 GB ou mais e 1024 nas outras.",
            [("", "Automático"), ("2048", "2048 MB"), ("1024", "1024 MB"), ("off", "Não mexer no driver")], Section: "DRIVER"),
        new("LP_SOMBRA", "Shader de sombra do larp", "O larp troca o shader das sombras do jogo por um feito à mão. Em alguns drivers da NVIDIA (os 616, e algumas RTX 5060), montar esse shader enche a memória do PC e o jogo cai (\"O Windows ficou sem memória\"; issues #230 e #249 do larp). Sem ele, o jogo usa a tradução automática das sombras. No automático: sem ele nos drivers antes do 621, ou depois de uma partida que caiu assim.",
            [("", "Automático"), ("on", "Sempre usar"), ("off", "Não usar")], Section: "DRIVER"),
    ];

    public static readonly VictoryOption[] AmdOptions = Common("Automático (pela placa)");
}
