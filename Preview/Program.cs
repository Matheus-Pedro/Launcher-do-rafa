using Avalonia.Controls;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;

AppBuilder.Configure<LauncherDoRafa.App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();
LauncherDoRafa.MainWindow.PreviewMode = true;
LauncherDoRafa.Settings.PreviewMode = true;

var states = new[] { "erro", "librarypasta", "leila", "leilasettings", "ready", "intro", "stars", "download", "folder", "nogame", "settings", "bindings", "preload", "update", "updatevictory", "language", "shadersstale", "notice", "saves", "shortcuts", "mods", "modsdl", "amd", "amdsettings", "amdpreload", "amdkeys", "amdversions", "sixmoon", "sixmoonsettings", "sixmoonpreload", "donnie", "donnieamd", "donnieamdsettings", "jaxenv", "jaxenvsettings", "donnielibrary", "donniesettings", "donniepreload", "darner", "darnersettings", "darnerpreload", "darnerbindings", "donniebindings", "darnerfolders", "folders", "install", "readytip", "whatsnew", "versions", "pccheck", "antesdejogar", "aviso", "recomendado", "easteregg", "coolfox", "coolfoxsettings", "coolfoxkeys", "foxhound", "vamd", "modversion", "portsave", "streamline", "reports", "reportar", "meusreports", "mandy", "mandysettings", "mandyfolders", "starsnag", "library", "librarymin", "donate", "donatepaypal", "donatenudge", "foxhoundsettings", "vamdsettings", "vamdkeys", "mandykeys", "foxhoundkeys", "scarlett", "scarlettsettings", "scarlettkeys", "lastsession", "aftercrash", "rollback", "saveguard", "foxhoundprep", "scarlettpreload", "mandypreload", "vamdpreload", "terminal", "precompilando", "terminalexpandido", "starsamigo", "mural", "muralmenu", "muralmenumin", "videos", "videosenviar", "videosvazio", "videoplayer", "videoplayermeio", "revictory", "revictorysettings", "oldwolf", "oldwolfsettings", "oldwolfpccheck", "belobug", "belobugsettings", "larp", "larpsettings", "larpamd", "sandbar", "sandbarsettings", "sandbarpccheck", "minivi", "minivisettings", "minivipccheck", "turing", "turingsettings", "turingpccheck", "whipamdv2", "whipamdv2settings", "whipnvv2", "whipnvv2settings", "whipamd", "whipamdsettings", "whipamdkeys", "whipnv", "whipnvsettings", "xmem", "xmemsettings", "persa" };

if (args.Length > 0 && args[0] == "--check-whiplash") { WhiplashChecks.Run(); return; }

var only = Environment.GetEnvironmentVariable("LAUNCHERDORAFA_STATES")?.Split(',', StringSplitOptions.RemoveEmptyEntries);

// --check [largura altura]: verificador de layout (textos que vazam ou ficam por cima de botões), sem gerar imagens
if (args.Length > 0 && args[0] == "--check")
{
    var size = args.Length >= 3 ? new Size(double.Parse(args[1]), double.Parse(args[2])) : (Size?)null;
    var found = 0;
    foreach (var state in states.Where(s => s is not "intro" and not "easteregg" && (only is null || only.Contains(s))))
    {
        var w = new LauncherDoRafa.MainWindow(autoStart: false);
        if (size is { } sz) { w.Width = sz.Width; w.Height = sz.Height; }
        w.Show();
        w.DemoState(state);
        for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        foreach (var p in LayoutCheck.Run(w, state))
        {
            found++;
            Console.WriteLine($"[{state}] {p.Kind}: \"{(p.Text.Length > 60 ? p.Text[..60] + "…" : p.Text)}\"  — {p.Where}");
        }
        w.Close();
    }
    Console.WriteLine(found == 0 ? "layout ok" : $"{found} problema(s)");
    return;
}

// --padseq pasta A,Left,Up...: aperta os botões do controle um por um e salva a tela depois de cada um
if (args.Length > 2 && args[0] == "--padseq")
{
    var w = new LauncherDoRafa.MainWindow(autoStart: false);
    w.Show(); w.DemoState("ready");
    var i = 0;
    foreach (var name in args[2].Split(','))
    {
        var b = Enum.Parse<LauncherDoRafa.PadButton>(name);
        var got = w.DemoPad(b);
        for (var k = 0; k < 4; k++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        w.CaptureRenderedFrame()!.Save(Path.Combine(args[1], $"p{i:D2}-{name}.png"));
        Console.WriteLine($"{i:D2} {name} -> {got}");
        i++;
    }
    return;
}

// --streamline pasta-do-jogo-de-teste: baixa o Streamline da NVIDIA como o launcher faz (para conferir)
if (args.Length > 1 && args[0] == "--streamline")
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    // fora do dispatcher do Avalonia (bloquear a thread dele aqui travaria os "await")
    Task.Run(() => LauncherDoRafa.Streamline.InstallAsync(args[1], null, CancellationToken.None)).GetAwaiter().GetResult();
    Console.WriteLine($"ok em {sw.Elapsed.TotalSeconds:0}s · instalado: {LauncherDoRafa.Streamline.Installed(args[1])}");
    return;
}

// --film pasta [fps]: a abertura inteira (abertura + entrada da cena e dos botões), um PNG por quadro
if (args.Length > 1 && args[0] == "--film")
{
    var fps = args.Length > 2 ? int.Parse(args[2]) : 30;
    var w = new LauncherDoRafa.MainWindow(autoStart: false);
    w.Show();
    var n = (int)(5.0 * fps);
    for (var i = 0; i <= n; i++)
    {
        w.DemoOpening(i / (double)fps);
        for (var k = 0; k < 3; k++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        w.CaptureRenderedFrame()!.Save(Path.Combine(args[1], $"f{i:D4}.png"));
    }
    return;
}

// --modengine pasta: os cartões do seletor de mod menu (o flyout do MOD MENU) e o botão dele na tela
if (args.Length > 1 && args[0] == "--modengine")
{
    var mw = new LauncherDoRafa.MainWindow(autoStart: false);
    mw.Show();
    mw.DemoState("ready");
    var w = new Avalonia.Controls.Window
    {
        Width = 400, Height = 420, Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1B1230")),
        Content = new Avalonia.Controls.Border { Padding = new Thickness(16), Child = mw.ModEngineCards(() => { }) },
    };
    w.Show();
    for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    w.CaptureRenderedFrame()!.Save(Path.Combine(args[1], "modengine-cards.png"));
    w.Close();
    for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    mw.CaptureRenderedFrame()!.Save(Path.Combine(args[1], "modengine-tela.png"));
    mw.Close();
    return;
}

// --dots: clicar no ⋯ de um card não pode abrir o port (tem que continuar na biblioteca)
if (args.Length > 0 && args[0] == "--dots")
{
    var w = new LauncherDoRafa.MainWindow(autoStart: false) { Width = 980, Height = 580 };
    w.Show();
    w.DemoState("library");
    for (var k = 0; k < 3; k++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    var grid = w.FindControl<Avalonia.Controls.StackPanel>("LibraryRow")!;
    var lib = w.FindControl<Avalonia.Controls.Grid>("LibraryView")!;
    var dots = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(grid).OfType<Avalonia.Controls.Button>().First(b => b.Classes.Contains("win"));
    dots.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
    for (var k = 0; k < 3; k++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    Console.WriteLine("depois do ⋯, ainda na biblioteca: " + lib.IsVisible);
    var card = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(grid).OfType<Avalonia.Controls.Button>().First(b => b.Classes.Contains("libcard"));
    card.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
    for (var k = 0; k < 3; k++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    Console.WriteLine("depois do card, na biblioteca: " + lib.IsVisible + " (tem que ser False)");
    return;
}

// --sidebar <pasta>: quadros da transição da barra lateral (recolher e abrir de novo)
if (args.Length > 1 && args[0] == "--sidebar")
{
    LauncherDoRafa.MainWindow.SidebarAnimSeconds = 3; // câmera lenta: a janela sem tela é lenta para desenhar
    var w = new LauncherDoRafa.MainWindow(autoStart: false) { Width = 980, Height = 580 };
    w.Show();
    w.DemoState("library");
    void Pump() { for (var k = 0; k < 3; k++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } }
    Pump();
    var i = 0;
    foreach (var _ in new[] { 1, 2 })
    {
        w.DemoToggleSidebar();
        var start = DateTime.Now;
        var widths = new List<string>();
        var shot = false;
        while ((DateTime.Now - start).TotalSeconds < 3.6)
        {
            Pump();
            var sb = w.FindControl<Avalonia.Controls.Border>("Sidebar")!;
            widths.Add(sb.Bounds.Width.ToString("0"));
            // um quadro no meio da transição
            if (!shot && sb.Bounds.Width is > 90 and < 170) { w.CaptureRenderedFrame()!.Save(Path.Combine(args[1], $"meio{i++}.png")); shot = true; }
            Thread.Sleep(15);
        }
        Console.WriteLine(string.Join(" ", widths));
    }
    Console.WriteLine($"{i} quadros");
    return;
}

// --pad: a navegação pelo controle (sem controle de verdade: aperta os botões pelo DemoPad) e as imagens dela
if (args.Length > 1 && args[0] == "--pad")
{

    void Shot(LauncherDoRafa.MainWindow w, string name)
    {
        for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        w.CaptureRenderedFrame()!.Save(Path.Combine(args[1], $"pad-{name}.png"));
    }
    var w1 = new LauncherDoRafa.MainWindow(autoStart: false);
    w1.Show(); w1.DemoState("ready");
    Console.WriteLine("começo (A): " + w1.DemoPad(LauncherDoRafa.PadButton.A));
    Console.WriteLine("cima: " + w1.DemoPad(LauncherDoRafa.PadButton.Up));
    Console.WriteLine("cima: " + w1.DemoPad(LauncherDoRafa.PadButton.Up));
    Console.WriteLine("cima: " + w1.DemoPad(LauncherDoRafa.PadButton.Up));
    Shot(w1, "main");
    Console.WriteLine("cima: " + w1.DemoPad(LauncherDoRafa.PadButton.Up));
    Console.WriteLine("cima: " + w1.DemoPad(LauncherDoRafa.PadButton.Up));
    Console.WriteLine("cima: " + w1.DemoPad(LauncherDoRafa.PadButton.Up));
    Console.WriteLine("direita: " + w1.DemoPad(LauncherDoRafa.PadButton.Right));
    Console.WriteLine("RB (port): " + w1.DemoPad(LauncherDoRafa.PadButton.RB));
    Console.WriteLine("Y (configurar): " + w1.DemoPad(LauncherDoRafa.PadButton.Y) + " · aberta: " + w1.FindControl<Avalonia.Controls.Border>("SettingsOverlay")!.IsVisible);
    Console.WriteLine("baixo: " + w1.DemoPad(LauncherDoRafa.PadButton.Down));
    Console.WriteLine("baixo: " + w1.DemoPad(LauncherDoRafa.PadButton.Down));
    Console.WriteLine("baixo: " + w1.DemoPad(LauncherDoRafa.PadButton.Down));
    Shot(w1, "settings");
    Console.WriteLine("B (voltar): " + w1.DemoPad(LauncherDoRafa.PadButton.B) + " · aberta: " + w1.FindControl<Avalonia.Controls.Border>("SettingsOverlay")!.IsVisible);
    Console.WriteLine("X (versões): " + w1.DemoPad(LauncherDoRafa.PadButton.X));
    w1.Close();
    return;
}

// [pasta] [largura altura]: as imagens num tamanho de janela (padrão 980x580)
var shotSize = args.Length >= 3 ? new Size(double.Parse(args[1]), double.Parse(args[2])) : (Size?)null;
// LAUNCHERDORAFA_STATES=ready,settings: só esses
foreach (var state in states.Where(s => only is null || only.Contains(s)))
{
    var w = new LauncherDoRafa.MainWindow(autoStart: false);
    if (shotSize is { } ss) { w.Width = ss.Width; w.Height = ss.Height; }
    w.Show();
    w.DemoState(state);
    for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    var frame = w.CaptureRenderedFrame();
    frame!.Save(Path.Combine(args[0], $"preview-{state}.png"));
    w.Close();
}
// o "LRafa" que aparece por cima do jogo, num fundo escuro no lugar do jogo
{
    var w = new Avalonia.Controls.Window
    {
        Width = 520, Height = 200,
        Background = new Avalonia.Media.LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new(Avalonia.Media.Color.Parse("#3B1E4F"), 0), new(Avalonia.Media.Color.Parse("#C2456E"), 1) }
        },
        Content = new Avalonia.Controls.Border { Padding = new Thickness(32), Child = LauncherDoRafa.GameSplash.BuildContent("Victory NVIDIA  ·  v2026.11.28.01") }
    };
    w.Show();
    for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    w.CaptureRenderedFrame()!.Save(Path.Combine(args[0], "preview-splash.png"));
    w.Close();
}
Console.WriteLine("ok");
