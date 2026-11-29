using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;

AppBuilder.Configure<LauncherDoRafa.App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

foreach (var state in new[] { "ready", "intro", "stars", "download", "folder", "nogame", "settings", "bindings", "preload", "update", "updatevictory", "language", "shadersstale", "notice", "saves", "shortcuts", "mods", "modsdl", "amd", "amdsettings", "amdpreload", "amdkeys", "amdversions", "sixmoon", "sixmoonsettings", "sixmoonpreload", "folders", "install", "readytip", "whatsnew", "versions", "easteregg", "coolfox", "coolfoxsettings", "coolfoxkeys" })
{
    var w = new LauncherDoRafa.MainWindow(autoStart: false);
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
