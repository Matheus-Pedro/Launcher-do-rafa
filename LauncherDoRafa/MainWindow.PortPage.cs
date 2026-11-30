using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System.Net.Http.Json;

namespace LauncherDoRafa;

/// <summary>
/// Os cartões dos ports (com capa) e a página do port escolhido (no lugar do cartão de novidades): nome, autor,
/// saúde pelos dados de quem joga pelo launcher, etiquetas, números da placa da pessoa e as abas NOVIDADES / SOBRE.
/// A capa de cada port fica em Assets/covers/&lt;port&gt;.jpg (ou .png); sem ela, um recorte do banner na cor do port.
/// </summary>
public partial class MainWindow
{
    /// <summary>O que a página mostra de cada port (o que não muda; a saúde e os números vêm do servidor).</summary>
    private sealed record PortInfo(string Key, string Name, string Owner, string Repo, string? License, string[] Tags, string About, string Color);

    private PortInfo InfoOf(string port) => port switch
    {
        "amd" => new("amd", "RAZDA4A XEN", _cfg.AmdOwner, _cfg.AmdRepo, "GPL-3.0", ["AMD RX 6000+", "FSR", "Frame Gen"],
            T("Para placas AMD Radeon RX 6000, 7000 e 9000 (RDNA2 ou mais nova), com FSR, geração de quadros e as opções do launcher do XEN."), "#E76624"),
        "sixmoon" => new("sixmoon", "sixmoon", _cfg.SixmoonOwner, _cfg.SixmoonRepo, "GPL-3.0-or-later", ["NVIDIA RTX", T("Menu F1")],
            T("Outro port para placas NVIDIA RTX, com menu F1 próprio e a pré-tradução dos shaders no launcher."), "#00A888"),
        "coolfox" => new("coolfox", "cool_fox", _cfg.CoolFoxOwner, _cfg.CoolFoxRepo, "GPL-3.0-or-later", ["NVIDIA", "AMD", T("Perfis")],
            T("Da família do Victory, para NVIDIA e AMD, com perfis prontos para placas de 4 GB, 8 GB e AMD."), "#D28E05"),
        "foxhound" => new("foxhound", "foxhound", _cfg.FoxhoundOwner, _cfg.FoxhoundRepo, null, ["NVIDIA RTX", "DLSS", "Frame Gen", T("EM TESTE")],
            T("Port novo para placas NVIDIA RTX, com DLSS e geração de quadros. As opções ficam na janela dele (CONFIGURAR)."), "#C05AD6"),
        "vamd" => new("vamd", "VIctory AMD", _cfg.VamdOwner, _cfg.VamdRepo, "GPL-3.0", ["AMD RX 6000+", "FSR 4", T("EM TESTE")],
            T("Uma versão do RAZDA4A XEN com FSR 4 também nas RX 6000/7000, ajuste automático para a placa e mouse e teclado no carro."), "#D8434F"),
        _ => new("nvidia", "Victory NVIDIA", _cfg.Owner, _cfg.Repo, "GPL-3.0", ["NVIDIA RTX", "GTX 16", "DLSS", "Frame Gen"],
            T("O port mais usado: feito para placas NVIDIA RTX e GTX 16, com DLSS, geração de quadros e o menu F1 completo."), "#338CED"),
    };

    private sealed record PortCard(Button Button, Image Cover, Ellipse Dot);
    private readonly Dictionary<string, PortCard> _cards = [];

    /// <summary>A saúde de cada port (todas as placas, 14 dias): partidas e a parte que caiu ou não abriu.</summary>
    private readonly Dictionary<string, (double Rate, int Sessions, string? Best)> _portHealth = [];
    /// <summary>Da placa da pessoa no port escolhido (o /compat): PCs que jogaram e o FPS médio.</summary>
    private (string Port, int Pcs, double? Fps)? _myCompat;

    private static Bitmap? _banner;
    private static readonly Dictionary<string, Bitmap?> Covers = [];

    /// <summary>A capa do port (Assets/covers), ou null para usar o banner.</summary>
    private static Bitmap? CoverOf(string port)
    {
        if (Covers.TryGetValue(port, out var b)) return b;
        Bitmap? found = null;
        foreach (var ext in new[] { "jpg", "png", "webp" })
        {
            var uri = new Uri($"avares://LauncherDoRafa/Assets/covers/{port}.{ext}");
            try { if (Avalonia.Platform.AssetLoader.Exists(uri)) { found = new Bitmap(Avalonia.Platform.AssetLoader.Open(uri)); break; } }
            catch { /* capa com problema: usa o banner */ }
        }
        return Covers[port] = found;
    }

    private static Bitmap? Banner()
    {
        if (_banner is not null) return _banner;
        try { _banner = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://LauncherDoRafa/Assets/banner.jpg"))); } catch { }
        return _banner;
    }

    /// <summary>Monta os 6 cartões (os botões continuam os mesmos: clique, controle e "selected" não mudam).</summary>
    private void BuildPortCards()
    {
        var buttons = new (Button B, string Port, string Label)[]
        {
            (VendorNvidiaBtn, "nvidia", "NVIDIA"), (VendorSixmoonBtn, "sixmoon", "SIXMOON"), (VendorFoxhoundBtn, "foxhound", "FOXHOUND"),
            (VendorAmdBtn, "amd", "AMD (XEN)"), (VendorVamdBtn, "vamd", "VICTORY AMD"), (VendorCoolFoxBtn, "coolfox", "COOL FOX"),
        };
        var i = 0;
        foreach (var (b, port, label) in buttons)
        {
            var info = InfoOf(port);
            var own = CoverOf(port);
            var grid = new Grid();
            var cover = new Image
            {
                Source = own ?? Banner(), Stretch = Stretch.UniformToFill, Opacity = 0.5,
                // sem capa própria: um pedaço diferente do banner para cada cartão (não ficam todos iguais)
                HorizontalAlignment = own is null ? (i % 3 == 0 ? HorizontalAlignment.Left : i % 3 == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right) : HorizontalAlignment.Center,
            };
            RenderOptions.SetBitmapInterpolationMode(cover, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
            grid.Children.Add(cover);
            if (own is null) // a cor do port por cima do banner
                grid.Children.Add(new Rectangle { Fill = new SolidColorBrush(Color.Parse(info.Color)), Opacity = 0.42, IsHitTestVisible = false });
            grid.Children.Add(new Rectangle
            {
                IsHitTestVisible = false,
                Fill = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Color.Parse("#00000000"), 0), new GradientStop(Color.Parse("#CC07020F"), 1) },
                },
            });
            grid.Children.Add(new TextBlock
            {
                Text = label, FontSize = 11, FontWeight = FontWeight.ExtraBold, Foreground = Brushes.White, LetterSpacing = 0.5,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 8, 5),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Effect = new DropShadowEffect { BlurRadius = 6, OffsetX = 0, OffsetY = 1, Color = Colors.Black, Opacity = 0.9 },
            });
            var dot = new Ellipse
            {
                Width = 7, Height = 7, Fill = new SolidColorBrush(Color.Parse("#66FFFFFF")), HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 7, 0), IsVisible = false,
            };
            grid.Children.Add(dot);
            b.Content = grid;
            _cards[port] = new PortCard(b, cover, dot);
            i++;
        }
        PortTabNews.Click += (_, _) => ShowPortTab(news: true);
        PortTabAbout.Click += (_, _) => ShowPortTab(news: false);
        PortRepoBtn.Click += (_, _) => { var p = InfoOf(PortKey); OpenUrl($"https://github.com/{p.Owner}/{p.Repo}"); };
        PortIssuesBtn.Click += (_, _) => { var p = InfoOf(PortKey); OpenUrl($"https://github.com/{p.Owner}/{p.Repo}/issues"); };
        ShowPortTab(news: true);
    }

    private void ShowPortTab(bool news)
    {
        PortNewsView.IsVisible = news;
        PortAboutView.IsVisible = !news;
        PortTabNews.Classes.Set("selected", news);
        PortTabAbout.Classes.Set("selected", !news);
    }

    private static (string Color, string Label) HealthLook(double rate, int sessions) =>
        sessions < 20 ? ("#99FFFFFF", T("Poucos dados ainda"))
        : rate < 0.10 ? ("#3DDC97", F("Estável · {0}% sem cair", Math.Round(100 * (1 - rate))))
        : rate < 0.25 ? ("#FFC857", F("Com problemas · cai em {0}%", Math.Round(100 * rate)))
        : ("#FF5A6A", F("Instável · cai em {0}%", Math.Round(100 * rate)));

    /// <summary>Atualiza os cartões (a capa do escolhido acende, as bolinhas de saúde) e a página do port.</summary>
    private void ShowPortPage()
    {
        if (_cards.Count == 0) return;
        foreach (var (port, card) in _cards)
        {
            card.Cover.Opacity = port == PortKey ? 1 : 0.5;
            if (_portHealth.TryGetValue(port, out var h) && h.Sessions >= 20)
            {
                card.Dot.Fill = new SolidColorBrush(Color.Parse(HealthLook(h.Rate, h.Sessions).Color));
                card.Dot.IsVisible = true;
                ToolTip.SetTip(card.Button, InfoOf(port).Name + " · " + HealthLook(h.Rate, h.Sessions).Label);
            }
        }
        var info = InfoOf(PortKey);
        PortPageName.Text = info.Name;
        PortPageBy.Text = F("por {0}", info.Owner) + (info.License is { } l ? "  ·  " + l : "");
        PortPageTags.Children.Clear();
        foreach (var tag in info.Tags)
            PortPageTags.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse(tag == T("EM TESTE") ? "#33FFC857" : "#1AFFFFFF")),
                BorderBrush = new SolidColorBrush(Color.Parse(tag == T("EM TESTE") ? "#88FFC857" : "#33FFFFFF")), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 1), Margin = new Thickness(0, 0, 5, 3),
                Child = new TextBlock { Text = tag, FontSize = 9.5, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse(tag == T("EM TESTE") ? "#FFD166" : "#D9FFFFFF")) },
            });
        PortAboutText.Text = info.About;
        // saúde: a etiqueta no canto
        if (_portHealth.TryGetValue(PortKey, out var health))
        {
            var (color, label) = HealthLook(health.Rate, health.Sessions);
            PortPageHealth.Text = label;
            PortPageHealthDot.Fill = new SolidColorBrush(Color.Parse(color));
            PortPageHealthBox.IsVisible = true;
            ToolTip.SetTip(PortPageHealthBox, F("Nos últimos 14 dias, de quem joga pelo launcher: {0} partidas, {1}% caíram ou não abriram (fechar o jogo cedo não conta).",
                health.Sessions.ToString("N0", Tr.Culture), Math.Round(100 * health.Rate)));
        }
        else PortPageHealthBox.IsVisible = false;
        // números da placa da pessoa
        var parts = new List<string>();
        if (_myCompat is { } c && c.Port == PortKey && c.Pcs > 0)
        {
            parts.Add(F("{0} PCs com a sua placa jogaram", c.Pcs));
            if (c.Fps is { } fps) parts.Add(F("~{0} FPS", Math.Round(fps)));
        }
        if (_portHealth.TryGetValue(PortKey, out var hb) && hb.Best is { Length: > 0 } best) parts.Add(F("mais estável: {0}", best));
        PortPageStats.Text = string.Join("  ·  ", parts);
        PortPageStats.IsVisible = parts.Count > 0;
    }

    /// <summary>A saúde dos 6 ports (o /recomenda de cada um: todas as placas, 14 dias). Sem servidor: os cartões ficam sem bolinha.</summary>
    private async Task LoadPortHealthAsync()
    {
        if (!Online.Enabled(_cfg)) return;
        var gpu = Uri.EscapeDataString(GpuName());
        foreach (var port in ModMenu.Ports)
        {
            try
            {
                using var doc = await GitHub.Http.GetFromJsonAsync<System.Text.Json.JsonDocument>(
                    $"{_cfg.OnlineUrl.TrimEnd('/')}/recomenda?gpu={gpu}&port={port}", _cts.Token);
                if (doc is null) continue;
                int sessions = 0, failed = 0;
                foreach (var v in doc.RootElement.GetProperty("versions").EnumerateArray())
                {
                    sessions += v.GetProperty("sessions").GetInt32();
                    failed += v.TryGetProperty("failed", out var f) && f.ValueKind == System.Text.Json.JsonValueKind.Number ? f.GetInt32() : 0;
                }
                var best = doc.RootElement.TryGetProperty("best_version", out var b) ? b.GetString() : null;
                _portHealth[port] = (sessions > 0 ? (double)failed / sessions : 0, sessions, best);
                ShowPortPage();
            }
            catch (OperationCanceledException) { return; }
            catch { /* sem dados desse port: segue */ }
        }
    }
}
