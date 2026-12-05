using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using QRCoder;

namespace LauncherDoRafa;

/// <summary>
/// VÍDEOS DA COMUNIDADE na página do port (embaixo dos cartões, como nas lojas de jogos): vídeos de quem joga (com o áudio do jogo e o launcher aparecendo), com as especificações
/// do PC de quem gravou, aprovados no painel (servidor-online/videos.py). Assistir: no próprio launcher (VideoPlayerHost),
/// ou no navegador sem o WebView2. Mandar: um por PC por port, até 300 MB (MP4), com um Pix de R$ 1 (contra spam); o dono
/// troca quando quiser (o novo passa por aprovação; o servidor pode pôr uma espera, VIDEO_REPLACE_DAYS). Com 3 aprovados o port fecha e o launcher manda para o canal de specs e prints do Discord.
/// O Pix só é pedido depois de o servidor dizer que o envio vai ser aceito.
/// </summary>
public partial class MainWindow
{
    private sealed record VideoItem(long Id, string Nick, double Ts, double Mb, List<(string Key, string Value)> Specs, bool Thumb);

    private JsonElement? _videosInfo;
    private string _videosPort = "";
    private string? _videoFile;
    private string _videoPixPayload = "";
    private int _videoReq;
    private bool _videoSending;
    private static readonly HttpClient VideoUpload = new() { Timeout = TimeSpan.FromHours(3) };

    private void InitVideos()
    {
        // o selo VÍDEOS ao lado das etiquetas leva até a galeria, embaixo dos cartões
        VideosBtn.Click += (_, _) => ScrollToVideos();
        VideosDiscordBtn.Click += (_, _) => OpenUrl(_cfg.DiscordInvite);
        VideoPlayerCloseBtn.Click += (_, _) => CloseVideoPlayer();
        VideoPlayerBrowserBtn.Click += (_, _) => { if (_playing is { } p) { CloseVideoPlayer(); OpenUrl(VideoLink(p.Id)); } };
        VideoPlayerShareBtn.Click += async (_, _) => { if (_playing is { } p) await CopyVideoLinkAsync(p.Id, VideoPlayerShareBtn, T("🔗 COPIAR LINK")); };
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape && VideoPlayerOverlay.IsVisible) { CloseVideoPlayer(); e.Handled = true; } };
        SizeChanged += (_, _) => { if (VideoPlayerOverlay.IsVisible) FitVideoPlayer(); };
        VideoPlayerSlot.SizeChanged += (_, e) => { if (VideoPlayerHostBox.Content is VideoPlayerHost h) h.Fill(e.NewSize); };
        VideosShareBtn.Click += async (_, _) => { if (_myVideoId is { } id) await CopyVideoLinkAsync(id, VideosShareBtn, T("COPIAR O LINK DO MEU VÍDEO")); };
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
        // a primeira tela da página do port (banner e cartões) tem a altura da janela; a galeria fica logo abaixo
        PortScroll.SizeChanged += (_, e) => { ContentGrid.Height = e.NewSize.Height; UpdateScrollHint(); };
        // a sombra de baixo: mostra que a página continua (os vídeos), e some ao rolar
        PortScroll.ScrollChanged += (_, _) => UpdateScrollHint();
        PortScroll.PropertyChanged += (_, e) => { if (e.Property == Visual.IsVisibleProperty || e.Property == Layoutable.MarginProperty) UpdateScrollHint(); };
        PortScrollHintBtn.Click += (_, _) => ScrollToVideos();
    }

    /// <summary>
    /// A sombra na borda de baixo da página do port: aparece enquanto tem conteúdo embaixo (os vídeos) e a pessoa ainda
    /// está no topo; some suave ao rolar. Fica na mesma margem da PortScroll (que muda com o tamanho da janela).
    /// </summary>
    private void UpdateScrollHint()
    {
        var m = PortScroll.Margin;
        PortScrollHint.Margin = new Thickness(m.Left, 0, m.Right, m.Bottom);
        var below = PortScroll.Extent.Height - PortScroll.Viewport.Height - PortScroll.Offset.Y;
        var show = PortScroll.IsVisible && below > 24;
        PortScrollHint.IsVisible = show || PortScrollHint.Opacity > 0.01 && PortScroll.IsVisible;
        PortScrollHint.Opacity = show ? (PortScroll.Offset.Y < 40 ? 1 : 0.55) : 0;
        PortScrollHintBtn.IsVisible = show && PortScroll.Offset.Y < 40 && VideosSection.IsVisible; // o atalho só no topo
        PortScrollHintText.Text = T("VÍDEOS DA COMUNIDADE");
    }

    private string VideosBase => $"{_cfg.OnlineUrl.TrimEnd('/')}/videos";

    /// <summary>O vídeo aprovado desta pessoa no port aberto (para o COPIAR O LINK DO MEU VÍDEO). null = não tem.</summary>
    private long? _myVideoId;

    /// <summary>O vídeo tocando no player do launcher (null = fechado).</summary>
    private VideoItem? _playing;
    /// <summary>A miniatura clicada (para o player crescer a partir dela e voltar para ela ao fechar).</summary>
    private Control? _playingFrom;
    private int _playerAnim; // cada animação nova cancela a anterior

    /// <summary>
    /// Assiste no próprio launcher: o cartão do player sai da miniatura clicada e cresce, fluido, até cobrir a área do
    /// port; aí o vídeo começa. Sem o WebView2 neste PC, abre no navegador, como antes.
    /// </summary>
    private void PlayVideo(VideoItem it, Control from, IImage? poster)
    {
        if (!VideoPlayerHost.Available) { OpenUrl(VideoLink(it.Id)); return; }
        _playing = it;
        _playingFrom = from;
        string Spec(string key) => it.Specs.FirstOrDefault(s => s.Key == key).Value ?? "";
        VideoPlayerTitle.Text = F("{0} jogando o {1}", it.Nick, PortName(PortKey));
        VideoPlayerSub.Text = string.Join(" · ", new[] { Spec("Placa"), Spec("Processador"), Spec("RAM"),
            Spec("FPS médio") is { Length: > 0 } f ? F("{0} FPS", f) : "" }.Where(x => x.Length > 0));
        VideoPlayerPoster.Source = poster;
        VideoPlayerPoster.IsVisible = true;
        VideoPlayerHostBox.Content = null;
        VideoPlayerOverlay.IsVisible = true;

        var start = RectOf(from) ?? PlayerTarget();
        AnimatePlayer(start, PlayerTarget(), 0, 1, open: true, done: () =>
        {
            if (_playing != it) return;
            var host = new VideoPlayerHost();
            host.CloseRequested += () => Avalonia.Threading.Dispatcher.UIThread.Post(CloseVideoPlayer);
            host.Ready += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => VideoPlayerPoster.IsVisible = false);
            host.Play($"{VideosBase}/arquivo/{it.Id}");
            VideoPlayerHostBox.Content = host;
            // o player do tamanho do quadro preto, agora e a cada mudança de tamanho (maximizar, tela cheia)
            host.Fill(VideoPlayerSlot.Bounds.Size);
            Avalonia.Threading.DispatcherTimer.RunOnce(() => host.Fill(VideoPlayerSlot.Bounds.Size), TimeSpan.FromMilliseconds(300));
        });
    }

    /// <summary>Onde está este controle, nas coordenadas do player (null = fora da tela).</summary>
    private Rect? RectOf(Control c)
    {
        if (!c.IsEffectivelyVisible || c.TranslatePoint(new Point(0, 0), VideoPlayerOverlay) is not { } p) return null;
        // a miniatura (16:9) mais a margem do cartão do player, para a imagem casar com a miniatura no começo
        return new Rect(p.X - 12, p.Y - 12, c.Bounds.Width + 24, c.Bounds.Height + 24);
    }

    /// <summary>O tamanho final: a área do port (embaixo do topo do launcher), com uma pequena margem.</summary>
    private Rect PlayerTarget()
    {
        if (PortScroll.IsEffectivelyVisible && PortScroll.TranslatePoint(new Point(0, 0), VideoPlayerOverlay) is { } p
            && PortScroll.Bounds.Width > 200 && PortScroll.Bounds.Height > 150)
            return new Rect(p.X, p.Y, PortScroll.Bounds.Width, PortScroll.Bounds.Height);
        var b = VideoPlayerOverlay.Bounds;
        return new Rect(24, 52, Math.Max(320, b.Width - 48), Math.Max(240, b.Height - 72));
    }

    private void PlaceCard(Rect r)
    {
        VideoPlayerCard.Margin = new Thickness(r.X, r.Y, 0, 0);
        VideoPlayerCard.Width = Math.Max(40, r.Width);
        VideoPlayerCard.Height = Math.Max(30, r.Height);
    }

    /// <summary>
    /// Leva o cartão de um retângulo a outro, quadro a quadro (o ritmo da tela), com a curva que desacelera no fim.
    /// O fundo escurece junto e o título aparece no fim (open) ou some no começo (fechando).
    /// </summary>
    private void AnimatePlayer(Rect from, Rect to, double backFrom, double backTo, bool open, Action done)
    {
        var id = ++_playerAnim;
        var ms = open ? 380.0 : 300.0;
        TimeSpan? t0 = null;
        void Frame(TimeSpan now)
        {
            if (id != _playerAnim) return;
            t0 ??= now;
            var t = Math.Clamp((now - t0.Value).TotalMilliseconds / ms, 0, 1);
            PlayerFrame(from, to, backFrom, backTo, open, t);
            if (t < 1) RequestAnimationFrame(Frame);
            else done();
        }
        PlayerFrame(from, to, backFrom, backTo, open, 0);
        RequestAnimationFrame(Frame);
    }

    /// <summary>Um quadro da animação: t de 0 a 1.</summary>
    private void PlayerFrame(Rect from, Rect to, double backFrom, double backTo, bool open, double t)
    {
        static double Lerp(double a, double b, double t) => a + (b - a) * t;
        var e = 1 - Math.Pow(1 - t, 4); // desacelera suave no fim (quartic out)
        PlaceCard(new Rect(Lerp(from.X, to.X, e), Lerp(from.Y, to.Y, e), Lerp(from.Width, to.Width, e), Lerp(from.Height, to.Height, e)));
        VideoPlayerBackdrop.Opacity = Lerp(backFrom, backTo, e);
        VideoPlayerCard.Opacity = open ? Math.Min(1, 0.6 + t * 2) : 1 - Math.Max(0, t - 0.6) * 2.5;
        VideoPlayerHeader.Opacity = open ? Math.Max(0, (t - 0.55) / 0.45) : Math.Max(0, 1 - t * 3);
    }

    private void FitVideoPlayer()
    {
        if (_playing is null) return;
        _playerAnim++; // redimensionou no meio da animação: vai direto para o tamanho certo
        PlaceCard(PlayerTarget());
        VideoPlayerHeader.Opacity = VideoPlayerCard.Opacity = VideoPlayerBackdrop.Opacity = 1;
    }

    private void CloseVideoPlayer()
    {
        if (!VideoPlayerOverlay.IsVisible || _playing is null) return;
        _playing = null;
        VideoPlayerPoster.IsVisible = true; // a capa volta para a animação de fechar
        VideoPlayerHostBox.Content = null; // fecha o WebView2 (o som para na hora); a capa fica no lugar durante a volta
        var from = new Rect(VideoPlayerCard.Margin.Left, VideoPlayerCard.Margin.Top, VideoPlayerCard.Bounds.Width, VideoPlayerCard.Bounds.Height);
        var back = _playingFrom is { } c ? RectOf(c) : null;
        var to = back ?? new Rect(from.Center.X - from.Width * 0.4, from.Center.Y - from.Height * 0.4, from.Width * 0.8, from.Height * 0.8);
        AnimatePlayer(from, to, VideoPlayerBackdrop.Opacity, 0, open: false, done: () =>
        {
            if (_playing is not null) return; // abriram outro no meio da volta
            VideoPlayerOverlay.IsVisible = false;
            VideoPlayerPoster.Source = null;
        });
    }

    /// <summary>O link para mandar no Discord: a página /v/&lt;id&gt; do servidor (com a capa, o PC e o vídeo tocando lá).</summary>
    private string VideoLink(long id) => $"{_cfg.OnlineUrl.TrimEnd('/')}/v/{id}";

    private async Task CopyVideoLinkAsync(long id, Button button, string label)
    {
        try { if (Clipboard is { } cb) await cb.SetTextAsync(VideoLink(id)); }
        catch { return; }
        button.Content = T("✓ LINK COPIADO, É SÓ COLAR NO DISCORD");
        await Task.Delay(2500);
        button.Content = label;
    }

    /// <summary>Trocou de port: volta para o topo e carrega a galeria dele.</summary>
    private void PortVideosChanged()
    {
        PortScroll.Offset = new Vector(0, 0);
        if (_videosPort == PortKey) return;
        _videosPort = PortKey;
        _videosInfo = null;
        if (!_videoSending) VideosSendPanel.IsVisible = false;
        VideosBtnText.Text = T("VÍDEOS");
        ShowVideos();
        if (!PreviewMode) _ = LoadVideosAsync();
    }

    private void ScrollToVideos()
    {
        var y = VideosSection.TranslatePoint(new Point(0, 0), PortStack)?.Y ?? 0;
        PortScroll.Offset = new Vector(0, Math.Max(0, y - 8));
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
        catch { if (port == PortKey) VideosNote.Text = T("Não deu para carregar os vídeos agora."); }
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
                v.TryGetProperty("mb", out var mb) ? mb.GetDouble() : 0, specs, v.TryGetProperty("thumb", out var th) && th.GetBoolean()));
        }
        return list;
    }

    private void ShowVideos()
    {
        VideosList.Children.Clear();
        VideosList.Columns = 3;
        VideosTitle.Text = T("VÍDEOS DA COMUNIDADE");
        if (_videosInfo is not { } info)
        {
            VideosNote.Text = F("Gente de verdade jogando o {0}, com o PC de cada um.", InfoOf(PortKey).Name);
            VideosSendBtn.IsVisible = VideosDiscordBtn.IsVisible = VideosShareBtn.IsVisible = false;
            for (var i = 0; i < 3; i++) VideosList.Children.Add(VideoSkeleton());
            return;
        }
        var items = VideoItems(info);
        var open = info.GetProperty("aberto").GetBoolean();
        var code = info.TryGetProperty("codigo", out var c) ? c.GetString() ?? "" : "";
        var mine = info.TryGetProperty("meu", out var m) && m.ValueKind == JsonValueKind.Object ? m : (JsonElement?)null;
        var max = info.TryGetProperty("max", out var mx) ? mx.GetInt32() : 3;
        // o vídeo desta pessoa no ar: o botão de copiar o link dele (para mandar no Discord)
        _myVideoId = mine is { } myv && myv.GetProperty("status").GetString() == "aprovado" ? myv.GetProperty("id").GetInt64() : null;
        VideosShareBtn.IsVisible = _myVideoId is not null;
        if (items.Count == 0 && open)
        {
            // nenhum vídeo ainda: no lugar da grade vazia, um convite largo para ser o primeiro
            VideosList.Columns = 1;
            VideosList.Children.Add(VideoFirstBanner());
            VideosBtnText.Text = T("VÍDEOS");
            VideosSendBtn.IsVisible = false; // o botão do banner faz isso
            VideosDiscordBtn.IsVisible = false;
            VideosNote.Text = F("Ainda não tem vídeo do {0}. O seu pode ser o primeiro.", InfoOf(PortKey).Name);
            return;
        }
        foreach (var it in items) VideosList.Children.Add(VideoTile(it));
        // vaga livre: um cartão para mandar o seu (no lugar do vídeo que falta)
        if (items.Count < max && (open || code is "pendente" or "espera"))
            VideosList.Children.Add(VideoInviteTile(open, code));
        while (VideosList.Children.Count < 3) VideosList.Children.Add(new Panel()); // a grade fica com 3 colunas do mesmo tamanho
        VideosBtnText.Text = items.Count > 0 ? F("VÍDEOS ({0})", items.Count) : T("VÍDEOS");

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
            _ => F("Gente de verdade jogando o {0}, com o PC de cada um. Cada vídeo é conferido antes de aparecer aqui.", InfoOf(PortKey).Name),
        };
    }

    private static readonly Dictionary<long, Bitmap?> VideoThumbs = new();

    /// <summary>Um vídeo como nas lojas de jogos: a miniatura 16:9 com o play no meio, quem gravou e o PC.</summary>
    private Control VideoTile(VideoItem it)
    {
        var image = new Image { Stretch = Stretch.UniformToFill, Source = SceneArt.Source, Opacity = 0.55 };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
        if (it.Thumb) _ = LoadThumbAsync(it.Id, image);
        var play = new Border
        {
            Width = 54, Height = 54, CornerRadius = new CornerRadius(27), Background = new SolidColorBrush(Color.Parse("#CCFF2A6D")),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            BoxShadow = BoxShadows.Parse("0 6 24 0 #80000000"),
            Child = new Avalonia.Controls.Shapes.Path
            {
                Width = 18, Height = 20, Stretch = Stretch.Uniform, Fill = Brushes.White, Margin = new Thickness(4, 0, 0, 0),
                Data = Geometry.Parse("M0,0 L10,6 L0,12 Z"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var size = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#CC000000")), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 2),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8),
            Child = new TextBlock { Text = F("{0} MB", it.Mb.ToString("0", Tr.Culture)), FontSize = 10, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
        };
        var shade = new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#00000000"), 0.45), new GradientStop(Color.Parse("#B3000000"), 1) },
            },
        };
        var thumb = new Border { CornerRadius = new CornerRadius(12), ClipToBounds = true, Background = new SolidColorBrush(Color.Parse("#120E1A")) };
        thumb.Child = new Panel { Children = { image, shade, play, size } };
        thumb.SizeChanged += (_, e) => { if (Math.Abs(e.NewSize.Height - e.NewSize.Width * 9 / 16) > 1) thumb.Height = Math.Round(e.NewSize.Width * 9 / 16); };

        string Spec(string key) => it.Specs.FirstOrDefault(s => s.Key == key).Value ?? "";
        var gpu = System.Text.RegularExpressions.Regex.Replace(Spec("Placa"), @"^(NVIDIA GeForce|AMD Radeon|NVIDIA|AMD)\s+", "");
        var line = string.Join(" · ", new[] { gpu, Spec("RAM"), Spec("FPS médio") is { Length: > 0 } f ? F("{0} FPS", f) : "" }.Where(x => x.Length > 0));
        var info = new StackPanel { Spacing = 1, Margin = new Thickness(2, 8, 2, 0) };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        head.Children.Add(new TextBlock { Text = it.Nick, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 160 });
        head.Children.Add(new TextBlock { Text = Ago(it.Ts), FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#66FFFFFF")), VerticalAlignment = VerticalAlignment.Center });
        info.Children.Add(head);
        info.Children.Add(new TextBlock { Text = line, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")), TextTrimming = TextTrimming.CharacterEllipsis });
        // o link para o Discord (a página com a capa, o PC e o vídeo tocando lá): um botão pequeno, que não abre o vídeo
        var shareLabel = T("🔗 COPIAR LINK");
        var share = new Button
        {
            Content = shareLabel, FontSize = 9.5, FontWeight = FontWeight.Bold, Padding = new Thickness(7, 2), Margin = new Thickness(0, 4, 0, 0),
            Background = new SolidColorBrush(Color.Parse("#26FFFFFF")), Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")),
            BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        ToolTip.SetTip(share, T("Copia o link do vídeo para mandar no Discord: lá ele aparece com a capa e o PC, e toca ali mesmo."));
        share.Click += async (_, _) => await CopyVideoLinkAsync(it.Id, share, shareLabel);
        info.Children.Add(share);
        var tip = string.Join("\n", it.Specs.Select(s => $"{T(s.Key)}: {s.Value}"));
        var tile = new Border
        {
            Margin = new Thickness(0, 0, 12, 4), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand), Background = Brushes.Transparent,
            Child = new StackPanel { Children = { thumb, info } },
        };
        ToolTip.SetTip(tile, (tip.Length > 0 ? tip + "\n\n" : "") + (VideoPlayerHost.Available ? T("Clique para assistir") : T("Clique para assistir (abre no navegador)")));
        tile.PointerEntered += (_, _) => { play.Background = new SolidColorBrush(Color.Parse("#FF2A6D")); image.Opacity = it.Thumb && image.Source != SceneArt.Source ? 1 : 0.7; };
        tile.PointerExited += (_, _) => { play.Background = new SolidColorBrush(Color.Parse("#CCFF2A6D")); image.Opacity = it.Thumb && image.Source != SceneArt.Source ? 0.9 : 0.55; };
        tile.PointerReleased += (_, _) => PlayVideo(it, thumb, image.Source);
        return tile;
    }

    /// <summary>A miniatura que o servidor tirou do vídeo (guardada enquanto o launcher está aberto).</summary>
    private async Task LoadThumbAsync(long id, Image target)
    {
        if (VideoThumbs.TryGetValue(id, out var cached))
        {
            if (cached is not null) { target.Source = cached; target.Opacity = 0.9; }
            return;
        }
        try
        {
            var bytes = await GitHub.Http.GetByteArrayAsync($"{VideosBase}/miniatura/{id}", _cts.Token);
            using var ms = new MemoryStream(bytes);
            var bmp = new Bitmap(ms);
            VideoThumbs[id] = bmp;
            target.Source = bmp;
            target.Opacity = 0.9;
        }
        catch { VideoThumbs[id] = null; }
    }

    /// <summary>A vaga livre na galeria: um cartão tracejado para mandar o seu vídeo.</summary>
    private Control VideoInviteTile(bool open, string code)
    {
        var text = open ? T("Mande o seu vídeo jogando!") : code == "pendente" ? T("O seu vídeo está em aprovação") : T("Você já mandou o seu");
        var box = new Border
        {
            CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.5), BorderBrush = new SolidColorBrush(Color.Parse("#55FF7AA2")),
            Background = new SolidColorBrush(Color.Parse("#140E0620")), Margin = new Thickness(0, 0, 12, 4),
            Cursor = open ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) : null,
            Child = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 6,
                Children =
                {
                    new TextBlock { Text = open ? "+" : "⏳", FontSize = 30, FontWeight = FontWeight.Light, Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")), HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = open ? T("MP4 até 300 MB, com o seu PC junto") : "", FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")), HorizontalAlignment = HorizontalAlignment.Center, IsVisible = open },
                },
            },
        };
        box.SizeChanged += (_, e) => { if (Math.Abs(e.NewSize.Height - e.NewSize.Width * 9 / 16) > 1) box.Height = Math.Round(e.NewSize.Width * 9 / 16); };
        if (open) box.PointerReleased += (_, _) => { VideosSendPanel.IsVisible = true; ResetVideoSend(); };
        return new StackPanel { Children = { box } };
    }

    /// <summary>
    /// O port ainda não tem vídeo: um banner largo chamando para ser o primeiro, com a arte do jogo por trás, o título na
    /// paleta do jogo (o rosa, o laranja e o amarelo dos títulos), por que ajuda e o botão para mandar.
    /// </summary>
    private Control VideoFirstBanner()
    {
        var name = InfoOf(PortKey).Name;
        // a arte como fundo (um pincel não manda na altura: quem manda é o texto)
        var art = new Border
        {
            Background = SceneArt.Source is Bitmap bmp ? new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, Opacity = 0.35, AlignmentY = AlignmentY.Center } : null,
        };
        var shade = new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#F20B0912"), 0), new GradientStop(Color.Parse("#CC0B0912"), 0.55), new GradientStop(Color.Parse("#400B0912"), 1) },
            },
        };
        var title = new TextBlock
        {
            Text = F("SEJA O PRIMEIRO A MOSTRAR O {0} RODANDO", name.ToUpperInvariant()), FontSize = 22, FontWeight = FontWeight.Black,
            FontStyle = FontStyle.Italic, TextWrapping = TextWrapping.Wrap, LineHeight = 25,
            Foreground = new LinearGradientBrush // a paleta do jogo, como o título do banner
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#FF6FA6"), 0), new GradientStop(Color.Parse("#FFA45C"), 0.55), new GradientStop(Color.Parse("#FFD45C"), 1) },
            },
            Effect = new DropShadowEffect { BlurRadius = 8, OffsetX = 0, OffsetY = 2, Color = Colors.Black, Opacity = 0.8 },
        };
        var body = new TextBlock
        {
            Text = F("Ninguém mandou vídeo do {0} ainda. Um vídeo seu jogando, com o seu PC junto, mostra para quem tem uma máquina parecida o que esperar antes de baixar. É assim que a comunidade escolhe o port certo, e quem faz o port vê o que precisa melhorar.", name),
            FontSize = 12.5, LineHeight = 18, Foreground = new SolidColorBrush(Color.Parse("#D9FFFFFF")), TextWrapping = TextWrapping.Wrap, MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left,
        };
        var send = new Button
        {
            Content = new TextBlock { Text = T("ENVIAR O PRIMEIRO VÍDEO"), FontSize = 12, FontWeight = FontWeight.Black, LetterSpacing = 1.2, Foreground = Brushes.White },
            Padding = new Thickness(18, 9), CornerRadius = new CornerRadius(10), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#FF2A6D"), 0), new GradientStop(Color.Parse("#FF8A3D"), 1) },
            },
            BorderThickness = new Thickness(0),
        };
        send.Click += (_, _) => { VideosSendPanel.IsVisible = true; ResetVideoSend(); };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 6, 0, 0) };
        actions.Children.Add(send);
        actions.Children.Add(new TextBlock
        {
            Text = T("MP4 até 300 MB · o seu PC vai junto · conferido antes de aparecer"), FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
        });
        var text = new StackPanel { Spacing = 8, Margin = new Thickness(24, 20, 24, 20), VerticalAlignment = VerticalAlignment.Center, Children = { title, body, actions } };
        return new Border
        {
            CornerRadius = new CornerRadius(14), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 4), MinHeight = 190,
            BorderBrush = new SolidColorBrush(Color.Parse("#55FF7AA2")), BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.Parse("#120E1A")),
            Child = new Panel { Children = { art, shade, text } },
        };
    }

    /// <summary>Enquanto carrega: um cartão vazio no formato do vídeo.</summary>
    private static Control VideoSkeleton()
    {
        var b = new Border { CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.Parse("#14FFFFFF")), Margin = new Thickness(0, 0, 12, 4) };
        b.SizeChanged += (_, e) => { if (Math.Abs(e.NewSize.Height - e.NewSize.Width * 9 / 16) > 1) b.Height = Math.Round(e.NewSize.Width * 9 / 16); };
        return b;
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
            + (pix ? " " + T("Custa R$ 1 por Pix, para evitar spam. Você pode trocar o seu vídeo quando quiser.") : " " + T("Você pode trocar o seu vídeo quando quiser."));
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
        var req = ++_videoReq;
        VideosSendNote.Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF"));
        VideosSendNote.Text = T("Conferindo com o servidor...");
        try
        {
            // um Pix deste port já pago e ainda sem vídeo (o envio falhou ou o launcher fechou antes): usa ele
            if (_settings.VideoPix.TryGetValue(PortKey, out var saved) && await PixApprovedAsync(saved))
            {
                if (req != _videoReq) return;
                await UploadVideoAsync(saved);
                return;
            }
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
            if (!string.IsNullOrEmpty(id)) { _settings.VideoPix[PortKey] = id; _settings.Save(); }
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
                if (await PixApprovedAsync(id))
                {
                    if (req != _videoReq) return;
                    VideosPixPanel.IsVisible = false;
                    await UploadVideoAsync(id);
                    return;
                }
                if (_cts.IsCancellationRequested) return;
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
        var port = PortKey;
        _videoSending = true;
        VideosPickBtn.IsEnabled = false;
        VideosProgress.IsVisible = true;
        VideosProgress.Value = 0;
        VideosSendNote.Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF"));
        VideosSendNote.Text = T("Enviando o vídeo... pode continuar usando o launcher.");
        try
        {
            var specs = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(VideoSpecs())));
            var url = $"{VideosBase}/enviar?port={port}&uid={Uri.EscapeDataString(_settings.InstallId)}&pid={Uri.EscapeDataString(pid ?? "")}" +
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
                ForgetVideoPix(port, pid);
                VideosSendNote.Foreground = Green;
                VideosSendNote.Text = T("✓ Vídeo enviado! Ele aparece aqui assim que for aprovado. Valeu por ajudar o projeto!");
                VideosProgress.Value = 100;
                await LoadVideosAsync();
                return;
            }
            string? err = null, code = null;
            try
            {
                using var d = JsonDocument.Parse(body);
                err = d.RootElement.TryGetProperty("erro", out var e) ? e.GetString() : null;
                code = d.RootElement.TryGetProperty("codigo", out var c) ? c.GetString() : null;
            }
            catch { /* sem JSON */ }
            // o Pix já virou um envio (o que chegou mesmo com a resposta perdida): o próximo envio gera outro Pix
            if (err == "esse Pix já foi usado num envio" || code == "pendente") ForgetVideoPix(port, pid);
            VideosSendNote.Foreground = Red;
            VideosSendNote.Text = (err is not null ? T(err) : F("O servidor recusou o envio ({0}).", (int)resp.StatusCode))
                + (KeepsVideoPix(port, pid) ? " " + T("O seu Pix já está pago e fica guardado: escolha o vídeo de novo e ele vai sem cobrar outro.") : "");
        }
        catch (OperationCanceledException) { }
        catch
        {
            VideosSendNote.Foreground = Red;
            VideosSendNote.Text = KeepsVideoPix(port, pid)
                ? T("O envio caiu no meio. O seu Pix já está pago e fica guardado: escolha o vídeo de novo e ele vai sem cobrar outro.")
                : T("O envio caiu no meio. Tente de novo.");
        }
        finally
        {
            _videoSending = false;
            VideosPickBtn.IsEnabled = true;
        }
    }

    /// <summary>O Pix (de vídeo) com esse id já caiu? Falso também quando não deu para perguntar.</summary>
    private async Task<bool> PixApprovedAsync(string? id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        try
        {
            using var st = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{_cfg.OnlineUrl.TrimEnd('/')}/doar/status?id={Uri.EscapeDataString(id)}", _cts.Token);
            return st?.RootElement.TryGetProperty("status", out var s) == true && s.GetString() == "approved";
        }
        catch { return false; }
    }

    /// <summary>O Pix pago deste port continua guardado para o próximo envio?</summary>
    private bool KeepsVideoPix(string port, string? pid) => pid is not null && _settings.VideoPix.TryGetValue(port, out var s) && s == pid;

    /// <summary>O vídeo chegou (ou o Pix já foi usado): o Pix guardado deste port sai.</summary>
    private void ForgetVideoPix(string port, string? pid)
    {
        if (pid is null || !_settings.VideoPix.TryGetValue(port, out var s) || s != pid) return;
        _settings.VideoPix.Remove(port);
        _settings.Save();
    }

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

    /// <summary>Para as prévias: o player aberto (t = 1) ou no meio da animação, a partir do primeiro vídeo.</summary>
    internal void DemoVideoPlayer(double t)
    {
        if (VideosList.Children.OfType<Control>().FirstOrDefault() is not { } tile) return;
        var thumb = tile.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.CornerRadius.TopLeft == 12) ?? tile;
        _playing = new VideoItem(1, "Juvitando", 0, 212.4, [("Placa", "NVIDIA GeForce RTX 4070"), ("Processador", "AMD Ryzen 7 5700X3D"), ("RAM", "32 GB"), ("FPS médio", "31.4")], false);
        _playingFrom = thumb;
        VideoPlayerTitle.Text = F("{0} jogando o {1}", "Juvitando", PortName(PortKey));
        VideoPlayerSub.Text = "NVIDIA GeForce RTX 4070 · AMD Ryzen 7 5700X3D · 32 GB · 31.4 FPS";
        VideoPlayerPoster.Source = SceneArt.Source;
        VideoPlayerOverlay.IsVisible = true;
        PlayerFrame(RectOf(thumb) ?? PlayerTarget(), PlayerTarget(), 0, 1, true, t);
    }

    /// <summary>Para as prévias: a página com dois vídeos de exemplo e o envio aberto.</summary>
    internal void DemoVideos(bool sendOpen = false, bool empty = false)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (empty)
        {
            _videosInfo = JsonDocument.Parse("""{"videos":[],"aberto":true,"motivo":"","codigo":"","meu":null,"pix":true,"preco":1.0,"max_mb":300,"max":3,"troca_dias":0.0}""").RootElement.Clone();
            _videosPort = PortKey;
            ShowVideos();
            VideosSendPanel.IsVisible = false;
            Avalonia.Threading.Dispatcher.UIThread.Post(ScrollToVideos, Avalonia.Threading.DispatcherPriority.Background);
            return;
        }
        var json = """
        {"videos":[{"id":1,"nick":"Juvitando","ts":T1,"mb":212.4,"specs":{"Placa":"NVIDIA GeForce RTX 4070","Processador":"AMD Ryzen 7 5700X3D","RAM":"32 GB","Windows":"11","Port":"Victory NVIDIA v2026.11.30.02","FPS médio":31.4}},
                     {"id":2,"nick":"Kaique","ts":T2,"mb":148.0,"specs":{"Placa":"NVIDIA GeForce RTX 3060","Processador":"Intel Core i5-12400F","RAM":"16 GB","Windows":"10","Port":"Victory NVIDIA v2026.11.29.05","FPS médio":24.8}}],
         "aberto":true,"motivo":"","codigo":"","meu":null,"pix":true,"preco":1.0,"max_mb":300,"max":3,"troca_dias":0.0}
        """.Replace("T1", (now - 3600).ToString()).Replace("T2", (now - 90000).ToString());
        _videosInfo = JsonDocument.Parse(json).RootElement.Clone();
        _videosPort = PortKey;
        ShowVideos();
        if (!sendOpen) { VideosSendPanel.IsVisible = false; Avalonia.Threading.Dispatcher.UIThread.Post(ScrollToVideos, Avalonia.Threading.DispatcherPriority.Background); return; }
        VideosSendPanel.IsVisible = true;
        ResetVideoSend();
        Avalonia.Threading.Dispatcher.UIThread.Post(ScrollToVideos, Avalonia.Threading.DispatcherPriority.Background);
    }
}
