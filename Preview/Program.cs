using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;

AppBuilder.Configure<LauncherDoRafa.App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

foreach (var state in new[] { "ready", "intro", "stars", "download", "folder", "nogame", "settings", "bindings", "preload", "update", "updatevictory", "language", "shadersstale", "notice", "saves", "shortcuts", "mods", "modsdl", "amd", "amdsettings", "amdpreload", "amdkeys" })
{
    var w = new LauncherDoRafa.MainWindow(autoStart: false);
    w.Show();
    w.DemoState(state);
    for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    var frame = w.CaptureRenderedFrame();
    frame!.Save(Path.Combine(args[0], $"preview-{state}.png"));
    w.Close();
}
Console.WriteLine("ok");
