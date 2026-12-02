using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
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

    public static IReadOnlyList<TorrentSource> Sources { get; private set; } = SafeLoad();

    /// <summary>Lê de novo as receitas (chegaram ou saíram extras publicados pelo painel: ServerExtras).</summary>
    public static void Reload() => Sources = SafeLoad();

    /// <summary>
    /// As receitas, sem nunca derrubar o launcher. O LoadSources usa o MonoTorrent: se a DLL dele não carrega (painel,
    /// 25/11 a 02/12: "Could not load MonoTorrent.Client", 19 PCs, até a v3.0.72), o erro vinha no inicializador desta classe
    /// e derrubava o launcher na abertura (TypeInitializationException no RefreshModsButton). Agora fica sem os presentes.
    /// </summary>
    private static List<TorrentSource> SafeLoad()
    {
        try { return LoadSources(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"torrents: receitas não carregaram ({ex.GetType().Name}): {ex.Message}"); return []; }
    }

    /// <summary>As receitas: as de dentro do .exe (pasta Extras) e as publicadas pelo painel (ServerExtras).</summary>
    private static IEnumerable<(string RelPath, byte[] Bytes)> Recipes()
    {
        var asm = Assembly.GetExecutingAssembly();
        foreach (var (resource, relPath) in ExtraFiles.Embedded.Where(f => IsTorrentRecipe(f.RelPath)))
        {
            using var s = asm.GetManifestResourceStream(resource);
            if (s is null) continue;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            yield return (relPath, ms.ToArray());
        }
        foreach (var r in ServerExtras.Recipes()) yield return r;
    }

    private static List<TorrentSource> LoadSources()
    {
        var list = new List<TorrentSource>();
        foreach (var (relPath, bytes) in Recipes())
        {
            using var ms = new MemoryStream(bytes);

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

        var port = FreePort();
        var engine = new ClientEngine(new EngineSettingsBuilder
        {
            CacheDirectory = cache,
            // Porta fixa (a biblioteca sorteia uma a cada abertura): a regra do firewall, o UPnP e o que a DHT e os
            // trackers sabem de nós continuam valendo de uma vez para a outra, e mais fontes conseguem conectar.
            ListenEndPoints = new Dictionary<string, IPEndPoint>
            {
                ["ipv4"] = new(IPAddress.Any, port),
                ["ipv6"] = new(IPAddress.IPv6Any, port),
            },
            DhtEndPoint = new IPEndPoint(IPAddress.Any, port),
            AutoSaveLoadFastResume = true,           // parou no meio? continua de onde parou
            // (Accurate) fechou de um jeito estranho? Não confere todos os GB de novo antes de continuar: no pior caso
            // baixa de novo um pedacinho.
            FastResumeMode = FastResumeMode.BestEffort,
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
            MaximumUploadRate = MinUpload,           // ajustado sozinho enquanto baixa (AdjustUploadAsync)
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
                    long lastAdjust = 0;
                    await manager.StartAsync();
                    while (true)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (manager.State == TorrentState.Error)
                            throw manager.Error?.Exception ?? new IOException("Erro desconhecido no torrent.");

                        progress.Report(Snapshot(manager, src, i, items.Count, clock.Elapsed, dir));
                        if (clock.ElapsedMilliseconds - lastAdjust > 3000)
                        {
                            lastAdjust = clock.ElapsedMilliseconds;
                            await AdjustUploadAsync(engine, manager);
                        }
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

    // ------------------------------------------------------------------ baixar no programa de torrent da pessoa

    /// <summary>
    /// Abre no programa de torrent do PC (uTorrent, qBittorrent...): o .torrent (gravado num temporário) ou o magnet.
    /// false = nenhum programa de torrent instalado.
    /// </summary>
    public static bool OpenInExternalClient(TorrentSource src)
    {
        string target;
        if (src.TorrentBytes is not null)
        {
            var safe = string.Concat(src.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            target = Path.Combine(Path.GetTempPath(), safe + ".torrent");
            File.WriteAllBytes(target, src.TorrentBytes);
        }
        else target = src.Magnet!;
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    /// <param name="Percent">Quanto do conteúdo está na pasta e confere (0 a 100).</param>
    /// <param name="Found">Achou algum arquivo do torrent na pasta.</param>
    public readonly record struct VerifyResult(double Percent, bool Complete, bool Found);

    /// <summary>
    /// Confere o que foi baixado fora do launcher, pedaço por pedaço (o mesmo hash do torrent), em <paramref name="dir"/>:
    /// direto nela (como o launcher baixa) ou dentro da pasta com o nome do torrent (como os programas de torrent
    /// salvam). Completo = fica registrado como baixado. Magnet: precisa achar fontes para saber a lista de arquivos
    /// (na segunda vez já está guardada).
    /// </summary>
    public static async Task<VerifyResult> VerifyAsync(Settings settings, TorrentSource src, string dir, CancellationToken ct)
    {
        var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LauncherDoRafa", "torrent");
        Directory.CreateDirectory(cache);
        var engine = new ClientEngine(new EngineSettingsBuilder
        {
            CacheDirectory = cache,
            AutoSaveLoadFastResume = false,
            AutoSaveLoadMagnetLinkMetadata = true,
            AutoSaveLoadDhtCache = true,
            AllowPortForwarding = false,
        }.ToSettings());
        var best = new VerifyResult(0, false, false);
        (List<(string Full, long Length)> Files, string? Root, string Name)? done = null;
        try
        {
            foreach (var withFolder in new[] { false, true })
            {
                var ts = new TorrentSettingsBuilder { CreateContainingDirectory = withFolder }.ToSettings();
                var manager = src.TorrentBytes is not null
                    ? await engine.AddAsync(Torrent.Load(src.TorrentBytes), dir, ts)
                    : await engine.AddAsync(MagnetLink.Parse(src.Magnet!), dir, ts);
                try
                {
                    if (!manager.HasMetadata)
                    {
                        await AddPublicTrackersAsync(manager, src);
                        await manager.StartAsync();
                        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        wait.CancelAfter(TimeSpan.FromSeconds(90));
                        try { await manager.WaitForMetadataAsync(wait.Token); }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                        await manager.StopAsync(TimeSpan.FromSeconds(5));
                        if (!manager.HasMetadata) throw new TimeoutException(Tr.T("Não deu para buscar a lista de arquivos do torrent (sem fontes agora). Tente de novo daqui a pouco."));
                    }
                    if (!manager.Files.Any(f => File.Exists(f.FullPath))) continue;
                    await manager.HashCheckAsync(autoStart: false);
                    var result = new VerifyResult(manager.Progress, manager.Complete, true);
                    if (result.Complete)
                    {
                        done = (manager.Files.Select(f => (f.FullPath, f.Length)).ToList(), withFolder ? manager.ContainingDirectory : null,
                                manager.Torrent?.Name ?? src.Name);
                        best = result;
                        break;
                    }
                    if (result.Percent > best.Percent || !best.Found) best = result;
                }
                finally
                {
                    try { await engine.RemoveAsync(manager, RemoveMode.CacheDataOnly); } catch { /* ignora */ } // os arquivos ficam
                }
            }
        }
        finally
        {
            try { await engine.StopAllAsync(TimeSpan.FromSeconds(5)); } catch { /* ignora */ }
            engine.Dispose(); // solta os arquivos (a biblioteca deixa abertos depois de conferir)
        }
        if (done is not { } d) return best;
        var files = d.Files;
        // salvo dentro da pasta com o nome do torrent (como os programas de torrent fazem): o presente vai direto na
        // pasta escolhida, como o launcher baixa
        if (d.Root is { } root) files = await Task.Run(() => MoveUp(files, root, dir), ct);
        settings.SetTorrent(src.Key, new TorrentRecord
        {
            Name = d.Name,
            SavePath = dir,
            Complete = true,
            Files = files.Select(f => new TorrentFileRecord { Path = Path.GetRelativePath(dir, f.Full), Size = f.Length }).ToList()
        });
        settings.Save();
        return best;
    }

    /// <summary>
    /// Tira os arquivos da pasta com o nome do torrent e põe direto em <paramref name="dir"/>. Antes confere se nenhum
    /// está aberto (o programa de torrent ainda enviando): aí não move nada e pede para parar o torrent lá.
    /// </summary>
    private static List<(string Full, long Length)> MoveUp(List<(string Full, long Length)> files, string root, string dir)
    {
        foreach (var (full, _) in files)
        {
            try { using var _ = new FileStream(full, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { throw new IOException(Tr.T("O seu programa de torrent ainda está usando os arquivos. Pare (ou remova) o torrent nele, sem apagar os arquivos, e clique em JÁ BAIXEI de novo.")); }
        }
        var moved = new List<(string, long)>();
        foreach (var (full, length) in files)
        {
            var to = Path.Combine(dir, Path.GetRelativePath(root, full));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Move(full, to, overwrite: true);
            moved.Add((to, length));
        }
        try
        {
            foreach (var d in Directory.GetDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length))
                if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
            if (!Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
        }
        catch { /* sobrou pasta vazia: tudo bem */ }
        return moved;
    }

    /// <summary>Porta preferida para receber conexões (TCP e a DHT em UDP). Ocupada: outra, livre.</summary>
    public const int PreferredPort = 47321;

    private static int FreePort()
    {
        foreach (var p in new[] { PreferredPort, PreferredPort + 1, PreferredPort + 2 })
        {
            try
            {
                var tcp = new TcpListener(IPAddress.Any, p);
                tcp.Start();
                tcp.Stop();
                using var udp = new UdpClient(p);
                return p;
            }
            catch (SocketException) { /* ocupada: tenta a próxima */ }
        }
        return 0; // a biblioteca escolhe
    }

    /// <summary>Upload mínimo e máximo enquanto baixa (bytes/s).</summary>
    private const int MinUpload = 64 * 1024, MaxUpload = 2 * 1024 * 1024;

    /// <summary>
    /// Na internet de casa o upload é bem menor que o download: enviando sem limite, ele lota e o download despenca
    /// (as confirmações do que chega ficam presas na fila de saída). O uTorrent se controla sozinho nisso; aqui o
    /// upload fica em ~20% do que está chegando (entre 64 KB/s e 2 MB/s). Enviar um pouco continua importante: é o
    /// que faz os outros mandarem mais rápido para nós.
    /// </summary>
    private static async Task AdjustUploadAsync(ClientEngine engine, TorrentManager manager)
    {
        if (manager.Complete) return;
        var down = manager.Monitor.DownloadRate;
        var target = (int)Math.Clamp(down / 5, MinUpload, MaxUpload);
        var current = engine.Settings.MaximumUploadRate;
        if (current > 0 && Math.Abs(target - current) < current / 4) return; // muda só quando a diferença vale
        try { await engine.UpdateSettingsAsync(new EngineSettingsBuilder(engine.Settings) { MaximumUploadRate = target }.ToSettings()); }
        catch { /* fica o limite de antes */ }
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
