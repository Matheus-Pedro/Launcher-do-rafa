using System.Diagnostics;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>
/// O CONFIGURAR do Donnie com as mesmas opções do F1 dele, tiradas do próprio donnie.exe ("donnie launcher-data": a
/// lista do menu, com as abas, os nomes, o que cada uma faz e os valores em português, inglês e espanhol). Assim o
/// launcher e o jogo mostram sempre as mesmas opções, com os mesmos nomes, e uma opção nova do Donnie aparece aqui
/// sem mudar o launcher. A lista fica guardada por versão do donnie.exe (launcher-menu.json na pasta do Donnie);
/// sem ela (Donnie ainda não instalado, ou um donnie.exe antigo), vale a lista fixa de DonnieSettings.
/// </summary>
public static class DonnieMenu
{
    /// <summary>O modo do F1 (Qualidade, Equilibrado, Desempenho): trava as abas de imagem, luz e velocidade.</summary>
    public const string ModeVar = "DONNIE_PRESET";

    /// <summary>As abas que o modo trava (LOCKED_TABS do menu.rs): mudar uma delas aqui volta o modo a Personalizado.</summary>
    private static readonly int[] LockedTabs = [0, 1, 2];

    private static string CachePath => Path.Combine(Donnie.Home, "launcher-menu.json");

    /// <summary>
    /// O começo do "stamp" das listas lidas em UTF-8. As de antes (launcher 3.0.92 e anteriores) foram lidas na página de
    /// código do Windows e ficaram com "GeraÃ§Ã£o" no lugar de "Geração" (report #23 do painel, 03/12): sem ele, a
    /// lista guardada não vale e é pedida de novo ao donnie.exe.
    /// </summary>
    private const string Utf8Stamp = "u8:";

    private static VictoryOption[]? _options;
    private static HashSet<string> _locked = [];
    private static string _lang = "";
    private static DateTime _staleCache;

    /// <summary>As opções do F1 no idioma do launcher, ou null sem a lista (aí vale a fixa).</summary>
    public static VictoryOption[]? Options
    {
        get
        {
            if (_options is not null && _lang == Tr.Lang) return _options;
            try
            {
                if (!File.Exists(CachePath)) return null;
                var when = File.GetLastWriteTimeUtc(CachePath);
                if (when == _staleCache) return null; // a guardada é da leitura antiga: não lê de novo a cada opção
                Parse(File.ReadAllText(CachePath));
                if (_options is null) _staleCache = when;
            }
            catch { _options = null; }
            return _options;
        }
    }

    /// <summary>Se a opção fica numa aba que o modo do F1 trava.</summary>
    public static bool LockedByMode(string var) => Options is not null && _locked.Contains(var);

    /// <summary>
    /// Pede a lista ao donnie.exe instalado quando ele mudou desde a última vez (outra versão). Em segundo plano; true
    /// se a lista mudou (o CONFIGURAR pode se refazer).
    /// </summary>
    public static async Task<bool> RefreshAsync(string exe, CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(exe)) return false;
        var info = new FileInfo(exe);
        var stamp = $"{Utf8Stamp}{info.Length}:{info.LastWriteTimeUtc.Ticks}";
        try
        {
            if (File.Exists(CachePath) && JsonDocument.Parse(File.ReadAllText(CachePath)).RootElement.TryGetProperty("stamp", out var s) && s.GetString() == stamp)
                return false;
        }
        catch { /* refaz */ }
        var psi = new ProcessStartInfo(exe, "launcher-data")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            // o donnie.exe escreve em UTF-8; sem isso o .NET lê na página de código do Windows e os acentos viram "Ã§"
            StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(exe)!,
        };
        PortEnv.Clean(psi, Donnie.Key);
        Donnie.Allow(psi);
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return false;
            var read = p.StandardOutput.ReadToEndAsync(ct);
            _ = p.StandardError.ReadToEndAsync(ct);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(30));
            try { await p.WaitForExitAsync(limit.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { try { p.Kill(true); } catch { } return false; }
            var text = await read;
            var start = text.IndexOf('{');
            if (start < 0) return false;
            using var doc = JsonDocument.Parse(text[start..]);
            if (!doc.RootElement.TryGetProperty("menu", out var menu) || !menu.TryGetProperty("items", out _)) return false;
            var json = "{\"stamp\":" + JsonSerializer.Serialize(stamp) + ",\"menu\":" + menu.GetRawText() + "}";
            Directory.CreateDirectory(Donnie.Home);
            await File.WriteAllTextAsync(CachePath, json, ct);
            _options = null;
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch { return false; }
    }

    /// <summary>"[pt, en, es]" no idioma do launcher (o russo usa o inglês).</summary>
    private static string Pick(JsonElement l3)
    {
        if (l3.ValueKind != JsonValueKind.Array || l3.GetArrayLength() < 3) return l3.ValueKind == JsonValueKind.String ? l3.GetString() ?? "" : "";
        var at = Tr.Lang switch { "pt" => 0, "es" => 2, _ => 1 };
        return l3[at].GetString() ?? "";
    }

    private static void Parse(string text)
    {
        using var doc = JsonDocument.Parse(text);
        // uma lista guardada antes da leitura em UTF-8 tem os acentos estragados: vale a lista fixa até a nova chegar
        if (!doc.RootElement.TryGetProperty("stamp", out var st) || st.GetString()?.StartsWith(Utf8Stamp) != true)
        {
            _options = null;
            return;
        }
        var menu = doc.RootElement.GetProperty("menu");
        var tabs = menu.GetProperty("tabs").EnumerateArray().Select(Pick).ToArray();
        var items = new List<(int Tab, int Order, VictoryOption Option)>();
        var locked = new HashSet<string>();
        var order = 0;
        var standard = Tr.T("Padrão do Donnie");
        foreach (var it in menu.GetProperty("items").EnumerateArray())
        {
            var var = it.GetProperty("var").GetString() ?? "";
            if (var.Length == 0 || var == ModeVar) continue; // o modo: os presets de cima fazem o papel dele aqui
            var tab = it.GetProperty("tab").GetInt32();
            var values = it.GetProperty("values").EnumerateArray()
                .Select(v => (Value: v[0].GetString() ?? "", Label: Pick(v[1]))).ToList();
            if (values.Count == 0) continue;
            // sem valor no arquivo, o Donnie usa o padrão dele (o que o play decide): "Padrão do Donnie", e não a
            // primeira opção da lista como se fosse a escolhida
            if (!values.Any(v => v.Value.Length == 0)) values.Insert(0, ("", standard));
            var about = Pick(it.GetProperty("about"));
            var live = it.TryGetProperty("live", out var l) && l.ValueKind == JsonValueKind.True;
            if (live) about = about.Length > 0 ? about + " " + Tr.T("(Muda na hora, com o jogo aberto.)") : Tr.T("(Muda na hora, com o jogo aberto.)");
            var option = var == "DONNIE_MENU_RES"
                ? new VictoryOption(var, Pick(it.GetProperty("label")), about, values.ToArray(), OnlyWhenVar: "DONNIE_MENU_CONSOLE", OnlyWhenValue: "series-x")
                : new VictoryOption(var, Pick(it.GetProperty("label")), about, values.ToArray());
            items.Add((tab, order++, option));
            if (LockedTabs.Contains(tab)) locked.Add(var);
        }
        // a câmera no mouse é só do launcher (o F1 não tem): fica com os controles
        items.Add((3, order++, new VictoryOption("DONNIE_MOUSE_LOOK", Tr.T("Mouse na câmera"),
            Tr.T("O mouse gira a câmera; botão esquerdo atira e o direito mira. As teclas mudam no F1, CONTROLES."),
            [("", Tr.T("Desligado")), ("1", Tr.T("Normal")), ("0.5", Tr.T("Lento")), ("2", Tr.T("Rápido"))])));
        var list = new List<VictoryOption>();
        foreach (var group in items.OrderBy(i => i.Tab).ThenBy(i => i.Order).GroupBy(i => i.Tab))
        {
            var first = true;
            foreach (var (tab, _, option) in group)
            {
                list.Add(first ? option with { Section = tab < tabs.Length ? tabs[tab].ToUpper(Tr.Culture) : null } : option);
                first = false;
            }
        }
        _options = list.ToArray();
        _locked = locked;
        _lang = Tr.Lang;
    }
}
