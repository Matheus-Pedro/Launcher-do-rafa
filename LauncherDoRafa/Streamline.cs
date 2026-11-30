using System.IO.Compression;
using System.Net.Http.Headers;

namespace LauncherDoRafa;

/// <summary>
/// O Streamline da NVIDIA para o DLSS e o Frame Generation do foxhound (opcional). A licença da NVIDIA não deixa o
/// foxhound (nem o launcher) distribuir: o launcher baixa, a pedido da pessoa, direto da release oficial da NVIDIA
/// (github.com/NVIDIA-RTX/Streamline) e põe na pasta "streamline" ao lado do Foxhound.exe, que o foxhound acha sozinho.
///
/// Do zip (276 MB) só servem 8 arquivos de bin\x64 (uns 68 MB, os que o foxhound carrega: docs/dlss.md dele). O zip é
/// lido pela internet aos pedaços (Range): baixa só o índice e esses arquivos. Se o servidor não aceitar pedaços,
/// baixa o zip inteiro.
/// </summary>
public static class Streamline
{
    /// <summary>A versão testada pelo foxhound (README dele: streamline-sdk-v2.14.16.zip).</summary>
    public const string Version = "2.14.16";
    public static string ZipUrl => $"https://github.com/NVIDIA-RTX/Streamline/releases/download/v{Version}/streamline-sdk-v{Version}.zip";
    public const string LicenseUrl = "https://github.com/NVIDIA-RTX/Streamline/blob/main/license.txt";

    private static readonly string[] Files =
    [
        "sl.interposer.dll", "sl.common.dll", "sl.dlss.dll", "sl.dlss_g.dll", "sl.reflex.dll", "sl.pcl.dll",
        "nvngx_dlss.dll", "nvngx_dlssg.dll",
    ];

    /// <summary>A pasta do Foxhound.exe (dentro da pasta foxhound do jogo). null = foxhound não instalado.</summary>
    public static string? FoxhoundExeDir(string game)
    {
        var root = Foxhound.InstallDir(game);
        try
        {
            if (!Directory.Exists(root)) return null;
            if (File.Exists(Path.Combine(root, "Foxhound.exe"))) return root;
            var exe = Directory.EnumerateFiles(root, "Foxhound.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .OrderBy(f => f.Length).FirstOrDefault();
            return exe is null ? null : Path.GetDirectoryName(exe);
        }
        catch { return null; }
    }

    public static string? TargetDir(string game) => FoxhoundExeDir(game) is { } d ? Path.Combine(d, "streamline") : null;

    public static bool Installed(string game) =>
        TargetDir(game) is { } d && Files.All(f => File.Exists(Path.Combine(d, f)));

    /// <summary>Os arquivos estão nessa pasta (a do foxhound ou a do mandy).</summary>
    public static bool InstalledIn(string dir) => Files.All(f => File.Exists(Path.Combine(dir, f)));

    /// <summary>Baixa da NVIDIA e põe na pasta "streamline" do foxhound. Junto vai o license.txt da NVIDIA.</summary>
    public static Task InstallAsync(string game, IProgress<(long done, long total)>? progress, CancellationToken ct) =>
        InstallToAsync(TargetDir(game) ?? throw new InvalidOperationException("Instale o foxhound antes."), progress, ct);

    /// <summary>Baixa da NVIDIA e põe os arquivos nessa pasta (a do foxhound, ou o nvidia-sdk\Streamline\bin\x64 do mandy).</summary>
    public static async Task InstallToAsync(string target, IProgress<(long done, long total)>? progress, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temp = target + ".download";
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        try
        {
            await Task.Run(async () =>
            {
                HttpRangeStream? remote = null;
                try { remote = await HttpRangeStream.OpenAsync(GitHub.Http, ZipUrl, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch { /* sem pedaços: o zip inteiro abaixo */ }
                if (remote is not null)
                {
                    using (remote) Extract(remote, temp, progress, remote, ct);
                }
                else
                {
                    var zip = Path.Combine(GitHub.PartialDir, $"streamline-sdk-v{Version}.zip");
                    Directory.CreateDirectory(GitHub.PartialDir);
                    await GitHub.DownloadAsync(new ReleaseAsset(Path.GetFileName(zip), ZipUrl, 0), zip, progress, ct);
                    try { using var fs = File.OpenRead(zip); Extract(fs, temp, null, null, ct); }
                    finally { try { File.Delete(zip); } catch { /* fica para a limpeza */ } }
                }
            }, ct);
            if (!Files.All(f => File.Exists(Path.Combine(temp, f)))) throw new InvalidDataException("O pacote da NVIDIA veio sem os arquivos do DLSS.");
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.Move(temp, target);
        }
        finally { try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { /* ignora */ } }
    }

    private static void Extract(Stream zipStream, string dest, IProgress<(long done, long total)>? progress, HttpRangeStream? counter, CancellationToken ct)
    {
        using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read);
        var wanted = zip.Entries.Where(e =>
        {
            var n = e.FullName.Replace('\\', '/');
            return n.Equals("license.txt", StringComparison.OrdinalIgnoreCase)
                || (n.StartsWith("bin/x64/", StringComparison.OrdinalIgnoreCase) && n.Count(c => c == '/') == 2 && Files.Contains(e.Name, StringComparer.OrdinalIgnoreCase));
        }).ToList();
        var total = wanted.Sum(e => e.CompressedLength);
        long done = 0;
        foreach (var e in wanted)
        {
            ct.ThrowIfCancellationRequested();
            e.ExtractToFile(Path.Combine(dest, e.Name), overwrite: true);
            done += e.CompressedLength;
            progress?.Report((Math.Min(done, total), total));
        }
    }
}

/// <summary>Um arquivo na internet lido como um Stream com Seek, aos pedaços (cabeçalho Range): para abrir só parte de um zip grande.</summary>
public sealed class HttpRangeStream : Stream
{
    private const int Chunk = 4 * 1024 * 1024;
    private readonly HttpClient _http;
    private readonly Uri _url;
    private readonly CancellationToken _ct;
    private long _pos;
    private byte[] _buf = [];
    private long _bufStart = -1;

    /// <summary>Quantos bytes já vieram da internet.</summary>
    public long Fetched { get; private set; }

    private HttpRangeStream(HttpClient http, Uri url, long length, CancellationToken ct) { _http = http; _url = url; Length = length; _ct = ct; }

    /// <summary>Confere se o servidor aceita pedaços (206) e guarda o endereço final (depois do redirecionamento).</summary>
    public static async Task<HttpRangeStream> OpenAsync(HttpClient http, string url, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Range = new RangeHeaderValue(0, 0);
        using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (resp.StatusCode != System.Net.HttpStatusCode.PartialContent || resp.Content.Headers.ContentRange?.Length is not { } len)
            throw new NotSupportedException("sem Range");
        return new HttpRangeStream(http, resp.RequestMessage?.RequestUri ?? new Uri(url), len, ct);
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length { get; }
    public override long Position { get => _pos; set => _pos = value; }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_pos >= Length || count <= 0) return 0;
        if (_bufStart < 0 || _pos < _bufStart || _pos >= _bufStart + _buf.Length) Fill(_pos);
        var n = (int)Math.Min(count, _bufStart + _buf.Length - _pos);
        Array.Copy(_buf, _pos - _bufStart, buffer, offset, n);
        _pos += n;
        return n;
    }

    private void Fill(long from)
    {
        var to = Math.Min(from + Chunk, Length) - 1;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, _url);
                req.Headers.Range = new RangeHeaderValue(from, to);
                using var resp = _http.Send(req, HttpCompletionOption.ResponseContentRead, _ct);
                if (resp.StatusCode != System.Net.HttpStatusCode.PartialContent) throw new IOException($"HTTP {(int)resp.StatusCode}");
                _buf = resp.Content.ReadAsByteArrayAsync(_ct).GetAwaiter().GetResult();
                _bufStart = from;
                Fetched += _buf.Length;
                return;
            }
            catch (OperationCanceledException) when (_ct.IsCancellationRequested) { throw; }
            catch when (attempt < 3) { Thread.Sleep(1000 * attempt); }
        }
    }

    public override long Seek(long offset, SeekOrigin origin) => _pos = origin switch
    {
        SeekOrigin.Begin => offset, SeekOrigin.Current => _pos + offset, _ => Length + offset,
    };

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
