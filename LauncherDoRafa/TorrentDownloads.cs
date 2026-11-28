using System.Reflection;
using System.Text;
using MonoTorrent;
using MonoTorrent.Client;

namespace LauncherDoRafa;

/// <summary>Um torrent embutido na pasta Extras: um arquivo .torrent ou uma linha do magnet.txt.</summary>
public sealed record TorrentSource(string Name, byte[]? TorrentBytes, string? Magnet);

/// <summary>Progresso para a tela.</summary>
public readonly record struct TorrentProgress(
    string Name, int Index, int Count, bool HasMetadata, double Percent,
    long Done, long Total, long BytesPerSecond, int Peers);

/// <summary>
/// Baixa para a pasta do jogo os torrents que vierem embutidos na pasta Extras
/// (arquivos *.torrent e/ou links magnet no Extras/magnet.txt, um por linha).
/// O conteúdo vai direto para a pasta do jogo (sem a pasta-raiz do torrent).
/// Se fechar no meio, continua de onde parou na próxima vez.
/// </summary>
public static class TorrentDownloads
{
    public const string MagnetFile = "magnet.txt";

    /// <summary>Arquivos da pasta Extras que são "receita" de torrent e não devem ser copiados para o jogo.</summary>
    public static bool IsTorrentRecipe(string relPath) =>
        relPath.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase)
        || relPath.Equals(MagnetFile, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<TorrentSource> Sources { get; } = LoadSources();

    private static List<TorrentSource> LoadSources()
    {
        var list = new List<TorrentSource>();
        var asm = Assembly.GetExecutingAssembly();
        foreach (var (resource, relPath) in ExtraFiles.Embedded.Where(f => IsTorrentRecipe(f.RelPath)))
        {
            using var s = asm.GetManifestResourceStream(resource);
            if (s is null) continue;
            using var ms = new MemoryStream();
            s.CopyTo(ms);

            if (relPath.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(new TorrentSource(Path.GetFileNameWithoutExtension(relPath), ms.ToArray(), null));
                continue;
            }
            foreach (var raw in Encoding.UTF8.GetString(ms.ToArray()).Split('\n'))
            {
                var line = raw.Trim().TrimStart('﻿');
                if (!line.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)) continue; // ignora vazias e comentários
                string name;
                try { name = MagnetLink.Parse(line).Name ?? ""; } catch { continue; }   // link inválido: ignora
                list.Add(new TorrentSource(string.IsNullOrWhiteSpace(name) ? "conteúdo extra" : name, null, line));
            }
        }
        return list;
    }

    /// <summary>
    /// Quais torrents ainda precisam ser baixados nesta pasta: nunca terminou, ou algum arquivo
    /// que ele baixou sumiu/mudou de tamanho.
    /// </summary>
    public static List<TorrentSource> Pending(Settings settings, string gameDir) =>
        Sources.Where(src =>
        {
            var rec = settings.TorrentFor(gameDir, KeyOf(src));
            return rec is null || rec.Files.Any(f =>
            {
                var p = Path.Combine(gameDir, f.Path);
                return !File.Exists(p) || new FileInfo(p).Length != f.Size;
            });
        }).ToList();

    /// <summary>Identificador estável do torrent (infohash quando der).</summary>
    public static string KeyOf(TorrentSource src)
    {
        try
        {
            if (src.TorrentBytes is not null) return Torrent.Load(src.TorrentBytes).InfoHashes.V1OrV2.ToHex();
            if (src.Magnet is not null) return MagnetLink.Parse(src.Magnet).InfoHashes.V1OrV2.ToHex();
        }
        catch { /* cai no nome */ }
        return src.Name;
    }

    /// <summary>Baixa os torrents pendentes, um por vez. Lança exceção se der erro; cancelável (o progresso fica salvo).</summary>
    public static async Task DownloadAsync(Settings settings, string gameDir, IReadOnlyList<TorrentSource> pending,
        IProgress<TorrentProgress> progress, CancellationToken ct)
    {
        // Testa permissão de escrita antes (pasta em Program Files etc. -> pede admin)
        var probe = Path.Combine(gameDir, $".rafa_write_test_{Guid.NewGuid():N}");
        File.WriteAllText(probe, "");
        File.Delete(probe);

        var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LauncherDoRafa", "torrent");
        Directory.CreateDirectory(cache);

        var engine = new ClientEngine(new EngineSettingsBuilder
        {
            CacheDirectory = cache,
            AutoSaveLoadFastResume = true,           // fechou no meio? continua de onde parou
            AutoSaveLoadMagnetLinkMetadata = true,
            AllowPortForwarding = true,
        }.ToSettings());

        try
        {
            for (var i = 0; i < pending.Count; i++)
            {
                var src = pending[i];
                var torrentSettings = new TorrentSettingsBuilder { CreateContainingDirectory = false }.ToSettings();
                var manager = src.TorrentBytes is not null
                    ? await engine.AddAsync(Torrent.Load(src.TorrentBytes), gameDir, torrentSettings)
                    : await engine.AddAsync(MagnetLink.Parse(src.Magnet!), gameDir, torrentSettings);

                try
                {
                    await manager.StartAsync();
                    while (!manager.Complete)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (manager.State == TorrentState.Error)
                            throw manager.Error?.Exception ?? new IOException("Erro desconhecido no torrent.");

                        var total = manager.HasMetadata ? manager.Torrent!.Size : 0;
                        progress.Report(new TorrentProgress(
                            manager.Torrent?.Name ?? src.Name, i + 1, pending.Count, manager.HasMetadata,
                            manager.HasMetadata ? manager.Progress : 0,
                            (long)(total * manager.Progress / 100.0), total,
                            manager.Monitor.DownloadRate, manager.Peers.Seeds + manager.Peers.Leechs));
                        await Task.Delay(500, ct);
                    }

                    // Guarda o que foi baixado (para saber depois se algo sumiu)
                    settings.SetTorrent(gameDir, KeyOf(src), new TorrentRecord
                    {
                        Name = manager.Torrent?.Name ?? src.Name,
                        Files = manager.Files.Select(f => new TorrentFileRecord
                        {
                            Path = Path.GetRelativePath(gameDir, f.FullPath),
                            Size = f.Length
                        }).ToList()
                    });
                    settings.Save();
                }
                finally
                {
                    try { await manager.StopAsync(TimeSpan.FromSeconds(5)); } catch { /* ignora */ }
                    // Terminou: apaga o cache de retomada. Parou no meio: mantém para continuar depois.
                    var mode = manager.Complete ? RemoveMode.CacheDataOnly : RemoveMode.KeepAllData;
                    try { await engine.RemoveAsync(manager, mode); } catch { /* ignora */ }
                }
            }
        }
        finally
        {
            try { await engine.StopAllAsync(TimeSpan.FromSeconds(5)); } catch { /* ignora */ }
            engine.Dispose();
        }
    }
}
