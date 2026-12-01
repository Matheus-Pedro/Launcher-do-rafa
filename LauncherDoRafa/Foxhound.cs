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

    public static string InstallDir(string game) => Path.Combine(game, Folder);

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

    /// <summary>Etapa 1 = traduzir os shaders, 2 = montar os pipelines. Total 0 = ainda não se sabe.</summary>
    public sealed record PrepProgress(int Step, long Done, long Total);

    private static readonly System.Text.RegularExpressions.Regex ShadersAt = new(@"^(\d+) shaders in the cache");
    private static readonly System.Text.RegularExpressions.Regex PipesAt = new(@"^(\d+) of (\d+), ");
    private static readonly System.Text.RegularExpressions.Regex PipesStart = new(@"^(\d+) pipelines known.*?; (\d+) to make");

    /// <summary>Onde a preparação está agora, pelo prepare.log escrito desde "since". null = nada desta preparação ainda.</summary>
    public static PrepProgress? ReadProgress(DateTime since)
    {
        try
        {
            var path = PrepareLog;
            if (!File.Exists(path) || File.GetLastWriteTime(path) < since.AddSeconds(-5)) return null;
            string text;
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                f.Seek(Math.Max(0, f.Length - 65536), SeekOrigin.Begin); // só o fim: o log da tradução tem milhares de linhas
                text = new StreamReader(f, Encoding.UTF8).ReadToEnd();
            }
            foreach (var raw in text.Split('\n').Reverse())
            {
                var line = raw.Trim();
                System.Text.RegularExpressions.Match m;
                if ((m = PipesAt.Match(line)).Success) return new(2, long.Parse(m.Groups[1].Value), long.Parse(m.Groups[2].Value));
                if ((m = PipesStart.Match(line)).Success) return new(2, 0, long.Parse(m.Groups[2].Value));
                if (line.StartsWith("> victory.exe warm", StringComparison.Ordinal)) return new(2, 0, 0);
                if ((m = ShadersAt.Match(line)).Success)
                {
                    var done = long.Parse(m.Groups[1].Value);
                    // o total: o que a última tradução contou (o Foxhound.exe guarda no launcher.ini) ou o do jogo de hoje
                    var total = long.TryParse(ReadIni().GetValueOrDefault("shader_total"), out var t) && t > 0 ? t : 25758;
                    return new(1, done, Math.Max(total, done));
                }
                if (line.StartsWith("> victory.exe shaders", StringComparison.Ordinal)) return new(1, 0, 0);
            }
            return null;
        }
        catch { return null; }
    }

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
