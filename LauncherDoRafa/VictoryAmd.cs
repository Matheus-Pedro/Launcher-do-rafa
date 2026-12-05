using System.Diagnostics;
using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// VIctory AMD, hoje "jaxe" (eikkapine/victory-amd): fork do RAZDA4A XEN (partiu da Wave 13) para placas AMD RX 6000 ou mais novas,
/// com FSR 4 também nas RX 6000/7000, ajuste automático pela placa, mouse e teclado no carro e ultrawide. Código aberto
/// (GPL-3.0). Fica em &lt;pasta do jogo&gt;\victory-amd.
///
/// O launcher dele (jaxe.ps1; VIctory.ps1 nas versões antes de 01/12/2026, PowerShell) escolhe as opções pela placa, pela VRAM e pela RAM a cada versão.
/// Por isso o Launcher do Rafa abre o script dele:
///   -NoGui   abre o jogo com as opções salvas (antes compila os shaders das partidas anteriores, numa janela)
///   -Warm    só traduz os shaders e monta os pipelines, e fecha
///   (nada)   a janela de opções dele (qualidade, resolução, FSR, Frame Generation, mouse e teclado...)
/// Ele mesmo tira as JAXE_* (antes VICTORY_*) que herda e guarda tudo na pasta dele (data, cache, logs, jaxe.ini): nada se mistura
/// com os outros ports.
/// </summary>
public static class VictoryAmd
{
    public const string Folder = "victory-amd";

    // Em 01/12/2026 o VIctory AMD passou a se chamar "jaxe": jaxe.exe, jaxe.ps1, jaxe.ini e as variáveis JAXE_*. O
    // resto é igual (-NoGui, -Warm, data, cache, logs\run-*.log). As versões de antes (fixadas em VERSÕES) continuam
    // com victory.exe, VIctory.ps1 e victory.ini: o launcher usa os nomes da versão que está instalada na pasta.
    public const string Script = "jaxe.ps1";
    public const string LegacyScript = "VIctory.ps1";
    public const string Exe = "jaxe.exe";
    public const string LegacyExe = "victory.exe";
    private const string Ini = "jaxe.ini";
    private const string LegacyIni = "victory.ini";

    /// <summary>Os .exe do port, o novo primeiro (a instalação aceita qualquer um dos dois).</summary>
    public const string ExeNames = Exe + "|" + LegacyExe;

    // O Donnie AMD (Donnie.AmdKey) é o jaxe AMD com o nome do Donnie: donnie.ps1, donnie.exe e donnie.ini, na pasta
    // donnie-amd. Tudo aqui decide pelos arquivos da pasta, então serve para os dois.
    public const string DonnieScript = "donnie.ps1";
    public const string DonnieExe = "donnie.exe";
    private const string DonnieIni = "donnie.ini";

    /// <summary>A pasta é a do Donnie AMD (tem o donnie.ps1)?</summary>
    public static bool IsDonnie(string dir) => File.Exists(Path.Combine(dir, DonnieScript));

    /// <summary>A pasta tem a versão nova (jaxe, ou o Donnie AMD, que vem dele) instalada?</summary>
    public static bool IsJaxe(string dir) => IsDonnie(dir) || File.Exists(Path.Combine(dir, Script)) || !File.Exists(Path.Combine(dir, LegacyScript));

    /// <summary>O script que abre o port nesta pasta (donnie.ps1, jaxe.ps1, ou o VIctory.ps1 das versões antigas).</summary>
    public static string ScriptPath(string dir) => Path.Combine(dir, IsDonnie(dir) ? DonnieScript : IsJaxe(dir) ? Script : LegacyScript);

    /// <summary>A pasta onde ficou o script (o zip pode ter uma pasta dentro): a do .exe instalado.</summary>
    public static string Dir(string game, string? installedExe, string folder = Folder)
    {
        var scripts = folder == Folder ? new[] { Script, LegacyScript } : new[] { DonnieScript };
        bool HasScript(string d) => scripts.Any(n => File.Exists(Path.Combine(d, n)));
        if (installedExe is { Length: > 0 })
        {
            var d = Path.GetDirectoryName(Path.Combine(game, installedExe));
            if (d is not null && HasScript(d)) return d;
        }
        var root = Path.Combine(game, folder);
        try
        {
            if (HasScript(root)) return root;
            foreach (var name in scripts)
                if (Directory.EnumerateFiles(root, name, SearchOption.AllDirectories).FirstOrDefault() is { } found)
                    return Path.GetDirectoryName(found)!;
        }
        catch { /* ainda não instalado */ }
        return root;
    }

    /// <summary>
    /// Depois de instalar uma versão: tira os arquivos de programa da outra geração (jaxe ou VIctory) que ficaram na
    /// pasta, para nunca abrir o script de uma versão com o .exe da outra. Saves, cache, logs e as opções ficam.
    /// </summary>
    public static void RemoveOtherGeneration(string dir, string installedExe)
    {
        if (IsDonnie(dir)) return; // o Donnie AMD tem uma geração só
        var jaxe = Path.GetFileName(installedExe).Equals(Exe, StringComparison.OrdinalIgnoreCase);
        var stale = jaxe ? new[] { LegacyExe, LegacyScript, "VIctory Launcher.cmd" } : new[] { Exe, Script, "jaxe Launcher.cmd" };
        foreach (var f in stale)
            try { File.Delete(Path.Combine(dir, f)); } catch { /* aberto ou sem permissão: o IsJaxe ainda decide pelo script */ }
        // o jaxe.ps1 copia o victory.ini uma vez; voltando para uma versão antiga, as opções mudadas no jaxe voltam junto
        if (!jaxe)
            try
            {
                var newer = Path.Combine(dir, Ini);
                if (File.Exists(newer)) File.Copy(newer, Path.Combine(dir, LegacyIni), overwrite: true);
            }
            catch { /* fica com o victory.ini que já tinha */ }
    }

    /// <summary>O que fica na pasta ao desinstalar: saves (data), cache de shaders, logs e as opções.</summary>
    public static bool KeepOnUninstall(string name) =>
        new[] { "data", "cache", "logs", Ini, LegacyIni, DonnieIni }.Any(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static string DataDir(string dir) => Path.Combine(dir, "data");
    public static string CacheDir(string dir) => Path.Combine(dir, "cache");
    public static string LogDir(string dir) => Path.Combine(dir, "logs");

    /// <summary>
    /// A queda que o jaxe gravou nesta partida no crashes.log dele (data\&lt;id do jogo&gt;\crashes.log), ou null. O jaxe
    /// (VIctory AMD) escreve a exceção só ali e na saída de erros, nunca no log da partida (logs\run-*.log), e o launcher
    /// contava essas partidas como "ok"; o Donnie AMD, desde a 0.1.6, escreve também no log da partida. Lendo os dois
    /// arquivos, os dois ports passam a ser medidos do mesmo jeito. O arquivo só recebe quedas e vai sendo acrescentado:
    /// mexido desde o começo da partida, a última queda nele é desta partida.
    /// </summary>
    public static (string Line, string File)? CrashSince(string dir, DateTime since)
    {
        try
        {
            var data = DataDir(dir);
            if (!Directory.Exists(data)) return null;
            var log = new DirectoryInfo(data).EnumerateDirectories()
                .Select(d => new FileInfo(Path.Combine(d.FullName, "crashes.log")))
                .Where(f => f.Exists && f.LastWriteTime >= since.AddSeconds(-5))
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
            return log is not null && ErrorReports.CrashLine(log.FullName) is { } line ? (line, log.FullName) : null;
        }
        catch { return null; }
    }

    /// <summary>O arquivo de opções para ler: o jaxe.ini; no jaxe ainda sem ele, o victory.ini (que o jaxe.ps1 copia).</summary>
    private static string IniPath(string dir)
    {
        if (IsDonnie(dir)) return Path.Combine(dir, DonnieIni);
        if (!IsJaxe(dir)) return Path.Combine(dir, LegacyIni);
        var ini = Path.Combine(dir, Ini);
        var legacy = Path.Combine(dir, LegacyIni);
        return !File.Exists(ini) && File.Exists(legacy) ? legacy : ini;
    }

    /// <summary>
    /// O arquivo de opções para gravar. No jaxe, antes de criar o jaxe.ini, copia o victory.ini como o jaxe.ps1 faz
    /// (senão, com o jaxe.ini já criado pelo launcher, o script não traria as opções de antes).
    /// </summary>
    private static string IniPathForWrite(string dir)
    {
        if (IsDonnie(dir)) return Path.Combine(dir, DonnieIni);
        if (!IsJaxe(dir)) return Path.Combine(dir, LegacyIni);
        var ini = Path.Combine(dir, Ini);
        var legacy = Path.Combine(dir, LegacyIni);
        if (!File.Exists(ini) && File.Exists(legacy))
            try { File.Copy(legacy, ini); } catch { /* grava um jaxe.ini novo */ }
        return ini;
    }

    public static Dictionary<string, string> ReadIni(string dir)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var line in File.ReadAllLines(IniPath(dir)))
            {
                var eq = line.IndexOf('=');
                if (eq > 0) values[line[..eq].Trim().TrimStart('﻿')] = line[(eq + 1)..].Trim();
            }
        }
        catch { /* ainda não existe: o script cria */ }
        return values;
    }

    /// <summary>A pasta do jogo no victory.ini dele (GameDir), sem mexer nas outras opções.</summary>
    public static void SetGameDir(string dir, string game)
    {
        var path = IniPathForWrite(dir);
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        var entry = "GameDir=" + game.TrimEnd('\\', '/');
        var at = lines.FindIndex(l => l.TrimStart('﻿').StartsWith("GameDir=", StringComparison.OrdinalIgnoreCase));
        if (at >= 0) { if (lines[at].TrimStart('﻿') == entry) return; lines[at] = entry; }
        else lines.Insert(0, entry);
        File.WriteAllLines(path, lines, new UTF8Encoding(true)); // o Set-Content -Encoding UTF8 dele grava com BOM
    }

    /// <summary>Grava opções no victory.ini dele (chave=valor), sem mexer nas outras linhas.</summary>
    public static void SetValues(string dir, IReadOnlyDictionary<string, string> values)
    {
        Directory.CreateDirectory(dir);
        var path = IniPathForWrite(dir);
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        foreach (var (key, value) in values)
        {
            var entry = key + "=" + value;
            var at = lines.FindIndex(l => l.TrimStart('\uFEFF').StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
            if (at >= 0) lines[at] = entry; else lines.Add(entry);
        }
        File.WriteAllLines(path, lines, new UTF8Encoding(true)); // o Set-Content -Encoding UTF8 dele grava com BOM
    }

    /// <summary>Tira uma opção do victory.ini dele (volta a valer o padrão do próprio port).</summary>
    public static void RemoveValue(string dir, string key)
    {
        var path = IniPathForWrite(dir);
        if (!File.Exists(path)) return;
        var lines = File.ReadAllLines(path).ToList();
        if (lines.RemoveAll(l => l.TrimStart('﻿').StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) > 0)
            File.WriteAllLines(path, lines, new UTF8Encoding(true)); // o Set-Content -Encoding UTF8 dele grava com BOM
    }

    /// <summary>
    /// PRÉ-COMPILAR dentro do launcher: o VIctory.ps1 -Warm sem janela. Ele roda o "shaders" e o "warm" do victory.exe
    /// no mesmo console (-NoNewWindow), então o progresso vem para o launcher, no formato do Victory.
    /// </summary>
    public static ProcessStartInfo WarmEmbedded(string dir)
    {
        var psi = ShaderPreload.Embedded(new ProcessStartInfo("powershell.exe") { WorkingDirectory = dir });
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ScriptPath(dir), "-Warm" }) psi.ArgumentList.Add(a);
        CleanEnv(psi, dir);
        return psi;
    }

    /// <summary>
    /// JOGAR sem janela preta: o VIctory.ps1 -NoGui com o Start-Process dele trocado (só nesta execução) por um que abre
    /// o victory.exe e a preparação dos shaders (o .cmd temporário) no console escondido, com a saída nos arquivos do
    /// launcher (o TERMINAL da página mostra). O log do jogo continua no logs\run-*.log dele.
    /// </summary>
    public static ProcessStartInfo PlayHidden(string dir, string gameOut, string gameErr, string prepOut, string prepErr)
    {
        static string Q(string v) => "'" + v.Replace("'", "''") + "'";
        var psi = new ProcessStartInfo("powershell.exe") { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command",
                     HiddenRun.PowerShellStartProcessOverride(("jaxe*.exe", gameOut, gameErr), ("victory*.exe", gameOut, gameErr), ("donnie*.exe", gameOut, gameErr), ("*.cmd", prepOut, prepErr))
                     + $"& {Q(ScriptPath(dir))} -NoGui; exit $LASTEXITCODE" })
            psi.ArgumentList.Add(a);
        CleanEnv(psi, dir);
        return psi;
    }

    /// <summary>O script dele ("-NoGui" joga, "-Warm" pré-compila, "" abre a janela de opções).</summary>
    public static ProcessStartInfo StartInfo(string dir, string mode)
    {
        var gui = mode.Length == 0;
        var psi = new ProcessStartInfo("powershell.exe")
        {
            Arguments = $"-NoProfile -ExecutionPolicy Bypass {(gui ? "-WindowStyle Hidden " : "")}-File \"{ScriptPath(dir)}\"{(gui ? "" : " " + mode)}",
            WorkingDirectory = dir,
            UseShellExecute = false,
            CreateNoWindow = !gui && mode == "-NoGui", // jogar: sem console; pré-compilar mostra a janela de progresso dele
        };
        CleanEnv(psi, dir); // nada dos outros ports (o script também tira as VICTORY_* que herda)
        return psi;
    }

    /// <summary>
    /// As variáveis dos outros ports saem. No Donnie AMD também todas as DONNIE_* que vieram do Windows ou do launcher
    /// (a DONNIE_HOME do Donnie NVIDIA mandaria os saves para outro lugar): só valem as que o donnie.ps1 põe. E a
    /// LAUNCHERDORAFA_DONNIE, sem a qual o donnie.exe não abre.
    /// </summary>
    private static void CleanEnv(ProcessStartInfo psi, string dir)
    {
        if (!IsDonnie(dir)) { PortEnv.Clean(psi, "vamd"); return; }
        PortEnv.Clean(psi, Donnie.AmdKey);
        Donnie.Allow(psi);
    }

    /// <summary>As opções principais salvas no victory.ini (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(string dir)
    {
        var ini = ReadIni(dir);
        var s = new Dictionary<string, string>();
        var prefix = IsDonnie(dir) ? "DONNIEAMD_" : "VAMD_";
        foreach (var (key, name) in new[] { ("Quality", "QUALITY"), ("Console", "CONSOLE"), ("Upscaler", "UPSCALER"), ("FrameGen", "FRAMEGEN") })
            s[prefix + name] = ini.TryGetValue(key, out var v) && v.Length is > 0 and <= 30 ? v : "Auto";
        return s;
    }
}
