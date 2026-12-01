using System.Diagnostics;
using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// VIctory AMD (eikkapine/victory-amd): fork do RAZDA4A XEN (partiu da Wave 13) para placas AMD RX 6000 ou mais novas,
/// com FSR 4 também nas RX 6000/7000, ajuste automático pela placa, mouse e teclado no carro e ultrawide. Código aberto
/// (GPL-3.0). Fica em &lt;pasta do jogo&gt;\victory-amd.
///
/// O launcher dele (release\VIctory.ps1, PowerShell) escolhe as opções pela placa, pela VRAM e pela RAM a cada versão.
/// Por isso o Launcher do Rafa abre o script dele:
///   -NoGui   abre o jogo com as opções salvas (antes compila os shaders das partidas anteriores, numa janela)
///   -Warm    só traduz os shaders e monta os pipelines, e fecha
///   (nada)   a janela de opções dele (qualidade, resolução, FSR, Frame Generation, mouse e teclado...)
/// Ele mesmo tira as VICTORY_* que herda e guarda tudo na pasta dele (data, cache, logs, victory.ini): nada se mistura
/// com os outros ports.
/// </summary>
public static class VictoryAmd
{
    public const string Folder = "victory-amd";
    public const string Script = "VIctory.ps1";

    /// <summary>A pasta onde ficou o VIctory.ps1 (o zip pode ter uma pasta dentro): a do victory.exe instalado.</summary>
    public static string Dir(string game, string? installedExe)
    {
        if (installedExe is { Length: > 0 })
        {
            var d = Path.GetDirectoryName(Path.Combine(game, installedExe));
            if (d is not null && File.Exists(Path.Combine(d, Script))) return d;
        }
        var root = Path.Combine(game, Folder);
        try
        {
            if (File.Exists(Path.Combine(root, Script))) return root;
            var found = Directory.EnumerateFiles(root, Script, SearchOption.AllDirectories).FirstOrDefault();
            if (found is not null) return Path.GetDirectoryName(found)!;
        }
        catch { /* ainda não instalado */ }
        return root;
    }

    public static string DataDir(string dir) => Path.Combine(dir, "data");
    public static string CacheDir(string dir) => Path.Combine(dir, "cache");
    public static string LogDir(string dir) => Path.Combine(dir, "logs");
    private static string IniPath(string dir) => Path.Combine(dir, "victory.ini");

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
        var path = IniPath(dir);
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
        var path = IniPath(dir);
        Directory.CreateDirectory(dir);
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        foreach (var (key, value) in values)
        {
            var entry = key + "=" + value;
            var at = lines.FindIndex(l => l.TrimStart('\uFEFF').StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
            if (at >= 0) lines[at] = entry; else lines.Add(entry);
        }
        File.WriteAllLines(path, lines, new UTF8Encoding(true)); // o Set-Content -Encoding UTF8 dele grava com BOM
    }

    /// <summary>
    /// PRÉ-COMPILAR dentro do launcher: o VIctory.ps1 -Warm sem janela. Ele roda o "shaders" e o "warm" do victory.exe
    /// no mesmo console (-NoNewWindow), então o progresso vem para o launcher, no formato do Victory.
    /// </summary>
    public static ProcessStartInfo WarmEmbedded(string dir)
    {
        var psi = ShaderPreload.Embedded(new ProcessStartInfo("powershell.exe") { WorkingDirectory = dir });
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(dir, Script), "-Warm" }) psi.ArgumentList.Add(a);
        PortEnv.Clean(psi, "vamd");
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
                     HiddenRun.PowerShellStartProcessOverride(("victory*.exe", gameOut, gameErr), ("*.cmd", prepOut, prepErr))
                     + $"& {Q(Path.Combine(dir, Script))} -NoGui; exit $LASTEXITCODE" })
            psi.ArgumentList.Add(a);
        PortEnv.Clean(psi, "vamd");
        return psi;
    }

    /// <summary>O script dele ("-NoGui" joga, "-Warm" pré-compila, "" abre a janela de opções).</summary>
    public static ProcessStartInfo StartInfo(string dir, string mode)
    {
        var gui = mode.Length == 0;
        var psi = new ProcessStartInfo("powershell.exe")
        {
            Arguments = $"-NoProfile -ExecutionPolicy Bypass {(gui ? "-WindowStyle Hidden " : "")}-File \"{Path.Combine(dir, Script)}\"{(gui ? "" : " " + mode)}",
            WorkingDirectory = dir,
            UseShellExecute = false,
            CreateNoWindow = !gui && mode == "-NoGui", // jogar: sem console; pré-compilar mostra a janela de progresso dele
        };
        PortEnv.Clean(psi, "vamd"); // nada dos outros ports (o script também tira as VICTORY_* que herda)
        return psi;
    }

    /// <summary>As opções principais salvas no victory.ini (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(string dir)
    {
        var ini = ReadIni(dir);
        var s = new Dictionary<string, string>();
        foreach (var (key, name) in new[] { ("Quality", "VAMD_QUALITY"), ("Console", "VAMD_CONSOLE"), ("Upscaler", "VAMD_UPSCALER"), ("FrameGen", "VAMD_FRAMEGEN") })
            s[name] = ini.TryGetValue(key, out var v) && v.Length is > 0 and <= 30 ? v : "Auto";
        return s;
    }
}
