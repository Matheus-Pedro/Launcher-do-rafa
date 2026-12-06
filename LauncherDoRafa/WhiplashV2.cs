using System.Diagnostics;
using System.Text.Json;
using System.IO.Compression;

namespace LauncherDoRafa;

/// <summary>Whiplash 2: comandos próprios, dados isolados e perfil AMD extraído do script da fonte verificada.</summary>
public static class WhiplashV2
{
    public static void ValidatePackage(ZipArchive zip, string executable)
    {
        try
        {
            var marker = zip.GetEntry("whiplash-runtime.json") ?? throw new InvalidDataException("Falta o marcador do pacote Whiplash v2.");
            if (marker.Length > 128_000 || zip.GetEntry(executable) is null || zip.GetEntry("D3D12/D3D12Core.dll") is null
                || !zip.Entries.Any(e => e.FullName.Equals("vcruntime140.dll", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("O pacote Whiplash v2 está incompleto.");
            using var stream = marker.Open();
            using var doc = JsonDocument.Parse(stream);
            var r = doc.RootElement;
            var port = executable == AmdExe ? "amd" : "nvidia";
            if (r.GetProperty("generation").GetInt32() != 2 || r.GetProperty("port").GetString() != port
                || r.GetProperty("executable").GetString() != executable || r.GetProperty("defaults").ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("O pacote não corresponde a esta variante do Whiplash v2.");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        { throw new InvalidDataException("O marcador do Whiplash v2 é inválido.", e); }
    }
    public const string AmdExe = "whiplash.exe";
    public static string Home(string port) => Path.Combine(Whiplash.Home(port), "v2");
    public static string StreamlineDir => Path.Combine(Home(Whiplash.NvidiaKey), "nvidia-sdk", "Streamline", "bin", "x64");

    public static bool IsV2(string? exe)
    {
        if (string.IsNullOrWhiteSpace(exe)) return false;
        // The package lives in its own v2 directory. Never infer v2 from a marker left in the legacy directory.
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(exe)!, "whiplash-runtime.json")));
            var r = doc.RootElement;
            return r.GetProperty("generation").GetInt32() == 2
                && r.GetProperty("executable").GetString()!.Equals(Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public static bool Installed(string port, Settings s) =>
        IsV2(Whiplash.Exe(port, s.GamePath, s.InstalledFor(s.GamePath, port)?.Exe));

    public static string ActiveHome(string port, Settings s) => Installed(port, s) ? Home(port) : Whiplash.Home(port);
    public static Dictionary<string, string> Saved(string port, Settings s) => port == Whiplash.NvidiaKey ? s.WhipNvV2Options : s.WhipAmdV2Options;
    public static Dictionary<string, string> Current(string port, Settings s) =>
        Options(port).ToDictionary(o => o.Var, o => Saved(port, s).GetValueOrDefault(o.Var, ""));

    private static readonly VictoryOption[] Common =
    [
        new("W2_CONSOLE", "Perfil do console", "Series S usa menos memória; Series X é o padrão da equipe.", [("", "Series X (padrão)"), ("s", "Series S (mais leve)")], Section: "IMAGEM"),
        new("W2_FULLSCREEN", "Tela cheia sem borda", "Abre em tela cheia sem borda.", [("", "Desligado"), ("1", "Ligado")]),
    ];

    public static VictoryOption[] Options(string port) => port == Whiplash.NvidiaKey
        ? [Common[0],
            new("W2_FPS", "Limite de FPS", "Limite aplicado na abertura. As demais opções gráficas ficam no F10 do Whiplash v2; F9 mostra a telemetria.", [("", "60 (padrão)"), ("30", "30"), ("40", "40")], Section: "DESEMPENHO"),
            new("W2_BUDGET", "Memória para streaming", "Orçamento do jogo em MB. Automático mantém o perfil do console.", [("", "Automático"), ("2000", "2000 MB"), ("3072", "3072 MB")]),
            new("W2_INTRO", "Vídeo de abertura", "O padrão pula a abertura, como o script da equipe.", [("", "Pular"), ("1", "Mostrar")])]
        : [Common[0],
            new("W2_MODE", "Resolução", "Os modos FSR da equipe; Automático usa FSR 4K quando a biblioteca está disponível, ou a imagem nativa.", [("", "Automático"), ("native", "Nativo"), ("1440p", "FSR 1440p"), ("4k", "FSR 4K")]),
            new("W2_PRESET", "Qualidade do FSR", "A qualidade do upscaler nos modos FSR.", [("", "Qualidade"), ("balanced", "Equilibrado"), ("performance", "Desempenho")]), Common[1],
            new("W2_FPS", "Limite de FPS", "Sem limite é o padrão do script da equipe.", [("", "Sem limite (padrão)"), ("30", "30"), ("40", "40"), ("60", "60")], Section: "DESEMPENHO"),
            new("W2_PANEL", "Contador de FPS", "O painel de desempenho do port.", [("", "Ligado"), ("0", "Desligado")])];

    /// <summary>Copy saves + storage, once, atomically. Never touch existing v2 title data or import old settings.</summary>
    public static void CopySaves(string legacyHome, string v2Home, string titleId = Whiplash.TitleId)
    {
        if (titleId.Length != 8 || !titleId.All(Uri.IsHexDigit)) throw new ArgumentException("Invalid title ID", nameof(titleId));
        var from = Path.Combine(legacyHome, "data", titleId);
        var into = Path.Combine(v2Home, "data", titleId);
        if (!Directory.Exists(Path.Combine(from, "saves")) || Directory.Exists(into)) return;
        var parent = Path.GetDirectoryName(into)!;
        Directory.CreateDirectory(parent);
        var stage = Path.Combine(parent, ".save-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(stage);
            var scan = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var file in Directory.EnumerateFiles(from, "*", scan))
            {
                var rel = Path.GetRelativePath(from, file);
                var top = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
                if (top is not ("saves" or "storage")) continue;
                var target = Path.Combine(stage, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: false);
            }
            if (!Directory.Exists(into)) Directory.Move(stage, into);
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true); }
    }

    public static ProcessStartInfo PlayInfo(string port, string exe, string game, Dictionary<string, string> options, string home)
    {
        var psi = EnvironmentFor(port, exe, game, options, home);
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add(Path.Combine(game.TrimEnd('\\', '/'), "game_scarlett_master.exe"));
        psi.ArgumentList.Add("--execute");
        psi.ArgumentList.Add("--console");
        psi.ArgumentList.Add(options.GetValueOrDefault("W2_CONSOLE") == "s" ? "series-s" : "series-x");
        if (port == Whiplash.NvidiaKey)
        {
            var budget = options.GetValueOrDefault("W2_BUDGET");
            if (budget is "2000" or "3072")
            {
                psi.ArgumentList.Add("--stream-budget"); psi.ArgumentList.Add(budget);
            }
            if (options.GetValueOrDefault("W2_INTRO") != "1") { psi.ArgumentList.Add("--"); psi.ArgumentList.Add("-skipToIIS"); }
        }
        return psi;
    }

    public static ProcessStartInfo EnvironmentFor(string port, string exe, string game, Dictionary<string, string> options, string home)
    {
        string V(string key) => options.GetValueOrDefault(key, "");
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true };
        PortEnv.Clean(psi, port);
        psi.Environment["WHIPLASH_GAME_DIR"] = game.TrimEnd('\\', '/');
        psi.Environment["WHIPLASH_DATA_DIR"] = Path.Combine(home, "data");
        psi.Environment["WHIPLASH_CACHE_DIR"] = Path.Combine(home, "cache");
        var ffx = Path.Combine(Path.GetDirectoryName(exe)!, "fidelityfx");
        if (port == Whiplash.NvidiaKey)
        {
            psi.Environment["WHIPLASH_FRAME_RATE"] = V("W2_FPS") is "30" or "40" ? V("W2_FPS") : "60";
            psi.Environment["WHIPLASH_DLSS_PATH"] = Path.Combine(home, "nvidia-sdk", "Streamline", "bin", "x64");
            psi.Environment["WHIPLASH_FSR_PATH"] = ffx;
        }
        else
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(exe)!, "whiplash-runtime.json")));
            foreach (var item in doc.RootElement.GetProperty("defaults").EnumerateObject())
                if (item.Name.StartsWith("WHIPLASH_", StringComparison.Ordinal) && item.Value.ValueKind == JsonValueKind.String)
                    psi.Environment[item.Name] = item.Value.GetString();
            // The literal defaults plus the default values of the script's conditional switches.
            psi.Environment["WHIPLASH_FULLSCREEN"] = V("W2_FULLSCREEN") == "1" ? "1" : "0";
            psi.Environment["WHIPLASH_PANEL"] = V("W2_PANEL") == "0" ? "0" : "1";
            psi.Environment["WHIPLASH_ENHANCED_BARRIERS"] = psi.Environment["WHIPLASH_BARRIER_NATIVE"] = "1";
            psi.Environment["WHIPLASH_WC_NO_BACK"] = "1";
            psi.Environment["WHIPLASH_WC_NO_BACK_MIN_KB"] = "64";
            psi.Environment["WHIPLASH_NON_COHERENT_NO_BACK"] = "0";
            psi.Environment["WHIPLASH_PORT_CONSTANTS"] = "1";
            psi.Environment["WHIPLASH_PORT_DESCRIPTORS"] = "0";
            var gb = GpuInfo.VideoMemory / (double)(1UL << 30);
            psi.Environment["WHIPLASH_MEMORY_CARD_MB"] = gb >= 20 ? "4096" : gb is > 0 and < 14 ? "1536" : "2560";
            psi.Environment["WHIPLASH_D3D12_DRED"] = "light";
            psi.Environment["WHIPLASH_FPS_CAP"] = V("W2_FPS") is "30" or "40" or "60" ? V("W2_FPS") : "0";
            var fsr = File.Exists(Path.Combine(ffx, "amd_fidelityfx_upscaler_dx12.dll"));
            if (fsr) psi.Environment["WHIPLASH_FIDELITYFX_DIR"] = ffx;
            var mode = V("W2_MODE") is "native" or "1440p" or "4k" ? V("W2_MODE") : fsr ? "4k" : "native";
            var preset = V("W2_PRESET") is "balanced" or "performance" ? V("W2_PRESET") : "quality";
            psi.Environment["WHIPLASH_FSR_1440P"] = mode == "1440p" ? preset : "0";
            psi.Environment["WHIPLASH_FSR_4K"] = mode == "4k" ? preset : "0";
            psi.Environment["WHIPLASH_UI_1440P_VIEWPORT"] = mode == "1440p" ? "1" : "0";
        }
        return psi;
    }
}
