using System.Text;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>Quantos estão com o launcher aberto e quantos estão jogando (no total e em cada port).</summary>
public sealed record OnlineCounts(int Online, int Playing, Dictionary<string, (int Online, int Playing)> Ports);

/// <summary>
/// O contador de online (servidor-online/online.py, na VPS): a cada minuto o launcher manda um "estou aqui" com um
/// código anônimo (Settings.InstallId, sorteado na instalação), o port escolhido e se o jogo está aberto, e recebe
/// as contas de volta. Ao sair, avisa para sair da conta na hora. Sem endereço configurado (Config.OnlineUrl), nada.
/// </summary>
public static class Online
{
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(60);

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"LauncherDoRafa/{AppInfo.Version.ToString(3)}");
        return http;
    }

    private static string Url(Config cfg, string path) => cfg.OnlineUrl.TrimEnd('/') + path;

    public static bool Enabled(Config cfg) =>
        cfg.OnlineUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || cfg.OnlineUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    /// <summary>"Estou aqui". Devolve as contas, ou null se o servidor não respondeu (sem internet, fora do ar).</summary>
    public static async Task<OnlineCounts?> PingAsync(Config cfg, string id, string port, bool playing, CancellationToken ct)
    {
        if (!Enabled(cfg)) return null;
        try
        {
            using var resp = await Http.PostAsync(Url(cfg, "/ping"), Json(new { id, port, playing }), ct);
            if (!resp.IsSuccessStatusCode && (int)resp.StatusCode != 429) return null; // 429: não contou este, mas as contas vêm
            return Parse(await resp.Content.ReadAsStringAsync(ct));
        }
        catch { return null; }
    }

    /// <summary>Saindo: tira da conta na hora (sem esperar os 2 minutos e meio). Espera no máximo 2 s.</summary>
    public static void Bye(Config cfg, string id)
    {
        if (!Enabled(cfg)) return;
        try { Http.PostAsync(Url(cfg, "/bye"), Json(new { id })).Wait(TimeSpan.FromSeconds(2)); }
        catch { /* saindo de qualquer jeito */ }
    }

    /// <summary>JSON com o tamanho no cabeçalho (o PostAsJsonAsync manda em pedaços, sem tamanho, e o servidor recusa).</summary>
    private static StringContent Json(object body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    public static OnlineCounts? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var ports = new Dictionary<string, (int, int)>();
            if (r.TryGetProperty("ports", out var p) && p.ValueKind == JsonValueKind.Object)
                foreach (var e in p.EnumerateObject())
                    ports[e.Name] = (e.Value.TryGetProperty("online", out var o) ? o.GetInt32() : 0,
                                     e.Value.TryGetProperty("playing", out var g) ? g.GetInt32() : 0);
            return new OnlineCounts(r.GetProperty("online").GetInt32(), r.TryGetProperty("playing", out var pl) ? pl.GetInt32() : 0, ports);
        }
        catch { return null; }
    }
}
