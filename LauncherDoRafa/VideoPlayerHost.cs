using Avalonia;
using Avalonia.Controls;
using Microsoft.Web.WebView2.Core;

namespace LauncherDoRafa;

/// <summary>
/// O player dos vídeos da comunidade dentro do launcher: o WebView2 (o Edge que já vem no Windows 10 e 11) tocando o
/// MP4 do servidor num &lt;video&gt; com os controles normais (pular, volume, tela cheia). O servidor responde com Range:
/// começa logo e pula para qualquer ponto sem baixar o vídeo todo.
///
/// O WebView2 fica direto na janela do launcher, e este controle só marca onde ele deve ficar: a cada quadro de
/// layout e a cada 100 ms enquanto está aberto, o launcher põe o WebView2 exatamente em cima dele, em pixels (posição e
/// tamanho em pontos vezes a escala da janela, a mesma conta que o Avalonia usa para desenhar). Antes ele ficava numa
/// janela filha dentro da janela que o Avalonia cria para controles nativos: três tamanhos que precisavam bater, e ao
/// maximizar ou pôr em tela cheia um deles ficava com o tamanho velho e sobrava uma faixa preta à direita e embaixo
/// (3.0.93 e 3.0.94 tentaram acertar a conta; o pedido voltou em 04/12).
///
/// Sem o WebView2 (Linux, ou um Windows sem ele): <see cref="Available"/> é false e o launcher abre no navegador.
/// Esc dentro do vídeo chega aqui por mensagem (<see cref="CloseRequested"/>): com o foco no player, o teclado é dele.
/// </summary>
public sealed class VideoPlayerHost : Control
{
    private CoreWebView2Controller? _controller;
    private string? _url;
    private bool _attached;
    private int _generation;
    private Avalonia.Threading.DispatcherTimer? _timer;
    private TopLevel? _top;
    private System.Drawing.Rectangle _last;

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

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        _top = TopLevel.GetTopLevel(this);
        if (!OperatingSystem.IsWindows() || _top?.TryGetPlatformHandle()?.Handle is not { } hwnd || hwnd == IntPtr.Zero) return;
        _top.LayoutUpdated += OnLayout;
        _timer = new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(100), Avalonia.Threading.DispatcherPriority.Render, (_, _) => Fit());
        _timer.Start();
        _ = InitAsync(hwnd, ++_generation);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _attached = false;
        _generation++;
        _timer?.Stop();
        _timer = null;
        if (_top is not null) _top.LayoutUpdated -= OnLayout;
        _top = null;
        try { _controller?.Close(); } catch { /* já fechado */ }
        _controller = null;
    }

    private void OnLayout(object? sender, EventArgs e) => Fit();

    private async Task InitAsync(IntPtr hwnd, int generation)
    {
        try
        {
            var env = await Env();
            var controller = await env.CreateCoreWebView2ControllerAsync(hwnd);
            if (!_attached || generation != _generation) { controller.Close(); return; }
            _controller = controller;
            controller.DefaultBackgroundColor = System.Drawing.Color.Black;
            controller.BoundsMode = CoreWebView2BoundsMode.UseRawPixels; // as contas abaixo são em pixels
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
            _last = default;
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
    /// Põe o WebView2 em cima deste controle: onde ele está na janela e o tamanho dele, em pontos, vezes a escala da
    /// janela (RenderScaling: a conta do próprio Avalonia de pontos para pixels da área da janela). Escondido ou fora da
    /// árvore: o WebView2 some junto.
    /// </summary>
    private void Fit()
    {
        if (_controller is null || _top is null) return;
        try
        {
            var visible = IsEffectivelyVisible && Bounds.Width > 1 && Bounds.Height > 1;
            if (_controller.IsVisible != visible) _controller.IsVisible = visible;
            if (!visible || this.TranslatePoint(new Point(0, 0), _top) is not { } p) return;
            var scale = _top.RenderScaling;
            var x = (int)Math.Floor(p.X * scale);
            var y = (int)Math.Floor(p.Y * scale);
            var r = new System.Drawing.Rectangle(x, y,
                Math.Max(1, (int)Math.Ceiling((p.X + Bounds.Width) * scale) - x),
                Math.Max(1, (int)Math.Ceiling((p.Y + Bounds.Height) * scale) - y));
            if (r == _last) return;
            _last = r;
            _controller.Bounds = r;
            _controller.NotifyParentWindowPositionChanged(); // a janela mudou de lugar ou de tela: o menu de contexto e o arrastar acompanham
        }
        catch { /* fechando */ }
    }

    /// <summary>Compatibilidade: o tamanho agora vem do próprio controle (ele estica no quadro do player).</summary>
    public void Fill(Size space) => Fit();
}
