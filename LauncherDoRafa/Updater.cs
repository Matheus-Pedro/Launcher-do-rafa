using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace LauncherDoRafa;

/// <param name="Sha256">Hash informado pelo GitHub para o arquivo (campo "digest"), se houver.</param>
public sealed record ReleaseAsset(string Name, string Url, long Size, string? Sha256 = null);

/// <param name="FromMirror">true = veio do backup no repositório do Launcher do Rafa.</param>
public sealed record ReleaseInfo(string Tag, string Title, string Notes, DateTimeOffset? Published,
    ReleaseAsset Asset, bool FromMirror = false);

/// <summary>Uma versão para a tela VERSÕES: na origem oficial, no backup do Launcher do Rafa, ou nos dois.</summary>
public sealed record VersionChoice(string Tag, DateTimeOffset? Published, bool Official, bool Backup);

/// <summary>Conversa com a API de releases do GitHub.</summary>
public static class GitHub
{
    public static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("LauncherDoRafa", AppInfo.Version.ToString(3)));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return http;
    }

    /// <summary>
    /// GET na API do GitHub guardando a última resposta de cada endereço em %APPDATA%\LauncherDoRafa\github-cache.
    /// A API deixa só 60 consultas por hora por internet sem login (e a operadora pode pôr várias casas no mesmo
    /// IP), então: <paramref name="stillCurrent"/> diz se a guardada ainda vale (ex.: a tag que a página do GitHub
    /// mostra é a mesma) e aí nem pergunta; <paramref name="maxAge"/> usa a guardada se for mais nova que isso.
    /// Sem internet ou no limite, usa a última guardada em vez de falhar.
    /// </summary>
    public static async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct,
        Func<JsonElement, bool>? stillCurrent = null, TimeSpan? maxAge = null)
    {
        var cached = ReadCache(url);
        if (cached is not null)
        {
            var doc = JsonDocument.Parse(cached.Body);
            var fresh = maxAge is { } age && DateTime.UtcNow - File.GetLastWriteTimeUtc(CachePath(url)) < age;
            bool current;
            try { current = fresh || (stillCurrent?.Invoke(doc.RootElement) ?? false); } catch { current = false; }
            if (current) return doc;
            doc.Dispose();
        }
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (cached?.ETag is { Length: > 0 } etag && EntityTagHeaderValue.TryParse(etag, out var tag))
                req.Headers.IfNoneMatch.Add(tag);
            using var resp = await Http.SendAsync(req, ct);
            if (resp.StatusCode == System.Net.HttpStatusCode.NotModified && cached is not null)
                return JsonDocument.Parse(cached.Body);
            if (IsGoneStatus(resp.StatusCode))
                throw new GoneException(resp.StatusCode); // o repositório saiu do ar: a resposta guardada não vale mais
            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadAsStringAsync(ct);
            var doc = JsonDocument.Parse(body);
            WriteCache(url, resp.Headers.ETag?.ToString(), body);
            return doc;
        }
        catch (Exception ex) when (cached is not null && ex is not GoneException && !(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            return JsonDocument.Parse(cached.Body); // GitHub fora do ar / limite por hora / sem internet
        }
    }

    /// <summary>404, 410 ou 451 (bloqueado por motivo legal): o endereço não existe mais, não é falha passageira.</summary>
    private static bool IsGoneStatus(System.Net.HttpStatusCode code) =>
        code is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Gone || (int)code == 451;

    /// <summary>A API respondeu que aquilo não existe mais (404/410/451): quem chama não usa a resposta guardada.</summary>
    public sealed class GoneException(System.Net.HttpStatusCode code)
        : HttpRequestException($"GitHub: {(int)code}", null, code);

    // ---- o repositório oficial de cada port ainda existe? (pela página do github.com, sem gastar a cota da API)

    /// <summary>Ok; Renamed (o GitHub redireciona para outro nome); Gone (404: apagado ou privado); Blocked (451); Unknown (sem resposta).</summary>
    public enum RepoState { Unknown, Ok, Renamed, Gone, Blocked }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (RepoState State, string? NewName, DateTime At)> RepoStates = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>O que aconteceu com o repositório (guardado por 30 minutos). NewName: "dono/repo" novo, no Renamed.</summary>
    public static async Task<(RepoState State, string? NewName)> RepoStateAsync(string owner, string repo, CancellationToken ct)
    {
        var key = owner + "/" + repo;
        if (RepoStates.TryGetValue(key, out var had) && DateTime.UtcNow - had.At < TimeSpan.FromMinutes(30)) return (had.State, had.NewName);
        var result = (State: RepoState.Unknown, NewName: (string?)null);
        try
        {
            using var resp = await Page.GetAsync($"https://github.com/{owner}/{repo}", HttpCompletionOption.ResponseHeadersRead, ct);
            var code = (int)resp.StatusCode;
            if (code is >= 200 and < 300) result = (RepoState.Ok, null);
            else if (code is 301 or 302 or 307 or 308 && resp.Headers.Location is { } to)
            {
                var path = (to.IsAbsoluteUri ? to.AbsolutePath : to.OriginalString).Trim('/').Split('/');
                result = path.Length >= 2 && !$"{path[0]}/{path[1]}".Equals(key, StringComparison.OrdinalIgnoreCase)
                    ? (RepoState.Renamed, $"{path[0]}/{path[1]}") : (RepoState.Ok, null);
            }
            else if (code == 451) result = (RepoState.Blocked, null);
            else if (code is 404 or 410) result = (RepoState.Gone, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* sem internet: Unknown, e tenta a origem como sempre */ }
        if (result.State != RepoState.Unknown) RepoStates[key] = (result.State, result.NewName, DateTime.UtcNow);
        return result;
    }

    /// <summary>A origem saiu do ar (apagada, privada ou bloqueada): o port só vem do backup do Launcher do Rafa.</summary>
    public static async Task<bool> UpstreamGoneAsync(string owner, string repo, CancellationToken ct) =>
        (await RepoStateAsync(owner, repo, ct)).State is RepoState.Gone or RepoState.Blocked;

    /// <summary>
    /// Versão de teste ("-test", "-pre", "-rc", "-beta", "-alpha" ou marcada como pré-lançamento): o "latest" do GitHub
    /// não escolhe essas, então o backup também não (os backups antigos não guardaram a marca de pré-lançamento).
    /// </summary>
    public static bool IsPreview(JsonElement release) =>
        (release.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True)
        || System.Text.RegularExpressions.Regex.IsMatch(Str(release, "tag_name"), @"[-_.](test|pre|rc|beta|alpha)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// As releases do repositório do launcher, página por página (100 cada), até <paramref name="enough"/> dizer que
    /// já basta ou acabar. O mandy publica várias por dia, então os backups dos outros ports passam das 100 mais novas.
    /// </summary>
    public static async Task<List<JsonElement>> ReleasePagesAsync(string owner, string repo, CancellationToken ct,
        Func<List<JsonElement>, bool>? enough = null, int maxPages = 6, TimeSpan? maxAge = null)
    {
        var all = new List<JsonElement>();
        for (var page = 1; page <= maxPages; page++)
        {
            var url = page == 1 ? ReleasesUrl(owner, repo) : ReleasesUrl(owner, repo) + "&page=" + page;
            using var doc = await GetJsonAsync(url, ct, maxAge: maxAge ?? (page == 1 ? null : TimeSpan.FromMinutes(30)));
            var count = 0;
            foreach (var r in doc.RootElement.EnumerateArray()) { all.Add(r.Clone()); count++; }
            if (count < 100 || (enough?.Invoke(all) ?? false)) break;
        }
        return all;
    }

    private sealed record CacheEntry(string? ETag, string Body);

    private static string CacheDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LauncherDoRafa", "github-cache");

    private static string CachePath(string url) =>
        Path.Combine(CacheDir, Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url)))[..32] + ".json");

    private static CacheEntry? ReadCache(string url)
    {
        try
        {
            var path = CachePath(url);
            return File.Exists(path) ? JsonSerializer.Deserialize<CacheEntry>(File.ReadAllText(path)) is { Body.Length: > 0 } e ? e : null : null;
        }
        catch { return null; }
    }

    private static void WriteCache(string url, string? etag, string body)
    {
        try
        {
            Directory.CreateDirectory(CacheDir);
            var path = CachePath(url);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(new CacheEntry(etag, body)));
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch { /* sem cache: só não ajuda da próxima vez */ }
    }

    public static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    public static List<ReleaseAsset> Assets(JsonElement release) =>
        release.GetProperty("assets").EnumerateArray()
            .Select(a =>
            {
                var digest = Str(a, "digest");
                return new ReleaseAsset(
                    Str(a, "name"),
                    Str(a, "browser_download_url"),
                    a.GetProperty("size").GetInt64(),
                    digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..].ToLowerInvariant() : null);
            })
            .ToList();

    /// <summary>A release mais nova (não rascunho) cuja tag começa com o prefixo.</summary>
    public static async Task<JsonElement?> LatestWithPrefixAsync(string owner, string repo, string prefix, CancellationToken ct)
    {
        // A lista de releases da página (sem cota) diz qual é a mais nova; se a guardada já tem ela, nem pergunta à API.
        var newest = (await ReleaseTagsAsync(owner, repo, ct)).FirstOrDefault(t => t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        using (var doc = await GetJsonAsync(ReleasesUrl(owner, repo), ct,
                   newest is null ? null : list => BestWithPrefix(list.EnumerateArray(), prefix) is { } b && Str(b, "tag_name") == newest))
            if (BestWithPrefix(doc.RootElement.EnumerateArray(), prefix, stableOnly: true) is { } best) return best;
        // passou das 100 mais novas (ou só tem versão de teste na primeira página): as páginas seguintes
        var all = await ReleasePagesAsync(owner, repo, ct, list => BestWithPrefix(list, prefix, stableOnly: true) is not null);
        return BestWithPrefix(all, prefix, stableOnly: true) ?? BestWithPrefix(all, prefix);
    }

    /// <summary>A lista de releases de um repositório (as 100 mais novas). O mesmo endereço em todo lugar: um cache só.</summary>
    public static string ReleasesUrl(string owner, string repo) => $"https://api.github.com/repos/{owner}/{repo}/releases?per_page=100";

    private static JsonElement? BestWithPrefix(IEnumerable<JsonElement> list, string prefix, bool stableOnly = false)
    {
        JsonElement? best = null;
        DateTimeOffset bestDate = DateTimeOffset.MinValue;
        foreach (var r in list)
        {
            if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
            if (!Str(r, "tag_name").StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (stableOnly && IsPreview(r)) continue;
            // só as estáveis (o Darner): uma release sem arquivo nenhum ainda não é instalável (publicada antes do upload)
            if (stableOnly && r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array && assets.GetArrayLength() == 0) continue;
            var date = DateTimeOffset.TryParse(Str(r, "published_at"), out var p) ? p : DateTimeOffset.MinValue;
            // pela versão; a data só desempata (os backups de várias versões saem juntos, fora de ordem)
            var cmp = best is null ? 1 : CompareVersions(Str(r, "tag_name")[prefix.Length..], Str(best.Value, "tag_name")[prefix.Length..]);
            if (cmp > 0 || (cmp == 0 && date > bestDate)) { best = r.Clone(); bestDate = date; }
        }
        return best;
    }

    /// <summary>
    /// Compara o número da versão no começo da tag ("v0.6.0" &gt; "v0.5.9"; "v2026.12.01" &gt; "v2026.11.30.8"). Tags
    /// sem número (o commit do XEN) ou com o mesmo número (várias do mandy no mesmo dia) dão 0: aí decide a data.
    /// </summary>
    public static int CompareVersions(string a, string b)
    {
        static long[] Nums(string t) =>
            System.Text.RegularExpressions.Regex.Match(t, @"^[vV]?(\d+(?:\.\d+)*)") is { Success: true } m
                ? m.Groups[1].Value.Split('.').Select(n => long.TryParse(n, out var v) ? v : 0).ToArray() : [];
        var x = Nums(a);
        var y = Nums(b);
        if (x.Length == 0 || y.Length == 0) return 0;
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            var c = (i < x.Length ? x[i] : 0).CompareTo(i < y.Length ? y[i] : 0);
            if (c != 0) return c;
        }
        return 0;
    }

    // ---- páginas do github.com (não são a API: não entram nas 60 consultas por hora)

    private static readonly HttpClient Page = CreatePageClient();

    private static HttpClient CreatePageClient()
    {
        var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("LauncherDoRafa", AppInfo.Version.ToString(3)));
        return http;
    }

    /// <summary>
    /// O arquivo de uma release está lá? Um HEAD no endereço fixo (sem a API): 302 para o armazenamento = sim, 404 = não.
    /// null = não deu para saber (sem internet). O Darner publicou a v2026.12.02.01 sem o darner.exe, e o launcher
    /// montava o endereço e dava 404 no download (02/12).
    /// </summary>
    public static async Task<bool?> AssetExistsAsync(string url, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, url);
            using var resp = await Page.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            var code = (int)resp.StatusCode;
            return code is >= 200 and < 400 ? true : code is 404 or 410 ? false : null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
    }

    /// <summary>A tag da última release: github.com/dono/repo/releases/latest redireciona para .../releases/tag/&lt;tag&gt;. null = não deu.</summary>
    public static async Task<string?> LatestReleaseTagAsync(string owner, string repo, CancellationToken ct)
    {
        try
        {
            using var resp = await Page.GetAsync($"https://github.com/{owner}/{repo}/releases/latest", HttpCompletionOption.ResponseHeadersRead, ct);
            var to = resp.Headers.Location?.OriginalString ?? "";
            var at = to.LastIndexOf("/releases/tag/", StringComparison.Ordinal);
            return at < 0 ? null : Uri.UnescapeDataString(to[(at + "/releases/tag/".Length)..]);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
    }

    /// <summary>As tags das releases mais recentes (as ~10 do releases.atom), da mais nova para a mais velha. Vazia = não deu.</summary>
    public static async Task<List<string>> ReleaseTagsAsync(string owner, string repo, CancellationToken ct)
    {
        var feed = await AtomAsync($"https://github.com/{owner}/{repo}/releases.atom", ct);
        return feed?.Descendants(Atom + "entry")
                   .Select(e => (string?)e.Element(Atom + "id") ?? "")
                   .Select(id => id[(id.LastIndexOf('/') + 1)..])
                   .Where(t => t.Length > 0).ToList() ?? [];
    }

    /// <summary>O último commit de um branch (commits/&lt;branch&gt;.atom): sha e data. null = não deu.</summary>
    public static async Task<(string Sha, DateTimeOffset? Date)?> LatestCommitAsync(string repo, string branch, CancellationToken ct)
    {
        var entry = (await AtomAsync($"https://github.com/{repo}/commits/{branch}.atom", ct))?.Descendants(Atom + "entry").FirstOrDefault();
        if (entry is null) return null;
        var id = (string?)entry.Element(Atom + "id") ?? "";
        var sha = id[(id.LastIndexOf('/') + 1)..];
        if (sha.Length < 40 || !sha.All(Uri.IsHexDigit)) return null;
        DateTimeOffset? date = DateTimeOffset.TryParse((string?)entry.Element(Atom + "updated"), out var d) ? d : null;
        return (sha, date);
    }

    private static readonly System.Xml.Linq.XNamespace Atom = "http://www.w3.org/2005/Atom";

    private static async Task<System.Xml.Linq.XDocument?> AtomAsync(string url, CancellationToken ct)
    {
        try
        {
            using var resp = await Page.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;
            return System.Xml.Linq.XDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
    }

    /// <summary>Baixa para um arquivo temporário, conferindo tamanho e SHA-256 quando o GitHub informa.</summary>
    /// <summary>
    /// Pasta dos downloads em andamento. O nome do arquivo depende só da versão: parado no meio (launcher
    /// fechado, sem internet), a próxima vez continua do ".part" em vez de começar do zero.
    /// </summary>
    public static string PartialDir
    {
        get
        {
            var d = Path.Combine(Path.GetTempPath(), "LauncherDoRafa", "downloads");
            Directory.CreateDirectory(d);
            return d;
        }
    }

    /// <summary>Apaga downloads pela metade com mais de 7 dias (de versões que já passaram).</summary>
    public static void CleanOldPartials()
    {
        try
        {
            foreach (var f in Directory.GetFiles(PartialDir, "*.part"))
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > TimeSpan.FromDays(7)) File.Delete(f);
        }
        catch { /* não é importante */ }
    }

    public static async Task DownloadAsync(ReleaseAsset asset, string dest,
        IProgress<(long done, long total)>? progress, CancellationToken ct)
    {
        // Baixa para "<dest>.part" e só no fim vira "<dest>". Se já tem um pedaço, pede o resto (Range);
        // se o servidor não aceitar (ex.: zip gerado na hora), começa de novo.
        var part = dest + ".part";
        // O GitHub manda o arquivo por um endereço assinado que vence em minutos ("618 jwt:expired"): aconteceu com o
        // mandy em 5 PCs. Um pedido novo pega um endereço novo, então tenta de novo (o que já baixou fica no .part).
        for (var attempt = 1; ; attempt++)
        {
            try { await DownloadPartAsync(asset, part, progress, ct); break; }
            catch (HttpRequestException ex) when (attempt < 3 && ex.StatusCode is { } code && ((int)code == 618 || code is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden))
            {
                await Task.Delay(1500 * attempt, ct);
            }
        }
        if (File.Exists(dest)) File.Delete(dest);
        File.Move(part, dest);

        if (asset.Size > 0 && new FileInfo(dest).Length != asset.Size)
            throw new IOException("Download incompleto (tamanho não confere). Tente novamente.");

        if (asset.Sha256 is { Length: 64 })
        {
            await using var f = File.OpenRead(dest);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(f, ct)).ToLowerInvariant();
            if (hash != asset.Sha256)
                throw new IOException("O arquivo baixado não confere com o publicado no GitHub (SHA-256). Tente novamente.");
        }
    }

    private static async Task DownloadPartAsync(ReleaseAsset asset, string part, IProgress<(long done, long total)>? progress, CancellationToken ct)
    {
        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (asset.Size > 0 && have > asset.Size) { File.Delete(part); have = 0; }
        using (var req = new HttpRequestMessage(HttpMethod.Get, asset.Url))
        {
            if (have > 0) req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(have, null);
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (have > 0 && resp.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                // já estava todo baixado (ou o pedaço não serve): confere abaixo pelo tamanho/SHA-256
            }
            else
            {
                resp.EnsureSuccessStatusCode();
                var resumed = have > 0 && resp.StatusCode == System.Net.HttpStatusCode.PartialContent;
                if (!resumed) have = 0;
                var total = resp.Content.Headers.ContentLength is { } len ? len + have : asset.Size;
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using var dst = new FileStream(part, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
                var buf = new byte[1 << 16];
                long done = have;
                var tick = Stopwatch.StartNew();
                int n;
                progress?.Report((done, total));
                while ((n = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    done += n;
                    if (tick.ElapsedMilliseconds > 100) { progress?.Report((done, total)); tick.Restart(); }
                }
                progress?.Report((done, total));
            }
        }
    }
}

/// <summary>
/// De onde vem um port que sai em releases do GitHub (Victory NVIDIA, sixmoon) e onde ele fica.
/// </summary>
/// <param name="AssetName">Parte do nome do arquivo da release (.exe ou .zip).</param>
/// <param name="ExeName">Se for .zip: qual .exe de dentro é o principal (vários separados por "|": o primeiro que tiver). Vazio = o primeiro.</param>
/// <param name="MirrorPrefix">Prefixo das tags de backup no repositório do Launcher do Rafa.</param>
/// <param name="SubDir">Pasta dentro da pasta do jogo onde o zip é extraído. Vazio = a própria pasta do jogo.</param>
public sealed record PortSource(string Owner, string Repo, string AssetName, string ExeName, string MirrorPrefix, string SubDir = "")
{
    /// <summary>
    /// Nome exato do arquivo numa tag, para baixar pelo endereço fixo quando a API do GitHub está no limite.
    /// "{version}" vira a tag sem o "v". Vazio = o próprio AssetName.
    /// </summary>
    public string AssetFile { get; init; } = "";

    /// <summary>
    /// A origem não publica releases (o mandy): as versões são só as compiladas pelo launcher, no repositório dele.
    /// Não pergunta nada à origem (não gasta a cota da API do GitHub à toa).
    /// </summary>
    public bool MirrorOnly { get; init; }

    /// <summary>Geração anterior, mantida em VERSÕES e instalada no seu diretório original.</summary>
    public PortSource? LegacySource { get; init; }

    /// <summary>
    /// Prefixo das tags na própria origem (o Donnie publica "donnie-v0.1.0"). O launcher mostra e guarda a versão sem
    /// ele ("v0.1.0") e põe de volta ao perguntar à origem. Vazio = as tags da origem são a própria versão.
    /// </summary>
    public string UpstreamTagPrefix { get; init; } = "";

    /// <summary>
    /// Só versões estáveis da origem: pela lista de releases, sem as de teste ("-test", "-rc"... ou pré-lançamento), em vez
    /// do "latest" do GitHub (o Darner publicou "v2026.12.01.01-test" sem marcar como pré-lançamento).
    /// </summary>
    public bool StableOnly { get; init; }

    /// <summary>
    /// A release é um .exe solto e o port fica numa pasta dele (SubDir): o .exe vai para lá, com o nome de ExeName (o
    /// Darner publica só o darner.exe, que mora em &lt;jogo&gt;\darner). Sem isso, um .exe solto vai para a pasta do jogo.
    /// </summary>
    public bool BareExeIntoSubDir { get; init; }

    /// <summary>
    /// Só o arquivo com AssetName serve: uma release sem ele não tem este port (o jaxe NVIDIA saiu na v2026.12.03.1; as
    /// releases de antes do jaxe só têm o zip AMD, que nunca pode ir para a pasta do jaxe NVIDIA).
    /// </summary>
    public bool RequireAsset { get; init; }

    /// <summary>A tag na origem para a versão que o launcher mostra.</summary>
    public string UpstreamTag(string tag) => UpstreamTagPrefix + tag;

    /// <summary>A versão que o launcher mostra para uma tag da origem; null = a tag não é deste port (outro prefixo).</summary>
    public string? FromUpstreamTag(string tag) =>
        UpstreamTagPrefix.Length == 0 ? tag
        : tag.StartsWith(UpstreamTagPrefix, StringComparison.OrdinalIgnoreCase) ? tag[UpstreamTagPrefix.Length..] : null;

    public string AssetFileFor(string tag) =>
        AssetFile.Length > 0 ? AssetFile.Replace("{version}", tag.TrimStart('v', 'V')) : AssetName;

    /// <summary>O cool_fox fica em &lt;pasta do jogo&gt;\cool_fox (o victory.exe dele não pode sobrescrever o do Victory NVIDIA).</summary>
    public static PortSource CoolFox(Config c) =>
        new(c.CoolFoxOwner, c.CoolFoxRepo, c.CoolFoxAssetName, "victory.exe", c.CoolFoxMirrorTagPrefix, LauncherDoRafa.CoolFox.Folder);

    /// <summary>O foxhound fica em &lt;pasta do jogo&gt;\foxhound (Foxhound.exe e o victory.exe dele).</summary>
    public static PortSource Foxhound(Config c) =>
        new(c.FoxhoundOwner, c.FoxhoundRepo, c.FoxhoundAssetName, "victory.exe", c.FoxhoundMirrorTagPrefix, LauncherDoRafa.Foxhound.Folder);

    /// <summary>
    /// O VIctory AMD fica em &lt;pasta do jogo&gt;\victory-amd: o jaxe.exe e o jaxe.ps1 dele (o victory.exe e o VIctory.ps1
    /// nas versões antes do nome novo).
    /// </summary>
    public static PortSource Vamd(Config c) =>
        new(c.VamdOwner, c.VamdRepo, c.VamdAssetName, LauncherDoRafa.VictoryAmd.ExeNames, c.VamdMirrorTagPrefix, LauncherDoRafa.VictoryAmd.Folder);

    /// <summary>
    /// O jaxe NVIDIA fica em &lt;pasta do jogo&gt;\jaxe-nvidia: o jaxe.ps1, o scripts\play-nvidia.ps1 e o target\diag\jaxe.exe. A
    /// mesma release do VIctory AMD (o zip jaxe-nvidia-&lt;tag&gt;.zip) e os mesmos backups (vamd-&lt;tag&gt;).
    /// </summary>
    public static PortSource JaxeNv(Config c) =>
        new(c.VamdOwner, c.VamdRepo, c.JaxeNvAssetName, LauncherDoRafa.JaxeNvidia.ExeName, c.VamdMirrorTagPrefix, LauncherDoRafa.JaxeNvidia.Folder)
        { AssetFile = "jaxe-nvidia-v{version}.zip", RequireAsset = true };

    /// <summary>O Old Wolf fica em &lt;pasta do jogo&gt;\oldwolf (o victory.exe compilado pelo launcher, rx580\skip e D3D12).</summary>
    public static PortSource OldWolf(Config c) =>
        new(c.OldWolfOwner, c.OldWolfRepo, c.OldWolfAssetName, LauncherDoRafa.OldWolf.ExeName, c.OldWolfMirrorTagPrefix, LauncherDoRafa.OldWolf.Folder) { MirrorOnly = true };

    /// <summary>O Belobug fica em &lt;pasta do jogo&gt;\belobug (o victory.exe compilado pelo launcher e a pasta fidelityfx).</summary>
    public static PortSource Belobug(Config c) =>
        new(c.BelobugOwner, c.BelobugRepo, c.BelobugAssetName, LauncherDoRafa.Belobug.ExeName, c.BelobugMirrorTagPrefix, LauncherDoRafa.Belobug.Folder) { MirrorOnly = true };

    /// <summary>
    /// O larp fica em &lt;pasta do jogo&gt;\larp (o pacote completo deles: Larp\bin\larp.exe, o DLSS, o FSR e os shaders
    /// trocados). Só dos backups daqui (o backup-larp.yml guarda cada release deles), como os outros ports guardados.
    /// </summary>
    public static PortSource Larp(Config c) =>
        new(c.LarpOwner, c.LarpRepo, c.LarpAssetName, LauncherDoRafa.Larp.ExeName, c.LarpMirrorTagPrefix, LauncherDoRafa.Larp.NvidiaPort.Folder) { MirrorOnly = true };

    /// <summary>O larp AMD fica em &lt;pasta do jogo&gt;\larp-amd (o mesmo pacote, com o larp.exe compilado para Radeon).</summary>
    public static PortSource LarpAmd(Config c) =>
        new(c.LarpOwner, c.LarpRepo, c.LarpAmdAssetName, LauncherDoRafa.Larp.ExeName, c.LarpAmdMirrorTagPrefix, LauncherDoRafa.Larp.AmdPort.Folder) { MirrorOnly = true };

    /// <summary>O SandBar fica em &lt;pasta do jogo&gt;\sandbar (o victory.exe compilado pelo launcher, D3D12 e fidelityfx).</summary>
    public static PortSource SandBar(Config c) =>
        new(c.SandBarOwner, c.SandBarRepo, c.SandBarAssetName, LauncherDoRafa.SandBar.ExeName, c.SandBarMirrorTagPrefix, LauncherDoRafa.SandBar.Folder) { MirrorOnly = true };

    /// <summary>O MiniVI fica em &lt;pasta do jogo&gt;\minivi (o MiniVI.exe compilado pelo launcher, D3D12 e fidelityfx).</summary>
    public static PortSource MiniVi(Config c) =>
        new(c.MiniViOwner, c.MiniViRepo, c.MiniViAssetName, LauncherDoRafa.MiniVi.ExeName, c.MiniViMirrorTagPrefix, LauncherDoRafa.MiniVi.Folder) { MirrorOnly = true };

    /// <summary>O Turing fica em &lt;pasta do jogo&gt;\turing (o victory.exe compilado pelo launcher, D3D12 e fidelityfx).</summary>
    public static PortSource Turing(Config c) =>
        new(c.TuringOwner, c.TuringRepo, c.TuringAssetName, LauncherDoRafa.Turing.ExeName, c.TuringMirrorTagPrefix, LauncherDoRafa.Turing.Folder) { MirrorOnly = true };

    /// <summary>O ReVIctory fica em &lt;pasta do jogo&gt;\revictory (o victory.exe compilado pelo launcher e a pasta fidelityfx).</summary>
    public static PortSource ReVictory(Config c) =>
        new(c.ReVictoryOwner, c.ReVictoryRepo, c.ReVictoryAssetName, LauncherDoRafa.ReVictory.ExeName, c.ReVictoryMirrorTagPrefix, LauncherDoRafa.ReVictory.Folder) { MirrorOnly = true };

    /// <summary>O Leila fica em &lt;pasta do jogo&gt;\leila (o motor dele compilado pelo launcher: victory.exe, amd, leila.ico).</summary>
    public static PortSource Leila(Config c) =>
        new(c.LeilaOwner, c.LeilaRepo, c.LeilaAssetName, LauncherDoRafa.Leila.ExeName, c.LeilaMirrorTagPrefix, LauncherDoRafa.Leila.Folder) { MirrorOnly = true };

    /// <summary>
    /// O Whiplash fica em &lt;pasta do jogo&gt;\whiplash-amd ou \whiplash-nvidia. Não tem repositório de origem: as versões
    /// são só as que o build-whiplash.yml compila aqui (o "dono" é o próprio repositório do launcher).
    /// </summary>
    public static PortSource WhipAmd(Config c) =>
        new(c.LauncherOwner, c.LauncherRepo, "whiplash-v2-amd-win64.zip", "whiplash.exe", "whiplash-v2-amd-", Path.Combine(LauncherDoRafa.Whiplash.AmdFolder, "v2"))
        { MirrorOnly = true, LegacySource = new(c.LauncherOwner, c.LauncherRepo, c.WhipAmdAssetName, LauncherDoRafa.Whiplash.AmdExe, c.WhipAmdMirrorTagPrefix, LauncherDoRafa.Whiplash.AmdFolder) { MirrorOnly = true } };
    public static PortSource WhipNv(Config c) =>
        new(c.LauncherOwner, c.LauncherRepo, "whiplash-v2-nvidia-win64.zip", LauncherDoRafa.Whiplash.NvidiaExe, "whiplash-v2-nvidia-", Path.Combine(LauncherDoRafa.Whiplash.NvidiaFolder, "v2"))
        { MirrorOnly = true, LegacySource = new(c.LauncherOwner, c.LauncherRepo, c.WhipNvAssetName, LauncherDoRafa.Whiplash.NvidiaExe, c.WhipNvMirrorTagPrefix, LauncherDoRafa.Whiplash.NvidiaFolder) { MirrorOnly = true } };

    /// <summary>O ScarlettPort fica em &lt;pasta do jogo&gt;\scarlettport (o ScarlettPort.exe e a pasta runtime com a engine).</summary>
    public static PortSource Scarlett(Config c) =>
        new(c.ScarlettOwner, c.ScarlettRepo, c.ScarlettAssetName, LauncherDoRafa.Scarlett.RuntimeExe, c.ScarlettMirrorTagPrefix, LauncherDoRafa.Scarlett.Folder);

    /// <summary>O mandy fica em &lt;pasta do jogo&gt;\mandy (a estrutura do repositório dele, com o leonida.exe compilado).</summary>
    public static PortSource Mandy(Config c) =>
        new(c.MandyOwner, c.MandyRepo, c.MandyAssetName, LauncherDoRafa.Mandy.ExeName, c.MandyMirrorTagPrefix, LauncherDoRafa.Mandy.Folder) { MirrorOnly = true };

    public static PortSource Victory(Config c) => new(c.Owner, c.Repo, c.AssetName, c.ExeName, c.MirrorTagPrefix);

    /// <summary>O sixmoon fica em &lt;pasta do jogo&gt;\sixmoon: o que ele baixa ao lado dele (D3D12, FSR) não se mistura com o jogo.</summary>
    public static PortSource Sixmoon(Config c) =>
        new(c.SixmoonOwner, c.SixmoonRepo, c.SixmoonAssetName, "sixmoon.exe", c.SixmoonMirrorTagPrefix, "sixmoon")
        { AssetFile = "sixmoon-{version}-windows.zip" };

    /// <summary>
    /// O Donnie (o sixmoon com outro nome) fica em &lt;pasta do jogo&gt;\donnie. As releases ficam no repositório dele, com
    /// tags "donnie-v&lt;versão&gt;" e o zip donnie-&lt;versão&gt;-windows.zip.
    /// </summary>
    public static PortSource Donnie(Config c) =>
        new(c.DonnieOwner, c.DonnieRepo, c.DonnieAssetName, LauncherDoRafa.Donnie.ExeName, c.DonnieMirrorTagPrefix, LauncherDoRafa.Donnie.Folder)
        { AssetFile = "donnie-{version}-windows.zip", UpstreamTagPrefix = c.DonnieTagPrefix };

    /// <summary>O Donnie AMD fica em &lt;pasta do jogo&gt;\donnie-amd (o donnie.ps1, o donnie.exe, o FidelityFX e o D3D12).</summary>
    public static PortSource DonnieAmd(Config c) =>
        new(c.DonnieOwner, c.DonnieRepo, c.DonnieAssetName, LauncherDoRafa.VictoryAmd.DonnieExe, c.DonnieAmdMirrorTagPrefix, LauncherDoRafa.Donnie.AmdFolder)
        { AssetFile = "donnie-amd-{version}-windows.zip", UpstreamTagPrefix = c.DonnieAmdTagPrefix };

    /// <summary>
    /// O Darner (o VIctory NVIDIA com o nome novo) fica em &lt;pasta do jogo&gt;\darner. A release traz só o darner.exe
    /// (um zip com ele também serve); as versões de teste ficam de fora.
    /// </summary>
    public static PortSource Darner(Config c) =>
        new(c.DarnerOwner, c.DarnerRepo, c.DarnerAssetName, LauncherDoRafa.Darner.ExeName, c.DarnerMirrorTagPrefix, LauncherDoRafa.Darner.Folder)
        { AssetFile = "darner.exe", StableOnly = true, BareExeIntoSubDir = true };
}

/// <summary>A origem existe, mas ainda não publicou nenhuma versão (o Donnie antes da primeira release).</summary>
public sealed class NoReleaseYetException(string message) : HttpRequestException(message);

/// <summary>Busca a última versão de um port (Victory NVIDIA ou sixmoon) e instala na pasta do build.</summary>
public sealed class Updater(Config cfg, PortSource src)
{
    public static bool IsLegacyWhiplashVersion(string tag) =>
        System.Text.RegularExpressions.Regex.IsMatch(tag, @"^v?20\d{2}[.]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    internal static string SafeName(string s) => string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == ' ' ? '_' : c));

    /// <summary>Origem oficial primeiro; se o GitHub dele falhar, o backup no repositório do launcher.</summary>
    public async Task<ReleaseInfo> GetLatestAsync(CancellationToken ct)
    {
        // port compilado pelo launcher sem nenhuma release ainda (o Old Wolf logo depois de entrar, antes do 1º build):
        // a tela diz que ainda não saiu, e não "Não foi possível conectar ao GitHub" (falha de rede já lança antes daqui)
        if (src.MirrorOnly) return await GetMirrorAsync(ct) ?? throw new NoReleaseYetException(Tr.F("O {0} ainda não tem versão publicada", src.Repo));
        // a origem saiu do ar (apagada ou bloqueada): direto o backup, sem a resposta antiga guardada da origem
        if (await GitHub.UpstreamGoneAsync(src.Owner, src.Repo, ct))
            return await GetMirrorAsync(ct) ?? throw new HttpRequestException(Tr.F("O repositório do {0} saiu do ar e ainda não tem backup", src.Repo));
        try { return await GetUpstreamAsync(ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception upstreamError)
        {
            ReleaseInfo? mirror = null;
            try { mirror = await GetMirrorAsync(ct); }
            catch (OperationCanceledException) { throw; }
            catch { /* backup também falhou: mostra o erro da origem */ }
            if (mirror is not null) return mirror;
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(upstreamError);
            throw; // não chega aqui
        }
    }

    private async Task<ReleaseInfo> GetUpstreamAsync(CancellationToken ct)
    {
        if (src.UpstreamTagPrefix.Length > 0 || src.StableOnly) return await GetUpstreamWithPrefixAsync(ct);
        // A página do GitHub (sem cota) diz a tag da última release; a API (60 por hora) só se mudou.
        var tag = await GitHub.LatestReleaseTagAsync(src.Owner, src.Repo, ct);
        try
        {
            using var doc = await GitHub.GetJsonAsync($"https://api.github.com/repos/{src.Owner}/{src.Repo}/releases/latest", ct,
                tag is null ? null : r => GitHub.Str(r, "tag_name") == tag);
            var info = FromRelease(doc.RootElement, tagPrefix: "", fromMirror: false);
            if (tag is null || info.Tag == tag) return info;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) when (tag is not null && e is HttpRequestException or TaskCanceledException)
        { /* API no limite e sem nada guardado: monta pela tag abaixo */ }
        // Versão nova e a API no limite: o arquivo tem endereço fixo, então dá para baixar sem ela (sem as notas).
        var file = tag is null ? null : src.AssetFileFor(tag);
        if (tag is null || string.IsNullOrWhiteSpace(file)) throw new HttpRequestException("GitHub sem resposta");
        var asset = new ReleaseAsset(file,
            $"https://github.com/{src.Owner}/{src.Repo}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(file)}", 0);
        return new ReleaseInfo(tag, tag, "", null, asset);
    }

    /// <summary>
    /// A origem com prefixo nas tags (o Donnie), ou só as versões estáveis (o Darner, prefixo vazio): a release mais nova
    /// com o prefixo. Com a API no limite e nada guardado, a tag mais nova da página de releases (sem cota) e o arquivo
    /// pelo endereço fixo. Sem nenhuma release ainda:
    /// NoReleaseYetException (a tela diz que ainda não saiu, e não que falta internet).
    /// </summary>
    private async Task<ReleaseInfo> GetUpstreamWithPrefixAsync(CancellationToken ct)
    {
        var prefix = src.UpstreamTagPrefix;
        // Só as estáveis, sem prefixo (o Darner): primeiro a página /releases/latest, sem cota, como os outros ports. A
        // API (60 consultas por hora por internet) só quando a "Latest" é uma versão de teste. Antes ia direto à API, e
        // com a cota gasta o Darner dizia "Não foi possível conectar ao GitHub" (02/12).
        if (prefix.Length == 0 && src.StableOnly && await GitHub.LatestReleaseTagAsync(src.Owner, src.Repo, ct) is { Length: > 0 } pageTag
            && !System.Text.RegularExpressions.Regex.IsMatch(pageTag, @"[-_.](test|pre|rc|beta|alpha)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            try
            {
                using var doc = await GitHub.GetJsonAsync($"https://api.github.com/repos/{src.Owner}/{src.Repo}/releases/latest", ct,
                    r => GitHub.Str(r, "tag_name") == pageTag);
                var info = FromRelease(doc.RootElement, tagPrefix: "", fromMirror: false);
                if (info.Tag == pageTag && info.Asset is not null) return info;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* API no limite, ou a release ainda sem o arquivo: confere o endereço fixo */ }
            // só se o arquivo estiver mesmo lá: senão segue para a lista (a mais nova com arquivo) ou para o backup
            if (FixedUpstreamAsset(pageTag) is { } byPage && await GitHub.AssetExistsAsync(byPage.Asset.Url, ct) is true) return byPage;
        }
        JsonElement? latest;
        try { latest = await GitHub.LatestWithPrefixAsync(src.Owner, src.Repo, prefix, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            var tags = (await GitHub.ReleaseTagsAsync(src.Owner, src.Repo, ct))
                .Where(t => !src.StableOnly || !System.Text.RegularExpressions.Regex.IsMatch(t, @"[-_.](test|pre|rc|beta|alpha)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                .Select(src.FromUpstreamTag).Where(t => t is { Length: > 0 }).Select(t => t!).Take(5).ToList();
            if (tags.Count == 0) throw;
            // a mais nova que tem o arquivo de fato (uma release publicada antes do upload dava 404 no download)
            foreach (var tag in tags)
                if (FixedUpstreamAsset(tag) is { } byTag && (!src.StableOnly || await GitHub.AssetExistsAsync(byTag.Asset.Url, ct) is not false))
                    return byTag;
            throw new HttpRequestException("nenhuma versão recente com o arquivo");
        }
        if (latest is null) throw new NoReleaseYetException(Tr.F("O {0} ainda não tem versão publicada", src.Repo));
        return FromRelease(latest.Value, prefix, fromMirror: false);
    }

    /// <summary>A versão pelo endereço fixo do arquivo na origem (sem a API e sem as notas). null = sem nome de arquivo.</summary>
    private ReleaseInfo? FixedUpstreamAsset(string tag)
    {
        var file = src.AssetFileFor(tag);
        if (string.IsNullOrWhiteSpace(file)) return null;
        return new ReleaseInfo(tag, tag, "", null, new ReleaseAsset(file,
            $"https://github.com/{src.Owner}/{src.Repo}/releases/download/{Uri.EscapeDataString(src.UpstreamTag(tag))}/{Uri.EscapeDataString(file)}", 0));
    }

    /// <summary>
    /// As versões que dá para escolher na tela VERSÕES: as releases da origem e os backups do Launcher do Rafa, da
    /// mais nova para a mais velha. Uma versão que a origem apagou continua na lista se tiver backup.
    /// </summary>
    public async Task<List<VersionChoice>> ListVersionsAsync(CancellationToken ct)
    {
        var all = new Dictionary<string, VersionChoice>(StringComparer.OrdinalIgnoreCase);
        void Add(string tag, DateTimeOffset? date, bool official, bool backup)
        {
            if (tag.Length == 0) return;
            all[tag] = all.TryGetValue(tag, out var had)
                ? had with { Published = had.Published ?? date, Official = had.Official || official, Backup = had.Backup || backup }
                : new VersionChoice(tag, date, official, backup);
        }
        static IEnumerable<(string Tag, DateTimeOffset? Date)> Releases(IEnumerable<JsonElement> list) =>
            list
                .Where(r => !(r.TryGetProperty("draft", out var d) && d.GetBoolean()))
                .Select(r => (GitHub.Str(r, "tag_name"),
                              DateTimeOffset.TryParse(GitHub.Str(r, "published_at"), out var p) ? (DateTimeOffset?)p : null));

        if (!src.MirrorOnly && !await GitHub.UpstreamGoneAsync(src.Owner, src.Repo, ct))
        try
        {
            using var doc = await GitHub.GetJsonAsync(GitHub.ReleasesUrl(src.Owner, src.Repo), ct, maxAge: TimeSpan.FromMinutes(10));
            // só as estáveis (o Darner): de fora as de teste e as publicadas sem arquivo (o clique dava 404 ao baixar)
            var usable = doc.RootElement.EnumerateArray().Where(r => (!src.StableOnly
                || (!GitHub.IsPreview(r) && r.TryGetProperty("assets", out var a) && a.ValueKind == JsonValueKind.Array && a.GetArrayLength() > 0))
                && HasRequiredAsset(r));
            foreach (var (tag, date) in Releases(usable))
                if (src.FromUpstreamTag(tag) is { } version) Add(version, date, true, false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            // API no limite e nada guardado: as tags da página (sem data)
            foreach (var tag in await GitHub.ReleaseTagsAsync(src.Owner, src.Repo, ct))
                if (!(src.StableOnly && System.Text.RegularExpressions.Regex.IsMatch(tag, @"[-_.](test|pre|rc|beta|alpha)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    && src.FromUpstreamTag(tag) is { } version) Add(version, null, true, false);
        }
        try
        {
            // todas as páginas: os backups mais antigos passam das 100 releases mais novas do repositório do launcher
            var list = await GitHub.ReleasePagesAsync(cfg.LauncherOwner, cfg.LauncherRepo, ct, maxAge: TimeSpan.FromMinutes(10));
            foreach (var (tag, date) in Releases(list.Where(HasRequiredAsset)))
                if (tag.StartsWith(src.MirrorPrefix, StringComparison.OrdinalIgnoreCase))
                    Add(tag[src.MirrorPrefix.Length..], date, false, true); // a data da origem, se já veio, fica
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* sem a lista dos backups: só as da origem */ }
        if (src.LegacySource is { } legacy)
        {
            try
            {
                foreach (var v in await new Updater(cfg, legacy).ListVersionsAsync(ct))
                    Add(v.Tag, v.Published, v.Official, v.Backup);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch when (all.Count > 0) { /* a v2 já foi listada: indisponibilidade da API antiga não esconde a nova */ }
        }
        if (all.Count == 0) throw new HttpRequestException("GitHub sem resposta");
        // da mais nova para a mais velha pelo número da versão (os backups saem fora de ordem); a data desempata
        var sorted = all.Values.ToList();
        sorted.Sort((a, b) =>
        {
            if (src.LegacySource is not null && IsLegacyWhiplashVersion(a.Tag) != IsLegacyWhiplashVersion(b.Tag))
                return IsLegacyWhiplashVersion(a.Tag) ? 1 : -1;
            var c = GitHub.CompareVersions(b.Tag, a.Tag);
            if (c == 0) c = (b.Published ?? DateTimeOffset.MinValue).CompareTo(a.Published ?? DateTimeOffset.MinValue);
            return c != 0 ? c : StringComparer.OrdinalIgnoreCase.Compare(b.Tag, a.Tag);
        });
        return sorted;
    }

    /// <summary>A release tem o arquivo do port (RequireAsset: o jaxe NVIDIA só nas releases com o zip dele).</summary>
    private bool HasRequiredAsset(JsonElement release) =>
        !src.RequireAsset || GitHub.Assets(release).Any(a => a.Name.Contains(src.AssetName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Uma versão escolhida na tela VERSÕES: da origem; se ela não tiver mais (ou não responder), do backup.</summary>
    public async Task<ReleaseInfo> GetVersionAsync(string tag, CancellationToken ct)
    {
        if (src.MirrorOnly || await GitHub.UpstreamGoneAsync(src.Owner, src.Repo, ct))
            return await GetMirrorOfAsync(tag, ct) ?? throw new HttpRequestException(Tr.F("A versão {0} não está mais disponível", tag));
        try
        {
            using var doc = await GitHub.GetJsonAsync(
                $"https://api.github.com/repos/{src.Owner}/{src.Repo}/releases/tags/{Uri.EscapeDataString(src.UpstreamTag(tag))}", ct, maxAge: TimeSpan.FromHours(6));
            return FromRelease(doc.RootElement, tagPrefix: src.UpstreamTagPrefix, fromMirror: false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception upstreamError)
        {
            if (await GetMirrorOfAsync(tag, ct) is { } mirror) return mirror;
            // sem API e sem backup: o arquivo da origem tem endereço fixo (sem as notas)
            if (FixedUpstreamAsset(tag) is { } fixedAsset) return fixedAsset;
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(upstreamError);
            throw; // não chega aqui
        }
    }

    /// <summary>Último backup do port publicado no repositório do Launcher do Rafa.</summary>
    public async Task<ReleaseInfo?> GetMirrorAsync(CancellationToken ct)
    {
        var r = await GitHub.LatestWithPrefixAsync(cfg.LauncherOwner, cfg.LauncherRepo, src.MirrorPrefix, ct);
        return r is not null ? FromRelease(r.Value, src.MirrorPrefix, fromMirror: true)
            : src.LegacySource is { } legacy ? await new Updater(cfg, legacy).GetMirrorAsync(ct) : null;
    }

    /// <summary>O backup da mesma versão (para quando o download da origem falha).</summary>
    public async Task<ReleaseInfo?> GetMirrorOfAsync(string tag, CancellationToken ct)
    {
        if (src.LegacySource is { } legacy && IsLegacyWhiplashVersion(tag))
            return await new Updater(cfg, legacy).GetMirrorOfAsync(tag, ct);
        try
        {
            using var doc = await GitHub.GetJsonAsync(
                $"https://api.github.com/repos/{cfg.LauncherOwner}/{cfg.LauncherRepo}/releases/tags/{src.MirrorPrefix}{tag}", ct);
            return FromRelease(doc.RootElement, src.MirrorPrefix, fromMirror: true);
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }

    private ReleaseInfo FromRelease(JsonElement root, string tagPrefix, bool fromMirror)
    {
        var all = GitHub.Assets(root);
        // o zip do código-fonte nunca é o port: a release do VIctory AMD traz os dois ("VIctory-AMD-....zip" e
        // "victory-amd-...-source.zip"), e com o ".zip" o launcher pegava o primeiro da lista. Quando o GitHub listava
        // o código-fonte antes, instalava ele (sem o victory.exe) e o port ficava "não instalado".
        static bool IsSource(ReleaseAsset a) =>
            a.Name.Contains("source", StringComparison.OrdinalIgnoreCase) || a.Name.Contains("-src", StringComparison.OrdinalIgnoreCase)
            || a.Name.Contains("_src", StringComparison.OrdinalIgnoreCase);
        var assets = all.Where(a => !IsSource(a)).ToList() is { Count: > 0 } builds ? builds : all;
        if (src.RequireAsset && !assets.Any(a => a.Name.Contains(src.AssetName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(Tr.F("A versão {0} não tem o arquivo {1}. Escolha uma mais nova em VERSÕES.",
                GitHub.Str(root, "tag_name"), src.AssetName));
        var chosen = (!string.IsNullOrWhiteSpace(src.AssetName)
                         ? assets.FirstOrDefault(a => a.Name.Equals(src.AssetName, StringComparison.OrdinalIgnoreCase))
                           ?? assets.FirstOrDefault(a => a.Name.Contains(src.AssetName, StringComparison.OrdinalIgnoreCase))
                         : null)
                     ?? assets.FirstOrDefault(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                     ?? assets.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                                                   && !a.Name.Contains("source", StringComparison.OrdinalIgnoreCase));

        var tag = GitHub.Str(root, "tag_name");
        if (tagPrefix.Length > 0 && tag.StartsWith(tagPrefix, StringComparison.OrdinalIgnoreCase)) tag = tag[tagPrefix.Length..];
        if (chosen is null)
            throw new InvalidOperationException($"Nenhum arquivo .exe/.zip encontrado na release {tag}.");

        DateTimeOffset? published = DateTimeOffset.TryParse(GitHub.Str(root, "published_at"), out var d) ? d : null;
        return new ReleaseInfo(tag, GitHub.Str(root, "name"), GitHub.Str(root, "body"), published, chosen, fromMirror);
    }

    /// <summary>Baixa e instala na pasta do jogo. Retorna o .exe principal (relativo à pasta).</summary>
    public async Task<string> InstallAsync(ReleaseInfo rel, string gameDir,
        IProgress<(long done, long total)> progress, CancellationToken ct)
    {
        if (src.LegacySource is { } legacy && IsLegacyWhiplashVersion(rel.Tag))
            return await new Updater(cfg, legacy).InstallAsync(rel, gameDir, progress, ct);
        // Testa permissão de escrita ANTES de baixar (evita baixar 2x se precisar de admin)
        var probe = Path.Combine(gameDir, $".victory_write_test_{Guid.NewGuid():N}");
        File.WriteAllText(probe, "");
        File.Delete(probe);

        // mesmo nome para a mesma versão: um download parado continua (GitHub.DownloadAsync)
        var tmp = Path.Combine(GitHub.PartialDir, $"{SafeName(src.SubDir.Length > 0 ? src.SubDir : "victory")}_{SafeName(rel.Tag)}_{rel.Asset.Name}");
        try
        {
            await GitHub.DownloadAsync(rel.Asset, tmp, progress, ct);

            if (rel.Asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                string? mainExe;
                using (var zip = ZipFile.OpenRead(tmp))
                {
                    if (src.LegacySource is not null) WhiplashV2.ValidatePackage(zip, src.ExeName);
                    var exes = zip.Entries.Where(e => e.FullName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)).ToList();
                    mainExe = (!string.IsNullOrWhiteSpace(src.ExeName)
                                  ? src.ExeName.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                       .Select(name => exes.FirstOrDefault(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                                       .FirstOrDefault(e => e is not null)
                                  : exes.FirstOrDefault())?.FullName;
                }
                // o zip não tem o programa do port (veio o arquivo errado, ou o autor mudou o pacote): para aqui, sem
                // gravar uma instalação que não abre
                if (mainExe is null && !string.IsNullOrWhiteSpace(src.ExeName))
                    throw new InvalidOperationException($"O arquivo {rel.Asset.Name} não tem o {src.ExeName.Split('|')[0]}. Tente outra versão em VERSÕES.");
                var into = src.SubDir.Length > 0 ? Path.Combine(gameDir, src.SubDir) : gameDir;
                Directory.CreateDirectory(into);
                ZipFile.ExtractToDirectory(tmp, into, overwriteFiles: true);
                return mainExe is null ? "" : src.SubDir.Length > 0 ? Path.Combine(src.SubDir, mainExe) : mainExe;
            }

            if (src.BareExeIntoSubDir && src.SubDir.Length > 0)
            {
                // o .exe solto na pasta do port, com o nome que o launcher procura (a release pode chamar diferente)
                var name = src.ExeName.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? rel.Asset.Name;
                var dir = Path.Combine(gameDir, src.SubDir);
                Directory.CreateDirectory(dir);
                var into = Path.Combine(dir, name);
                if (File.Exists(into)) File.Copy(into, into + ".bak", overwrite: true);
                File.Copy(tmp, into, overwrite: true);
                return Path.Combine(src.SubDir, name);
            }
            var target = Path.Combine(gameDir, rel.Asset.Name);
            // Guarda a versão anterior como .bak: se a nova der problema, dá pra voltar na mão.
            if (File.Exists(target)) File.Copy(target, target + ".bak", overwrite: true);
            File.Copy(tmp, target, overwrite: true);
            return rel.Asset.Name;
        }
        finally
        {
            try { File.Delete(tmp); } catch { /* ignora */ }
        }
    }
}
