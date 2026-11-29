using System.Diagnostics;
using System.Reflection;
using System.Text;
using MonoTorrent;
using MonoTorrent.Client;

namespace LauncherDoRafa;

/// <summary>Um torrent embutido na pasta Extras: um arquivo .torrent ou uma linha do magnet.txt.</summary>
public sealed record TorrentSource(string Key, string Name, byte[]? TorrentBytes, string? Magnet)
{
    /// <summary>Tamanho total (só conhecido de antemão para .torrent; magnet descobre ao começar).</summary>
    public long? Size { get; init; }
    public int? FileCount { get; init; }
}

public readonly record struct TorrentFileProgress(string Path, long Size, double Percent);

/// <summary>Tudo o que a tela mostra sobre o download em andamento.</summary>
public sealed record TorrentStatus
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public int Count { get; init; }
    public string State { get; init; } = "";
    public bool HasMetadata { get; init; }
    public double Percent { get; init; }
    public long Done { get; init; }
    public long Total { get; init; }
    public long DownRate { get; init; }
    public long UpRate { get; init; }
    public long Downloaded { get; init; }
    public long Uploaded { get; init; }
    public int Seeds { get; init; }
    public int Leechers { get; init; }
    public int Available { get; init; }
    public TimeSpan Elapsed { get; init; }
    public TimeSpan? Remaining { get; init; }
    public string SavePath { get; init; } = "";
    public IReadOnlyList<TorrentFileProgress> Files { get; init; } = [];
}

/// <summary>
/// Torrents embutidos na pasta Extras (arquivos *.torrent e/ou links magnet no Extras/magnet.txt, um por linha).
/// Nada baixa sozinho: a tela pergunta, a pessoa escolhe a pasta e manda baixar.
/// O conteúdo vai direto para a pasta escolhida (sem a pasta-raiz do torrent).
/// Se parar no meio, continua de onde parou na próxima vez.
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
                try
                {
                    var t = Torrent.Load(ms.ToArray());
                    list.Add(new TorrentSource(t.InfoHashes.V1OrV2.ToHex(), t.Name, ms.ToArray(), null)
                    { Size = t.Size, FileCount = t.Files.Count });
                }
                catch { /* .torrent inválido: ignora */ }
                continue;
            }
            foreach (var raw in Encoding.UTF8.GetString(ms.ToArray()).Split('\n'))
            {
                var line = raw.Trim().TrimStart('﻿');
                if (!line.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)) continue; // ignora vazias e comentários
                try
                {
                    var m = MagnetLink.Parse(line);
                    list.Add(new TorrentSource(m.InfoHashes.V1OrV2.ToHex(),
                        string.IsNullOrWhiteSpace(m.Name) ? "Conteúdo extra" : m.Name!, null, line)
                    { Size = m.Size });
                }
                catch { /* link inválido: ignora */ }
            }
        }
        // o mesmo conteúdo como .torrent e como magnet conta uma vez só
        return list.GroupBy(x => x.Key).Select(g => g.OrderBy(x => x.TorrentBytes is null).First()).ToList();
    }

    /// <summary>Quais ainda precisam ser baixados: nunca terminou, ou algum arquivo sumiu/mudou de tamanho.</summary>
    public static List<TorrentSource> Pending(Settings settings) =>
        Sources.Where(src =>
        {
            var rec = settings.TorrentFor(src.Key);
            return rec is null || !rec.Complete || rec.Files.Any(f =>
            {
                var p = Path.Combine(rec.SavePath, f.Path);
                return !File.Exists(p) || new FileInfo(p).Length != f.Size;
            });
        }).ToList();

    /// <summary>
    /// Baixa os torrents, um por vez, para <paramref name="saveDir"/>. Lança exceção se der erro.
    /// Cancelar = pausar: o progresso fica salvo e continua depois.
    /// </summary>
    public static async Task DownloadAsync(Settings settings, string saveDir, IReadOnlyList<TorrentSource> items,
        IProgress<TorrentStatus> progress, CancellationToken ct)
    {
        var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LauncherDoRafa", "torrent");
        Directory.CreateDirectory(cache);

        var engine = new ClientEngine(new EngineSettingsBuilder
        {
            CacheDirectory = cache,
            AutoSaveLoadFastResume = true,           // parou no meio? continua de onde parou
            AutoSaveLoadMagnetLinkMetadata = true,
            AutoSaveLoadDhtCache = true,             // lembra os nós da DHT: acha fontes mais rápido na próxima vez
            AllowPortForwarding = true,              // UPnP/NAT-PMP: abre a porta no roteador (mais fontes conseguem conectar)
            AllowLocalPeerDiscovery = true,
            // Desempenho (padrões da biblioteca entre parênteses):
            MaximumHalfOpenConnections = 40,         // (8) tentativas de conexão ao mesmo tempo: o que mais atrasa o começo
            MaximumConnections = 300,                // (150) no total
            DiskCacheBytes = 64 * 1024 * 1024,       // (5 MB) grava no disco em blocos maiores: o disco não segura o download
            WebSeedDelay = TimeSpan.FromSeconds(10), // (1 min) se o torrent tiver servidor HTTP de reserva, usa logo
            ConnectionTimeout = TimeSpan.FromSeconds(8),
            MaximumDownloadRate = 0,                 // sem limite
            MaximumUploadRate = 0,
        }.ToSettings());

        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var src = items[i];
                // Se já começou em outra pasta, continua lá; senão usa a escolhida agora.
                var prev = settings.TorrentFor(src.Key);
                var dir = prev is { Complete: false } && Directory.Exists(prev.SavePath) ? prev.SavePath : saveDir;
                Directory.CreateDirectory(dir);
                // Testa permissão de escrita antes (pasta em Program Files etc.)
                var probe = Path.Combine(dir, $".rafa_write_test_{Guid.NewGuid():N}");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                settings.SetTorrent(src.Key, new TorrentRecord { Name = src.Name, SavePath = dir, Complete = false });
                settings.Save();

                var torrentSettings = new TorrentSettingsBuilder
                {
                    CreateContainingDirectory = false,
                    MaximumConnections = 200,        // (60) mais fontes ao mesmo tempo
                    UploadSlots = 8,                 // enviar também é o que faz os outros mandarem mais rápido (tit-for-tat)
                    AllowDht = true,
                    AllowPeerExchange = true,
                }.ToSettings();
                var manager = src.TorrentBytes is not null
                    ? await engine.AddAsync(Torrent.Load(src.TorrentBytes), dir, torrentSettings)
                    : await engine.AddAsync(MagnetLink.Parse(src.Magnet!), dir, torrentSettings);

                try
                {
                    await AddPublicTrackersAsync(manager, src);
                    var clock = Stopwatch.StartNew();
                    await manager.StartAsync();
                    while (true)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (manager.State == TorrentState.Error)
                            throw manager.Error?.Exception ?? new IOException("Erro desconhecido no torrent.");

                        progress.Report(Snapshot(manager, src, i, items.Count, clock.Elapsed, dir));
                        if (manager.Complete && manager.State is TorrentState.Seeding or TorrentState.Downloading) break;
                        await Task.Delay(500, ct);
                    }

                    // Guarda o que foi baixado (para saber depois se algo sumiu)
                    settings.SetTorrent(src.Key, new TorrentRecord
                    {
                        Name = manager.Torrent?.Name ?? src.Name,
                        SavePath = dir,
                        Complete = true,
                        Files = manager.Files.Select(f => new TorrentFileRecord
                        {
                            Path = Path.GetRelativePath(dir, f.FullPath),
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

    /// <summary>
    /// Trackers públicos conhecidos e estáveis: mais lugares para achar fontes, além dos do próprio torrent,
    /// da DHT e da troca entre fontes. Torrent privado não: lá só valem os trackers dele.
    /// </summary>
    private static readonly string[] PublicTrackers =
    [
        "udp://tracker.opentrackr.org:1337/announce",
        "udp://open.demonii.com:1337/announce",
        "udp://open.stealth.si:80/announce",
        "udp://tracker.torrent.eu.org:451/announce",
        "udp://exodus.desync.com:6969/announce",
        "https://tracker.opentrackr.org:443/announce",
    ];

    private static async Task AddPublicTrackersAsync(TorrentManager manager, TorrentSource src)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (src.TorrentBytes is not null)
        {
            var t = Torrent.Load(src.TorrentBytes);
            if (t.IsPrivate) return;
            foreach (var tier in t.AnnounceUrls) foreach (var u in tier) known.Add(u);
        }
        else if (src.Magnet is not null)
        {
            foreach (var u in MagnetLink.Parse(src.Magnet).AnnounceUrls) known.Add(u);
        }
        if (manager.TrackerManager.Private) return;
        foreach (var url in PublicTrackers.Where(u => !known.Contains(u)))
        {
            try { await manager.TrackerManager.AddTrackerAsync(new Uri(url)); }
            catch { /* um tracker a menos não impede o download */ }
        }
    }

    private static TorrentStatus Snapshot(TorrentManager m, TorrentSource src, int index, int count, TimeSpan elapsed, string dir)
    {
        var total = m.HasMetadata ? m.Torrent!.Size : src.Size ?? 0;
        var done = m.HasMetadata ? (long)(total * m.PartialProgress / 100.0) : 0;
        var rate = m.Monitor.DownloadRate;
        return new TorrentStatus
        {
            Name = m.Torrent?.Name ?? src.Name,
            Index = index + 1,
            Count = count,
            State = m.State switch
            {
                TorrentState.Metadata => "Buscando informações do torrent",
                TorrentState.Hashing => "Conferindo arquivos já baixados",
                TorrentState.Starting => "Iniciando",
                TorrentState.Downloading when rate == 0 && m.Peers.Available == 0 => "Procurando fontes",
                TorrentState.Downloading => "Baixando",
                TorrentState.Seeding => "Concluído",
                TorrentState.Paused or TorrentState.Stopping or TorrentState.Stopped => "Pausado",
                _ => m.State.ToString()
            },
            HasMetadata = m.HasMetadata,
            Percent = m.HasMetadata ? m.PartialProgress : 0,
            Done = done,
            Total = total,
            DownRate = rate,
            UpRate = m.Monitor.UploadRate,
            Downloaded = m.Monitor.DataBytesReceived,
            Uploaded = m.Monitor.DataBytesSent,
            Seeds = m.Peers.Seeds,
            Leechers = m.Peers.Leechs,
            Available = m.Peers.Available,
            Elapsed = elapsed,
            Remaining = rate > 0 && total > done ? TimeSpan.FromSeconds((total - done) / (double)rate) : null,
            SavePath = dir,
            Files = m.HasMetadata
                ? m.Files.Select(f => new TorrentFileProgress(f.Path, f.Length, f.BitField.PercentComplete)).ToList()
                : []
        };
    }
}
