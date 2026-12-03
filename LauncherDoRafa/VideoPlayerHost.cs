using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Microsoft.Web.WebView2.Core;

namespace LauncherDoRafa;

/// <summary>
/// O player dos vídeos da comunidade dentro do launcher: o WebView2 (o Edge que já vem no Windows 10 e 11) numa janela
/// filha, tocando o MP4 do servidor num &lt;video&gt; com os controles normais (pular, volume, tela cheia). O servidor
/// responde com Range: começa logo e pula para qualquer ponto sem baixar o vídeo todo.
/// Sem o WebView2 (Linux, ou um Windows sem ele): <see cref="Available"/> é false e o launcher abre no navegador.
/// Esc dentro do vídeo chega aqui por mensagem (<see cref="CloseRequested"/>): com o foco no player, o teclado é dele.
/// </summary>
public sealed class VideoPlayerHost : NativeControlHost
{
    private IntPtr _hwnd;
    private CoreWebView2Controller? _controller;
    private string? _url;
    private bool _closed;

    public event Action? CloseRequested;
    /// <summary>O player já está desenhando (a capa por trás pode sair: com ela à vista, sobrava uma faixa dela).</summary>
    public event Action? Ready;

    private static bool? _available;
    /// <summary>Tem o WebView2 neste PC? (conferido uma vez)</summary>
    public static bool Available
    {
        get
        {
            if (_available is { } a) return a;
            if (!OperatingSystem.IsWindows()) return (_available = false).Value;
            try { _available = !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()); }
            catch { _available = false; }
            return _available.Value;
        }
    }

    private static Task<CoreWebView2Environment>? _env;
    private static Task<CoreWebView2Environment> Env() => _env ??= CoreWebView2Environment.CreateAsync(null,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LauncherDoRafa", "WebView2"),
        // o vídeo começa sozinho, com som (a pessoa clicou para assistir)
        new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));

    /// <summary>Toca este vídeo (o endereço do MP4).</summary>
    public void Play(string url)
    {
        _url = url;
        if (_controller is not null) Navigate();
    }

    private void Navigate()
    {
        if (_controller is null || _url is null) return;
        var src = System.Net.WebUtility.HtmlEncode(_url);
        _controller.CoreWebView2.NavigateToString($$"""
            <!doctype html><html><head><meta charset="utf-8"><style>
            html,body{margin:0;height:100%;background:#000;overflow:hidden}
            video{width:100%;height:100%;object-fit:contain;background:#000;outline:none}
            </style></head><body>
            <video src="{{src}}" controls autoplay playsinline></video>
            <script>
            document.addEventListener('keydown', e => {
              if (e.key === 'Escape' && !document.fullscreenElement) window.chrome.webview.postMessage('close');
            });
            </script></body></html>
            """);
    }

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        if (!OperatingSystem.IsWindows()) return base.CreateNativeControlCore(parent);
        _hwnd = CreateWindowEx(0, "Static", "", WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN, 0, 0, 1, 1, parent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        _ = InitAsync(_hwnd);
        return new PlatformHandle(_hwnd, "HWND");
    }

    private async Task InitAsync(IntPtr hwnd)
    {
        try
        {
            var env = await Env();
            var controller = await env.CreateCoreWebView2ControllerAsync(hwnd);
            if (_closed || hwnd != _hwnd) { controller.Close(); return; }
            _controller = controller;
            controller.DefaultBackgroundColor = System.Drawing.Color.Black;
            var s = controller.CoreWebView2.Settings;
            s.AreDevToolsEnabled = false;
            s.AreDefaultContextMenusEnabled = false;
            s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false;
            controller.CoreWebView2.WebMessageReceived += (_, e) =>
            {
                if (e.TryGetWebMessageAsString() == "close") CloseRequested?.Invoke();
            };
            // um link dentro da página não navega o player para longe
            controller.CoreWebView2.NewWindowRequested += (_, e) => e.Handled = true;
            Fit();
            Navigate();
            Ready?.Invoke();
        }
        catch
        {
            _available = false; // não deu para ligar: da próxima vez vai pelo navegador
            CloseRequested?.Invoke();
        }
    }

    /// <summary>
    /// O WebView2 ocupa o espaço do player todo, em pixels de verdade (o tamanho do controle vezes a escala do Windows).
    /// Antes ele lia o tamanho da janela filha, que o Avalonia só muda depois: ao maximizar ou pôr o launcher em tela
    /// cheia, ficava com o tamanho velho e sobrava uma faixa à direita e embaixo (o vídeo não preenchia o espaço).
    /// </summary>
    private void Fit()
    {
        if (_controller is null || _hwnd == IntPtr.Zero) return;
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var w = (int)Math.Ceiling(Bounds.Width * scale);
        var h = (int)Math.Ceiling(Bounds.Height * scale);
        if (GetClientRect(_hwnd, out var r)) { w = Math.Max(w, r.Right - r.Left); h = Math.Max(h, r.Bottom - r.Top); }
        try { _controller.Bounds = new System.Drawing.Rectangle(0, 0, Math.Max(1, w), Math.Max(1, h)); }
        catch { /* fechando */ }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != BoundsProperty) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(Fit, Avalonia.Threading.DispatcherPriority.Background);
        // e de novo um pouco depois: a janela filha chega ao tamanho novo depois do arranjo
        Avalonia.Threading.DispatcherTimer.RunOnce(Fit, TimeSpan.FromMilliseconds(120));
    }

    protected override void DestroyNativeControlCore(IPlatformHandle control)
    {
        _closed = true;
        try { _controller?.Close(); } catch { /* já fechado */ }
        _controller = null;
        if (OperatingSystem.IsWindows() && control.Handle != IntPtr.Zero) DestroyWindow(control.Handle);
        _hwnd = IntPtr.Zero;
    }

    private const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPCHILDREN = 0x02000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string cls, string name, uint style, int x, int y, int w, int h,
                                                IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);

    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT r);
}
