using System.Diagnostics;
using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// foxhound (readmet3xt-lab/foxhound): fork do VIctory para placas NVIDIA RTX (DLSS, Frame Generation, perfil Series X
/// em 1440p). O zip da release traz o Foxhound.exe (o launcher dele) e o victory.exe; fica em &lt;pasta do jogo&gt;\foxhound.
///
/// As opções que deixam o foxhound rápido mudam a cada versão e ficam dentro do Foxhound.exe: por isso o Launcher do
/// Rafa não abre o victory.exe direto, e sim o Foxhound.exe com os argumentos dele:
///   --game &lt;pasta&gt; --play      abre o jogo na hora, com as opções salvas (ele traduz os shaders antes, numa tela de espera)
///   --game &lt;pasta&gt; --prepare   só traduz os shaders e monta os pipelines, e fecha
///   --game &lt;pasta&gt;             a janela de opções dele (resolução, DLSS, Frame Generation, VRAM, teclas...)
///
/// Para não misturar com o Victory NVIDIA (o padrão do foxhound é %LOCALAPPDATA%\victory, a mesma pasta), os saves e
/// o cache dele vão para %LOCALAPPDATA%\foxhound\data e \cache. O Foxhound.exe tira as VICTORY_* que herda, então isso
/// vai pelo campo "extra" do launcher.ini dele (linhas VICTORY_X=valor que ele passa ao jogo).
/// </summary>
public static class Foxhound
{
    public const string Folder = "foxhound";
    public const string LauncherExe = "Foxhound.exe";

    /// <summary>A pasta do launcher do foxhound (launcher.ini, logs): é dele; os dados e o cache ficam aqui dentro também.</summary>
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "foxhound");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache");
    public static string LogDir => Path.Combine(Home, "logs");
    public static string IniPath => Path.Combine(Home, "launcher.ini");

    /// <summary>
    /// A versão instalada pede o perfil do título (profile.toml e bcpack-tables.bin)? Da 0.8.3 em diante os dados
    /// específicos do jogo saíram do foxhound (docs/asset-policy.md deles) e vêm à parte; sem eles: sem 1440p, DLSS,
    /// FSR nem geração de quadros, texturas lisas e luz estourada. A 0.8.2 ainda tinha tudo dentro.
    /// </summary>
    /// <summary>
    /// A versão de antes do perfil do título, guardada no backup do launcher (foxhound-v0.8.2): a equipe do foxhound apagou
    /// as releases de antes da 0.8.3, e ela tem os dados do jogo dentro (1440p, DLSS, FSR, geração de quadros e as
    /// texturas BCPack sem o perfil). É também a versão dele com mais partidas de 10 min no painel (37%, 04/12).
    /// </summary>
    public const string NoProfileTag = "v0.8.2";

    public static bool NeedsTitleProfile(string? tag)
    {
        var m = System.Text.RegularExpressions.Regex.Match(tag ?? "", @"(\d+)\.(\d+)\.(\d+)");
        return m.Success && new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) >= new Version(0, 8, 3);
    }

    /// <summary>
    /// Tem um perfil do título onde o foxhound procura: instalado pelo botão dele (%LOCALAPPDATA%\foxhound\profiles) ou
    /// ao lado do Foxhound.exe / victory.exe / do .exe do jogo (ou uma pasta abaixo). Só olha se existe o profile.toml.
    /// </summary>
    /// <param name="official">
    /// true = só conta um perfil que não é o do launcher (<see cref="FoxhoundProfile"/>, marcado com launcherdorafa.txt):
    /// é o que decide ficar na 0.8.2. O do launcher fica para quem escolhe uma versão nova em VERSÕES; a 0.8.2, que
    /// funciona, continua o padrão (pedido do Rafa, 04/12).
    /// </param>
    public static bool HasTitleProfile(string game, bool official = false)
    {
        bool Has(string dir, int depth)
        {
            try
            {
                return Directory.Exists(dir) && Directory.EnumerateFiles(dir, "profile*.toml",
                        new EnumerationOptions { RecurseSubdirectories = depth > 0, MaxRecursionDepth = depth, IgnoreInaccessible = true })
                    .Any(f => !official || !FoxhoundProfile.IsOurs(Path.GetDirectoryName(f)!));
            }
            catch { return false; }
        }
        return Has(Path.Combine(Home, "profiles"), 2) || Has(Path.Combine(game, Folder), 1) || Has(game, 0); // na pasta do jogo (enorme), só ao lado do .exe
    }

    public static string InstallDir(string game) => Path.Combine(game, Folder);

    // ---- o Foxhound.exe que fica aberto: quando o jogo fecha (X, Alt+F4 ou queda), ele não sai, volta a mostrar a
    // janela dele (só sai pelo "Quit" do F1). Esse Foxhound.exe foi aberto com as variáveis daquele JOGAR: um Play nele
    // depois abre o jogo sem o mod menu (LAUNCHERDORAFA_MODS) e com as opções de antes, e o launcher, que conta ele como
    // jogo aberto, ficava em "JOGO ABERTO" e não deixava jogar de novo.

    /// <summary>Algum victory.exe rodando (o jogo do foxhound ou uma etapa da preparação dele).</summary>
    public static bool GameProcessRunning()
    {
        var ps = Process.GetProcessesByName("victory");
        foreach (var p in ps) p.Dispose();
        return ps.Length > 0;
    }

    /// <summary>Fecha o Foxhound.exe que ficou aberto sem jogo (com jogo rodando, não mexe). true = fechou algum.</summary>
    public static bool CloseIdleLauncher()
    {
        if (GameProcessRunning()) return false;
        var closed = false;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(LauncherExe)))
            using (p)
                try
                {
                    if (p.HasExited) continue;
                    p.CloseMainWindow(); // fechar normal: ele grava as opções dele
                    if (!p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(3000); }
                    closed = true;
                }
                catch { /* já saiu, ou sem permissão */ }
        return closed;
    }

    /// <summary>launcher.ini: linhas chave=valor; no valor, quebra de linha é \n e barra invertida é \\ (Store do Launcher.cs).</summary>
    private static string Escape(string v) => v.Replace("\\", "\\\\").Replace("\n", "\\n");

    private static string Unescape(string v)
    {
        var b = new StringBuilder(v.Length);
        for (var i = 0; i < v.Length; i++)
        {
            if (v[i] == '\\' && i + 1 < v.Length) { i++; b.Append(v[i] == 'n' ? '\n' : v[i]); }
            else b.Append(v[i]);
        }
        return b.ToString();
    }

    public static Dictionary<string, string> ReadIni()
    {
        var values = new Dictionary<string, string>();
        try
        {
            foreach (var line in File.ReadAllLines(IniPath, Encoding.UTF8))
            {
                var eq = line.IndexOf('=');
                if (eq > 0) values[line[..eq]] = Unescape(line[(eq + 1)..]);
            }
        }
        catch { /* ainda não existe: o Foxhound.exe cria */ }
        return values;
    }

    /// <summary>
    /// Põe (ou atualiza) no "extra" do launcher.ini as pastas de dados e de cache do foxhound, sem mexer nas outras
    /// linhas que a pessoa tenha posto lá nem nas outras opções.
    /// </summary>
    public static void EnsureSeparateFolders()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(CacheDir);
        var ini = ReadIni();
        var want = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["VICTORY_DATA_DIR"] = DataDir,
            ["VICTORY_CACHE_DIR"] = CacheDir,
        };
        var lines = (ini.TryGetValue("extra", out var extra) ? extra : "").Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var kept = lines.Where(l =>
        {
            var eq = l.IndexOf('=');
            if (eq <= 0) return l.Trim().Length > 0;
            var name = l[..eq].Trim();
            if (!name.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase)) name = "VICTORY_" + name;
            return !want.ContainsKey(name);
        }).ToList();
        kept.AddRange(want.Select(p => $"{p.Key}={p.Value}"));
        var updated = string.Join("\n", kept);
        if (ini.TryGetValue("extra", out var before) && before == updated) return;
        ini["extra"] = updated;
        File.WriteAllLines(IniPath, ini.Select(p => $"{p.Key}={Escape(p.Value)}"), new UTF8Encoding(false));
    }

    /// <summary>
    /// O Streamline da NVIDIA que o launcher baixou (&lt;foxhound&gt;\streamline) no "streamline_dir" do launcher.ini dele.
    /// O foxhound só liga o DLSS e a geração de quadros com essa pasta marcada (Settings.StreamlineDir do Launcher.cs:
    /// a pasta com o sl.interposer.dll); sem ela, a janela dele mostra "not set: no DLSS" e qualquer multiplicador de
    /// geração de quadros é ignorado. Antes o launcher baixava os arquivos e não marcava a pasta (Discord, 02/12: RTX 5070,
    /// "o frame gen não muda os fps"). Não mexe numa pasta que a pessoa escolheu e que ainda tem os arquivos.
    /// </summary>
    public static bool EnsureStreamlineDir(string game)
    {
        try
        {
            if (Streamline.TargetDir(game) is not { } ours || !Streamline.InstalledIn(ours)) return false;
            var now = ReadIni().GetValueOrDefault("streamline_dir", "");
            if (now.Length > 0 && File.Exists(Path.Combine(now, "sl.interposer.dll"))) return false; // a dela vale
            SetValues(new Dictionary<string, string> { ["streamline_dir"] = ours });
            return true;
        }
        catch { return false; } // sem o launcher.ini, o foxhound pede a pasta na janela dele
    }

    /// <summary>Grava opções no launcher.ini dele (o mesmo formato do Store do Launcher.cs), sem mexer nas outras.</summary>
    public static void SetValues(IReadOnlyDictionary<string, string> values)
    {
        Directory.CreateDirectory(Home);
        var ini = ReadIni();
        foreach (var (k, v) in values) ini[k] = v;
        File.WriteAllLines(IniPath, ini.Select(p => $"{p.Key}={Escape(p.Value)}"), new UTF8Encoding(false));
    }

    /// <summary>O Foxhound.exe com a pasta do jogo e o modo ("--play", "--prepare" ou vazio = a janela de opções).</summary>
    public static ProcessStartInfo StartInfo(string game, string mode)
    {
        var dir = InstallDir(game);
        var psi = new ProcessStartInfo(Path.Combine(dir, LauncherExe))
        {
            Arguments = $"--game \"{game.TrimEnd('\\', '/')}\"{(mode.Length > 0 ? " " + mode : "")}",
            WorkingDirectory = dir,
            UseShellExecute = false,
        };
        PortEnv.Clean(psi, "foxhound"); // nada dos outros ports (o Foxhound.exe também tira as VICTORY_* que herda)
        return psi;
    }

    // ---- o progresso da preparação (a janela "Getting ready" dele): o Foxhound.exe grava tudo o que o victory.exe
    // escreve no logs\prepare.log (zerado no começo de cada preparação, gravado linha a linha). O launcher lê o fim dele.

    public static string PrepareLog => Path.Combine(LogDir, "prepare.log");

    /// <summary>Onde a preparação está agora, pelo prepare.log escrito desde "since". null = nada desta preparação ainda.</summary>
    public static PrepLog.Progress? ReadProgress(DateTime since) =>
        // o total: o que a última tradução contou (o Foxhound.exe guarda no launcher.ini) ou o do jogo de hoje
        PrepLog.Read(PrepareLog, since, long.TryParse(ReadIni().GetValueOrDefault("shader_total"), out var t) && t > 0 ? t : 25758);

    /// <summary>As opções principais salvas no launcher.ini (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings()
    {
        var ini = ReadIni();
        var s = new Dictionary<string, string>();
        foreach (var (key, name, fallback) in new[]
                 {
                     ("resolution", "FOXHOUND_RES", "1440"), ("dlss", "FOXHOUND_DLSS", "quality"),
                     ("framegen", "FOXHOUND_FRAMEGEN", "0"), ("fps", "FOXHOUND_FPS", "title"),
                 })
            s[name] = ini.TryGetValue(key, out var v) && v.Length is > 0 and <= 20 ? v : fallback;
        return s;
    }
}
