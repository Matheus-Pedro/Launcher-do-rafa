using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>
/// Os extras publicados pelo painel (servidor-online/extras.py), além dos de dentro do .exe (ExtraFiles): ao abrir, o
/// launcher pega a lista publicada (GET /extras: caminho, tamanho e SHA-256) e, em segundo plano:
///   - arquivo comum: baixa para a pasta do jogo o que falta, e troca o que ele mesmo pôs antes e mudou (um arquivo que
///     já estava lá e não veio do launcher fica como está);
///   - .torrent e magnet.txt: guarda em %APPDATA%\LauncherDoRafa\extras e vira o download do presente (TorrentDownloads).
/// Cada arquivo é conferido pela SHA-256 antes de ir para o lugar. Com o jogo aberto não mexe na pasta dele.
/// </summary>
public static class ServerExtras
{
    public sealed record Entry(string Path, long Size, string Sha256);

    private static string Dir => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LauncherDoRafa", "extras");
    private static string RecipesDir => System.IO.Path.Combine(Dir, "receitas");

    public static bool IsRecipe(string path) => TorrentDownloads.IsTorrentRecipe(System.IO.Path.GetFileName(path)) || TorrentDownloads.IsTorrentRecipe(path);

    /// <summary>As receitas de torrent baixadas do servidor (as da última lista publicada).</summary>
    public static IEnumerable<(string Name, byte[] Bytes)> Recipes()
    {
        if (!Directory.Exists(RecipesDir)) yield break;
        foreach (var f in Directory.EnumerateFiles(RecipesDir))
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(f); } catch { continue; }
            // o nome é <sha256>-<nome original>: o tipo (.torrent ou magnet.txt) vem do nome original
            var name = System.IO.Path.GetFileName(f);
            yield return (name.Length > 65 ? name[65..] : name, bytes);
        }
    }

    /// <summary>O caminho na pasta do jogo, sem sair dela. null = inválido.</summary>
    public static string? Target(string gameDir, string rel)
    {
        if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..") || rel.Contains(':') || rel.StartsWith('/') || rel.StartsWith('\\')) return null;
        var root = System.IO.Path.GetFullPath(gameDir).TrimEnd('\\', '/') + System.IO.Path.DirectorySeparatorChar;
        var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, rel.Replace('/', System.IO.Path.DirectorySeparatorChar)));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    public static async Task<List<Entry>?> FetchAsync(Config cfg, CancellationToken ct)
    {
        if (!Online.Enabled(cfg)) return null;
        // a lista é pequena: servidor lento não segura a abertura (nem o JOGAR, que espera esta conferência)
        using var quick = CancellationTokenSource.CreateLinkedTokenSource(ct);
        quick.CancelAfter(TimeSpan.FromSeconds(15));
        using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{cfg.OnlineUrl.TrimEnd('/')}/extras", quick.Token);
        if (doc is null) return null;
        var list = new List<Entry>();
        foreach (var a in doc.RootElement.GetProperty("arquivos").EnumerateArray())
        {
            var sha = GitHub.Str(a, "sha256").ToLowerInvariant();
            var path = GitHub.Str(a, "caminho");
            if (sha.Length != 64 || path.Length == 0) continue;
            list.Add(new Entry(path, a.TryGetProperty("tamanho", out var t) ? t.GetInt64() : 0, sha));
        }
        return list;
    }

    private static string Sha(string file)
    {
        using var f = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();
    }

    private static async Task DownloadAsync(Config cfg, Entry e, string dest, CancellationToken ct)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest)!);
        var part = dest + ".extra_tmp";
        await GitHub.DownloadAsync(new ReleaseAsset(System.IO.Path.GetFileName(e.Path), $"{cfg.OnlineUrl.TrimEnd('/')}/extras/arquivo/{e.Sha256}", e.Size, e.Sha256), part, null, ct);
        File.Move(part, dest, overwrite: true);
    }

    /// <summary>
    /// Confere a lista publicada e deixa tudo no lugar. Retorna (quantos arquivos foram para a pasta do jogo, se as
    /// receitas de torrent mudaram). <paramref name="installed"/>: o que o launcher pôs antes (caminho → SHA-256).
    /// </summary>
    public static async Task<(int Files, bool RecipesChanged)> SyncAsync(Config cfg, string? gameDir, Dictionary<string, string> installed, CancellationToken ct)
    {
        var list = await FetchAsync(cfg, ct);
        if (list is null) return (0, false);

        // as receitas: só as da lista de agora (despublicou: some daqui também)
        Directory.CreateDirectory(RecipesDir);
        var want = list.Where(e => IsRecipe(e.Path)).ToDictionary(e => $"{e.Sha256}-{System.IO.Path.GetFileName(e.Path)}", e => e);
        var changed = false;
        foreach (var f in Directory.EnumerateFiles(RecipesDir))
            if (!want.ContainsKey(System.IO.Path.GetFileName(f))) { try { File.Delete(f); changed = true; } catch { /* em uso: fica para a próxima */ } }
        foreach (var (name, e) in want)
        {
            var dest = System.IO.Path.Combine(RecipesDir, name);
            if (File.Exists(dest)) continue;
            await DownloadAsync(cfg, e, dest, ct);
            changed = true;
        }

        // os arquivos comuns: na pasta do jogo (com ela escolhida e o jogo fechado)
        var files = 0;
        if (gameDir is { Length: > 0 } && Directory.Exists(gameDir) && !SaveBackups.GameRunning())
            foreach (var e in list.Where(e => !IsRecipe(e.Path)))
            {
                var target = Target(gameDir, e.Path);
                if (target is null) continue;
                var key = System.IO.Path.GetFullPath(target).ToLowerInvariant();
                if (File.Exists(target))
                {
                    if (installed.TryGetValue(key, out var had) && had == e.Sha256) continue; // já é este
                    // estava lá e não veio do launcher: fica como está (só confere se por acaso já é o mesmo arquivo)
                    if (!installed.ContainsKey(key)) { if (new FileInfo(target).Length == e.Size && Sha(target) == e.Sha256) installed[key] = e.Sha256; continue; }
                }
                await DownloadAsync(cfg, e, target, ct);
                installed[key] = e.Sha256;
                files++;
            }
        return (files, changed);
    }
}
