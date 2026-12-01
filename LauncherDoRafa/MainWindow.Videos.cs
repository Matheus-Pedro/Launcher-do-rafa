using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using QRCoder;

namespace LauncherDoRafa;

/// <summary>
/// VÍDEOS na página do port: vídeos de quem joga (com o áudio do jogo e o launcher aparecendo), com as especificações
/// do PC de quem gravou, aprovados no painel (servidor-online/videos.py). Assistir abre o vídeo no navegador.
/// Mandar: um por PC por port, até 300 MB (MP4), com um Pix de R$ 1 (contra spam); o dono troca a cada 2 dias (o novo
/// passa por aprovação). Com 3 aprovados o port fecha e o launcher manda para o canal de specs e prints do Discord.
/// O Pix só é pedido depois de o servidor dizer que o envio vai ser aceito.
/// </summary>
public partial class MainWindow
{
    private sealed record VideoItem(long Id, string Nick, double Ts, double Mb, List<(string Key, string Value)> Specs);

    private JsonElement? _videosInfo;
    private string _videosPort = "";
    private string? _videoFile;
    private string _videoPixPayload = "";
    private int _videoReq;
    private bool _videoSending;
    private static readonly HttpClient VideoUpload = new() { Timeout = TimeSpan.FromHours(3) };

    private void InitVideos()
    {
        VideosBtn.Click += (_, _) => OpenPage(VideosOverlay, OpenVideos);
        VideosCloseBtn.Click += (_, _) => VideosOverlay.IsVisible = false;
        VideosDiscordBtn.Click += (_, _) => OpenUrl(_cfg.DiscordInvite);
        VideosSendBtn.Click += (_, _) =>
        {
            VideosSendPanel.IsVisible = !VideosSendPanel.IsVisible;
            if (VideosSendPanel.IsVisible) ResetVideoSend();
        };
        VideosPickBtn.Click += async (_, _) => await PickVideoAsync();
        VideosCopyPixBtn.Click += async (_, _) =>
        {
            if (Clipboard is { } cb && _videoPixPayload.Length > 0) await cb.SetTextAsync(_videoPixPayload);
            VideosCopyPixBtn.Content = T("✓ COPIADO");
            await Task.Delay(2000);
            VideosCopyPixBtn.Content = T("COPIAR PIX");
        };
    }

    private string VideosBase => $"{_cfg.OnlineUrl.TrimEnd('/')}/videos";

    /// <summary>Quantos vídeos o port tem (no botão VÍDEOS), sem abrir a página.</summary>
    private async Task RefreshVideosCountAsync()
    {
        if (PreviewMode || !Online.Enabled(_cfg)) return;
        var port = PortKey;
        try
        {
            using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{VideosBase}?port={port}&uid={Uri.EscapeDataString(_settings.InstallId)}", _cts.Token);
            if (doc is null || port != PortKey) return;
            var n = doc.RootElement.GetProperty("videos").GetArrayLength();
            VideosBtnText.Text = n > 0 ? F("VÍDEOS ({0})", n) : T("VÍDEOS");
        }
        catch { /* sem servidor: fica VÍDEOS */ }
    }

    private void OpenVideos()
    {
        VideosOverlay.IsVisible = true;
        VideosTitle.Text = F("VÍDEOS DO {0}", InfoOf(PortKey).Name.ToUpperInvariant());
        if (_videosPort != PortKey) { _videosInfo = null; VideosSendPanel.IsVisible = false; }
        _videosPort = PortKey;
        ShowVideos();
        if (!PreviewMode) _ = LoadVideosAsync();
    }

    private async Task LoadVideosAsync()
    {
        if (!Online.Enabled(_cfg)) { VideosNote.Text = T("Sem conexão com o servidor do launcher agora."); return; }
        var port = PortKey;
        try
        {
            using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{VideosBase}?port={port}&uid={Uri.EscapeDataString(_settings.InstallId)}", _cts.Token);
            if (doc is null || port != PortKey) return;
            _videosInfo = doc.RootElement.Clone();
            ShowVideos();
        }
        catch { VideosNote.Text = T("Não deu para carregar os vídeos agora."); }
    }

    private static List<VideoItem> VideoItems(JsonElement info)
    {
        var list = new List<VideoItem>();
        foreach (var v in info.GetProperty("videos").EnumerateArray())
        {
            var specs = new List<(string, string)>();
            if (v.TryGetProperty("specs", out var s) && s.ValueKind == JsonValueKind.Object)
                foreach (var p in s.EnumerateObject())
                    specs.Add((p.Name, p.Value.ValueKind == JsonValueKind.Number ? p.Value.GetDouble().ToString("0.#", Tr.Culture) : p.Value.GetString() ?? ""));
            list.Add(new VideoItem(v.GetProperty("id").GetInt64(), v.GetProperty("nick").GetString() ?? "", v.GetProperty("ts").GetDouble(),
                v.TryGetProperty("mb", out var mb) ? mb.GetDouble() : 0, specs));
        }
        return list;
    }

    private void ShowVideos()
    {
        VideosList.Children.Clear();
        if (_videosInfo is not { } info)
        {
            VideosNote.Text = T("Carregando...");
            VideosSendBtn.IsVisible = VideosDiscordBtn.IsVisible = false;
            return;
        }
        var items = VideoItems(info);
        if (items.Count == 0)
            VideosList.Children.Add(new TextBlock
            {
                Text = T("Ainda não tem vídeo deste port. Seja o primeiro a mandar o seu!"), FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")), TextWrapping = TextWrapping.Wrap,
            });
        foreach (var it in items) VideosList.Children.Add(VideoCard(it));

        var open = info.GetProperty("aberto").GetBoolean();
        var code = info.TryGetProperty("codigo", out var c) ? c.GetString() ?? "" : "";
        var mine = info.TryGetProperty("meu", out var m) && m.ValueKind == JsonValueKind.Object ? m : (JsonElement?)null;
        var max = info.TryGetProperty("max", out var mx) ? mx.GetInt32() : 3;
        VideosSendBtn.Content = mine is { } mm && mm.GetProperty("status").GetString() == "aprovado" ? T("TROCAR MEU VÍDEO") : T("ENVIAR MEU VÍDEO");
        VideosSendBtn.IsVisible = open || _videoSending;
        VideosDiscordBtn.IsVisible = !open && code is "cheio" or "fila";
        VideosNote.Text = code switch
        {
            "cheio" => F("Este port já tem {0} vídeos. Mande o seu no nosso Discord, no canal de specs e prints: é lá que o pessoal compartilha.", max),
            "fila" => T("Muitos vídeos esperando aprovação agora. Mande no Discord, no canal de specs e prints, ou tente daqui a alguns dias."),
            "pendente" => T("O seu vídeo está esperando aprovação. Assim que for aprovado, aparece aqui."),
            "espera" when mine is { } me => F("Você pode trocar o seu vídeo a partir de {0}.",
                DateTimeOffset.FromUnixTimeMilliseconds((long)(me.GetProperty("pode_em").GetDouble() * 1000)).LocalDateTime.ToString("g", Tr.Culture)),
            _ when open => items.Count < max ? F("{0} de {1} vídeos. Mande o seu jogando este port!", items.Count, max) : T("Você pode trocar o seu vídeo."),
            _ => "",
        };
    }

    private Control VideoCard(VideoItem it)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(new TextBlock { Text = it.Nick, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#FFD166")) });
        head.Children.Add(new TextBlock { Text = Ago(it.Ts), FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#66FFFFFF")), VerticalAlignment = VerticalAlignment.Center });
        var specs = new WrapPanel();
        foreach (var (k, v) in it.Specs)
            specs.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#14FFFFFF")), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 3),
                Margin = new Thickness(0, 0, 6, 4),
                Child = new TextBlock
                {
                    FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#D9FFFFFF")),
                    Inlines = new Avalonia.Controls.Documents.InlineCollection
                    {
                        new Avalonia.Controls.Documents.Run(T(k) + " ") { Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")) },
                        new Avalonia.Controls.Documents.Run(v),
                    },
                },
            });
        var play = new Button
        {
            Classes = { "ghost" }, Padding = new Thickness(14, 8), VerticalAlignment = VerticalAlignment.Center,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children =
                {
                    new Avalonia.Controls.Shapes.Path { Width = 10, Height = 12, Stretch = Stretch.Uniform, Fill = new SolidColorBrush(Color.Parse("#FF7AA2")), Data = Geometry.Parse("M0,0 L10,6 L0,12 Z"), VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = T("ASSISTIR"), FontSize = 11, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        ToolTip.SetTip(play, F("Abre o vídeo no navegador ({0} MB)", it.Mb.ToString("0.#", Tr.Culture)));
        play.Click += (_, _) => OpenUrl($"{VideosBase}/arquivo/{it.Id}");
        var text = new StackPanel { Spacing = 5 };
        text.Children.Add(head);
        text.Children.Add(specs);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(text);
        Grid.SetColumn(play, 1);
        grid.Children.Add(play);
        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#D90D0619")), BorderBrush = new SolidColorBrush(Color.Parse("#26FFFFFF")),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10), Child = grid,
        };
    }

    // ------------------------------------------------------------------ mandar

    private void ResetVideoSend()
    {
        if (_videoSending) return;
        _videoFile = null;
        _videoReq++;
        var maxMb = _videosInfo is { } i && i.TryGetProperty("max_mb", out var mm) ? mm.GetInt32() : 300;
        var pix = _videosInfo is { } j && j.TryGetProperty("pix", out var p) && p.GetBoolean();
        VideosRules.Text = F("Um vídeo seu jogando o {0}, MP4 de até {1} MB, de preferência com o áudio do jogo e o launcher aparecendo no começo (Win + Alt + R grava a tela com o som pela Game Bar do Windows). Vão junto, para dar credibilidade: a sua placa, o processador, a RAM, o Windows, a versão do port e o seu FPS médio.",
            InfoOf(PortKey).Name, maxMb)
            + (pix ? " " + T("Custa R$ 1 por Pix, para evitar spam. Você pode trocar o seu vídeo a cada 2 dias.") : " " + T("Você pode trocar o seu vídeo a cada 2 dias."));
        VideosFileText.Text = T("Nenhum vídeo escolhido.");
        VideosPixPanel.IsVisible = false;
        VideosProgress.IsVisible = false;
        VideosSendNote.Text = "";
        VideosPickBtn.IsEnabled = true;
    }

    private async Task PickVideoAsync()
    {
        if (_videoSending) return;
        IReadOnlyList<IStorageFile> files;
        try
        {
            files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = T("Escolha o vídeo (.mp4)"), AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(T("Vídeo MP4")) { Patterns = ["*.mp4"] }],
            });
        }
        catch { files = []; }
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        var maxMb = _videosInfo is { } i && i.TryGetProperty("max_mb", out var mm) ? mm.GetInt32() : 300;
        var size = new FileInfo(path).Length;
        if (size > maxMb * 1024L * 1024)
        {
            VideosSendNote.Foreground = Red;
            VideosSendNote.Text = F("Esse vídeo tem {0} MB: o máximo é {1} MB. Corte ou grave em qualidade um pouco menor.", size / 1048576, maxMb);
            return;
        }
        if (!IsMp4(path))
        {
            VideosSendNote.Foreground = Red;
            VideosSendNote.Text = T("Esse arquivo não é um vídeo MP4. Grave em MP4 (a Game Bar do Windows e o OBS gravam assim).");
            return;
        }
        _videoFile = path;
        VideosFileText.Text = F("{0} · {1} MB", System.IO.Path.GetFileName(path), (size / 1048576.0).ToString("0.#", Tr.Culture));
        await StartVideoSendAsync();
    }

    private static bool IsMp4(string path)
    {
        try
        {
            using var f = File.OpenRead(path);
            var head = new byte[12];
            return f.Read(head, 0, 12) == 12 && head[4] == (byte)'f' && head[5] == (byte)'t' && head[6] == (byte)'y' && head[7] == (byte)'p';
        }
        catch { return false; }
    }

    /// <summary>Pergunta ao servidor se pode mandar e pede o Pix (ou manda direto, sem Pix exigido).</summary>
    private async Task StartVideoSendAsync()
    {
        if (_videoFile is null) return;
        if (_videoPaidPid is { } paid) { _videoPaidPid = null; await UploadVideoAsync(paid); return; } // o Pix de um envio que caiu
        var req = ++_videoReq;
        VideosSendNote.Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF"));
        VideosSendNote.Text = T("Conferindo com o servidor...");
        try
        {
            using var resp = await GitHub.Http.PostAsync($"{VideosBase}/pix", Json(new { port = PortKey, uid = _settings.InstallId }), _cts.Token);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(_cts.Token));
            var root = doc.RootElement;
            if (!resp.IsSuccessStatusCode)
            {
                VideosSendNote.Foreground = Red;
                VideosSendNote.Text = root.TryGetProperty("erro", out var e) ? T(e.GetString() ?? "") : T("Não deu para mandar agora.");
                return;
            }
            if (root.TryGetProperty("sem_pix", out var free) && free.GetBoolean()) { await UploadVideoAsync(null); return; }
            var id = root.GetProperty("id").GetString();
            _videoPixPayload = root.GetProperty("pix").GetString() ?? "";
            using (var data = new QRCodeGenerator().CreateQrCode(_videoPixPayload, QRCodeGenerator.ECCLevel.M))
            using (var ms = new MemoryStream(new PngByteQRCode(data).GetGraphic(8)))
                VideosQr.Source = new Bitmap(ms);
            VideosPixPanel.IsVisible = true;
            VideosSendNote.Text = T("Esperando o Pix de R$ 1...");
            // espera o Pix cair (até 30 minutos, como o Pix expira)
            for (var i = 0; i < 360 && req == _videoReq; i++)
            {
                await Task.Delay(5000);
                try
                {
                    using var st = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{_cfg.OnlineUrl.TrimEnd('/')}/doar/status?id={Uri.EscapeDataString(id ?? "")}", _cts.Token);
                    if (st?.RootElement.TryGetProperty("status", out var s) == true && s.GetString() == "approved")
                    {
                        if (req != _videoReq) return;
                        VideosPixPanel.IsVisible = false;
                        await UploadVideoAsync(id);
                        return;
                    }
                }
                catch (OperationCanceledException) { return; }
                catch { /* tenta de novo */ }
            }
            if (req == _videoReq) { VideosSendNote.Foreground = Yellow; VideosSendNote.Text = T("O Pix expirou. Escolha o vídeo de novo para gerar outro."); VideosPixPanel.IsVisible = false; }
        }
        catch (OperationCanceledException) { }
        catch
        {
            VideosSendNote.Foreground = Red;
            VideosSendNote.Text = T("Não deu para falar com o servidor agora.");
        }
    }

    /// <summary>As especificações que vão junto com o vídeo (aparecem embaixo dele).</summary>
    private Dictionary<string, object> VideoSpecs()
    {
        var specs = new Dictionary<string, object>();
        if (GpuName() is { Length: > 0 } gpu) specs["Placa"] = gpu;
        if (ErrorReports.CpuName() is { Length: > 0 } cpu) specs["Processador"] = cpu;
        if (PreloadGuard.TotalRamGb() is { } ram) specs["RAM"] = $"{Math.Round(ram)} GB";
        if (OperatingSystem.IsWindows()) specs["Windows"] = Environment.OSVersion.Version.Build >= 22000 ? "11" : "10";
        specs["Port"] = InfoOf(PortKey).Name + (Installed?.Tag is { Length: > 0 } tag ? " " + tag : "");
        var last = _settings.Sessions.LastOrDefault(s => s.Port == PortKey && s.Avg is not null);
        if (last?.Avg is { } fps) specs["FPS médio"] = Math.Round(fps, 1);
        return specs;
    }

    private async Task UploadVideoAsync(string? pid)
    {
        if (_videoFile is not { } path) return;
        _videoSending = true;
        VideosPickBtn.IsEnabled = false;
        VideosProgress.IsVisible = true;
        VideosProgress.Value = 0;
        VideosSendNote.Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF"));
        VideosSendNote.Text = T("Enviando o vídeo... pode continuar usando o launcher.");
        try
        {
            var specs = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(VideoSpecs())));
            var url = $"{VideosBase}/enviar?port={PortKey}&uid={Uri.EscapeDataString(_settings.InstallId)}&pid={Uri.EscapeDataString(pid ?? "")}" +
                      $"&nick={Uri.EscapeDataString((VideosNick.Text ?? "").Trim())}";
            await using var file = File.OpenRead(path);
            var total = file.Length;
            using var content = new StreamContent(new ProgressReadStream(file, done =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => VideosProgress.Value = 100.0 * done / Math.Max(1, total))), 1 << 20);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("video/mp4");
            content.Headers.ContentLength = total;
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
            req.Headers.Add("X-Specs", specs);
            using var resp = await VideoUpload.SendAsync(req, _cts.Token);
            var body = await resp.Content.ReadAsStringAsync(_cts.Token);
            if (resp.IsSuccessStatusCode)
            {
                VideosSendNote.Foreground = Green;
                VideosSendNote.Text = T("✓ Vídeo enviado! Ele aparece aqui assim que for aprovado. Valeu por ajudar o projeto!");
                VideosProgress.Value = 100;
                await LoadVideosAsync();
                return;
            }
            string? err = null;
            try { using var d = JsonDocument.Parse(body); err = d.RootElement.TryGetProperty("erro", out var e) ? e.GetString() : null; } catch { /* sem JSON */ }
            VideosSendNote.Foreground = Red;
            VideosSendNote.Text = err is not null ? T(err) : F("O servidor recusou o envio ({0}).", (int)resp.StatusCode);
        }
        catch (OperationCanceledException) { }
        catch
        {
            VideosSendNote.Foreground = Red;
            VideosSendNote.Text = pid is not null
                ? T("O envio caiu no meio. O seu Pix já está pago: escolha o mesmo vídeo de novo e o envio continua sem cobrar outro.")
                : T("O envio caiu no meio. Tente de novo.");
            _videoPaidPid = pid;
        }
        finally
        {
            _videoSending = false;
            VideosPickBtn.IsEnabled = true;
        }
    }

    /// <summary>O Pix já pago de um envio que caiu: o próximo envio usa ele (sem cobrar de novo).</summary>
    private string? _videoPaidPid;

    /// <summary>Um stream que avisa quanto já foi lido (a barra do envio).</summary>
    private sealed class ProgressReadStream(Stream inner, Action<long> onRead) : Stream
    {
        private long _done;
        private DateTime _last;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => Count(await inner.ReadAsync(buffer, ct));
        private int Count(int n)
        {
            _done += n;
            if (DateTime.Now - _last > TimeSpan.FromMilliseconds(200) || n == 0) { _last = DateTime.Now; onRead(_done); }
            return n;
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>Para as prévias: a página com dois vídeos de exemplo e o envio aberto.</summary>
    internal void DemoVideos()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var json = """
        {"videos":[{"id":1,"nick":"Juvitando","ts":T1,"mb":212.4,"specs":{"Placa":"NVIDIA GeForce RTX 4070","Processador":"AMD Ryzen 7 5700X3D","RAM":"32 GB","Windows":"11","Port":"Victory NVIDIA v2026.11.30.02","FPS médio":31.4}},
                     {"id":2,"nick":"Kaique","ts":T2,"mb":148.0,"specs":{"Placa":"NVIDIA GeForce RTX 3060","Processador":"Intel Core i5-12400F","RAM":"16 GB","Windows":"10","Port":"Victory NVIDIA v2026.11.29.05","FPS médio":24.8}}],
         "aberto":true,"motivo":"","codigo":"","meu":null,"pix":true,"preco":1.0,"max_mb":300,"max":3,"troca_dias":2.0}
        """.Replace("T1", (now - 3600).ToString()).Replace("T2", (now - 90000).ToString());
        _videosInfo = JsonDocument.Parse(json).RootElement.Clone();
        _videosPort = PortKey;
        OpenPage(VideosOverlay, () => { VideosOverlay.IsVisible = true; VideosTitle.Text = F("VÍDEOS DO {0}", InfoOf(PortKey).Name.ToUpperInvariant()); ShowVideos(); });
        VideosSendPanel.IsVisible = true;
        ResetVideoSend();
    }
}
