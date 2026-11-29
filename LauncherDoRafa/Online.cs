using System.Text;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>Quantos estão com o launcher aberto e quantos estão jogando (no total e em cada port).</summary>
/// <param name="Stars">Estrelas do repositório no GitHub (o servidor pergunta a cada 2 min). null = o servidor não mandou.</param>
public sealed record OnlineCounts(int Online, int Playing, Dictionary<string, (int Online, int Playing)> Ports, int? Stars = null);

/// <summary>
/// O contador de online (servidor-online/online.py, na VPS), em tempo real:
///   - "estou aqui" (POST /ping) com um código anônimo (Settings.InstallId, sorteado na instalação), o port e se o
///     jogo está aberto: ao abrir, quando o jogo abre ou fecha, e a cada 25 s;
///   - uma conexão aberta em /stream: o servidor manda a conta nova na hora em que alguém entra, sai, abre ou fecha
///     o jogo. Se ela cai (o launcher fechou ou caiu), o servidor tira este código da conta na hora.
/// Ao sair, avisa (/bye). Sem endereço configurado (Config.OnlineUrl), nada.
/// </summary>
public static class Online
{
    /// <summary>De quanto em quanto tempo vai o "estou aqui" (o servidor tira quem some por 75 s).</summary>
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(25);

    /// <summary>Para o /stream: sem tempo limite (fica aberto enquanto o launcher estiver aberto).</summary>
    private static readonly HttpClient StreamHttp = new() { Timeout = Timeout.InfiniteTimeSpan };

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

    /// <summary>
    /// Fica ouvindo o /stream até <paramref name="ct"/> cancelar: cada conta nova vai para <paramref name="onCounts"/>.
    /// Caiu (internet, servidor reiniciando), espera um pouco e conecta de novo; <paramref name="onConnected"/> roda a
    /// cada conexão (para mandar o "estou aqui" na hora: a conexão anterior ter caído tirou o código da conta).
    /// Sem nada do servidor por 40 s (ele manda sinal a cada 15), conecta de novo.
    /// </summary>
    public static async Task ListenAsync(Config cfg, string id, Action<OnlineCounts> onCounts, Func<Task> onConnected, CancellationToken ct)
    {
        var wait = TimeSpan.FromSeconds(2);
        while (Enabled(cfg) && !ct.IsCancellationRequested)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, Url(cfg, "/stream?id=" + Uri.EscapeDataString(id)));
                req.Headers.Accept.ParseAdd("text/event-stream");
                using var resp = await StreamHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (resp.IsSuccessStatusCode)
                {
                    wait = TimeSpan.FromSeconds(2);
                    await onConnected();
                    await using var body = await resp.Content.ReadAsStreamAsync(ct);
                    using var reader = new StreamReader(body, Encoding.UTF8);
                    while (!ct.IsCancellationRequested)
                    {
                        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        quiet.CancelAfter(TimeSpan.FromSeconds(40));
                        var line = await reader.ReadLineAsync(quiet.Token);
                        if (line is null) break; // o servidor fechou
                        if (line.StartsWith("data:", StringComparison.Ordinal) && Parse(line[5..].Trim()) is { } c) onCounts(c);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch { /* caiu ou ficou mudo: conecta de novo */ }
            try { await Task.Delay(wait, ct); } catch (OperationCanceledException) { return; }
            wait = TimeSpan.FromSeconds(Math.Min(60, wait.TotalSeconds * 2)); // fora do ar: cada vez espera mais
        }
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
            return new OnlineCounts(r.GetProperty("online").GetInt32(), r.TryGetProperty("playing", out var pl) ? pl.GetInt32() : 0, ports,
                                    r.TryGetProperty("stars", out var st) && st.ValueKind == JsonValueKind.Number ? st.GetInt32() : null);
        }
        catch { return null; }
    }
}
