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
        Donnie.Key => new(Donnie.Key, "Donnie", _cfg.DonnieOwner, _cfg.DonnieRepo, "GPL-3.0", ["NVIDIA RTX", T("Menu F1"), "BETA"],
            T("O port do próprio Launcher do Rafa (em beta): nasceu do sixmoon 1.1.7, para placas NVIDIA RTX, com menu F1 próprio e a pré-tradução dos shaders no launcher."), "#FF2F93"), // o rosa da marca do Donnie
        Donnie.AmdKey => new(Donnie.AmdKey, "Donnie AMD", _cfg.DonnieOwner, _cfg.DonnieRepo, "GPL-3.0", ["AMD RX 6000+", "FSR 4", "BETA"],
            T("O Donnie para placas AMD Radeon RX 6000 ou mais nova (em beta): a base é o jaxe AMD, o port que mais funciona nas AMD pelos dados do launcher, com a marca do Donnie, FSR 4 e ajuste automático pela placa."), "#FF2F93"),
        Darner.Key => new(Darner.Key, "Darner", _cfg.DarnerOwner, _cfg.DarnerRepo, "GPL-3.0", ["NVIDIA RTX", "DLSS", "Frame Gen", T("Menu F1"), T("NOVO")],
            T("O VIctory NVIDIA com o nome novo (do mesmo autor), com o trabalho mais recente: para placas NVIDIA RTX, com DLSS, geração de quadros, ray tracing e o menu F1 completo. Fica numa pasta só dele: não mexe nos saves nem no cache do Victory NVIDIA."), "#5CEBFF"), // o ciano da marca do Darner (theme::CYAN no menu dele)
        "coolfox" => new("coolfox", "cool_fox", _cfg.CoolFoxOwner, _cfg.CoolFoxRepo, "GPL-3.0-or-later", ["NVIDIA", "AMD", T("Perfis")],
            T("Da família do Victory, para NVIDIA e AMD, com perfis prontos para placas de 4 GB, 8 GB e AMD."), "#D28E05"),
        "foxhound" => new("foxhound", "foxhound", _cfg.FoxhoundOwner, _cfg.FoxhoundRepo, null, ["NVIDIA RTX", "DLSS", "Frame Gen", T("EM TESTE")],
            T("Port novo para placas NVIDIA RTX, com DLSS e geração de quadros."), "#C05AD6"),
        "mandy" => new("mandy", "mandy", _cfg.MandyOwner, _cfg.MandyRepo, "GPL-3.0", ["NVIDIA", "AMD", "Frame Gen", T("EM TESTE")],
            T("A continuação do Leonida, da família do Victory, para NVIDIA e AMD, com menu F1, trainer no F4 e Frame Generation. Compilado pelo launcher a partir do código deles."), "#E236AA"),
        "scarlett" => new("scarlett", "ScarlettPort", _cfg.ScarlettOwner, _cfg.ScarlettRepo, "GPL", ["NVIDIA", "AMD", "DLSS", "Frame Gen"],
            T("Runtime próprio com a engine baseada no Victory NVIDIA, para NVIDIA e AMD, com DLSS, geração de quadros e importação de save do PS5."), "#FF2D95"),
        "xmem" => new("xmem", "VIctory xmem", "lobomfz", "VIctory-xmem", "GPL-3.0", ["Linux", "AMD", "FSR 4", T("EM TESTE")],
            T("O VIctory no Linux com placa AMD: um driver Mesa modificado põe a memória do jogo direto na placa, como o console. Roda pelo Wine ou pelo Proton. O launcher baixa e prepara tudo pelo setup.sh dele."), "#2EC4B6"),
        "revictory" => new("revictory", "ReVIctory", _cfg.ReVictoryOwner, _cfg.ReVictoryRepo, "GPL-3.0", ["AMD RX 9000", "FSR 4", "Frame Gen"],
            T("Fork do VIctory feito para placas AMD RX 9000 (RDNA 4), mirando 30 fps firmes, com FSR 4, geração de quadros e ray tracing. Pede 32 GB de RAM ou mais. Compilado pelo launcher a partir do código dele."), "#9B5CFF"),
        OldWolf.Key => new(OldWolf.Key, "Old Wolf", _cfg.OldWolfOwner, _cfg.OldWolfRepo, "GPL-3.0", ["RX 580", "Sem mesh shaders", T("EM TESTE")],
            T("Fork do VIctory feito para placas antigas sem mesh shaders, como a AMD RX 580 8 GB: 10 a 18 fps, com cortes de qualidade e sombras ajustáveis. Pede 32 GB de RAM. Compilado pelo launcher a partir do código dele."), "#C0C8D8"),
        SandBar.Key => new(SandBar.Key, "SandBar", _cfg.SandBarOwner, _cfg.SandBarRepo, "GPL-3.0-or-later", ["NVIDIA RTX 30+", "Resizable BAR", "DLSS", T("EM TESTE")],
            T("Fork do VIctory NVIDIA que põe a memória do jogo direto na placa pela Resizable BAR, em vez de copiar a cada quadro: para RTX 30 ou mais nova, com Windows 11 24H2 e a Resizable BAR ligada (sem isso roda igual, um pouco mais lento). DLSS, geração de quadros e o menu F1. Pede 32 GB de RAM. Compilado pelo launcher a partir do código dele."), "#E2B866"),
        Leila.Key => new(Leila.Key, "Leila", _cfg.LeilaOwner, _cfg.LeilaRepo, "GPL-3.0", ["NVIDIA", "AMD", "DLSS", "Frame Gen", T("NOVO")],
            T("O VIctory NVIDIA com os 32 patches do Leila (de tshado): mais leve no processador, sem cenas pretas nem manchas na água, mod menu F4 dele, saves em JSON, mouse e teclado e DLSS. Compilado pelo launcher a partir do código dele."), "#E8A33D"),
        Whiplash.AmdKey => new(Whiplash.AmdKey, "Whiplash AMD", _cfg.LauncherOwner, _cfg.LauncherRepo, "GPL-3.0", ["AMD RX 7000+", "Ray tracing", "FSR 4K", T("EM TESTE")],
            T("Fork do VIctory do time Whiplash para placas AMD Radeon (RDNA 3 e mais novas), com o ray tracing do Series X e o FSR 4K. Pede muita RAM (64 GB recomendados). Compilado pelo launcher a partir do código deles."), "#F0532D"),
        Whiplash.NvidiaKey => new(Whiplash.NvidiaKey, "Whiplash NVIDIA", _cfg.LauncherOwner, _cfg.LauncherRepo, "GPL-3.0", ["NVIDIA RTX", "DLSS", "Frame Gen", T("EM TESTE")],
            T("Fork do VIctory do time Whiplash para placas NVIDIA RTX, com DLSS, geração de quadros até 6x (RTX 50) e o menu F1. 32 GB de RAM com memória virtual ligada. Compilado pelo launcher a partir do código deles."), "#5BC236"),
        JaxeNvidia.Key => new(JaxeNvidia.Key, "jaxe NVIDIA", _cfg.VamdOwner, _cfg.VamdRepo, "GPL-3.0", ["NVIDIA RTX", "DLSS", "Frame Gen", T("EM TESTE")],
            T("O jaxe com DLSS e geração de quadros para placas NVIDIA RTX (versão nova, em teste). Sai na mesma release do VIctory AMD (o trabalho NVIDIA é do toto) e fica numa pasta só dele, com os saves separados."), "#76B900"), // o verde do jaxe.ps1 NVIDIA
        "vamd" => new("vamd", "VIctory AMD", _cfg.VamdOwner, _cfg.VamdRepo, "GPL-3.0", ["AMD RX 6000+", "FSR 4"],
            T("Uma versão do RAZDA4A XEN com FSR 4 também nas RX 6000/7000, ajuste automático para a placa e mouse e teclado no carro. Desde 01/12/2026 se chama jaxe."), "#D8434F"),
        _ => new("nvidia", "Victory NVIDIA", _cfg.Owner, _cfg.Repo, "GPL-3.0", ["NVIDIA RTX", "GTX 16", "DLSS", "Frame Gen"],
            T("O port mais usado: feito para placas NVIDIA RTX e GTX 16, com DLSS, geração de quadros e o menu F1 completo."), "#338CED"),
    };

    /// <summary>Todos os ports do launcher (o mod menu não vale para o mandy, que tem o trainer dele no F4).</summary>
    /// <summary>Os ports de Windows (no Linux não abrem: são programas de Windows).</summary>
    private static readonly string[] WindowsPorts = ["nvidia", "amd", "sixmoon", Donnie.Key, Donnie.AmdKey, Darner.Key, "coolfox", "foxhound", "vamd", "mandy", JaxeNvidia.Key, "scarlett", "revictory", OldWolf.Key, SandBar.Key, Leila.Key, Whiplash.AmdKey, Whiplash.NvidiaKey];

    /// <summary>Os ports deste sistema: no Linux, só o VIctory xmem; no Windows, todos os outros.</summary>
    internal static string[] AllPorts => Xmem.Available && !PreviewMode ? ["xmem"] : WindowsPorts;

    private static Bitmap? _mandyLogo;
    /// <summary>A logo do mandy (do README deles): no banner e na miniatura da barra lateral.</summary>
    private static Bitmap? MandyLogo()
    {
        if (_mandyLogo is not null) return _mandyLogo;
        try { _mandyLogo = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://LauncherDoRafa/Assets/mandy-logo.png"))); } catch { }
        return _mandyLogo;
    }

    private static readonly Dictionary<string, Bitmap?> Brand = [];
    /// <summary>Uma imagem de Assets (a marca do Donnie: banner, ícone, logo), carregada uma vez.</summary>
    private static Bitmap? Asset(string file)
    {
        if (Brand.TryGetValue(file, out var b)) return b;
        try { b = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://LauncherDoRafa/Assets/" + file))); } catch { b = null; }
        return Brand[file] = b;
    }
    /// <summary>A arte do Donnie (a marca dele): o banner da página, o ícone da lista e a logo da biblioteca.</summary>
    private static Bitmap? DonnieBanner() => Asset("donnie-banner.jpg");
    private static Bitmap? DonnieIcon() => Asset("donnie-icon.png");
    private static Bitmap? DonnieLogo() => Asset("donnie-logo.png");
    /// <summary>A capa da biblioteca: a arte de capa do Donnie (já traz o nome).</summary>
    private static Bitmap? DonnieCover() => Asset("donnie-capa.jpg");

    private sealed record PortCard(Button Button, Image Cover, Ellipse Dot);
    private readonly Dictionary<string, PortCard> _cards = [];

    /// <summary>A saúde de cada port (todas as placas, 14 dias): partidas e a parte que caiu ou não abriu.</summary>
    private readonly Dictionary<string, (double Rate, int Sessions, string? Best)> _portHealth = [];
    /// <summary>Quantos PCs jogaram cada port nos últimos 14 dias (de quem joga pelo launcher).</summary>
    private readonly Dictionary<string, int> _portPlayers = [];
    /// <summary>Da placa da pessoa no port escolhido (o /compat): PCs que jogaram e o FPS médio.</summary>
    private (string Port, int Pcs, double? Fps)? _myCompat;

    private static Bitmap? _banner;
    private static readonly Dictionary<string, Bitmap?> Covers = [];

    /// <summary>A capa do jogo (Assets/cover.jpg): a mesma para todos os ports, com o nome do port por cima.</summary>
    private static Bitmap? Cover()
    {
        if (_banner is not null) return _banner;
        try { _banner = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://LauncherDoRafa/Assets/cover.jpg"))); } catch { }
        return _banner;
    }

    /// <summary>A lista dos ports na barra lateral (os botões continuam os mesmos: clique, controle e "selected").</summary>
    private void BuildPortCards()
    {
        var buttons = new (Button B, string Port)[]
        {
            (VendorNvidiaBtn, "nvidia"), (VendorSixmoonBtn, "sixmoon"), (VendorDonnieBtn, Donnie.Key), (VendorDarnerBtn, Darner.Key), (VendorFoxhoundBtn, "foxhound"),
            (VendorAmdBtn, "amd"), (VendorVamdBtn, "vamd"), (VendorCoolFoxBtn, "coolfox"), (VendorMandyBtn, "mandy"), (VendorJaxeNvBtn, JaxeNvidia.Key), (VendorScarlettBtn, "scarlett"), (VendorReVictoryBtn, "revictory"), (VendorOldWolfBtn, OldWolf.Key), (VendorSandBarBtn, SandBar.Key), (VendorLeilaBtn, Leila.Key), (VendorWhipAmdBtn, Whiplash.AmdKey), (VendorWhipNvBtn, Whiplash.NvidiaKey), (VendorXmemBtn, "xmem"),
        };
        foreach (var (b, port) in buttons)
        {
            b.IsVisible = AllPorts.Contains(port); // no Linux só o xmem; no Windows, todos menos ele
            var info = InfoOf(port);
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            var thumb = new Border
            {
                Width = 26, Height = 30, CornerRadius = new CornerRadius(6), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.Parse("#33FFFFFF")), BorderThickness = new Thickness(1),
            };
            var cover = new Image { Source = Cover(), Stretch = Stretch.UniformToFill, Opacity = 0.75 };
            RenderOptions.SetBitmapInterpolationMode(cover, BitmapInterpolationMode.HighQuality);
            if (port == "mandy" && MandyLogo() is { } logo)
            {
                // a capa com a logo do mandy por cima
                var logoImg = new Image { Source = logo, Stretch = Stretch.Uniform, Margin = new Thickness(2) };
                RenderOptions.SetBitmapInterpolationMode(logoImg, BitmapInterpolationMode.HighQuality);
                thumb.Child = new Grid { Children = { cover, new Border { Background = new SolidColorBrush(Color.Parse("#8C0B0912")) }, logoImg } };
            }
            else if (port == Donnie.Key && DonnieIcon() is { } icon)
            {
                // o Donnie com o ícone dele (a marca), no lugar da capa do jogo
                cover.Source = icon;
                cover.Opacity = 1;
                thumb.Child = cover;
            }
            else thumb.Child = cover;
            grid.Children.Add(thumb);
            var name = new TextBlock
            {
                Text = info.Name, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#D9FFFFFF")),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 6, 0), TextTrimming = TextTrimming.CharacterEllipsis,
                Classes = { "navlabel" }, // some com a barra recolhida
            };
            if (port == Donnie.Key)
            {
                // o Donnie em beta: a marca ao lado do nome, no laranja do título do jogo
                name.Text = null;
                name.Inlines = [new Avalonia.Controls.Documents.Run(info.Name),
                    new Avalonia.Controls.Documents.Run("  BETA") { FontSize = 9, FontWeight = FontWeight.Black, Foreground = new SolidColorBrush(Color.Parse("#24D6C5")) }]; // verde-água da marca
            }
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);
            var dot = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.Parse("#40FFFFFF")), VerticalAlignment = VerticalAlignment.Center, Classes = { "navlabel" } };
            ToolTip.SetTip(b, info.Name);
            Grid.SetColumn(dot, 2);
            grid.Children.Add(dot);
            b.Content = grid;
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            // botão direito: as mesmas opções do "⋯" da biblioteca (atualizar sozinho, versão, pasta, desinstalar)
            var menuPort = port;
            b.ContextRequested += (_, e) =>
            {
                e.Handled = true;
                var target = menuPort == Donnie.Key && IsDonnieAmd ? Donnie.AmdKey : menuPort; // o Donnie AMD divide o botão
                var fly = new Avalonia.Controls.Flyout { Placement = Avalonia.Controls.PlacementMode.RightEdgeAlignedTop };
                fly.Content = CardMenu(target, fly);
                fly.ShowAt(b);
            };
            _cards[port] = new PortCard(b, cover, dot);
        }
    }

    /// <summary>
    /// A saúde de um port, igual em todo lugar (a bolinha da lista de ports, a da capa na biblioteca, a linha embaixo da
    /// capa e a da página do port). Verde até 15% de quedas: com os ports gravando o motivo das quedas no log, o launcher
    /// passou a ver quedas que antes não via, e com o limite de 10% quase todos ficavam amarelos ("Com problemas") ao
    /// lado de "Pronto para jogar · 90% sem cair" na biblioteca (Discord, 03/12). Vermelho a partir de 25%, o mesmo
    /// "Instável agora" da biblioteca.
    /// </summary>
    private static (string Color, string Label) HealthLook(double rate, int sessions) =>
        sessions < 20 ? ("#99FFFFFF", T("Poucos dados ainda"))
        : rate < 0.15 ? ("#3DDC97", F("Estável · {0}% sem cair", Math.Round(100 * (1 - rate))))
        : rate < 0.25 ? ("#FFC857", F("Com problemas · cai em {0}%", Math.Round(100 * rate)))
        : ("#FF5A6A", F("Instável · cai em {0}%", Math.Round(100 * rate)));

    /// <summary>Atualiza a lista dos ports (o escolhido acende, as bolinhas de saúde) e o banner do port.</summary>
    private void ShowPortPage()
    {
        if (_cards.Count == 0) return;
        ApplySidebarVendor(); // o port aberto agora fica sempre à vista
        foreach (var (port, card) in _cards)
        {
            card.Cover.Opacity = port == PortKey ? 1 : 0.6;
            if (_portHealth.TryGetValue(port, out var h) && h.Sessions >= 20)
            {
                card.Dot.Fill = new SolidColorBrush(Color.Parse(HealthLook(h.Rate, h.Sessions).Color));
                ToolTip.SetTip(card.Button, InfoOf(port).Name + " · " + HealthLook(h.Rate, h.Sessions).Label);
            }
        }
        var info = InfoOf(PortKey);
        var backup = OnlyBackup(PortKey);
        var newName = NewNameOf(PortKey);
        PortPageBy.Text = info.Name + (newName is null ? "" : " " + F("(agora {0})", newName)) + "  ·  " + F("por {0}", info.Owner)
                          + (Installed?.Tag is { Length: > 0 } tag ? "  ·  " + tag : "") + (backup ? "  ·  " + T("pelo backup do launcher") : "");
        PortPageTags.Children.Clear();
        // os avisos da origem vêm antes, na paleta do jogo (rosa e laranja do título), para quem passa o olho na capa
        var notices = new List<(string Text, string? Tip)>();
        if (backup) notices.Add((T("SÓ BACKUP"), OnlyBackupTip(PortKey)));
        if (newName is not null) notices.Add((F("AGORA: {0}", newName.ToUpperInvariant()), F("O port mudou de nome para {0}. O launcher já usa o nome novo e continua abrindo as versões antigas.", newName)));
        foreach (var (text, tip) in notices)
        {
            var chip = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#B307020F")), BorderBrush = new SolidColorBrush(Color.Parse("#FF6FA6")), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2), Margin = new Thickness(0, 0, 6, 2),
                Child = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeight.Black, Foreground = new SolidColorBrush(Color.Parse("#FFA45C")) },
            };
            if (tip is not null) ToolTip.SetTip(chip, tip);
            PortPageTags.Children.Add(chip);
        }
        foreach (var t in info.Tags)
        {
            var test = t == T("EM TESTE") || t == "BETA";
            PortPageTags.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse(test ? "#40FFC857" : "#2EFFFFFF")),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2), Margin = new Thickness(0, 0, 6, 2),
                Child = new TextBlock { Text = t, FontSize = 10, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse(test ? "#FFD166" : "White")) },
            });
        }
        // o Donnie tem a caixa PLACA DE VÍDEO ao lado do MOD MENU, e a estabilidade não cabe mais ao lado dos botões:
        // vai para a linha das etiquetas, com a mesma cor e o mesmo texto (no Donnie AMD sem partidas ainda, "NOVO")
        if (IsDonnieAny)
        {
            PortPageHealthBox.IsVisible = false;
            var known = _portHealth.TryGetValue(PortKey, out var dh) && dh.Sessions > 0;
            var (dcolor, dlabel) = known ? HealthLook(dh.Rate, dh.Sessions) : ("#24D6C5", T("NOVO · juntando dados"));
            var pill = new Border
            {
                Background = new SolidColorBrush(Color.Parse(dcolor)) { Opacity = 0.18 }, CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 2), Margin = new Thickness(4, 0, 6, 2),
                Child = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6,
                    Children =
                    {
                        new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.Parse(dcolor)), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
                        new TextBlock { Text = dlabel, FontSize = 10, FontWeight = FontWeight.Bold, Foreground = Brushes.White, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
                    },
                },
            };
            ToolTip.SetTip(pill, known
                ? F("Nos últimos 14 dias, de quem joga pelo launcher: {0} partidas, {1}% caíram ou não abriram (fechar o jogo cedo não conta).",
                    dh.Sessions.ToString("N0", Tr.Culture), Math.Round(100 * dh.Rate))
                : T("Ainda não há partidas suficientes deste pacote no painel do launcher: a estabilidade aparece aqui assim que chegarem."));
            PortPageTags.Children.Add(pill);
        }
        else if (_portHealth.TryGetValue(PortKey, out var health))
        {
            var (color, label) = HealthLook(health.Rate, health.Sessions);
            PortPageHealth.Text = label;
            PortPageHealthDot.Fill = new SolidColorBrush(Color.Parse(color));
            PortPageHealthBox.Background = new SolidColorBrush(Color.Parse(color)) { Opacity = 0.16 };
            PortPageHealthBox.IsVisible = true;
            ToolTip.SetTip(PortPageHealthBox, F("Nos últimos 14 dias, de quem joga pelo launcher: {0} partidas, {1}% caíram ou não abriram (fechar o jogo cedo não conta).",
                health.Sessions.ToString("N0", Tr.Culture), Math.Round(100 * health.Rate)));
        }
        else PortPageHealthBox.IsVisible = false;
        PortPageStats.Text = _portHealth.TryGetValue(PortKey, out var hb) && hb.Best is { Length: > 0 } best ? F("Mais estável: {0}", best) : "";
        PortPageStats.IsVisible = PortPageStats.Text.Length > 0;
        PortVideosChanged();
        if (LibraryShown) RefreshContinue(); // a saúde chegou com a biblioteca aberta (a grade se refaz quando chegar tudo)
    }

    /// <summary>A ordem de sempre (quando ainda não tem dados).</summary>
    private static readonly string[] DefaultPortOrder = [Donnie.Key, Donnie.AmdKey, "nvidia", Darner.Key, "sixmoon", "foxhound", "amd", "vamd", "coolfox", "mandy", JaxeNvidia.Key, "scarlett", "revictory", OldWolf.Key, SandBar.Key, Leila.Key, Whiplash.AmdKey, Whiplash.NvidiaKey, "xmem"];

    /// <summary>
    /// Os ports do mais estável para o menos (a parte das partidas que caiu ou não abriu, 14 dias, de quem joga pelo
    /// launcher). Os com poucos dados (menos de 20 partidas) vão para o fim, na ordem de sempre. O Donnie, o port do
    /// próprio launcher, fica sempre em primeiro.
    /// </summary>
    private string[] RankedPorts() =>
        DefaultPortOrder.Where(AllPorts.Contains)
            .Select((p, i) => (p, i, h: _portHealth.TryGetValue(p, out var h) && h.Sessions >= 20 ? h.Rate : double.MaxValue))
            .OrderBy(x => x.p is not (Donnie.Key or Donnie.AmdKey)) // o Donnie (NVIDIA e AMD) fixo no topo
            .ThenBy(x => OnlyBackup(x.p)) // os que perderam o repositório oficial (só pelo backup) depois dos que continuam
            .ThenBy(x => x.h).ThenBy(x => x.i).Select(x => x.p).ToArray();

    /// <summary>Quantos ports o ranking põe em PRINCIPAIS (fora o Donnie e os fixados): a escolha da pessoa, 3 a 10.</summary>
    private int MainPortCount => Math.Clamp(_settings.SidebarMainCount, MinMainPorts, MaxMainPorts);
    private const int MinMainPorts = 3, MaxMainPorts = 10;

    /// <summary>Os principais sem dados do painel ainda (os mais jogados de 04/12).</summary>
    private static readonly string[] DefaultMainPorts = ["nvidia", "sixmoon", "vamd", Darner.Key, "foxhound"];

    /// <summary>Os ports de PRINCIPAIS (o Donnie sempre; os outros de <see cref="MainPorts"/>).</summary>
    private HashSet<string> _mainPorts = [Donnie.Key, Donnie.AmdKey, .. DefaultMainPorts];

    /// <summary>O launcher conferiu que a placa principal não tem mesh shaders (RX 580, GTX 10...).</summary>
    private bool NoMeshShaders => !PreviewMode && _settings.MeshShaderChecks.TryGetValue(GpuInfo.Current, out var hasMesh) && !hasMesh;

    private static bool IsDonnieKey(string p) => p is Donnie.Key or Donnie.AmdKey;

    private int PlayersOf(string p) => _portPlayers.TryGetValue(p, out var n) ? n : 0;
    private int SessionsOf(string p) => _portHealth.TryGetValue(p, out var h) ? h.Sessions : 0;

    /// <summary>
    /// Quem entra em PRINCIPAIS: os ports do mais jogado para o menos (PCs que jogaram nos últimos 14 dias; no empate,
    /// partidas). Sem dados do painel ainda: a ordem de sempre.
    /// </summary>
    private List<string> PopularPorts()
    {
        var order = DefaultPortOrder.ToList();
        return AllPorts.Where(p => !IsDonnieKey(p))
            .OrderByDescending(PlayersOf).ThenByDescending(SessionsOf).ThenBy(p => order.IndexOf(p)).ToList();
    }

    /// <summary>
    /// A ordem dentro de PRINCIPAIS: a média da posição em jogadores e da posição em estabilidade (a parte das
    /// partidas que caiu ou não abriu; com menos de 20 partidas, depois dos outros). No empate, o mais jogado.
    /// </summary>
    private List<string> MainOrder(IEnumerable<string> ports)
    {
        var list = ports.ToList();
        var byPlayers = PopularPorts().Where(list.Contains).ToList();
        var byStability = list.OrderBy(p => _portHealth.TryGetValue(p, out var h) && h.Sessions >= 20 ? h.Rate : double.MaxValue)
            .ThenBy(p => byPlayers.IndexOf(p)).ToList();
        return list.OrderBy(p => byPlayers.IndexOf(p) + byStability.IndexOf(p)).ThenBy(p => byPlayers.IndexOf(p)).ToList();
    }

    /// <summary>
    /// PRINCIPAIS: o Donnie (sempre, no lugar de sempre), os ports que a pessoa fixou (botão direito) e os
    /// <see cref="MainPortCount"/> primeiros do ranking (<see cref="PopularPorts"/>: os mais jogados; dentro de PRINCIPAIS, a ordem
    /// junta jogadores e estabilidade, <see cref="MainOrder"/>) que não estão instáveis (25% de quedas ou mais, com 50 partidas ou mais) e que a pessoa não mandou
    /// para MAIS PORTS. Sem dados, os de sempre. O resto vai para MAIS PORTS (FAMÍLIA VICTORY), recolhido.
    /// </summary>
    private HashSet<string> MainPorts()
    {
        var pinned = _settings.SidebarPinned.Where(p => AllPorts.Contains(p) && !IsDonnieKey(p)).ToList();
        var unpinned = _settings.SidebarUnpinned.ToHashSet();
        bool Unstable(string p) => _portHealth.TryGetValue(p, out var h) && h.Sessions >= 50 && h.Rate >= 0.25;
        var hasData = _portPlayers.Count > 0 || _portHealth.Values.Any(h => h.Sessions >= 50);
        var candidates = hasData
            ? PopularPorts().Where(p => !Unstable(p) && (PlayersOf(p) > 0 || SessionsOf(p) > 0))
            : DefaultMainPorts.Where(AllPorts.Contains);
        var picked = candidates.Where(p => !pinned.Contains(p) && !unpinned.Contains(p)).Take(MainPortCount).ToList();
        foreach (var p in DefaultMainPorts) // pouco dado no painel: completa com os de sempre
            if (picked.Count < MainPortCount && AllPorts.Contains(p) && !picked.Contains(p) && !pinned.Contains(p) && !unpinned.Contains(p)) picked.Add(p);
        // numa placa sem mesh shaders, o Old Wolf (o port feito para ela) fica entre os principais
        if (NoMeshShaders && AllPorts.Contains(OldWolf.Key) && !unpinned.Contains(OldWolf.Key) && !picked.Contains(OldWolf.Key)) picked.Insert(0, OldWolf.Key);
        return [Donnie.Key, Donnie.AmdKey, .. pinned, .. picked];
    }

    /// <summary>Fixa o port em PRINCIPAIS, manda para MAIS PORTS ou volta ao automático (null).</summary>
    private void SetSidebarPlace(string port, bool? main)
    {
        _settings.SidebarPinned.Remove(port);
        _settings.SidebarUnpinned.Remove(port);
        if (main == true) _settings.SidebarPinned.Add(port);
        else if (main == false) _settings.SidebarUnpinned.Add(port);
        _settings.Save();
        RefreshSidebarPlaces();
    }

    /// <summary>Muda quantos ports o ranking põe em PRINCIPAIS.</summary>
    private void SetMainPortCount(int count)
    {
        _settings.SidebarMainCount = Math.Clamp(count, MinMainPorts, MaxMainPorts);
        _settings.Save();
        RefreshSidebarPlaces();
    }

    /// <summary>Volta PRINCIPAIS ao automático: sem fixados, sem mandados para MAIS PORTS e com 5 do ranking.</summary>
    private void ResetSidebarPlaces()
    {
        _settings.SidebarPinned.Clear();
        _settings.SidebarUnpinned.Clear();
        _settings.SidebarMainCount = 5;
        _settings.Save();
        RefreshSidebarPlaces();
    }

    private void RefreshSidebarPlaces()
    {
        SortSidebarPorts();
        if (LibraryShown) BuildLibrary();
    }

    /// <summary>
    /// As opções de PRINCIPAIS do botão direito (e do "⋯" da biblioteca): fixar, mandar para MAIS PORTS, quantos
    /// entram pelo ranking e voltar ao automático. O Donnie não tem: ele fica sempre no topo.
    /// </summary>
    private void AddSidebarPlaceItems(StackPanel box, string port, Flyout fly)
    {
        if (IsDonnieKey(port)) return;
        var pinned = _settings.SidebarPinned.Contains(port);
        var unpinned = _settings.SidebarUnpinned.Contains(port);
        var isMain = _mainPorts.Contains(port);
        box.Children.Add(new TextBlock
        {
            Text = pinned ? T("📌 Fixado em PRINCIPAIS") : unpinned ? T("Você mandou para MAIS PORTS")
                : isMain ? T("Em PRINCIPAIS pelo ranking (jogadores e estabilidade)") : T("Em MAIS PORTS pelo ranking (jogadores e estabilidade)"),
            FontSize = 10, Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")), Margin = new Thickness(10, 2, 10, 2), TextWrapping = TextWrapping.Wrap,
        });
        if (!pinned)
            box.Children.Add(MenuItem(T("📌 Fixar em PRINCIPAIS"), () => { fly.Hide(); SetSidebarPlace(port, true); }));
        if (!unpinned && (isMain || pinned))
            box.Children.Add(MenuItem(T("Mandar para MAIS PORTS"), () => { fly.Hide(); SetSidebarPlace(port, false); }));
        if (pinned || unpinned)
            box.Children.Add(MenuItem(T("Deixar o ranking decidir"), () => { fly.Hide(); SetSidebarPlace(port, null); }));
        var n = MainPortCount;
        if (n < MaxMainPorts)
            box.Children.Add(MenuItem(F("Mais ports em PRINCIPAIS ({0} → {1})", n, n + 1), () => { fly.Hide(); SetMainPortCount(n + 1); }));
        if (n > MinMainPorts)
            box.Children.Add(MenuItem(F("Menos ports em PRINCIPAIS ({0} → {1})", n, n - 1), () => { fly.Hide(); SetMainPortCount(n - 1); }));
        if (_settings.SidebarPinned.Count > 0 || _settings.SidebarUnpinned.Count > 0 || n != 5)
            box.Children.Add(MenuItem(T("Voltar PRINCIPAIS ao automático"), () => { fly.Hide(); ResetSidebarPlaces(); }));
        box.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#1FFFFFFF")), Margin = new Thickness(6, 4) });
    }

    private Border? _mainHeader;
    private Border? _moreHeader;
    private TextBlock? _moreHeaderText;

    /// <summary>Os títulos PRINCIPAIS e MAIS PORTS (FAMÍLIA VICTORY) da lista (feitos uma vez).</summary>
    private void MakeSidebarHeaders()
    {
        if (_mainHeader is not null) return;
        TextBlock Label(string text) => new()
        {
            Text = text, FontSize = 9, FontWeight = FontWeight.Black, LetterSpacing = 1.6, Foreground = new SolidColorBrush(Color.Parse("#806F6780")),
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
        };
        _mainHeader = new Border { Classes = { "navlabel" }, Margin = new Thickness(8, 8, 4, 2), Child = Label(T("PRINCIPAIS")) };
        _moreHeaderText = Label("");
        _moreHeaderText.Foreground = new SolidColorBrush(Color.Parse("#B3FF7AA2"));
        var family = Label(T("família VIctory"));
        family.FontSize = 9;
        family.FontWeight = FontWeight.SemiBold;
        family.LetterSpacing = 0.4;
        family.Margin = new Thickness(11, 0, 0, 0);
        var more = new Button
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 2), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = new StackPanel { Children = { _moreHeaderText, family } },
        };
        ToolTip.SetTip(more, T("Os outros ports, quase todos forks do VIctory. Clique para mostrar ou esconder."));
        more.Click += (_, _) => ToggleMorePorts();
        _moreHeader = new Border { Classes = { "navlabel" }, Margin = new Thickness(8, 10, 4, 2), Child = more };
    }

    /// <summary>Abre ou fecha MAIS PORTS (na lista e na biblioteca) e guarda a escolha.</summary>
    private void ToggleMorePorts()
    {
        _settings.SidebarMoreOpen = !_settings.SidebarMoreOpen;
        _settings.Save();
        ApplySidebarVendor();
        if (LibraryShown) BuildLibrary();
    }

    /// <summary>
    /// A barra lateral: o Donnie, PRINCIPAIS e MAIS PORTS (FAMÍLIA VICTORY), cada parte do mais estável para o menos
    /// (os mesmos botões, só mudam de lugar).
    /// </summary>
    private void SortSidebarPorts()
    {
        if (_cards.Count == 0 || _cards.Values.First().Button.Parent is not StackPanel list) return;
        MakeSidebarHeaders();
        _mainPorts = MainPorts();
        var ranked = RankedPorts().Where(_cards.ContainsKey).ToList();
        var wanted = new List<Control>();
        wanted.AddRange(ranked.Where(p => p is Donnie.Key or Donnie.AmdKey).Select(p => _cards[p].Button));
        wanted.Add(_mainHeader!);
        // PRINCIPAIS na ordem do ranking (jogadores e estabilidade), os fixados junto, cada um no lugar dele
        wanted.AddRange(MainOrder(_mainPorts.Where(p => !IsDonnieKey(p) && _cards.ContainsKey(p))).Select(p => _cards[p].Button));
        wanted.Add(_moreHeader!);
        wanted.AddRange(ranked.Where(p => !_mainPorts.Contains(p)).Select(p => _cards[p].Button));
        // os botões fora da ordem (o xmem no Windows, escondido) ficam no fim, como estavam
        wanted.AddRange(list.Children.OfType<Button>().Where(b => !wanted.Contains(b)));
        ApplySidebarVendor();
        if (list.Children.SequenceEqual(wanted)) return;
        list.Children.Clear();
        list.Children.AddRange(wanted);
    }

    /// <summary>
    /// O filtro da lista da esquerda (report #30, 04/12: "minha placa é NVIDIA e não quero ver os ports da AMD"). Só
    /// esconde os botões: o port aberto agora fica sempre à vista, e a biblioteca continua com todos. O Donnie (NVIDIA e
    /// AMD), o port principal do launcher, fica sempre no topo, seja qual for o filtro (pedido do Rafa, 04/12).
    /// </summary>
    private void ApplySidebarVendor()
    {
        var want = _settings.SidebarVendor;
        bool ByCard(string port) => want is not ("nvidia" or "amd") || port is Donnie.Key or Donnie.AmdKey || port == PortKey || VendorOf(port) is "both" || VendorOf(port) == want;
        var open = _settings.SidebarMoreOpen;
        var more = 0;
        foreach (var (port, card) in _cards)
        {
            // só os ports deste sistema (no Windows, o xmem, que é de Linux, voltou a aparecer com o filtro novo da 3.0.98)
            var shown = AllPorts.Contains(port) && ByCard(port);
            var inMore = !_mainPorts.Contains(port);
            if (shown && inMore) more++;
            // em MAIS PORTS recolhido, só o port aberto agora continua à vista
            card.Button.IsVisible = shown && (!inMore || open || port == PortKey);
        }
        if (_moreHeaderText is not null && _moreHeader is not null)
        {
            _moreHeaderText.Text = (open ? "▾ " : "▸ ") + T("MAIS PORTS") + $" · {more}";
            _moreHeader.IsVisible = more > 0;
        }
        SidebarVendorText.Text = want switch { "nvidia" => "NVIDIA ▾", "amd" => "AMD ▾", _ => T("TODOS ▾") };
        ToolTip.SetTip(SidebarVendorBtn, want switch
        {
            "nvidia" => T("Mostrando só os ports para NVIDIA. Clique para trocar."),
            "amd" => T("Mostrando só os ports para AMD. Clique para trocar."),
            _ => T("Mostrando todos os ports. Clique para ver só os da sua placa."),
        });
    }

    /// <summary>Todos → a marca da placa do PC (ou NVIDIA) → a outra → todos.</summary>
    private void CycleSidebarVendor()
    {
        var first = SuggestedGpu() == "amd" ? "amd" : "nvidia";
        var second = first == "amd" ? "nvidia" : "amd";
        _settings.SidebarVendor = _settings.SidebarVendor == "" ? first : _settings.SidebarVendor == first ? second : "";
        _settings.Save();
        ApplySidebarVendor();
    }

    // ------------------------------------------------------------------ a origem de cada port

    /// <summary>O que aconteceu com o repositório oficial de cada port (pela página do GitHub, sem a cota da API).</summary>
    private readonly Dictionary<string, (GitHub.RepoState State, string? NewName)> _origins = [];

    /// <summary>O repositório oficial do port saiu do ar (apagado, privado ou bloqueado): ele só vem do backup do launcher.</summary>
    private bool OnlyBackup(string port) => _origins.TryGetValue(port, out var o) && o.State is GitHub.RepoState.Gone or GitHub.RepoState.Blocked;

    /// <summary>O nome novo de um port que mudou de nome (o VIctory AMD virou jaxe), para a etiqueta. null = o mesmo.</summary>
    private string? NewNameOf(string port) =>
        port == "vamd" ? "jaxe"
        : _origins.TryGetValue(port, out var o) && o is { State: GitHub.RepoState.Renamed, NewName: { } n } ? n[(n.IndexOf('/') + 1)..] : null;

    /// <summary>A explicação do "SÓ BACKUP" (dica da etiqueta e do cartão).</summary>
    private string OnlyBackupTip(string port) =>
        (_origins.TryGetValue(port, out var o) && o.State == GitHub.RepoState.Blocked
            ? F("O repositório oficial do {0} foi bloqueado no GitHub.", InfoOf(port).Name)
            : F("O repositório oficial do {0} saiu do GitHub (apagado ou fechado).", InfoOf(port).Name))
        + " " + T("O launcher instala e atualiza pelas versões guardadas no backup dele (em VERSÕES dá para escolher qualquer uma). Versão nova só se o autor voltar a publicar.");

    /// <summary>Confere a origem de cada port (uma vez por abertura) e reorganiza a lista: os que só têm backup vão para o fim.</summary>
    private async Task LoadPortOriginsAsync()
    {
        var changed = false;
        foreach (var port in AllPorts)
        {
            var info = InfoOf(port);
            try
            {
                var state = await GitHub.RepoStateAsync(info.Owner, info.Repo, _cts.Token);
                if (state.State == GitHub.RepoState.Unknown) continue; // sem resposta: não marca nada
                if (_origins.TryGetValue(port, out var had) && had == state) continue;
                _origins[port] = state;
                changed = true;
            }
            catch (OperationCanceledException) { return; }
            catch { /* segue */ }
        }
        if (!changed) return;
        ShowPortPage();
        SortSidebarPorts();
        BuildLibraryFilters(); // o filtro "Só backup" aparece mesmo com a biblioteca fechada
        if (LibraryShown) BuildLibrary();
    }

    /// <summary>A saúde dos 6 ports (o /recomenda de cada um: todas as placas, 14 dias). Sem servidor: os cartões ficam sem bolinha.</summary>
    private async Task LoadPortHealthAsync()
    {
        if (!Online.Enabled(_cfg)) return;
        var gpu = Uri.EscapeDataString(GpuName());
        foreach (var port in AllPorts)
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
                // jogadores: o total do servidor ("pcs"); servidor antigo: o da versão com mais PCs (o mínimo certo)
                _portPlayers[port] = doc.RootElement.TryGetProperty("pcs", out var pcsTotal) && pcsTotal.ValueKind == System.Text.Json.JsonValueKind.Number
                    ? pcsTotal.GetInt32()
                    : doc.RootElement.GetProperty("versions").EnumerateArray()
                        .Select(v => v.TryGetProperty("pcs", out var vp) && vp.ValueKind == System.Text.Json.JsonValueKind.Number ? vp.GetInt32() : 0)
                        .DefaultIfEmpty(0).Max();
                ShowPortPage();
            }
            catch (OperationCanceledException) { return; }
            catch { /* sem dados desse port: segue */ }
        }
        // com todos os dados: a lista do mais estável (uma vez só, para não pular enquanto chegam)
        SortSidebarPorts();
        if (LibraryShown) BuildLibrary();
    }
}
