using System.Diagnostics;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace LauncherDoRafa;

/// <summary>
/// O TERMINAL no banner do port: ao clicar JOGAR ou PRÉ-COMPILAR, o banner escurece, os botões saem (fica o nome do
/// port e o status) e o terminal mostra, ao vivo, o que o port escreve, no lugar das janelas pretas. O launcher abre os ports sem janela e manda a saída para um
/// arquivo (logs do launcher: jogo-&lt;port&gt;.log, precompilar-&lt;port&gt;.log); este painel lê esses arquivos (e o log
/// do próprio port, nos que gravam um) e mostra o fim deles. Os arquivos ficam: ABRIR O LOG mostra o arquivo.
/// </summary>
public partial class MainWindow
{
    /// <summary>Até quantos caracteres o terminal guarda (o começo sai quando passa).</summary>
    /// <summary>Quanto texto o terminal guarda (o arquivo inteiro fica no disco: ABRIR mostra tudo).</summary>
    private const int ConsoleMax = 64_000;
    /// <summary>Quanto aparece na tela: o fim. Um texto enorme na tela custava medir e desenhar tudo a cada leitura.</summary>
    private const int ConsoleShow = 24_000;
    /// <summary>Uma leitura nunca pega mais que isso de uma vez (o resto do meio fica só no arquivo).</summary>
    private const int ConsoleReadMax = 65_536;

    /// <summary>Uma atividade de um port: os arquivos que ela escreve e o que já foi lido de cada um.</summary>
    private sealed class ConsoleFeed
    {
        public required string Port;
        public required string Title;
        public DateTime Since;
        /// <summary>Arquivos fixos desta atividade e, por pasta, o padrão dos arquivos que o port cria (o log da partida).</summary>
        public List<string> Files = [];
        public List<(string Dir, string Pattern)> Dirs = [];
        public readonly Dictionary<string, long> Read = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, bool> Unicode = new(StringComparer.OrdinalIgnoreCase);
        public readonly StringBuilder Text = new();
        public string? LastFile;
        public bool Live = true;
        public int Version;
    }

    private readonly Dictionary<string, ConsoleFeed> _feeds = new();
    private DispatcherTimer? _consoleTimer;
    private int _consoleShownVersion = -1;
    private string _consoleShownPort = "";

    /// <summary>A pasta dos logs do launcher (os arquivos do terminal).</summary>
    public static string LauncherLogDir => System.IO.Path.Combine(Settings.Dir, "logs");
    private static string GameLogFile(string port) => System.IO.Path.Combine(LauncherLogDir, $"jogo-{port}.log");
    private static string PreloadLogFile(string port) => System.IO.Path.Combine(LauncherLogDir, $"precompilar-{port}.log");

    private void InitConsole()
    {
        // o terminal ocupa o espaço do banner que sobra acima do nome do port e do status
        HeroCard.SizeChanged += (_, _) => { if (_terminalMode) FitConsoleHeight(); };
        ConsoleCopyBtn.Click += async (_, _) =>
        {
            try { if (Clipboard is { } cb) await cb.SetTextAsync(ConsoleText.Text ?? ""); ConsoleCopyBtn.Content = T("✓ COPIADO"); }
            catch { ConsoleCopyBtn.Content = T("NÃO DEU PARA COPIAR"); }
            await Task.Delay(2000);
            ConsoleCopyBtn.Content = T("COPIAR");
        };
        ConsoleOpenBtn.Click += (_, _) =>
        {
            var file = _feeds.GetValueOrDefault(PortKey)?.LastFile ?? NewestConsoleFile(PortKey);
            if (file is not null && File.Exists(file)) RevealPath(file, isFile: true);
            else { Directory.CreateDirectory(LauncherLogDir); OpenFolder(LauncherLogDir); }
        };
        ConsoleExpandBtn.Click += (_, _) => SetTerminalExpanded(!_terminalExpanded);
        ConsoleHideBtn.Click += (_, _) => { _terminalHidden.Add(PortKey); SetTerminalMode(false); };
        ConsoleJumpBtn.Click += (_, _) => { _terminalHidden.Remove(PortKey); _consoleShownVersion = -1; SetTerminalMode(true); ShowConsole(); };
        _consoleTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => TickConsole());
        _consoleTimer.Start();
    }

    // ------------------------------------------------------------------ modo terminal do banner

    private bool _terminalMode;
    /// <summary>EXPANDIR: os cartões de baixo saem e o banner (com o terminal) vai até o fim da tela. Fica lembrado.</summary>
    private bool _terminalExpanded;

    private void SetTerminalExpanded(bool on)
    {
        _terminalExpanded = on;
        _settings.TerminalExpanded = on;
        _settings.Save();
        AnimateCards(show: !(on && _terminalMode));
        ConsoleExpandBtn.Content = on ? T("⤡ RECOLHER") : T("⤢ EXPANDIR");
    }

    /// <summary>A altura dos cartões de baixo (a do XAML), para voltarem ao tamanho certo.</summary>
    private const double CardsHeight = 196;
    private int _cardsAnim;

    /// <summary>
    /// Os cartões de baixo encolhem e somem (o banner com o terminal cresce junto, até o fim da tela) ou voltam, numa
    /// transição suave. O terminal acompanha a cada quadro (HeroCard.SizeChanged).
    /// </summary>
    private void AnimateCards(bool show)
    {
        var run = ++_cardsAnim;
        var from = InfoCards.IsVisible ? (double.IsNaN(InfoCards.Height) ? CardsHeight : InfoCards.Height) : 0;
        var to = show ? CardsHeight : 0;
        if (Math.Abs(from - to) < 0.5) { InfoCards.IsVisible = show; InfoCards.Height = CardsHeight; InfoCards.Opacity = 1; return; }
        InfoCards.IsVisible = true;
        var start = DateTime.Now;
        const double seconds = 0.32;
        void Frame(TimeSpan _)
        {
            if (run != _cardsAnim) return; // outro clique no meio: vale o último
            var t = Math.Clamp((DateTime.Now - start).TotalSeconds / seconds, 0, 1);
            var k = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2; // ease in-out cubic
            var h = from + (to - from) * k;
            InfoCards.Height = h;
            InfoCards.Opacity = Math.Clamp(h / CardsHeight, 0, 1);
            InfoCards.Margin = new Thickness(0, 12 * Math.Clamp(h / CardsHeight, 0, 1), 0, 0);
            if (_terminalMode) FitConsoleHeight();
            if (t < 1) { RequestAnimationFrame(Frame); return; }
            InfoCards.IsVisible = show;
            InfoCards.Height = CardsHeight;
            InfoCards.Opacity = 1;
            InfoCards.Margin = new Thickness(0, 12, 0, 0);
            if (_terminalMode) Dispatcher.UIThread.Post(FitConsoleHeight, DispatcherPriority.Loaded);
        }
        RequestAnimationFrame(Frame);
    }
    /// <summary>Ports em que a pessoa escondeu o terminal da atividade de agora (volta na próxima atividade).</summary>
    private readonly HashSet<string> _terminalHidden = new();

    /// <summary>O banner com o terminal (escuro, sem os botões; o nome do port e o status ficam) ou o normal.</summary>
    private void SetTerminalMode(bool on)
    {
        _terminalMode = on;
        HeroDim.IsVisible = on;
        ConsoleBox.IsVisible = on;
        HeroButtons.IsVisible = !on;
        PortPageTags.IsVisible = !on;
        VideosBtn.IsVisible = VideosSection.IsVisible = !on; // jogando ou pré-compilando: o terminal fica sozinho na tela
        if (on) PortScroll.Offset = new Vector(0, 0);
        JuvitandoBanner.Opacity = on ? 0.25 : 1;
        _terminalExpanded = _settings.TerminalExpanded;
        AnimateCards(show: !(on && _terminalExpanded)); // expandido: os cartões saem com a transição; fora do modo terminal, sempre voltam
        ConsoleExpandBtn.Content = _terminalExpanded ? T("⤡ RECOLHER") : T("⤢ EXPANDIR");
        ConsoleJumpBtn.IsVisible = !on && _feeds.ContainsKey(PortKey);
        if (on) Dispatcher.UIThread.Post(FitConsoleHeight, DispatcherPriority.Loaded);
    }

    /// <summary>O terminal do port escolhido: aparece se ele tem uma atividade rodando e a pessoa não escondeu.</summary>
    private void RefreshTerminalMode() =>
        SetTerminalMode(_feeds.GetValueOrDefault(PortKey) is { Live: true } && !_terminalHidden.Contains(PortKey));

    /// <summary>A altura do terminal: o banner menos o nome do port, o "por quem" e o status (o resto é dele).</summary>
    private void FitConsoleHeight()
    {
        var used = 0.0;
        var visible = 0;
        foreach (var c in HeroContent.Children)
        {
            if (!c.IsVisible) continue;
            visible++;
            if (c != ConsoleBox) used += c.Bounds.Height + c.Margin.Top + c.Margin.Bottom;
        }
        var free = HeroCard.Bounds.Height - HeroContent.Margin.Bottom - 20 - used - HeroContent.Spacing * Math.Max(0, visible - 1)
                   - ConsoleBox.Margin.Top - ConsoleBox.Margin.Bottom;
        ConsoleBox.Height = Math.Max(110, free);
    }

    /// <summary>Começa uma atividade nova do port (a anterior dele sai da tela; os arquivos ficam).</summary>
    private void StartConsole(string port, string title, IEnumerable<string> files, IEnumerable<(string Dir, string Pattern)>? dirs = null)
    {
        var feed = new ConsoleFeed { Port = port, Title = title, Since = DateTime.Now, Files = files.ToList(), Dirs = dirs?.ToList() ?? [] };
        // os arquivos fixos são recriados por esta atividade: lê do começo (os antigos que ainda não mudaram ficam de fora pela data)
        _feeds[port] = feed;
        _terminalHidden.Remove(port);
        if (port == PortKey) { _consoleShownVersion = -1; SetTerminalMode(true); }
        TickConsole();
    }

    /// <summary>A atividade acabou: o terminal para de procurar arquivo novo daqui a pouco (o fim ainda é lido).</summary>
    private void StopConsoleSoon(string port)
    {
        if (_feeds.GetValueOrDefault(port) is not { } feed) return;
        _ = Task.Delay(4000).ContinueWith(_ => Dispatcher.UIThread.Post(() =>
        {
            TickConsole();
            feed.Live = false;
            feed.Version++;
            // acabou: o banner volta (com o resultado no status); VER O TERMINAL mostra de novo o que ele escreveu
            if (port == PortKey) SetTerminalMode(false);
        }));
    }

    private void TickConsole()
    {
        // janela escondida (o jogo aberto, o launcher perto do relógio) ou minimizada: ninguém vê o terminal, então não
        // lê nem desenha nada. Quando a janela volta, a próxima leitura pega o fim do que o port escreveu nesse tempo.
        if (!IsVisible || WindowState == Avalonia.Controls.WindowState.Minimized || QuietMode.Active) return;
        foreach (var feed in _feeds.Values.Where(f => f.Live)) ReadFeed(feed);
        ShowConsole();
    }

    private static void ReadFeed(ConsoleFeed feed)
    {
        var candidates = new List<string>(feed.Files);
        foreach (var (dir, pattern) in feed.Dirs)
        {
            try
            {
                if (Directory.Exists(dir))
                    candidates.AddRange(new DirectoryInfo(dir).GetFiles(pattern).Where(f => f.LastWriteTime >= feed.Since.AddSeconds(-5))
                        .OrderByDescending(f => f.LastWriteTime).Take(1).Select(f => f.FullName));
            }
            catch { /* pasta sem acesso */ }
        }
        foreach (var file in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists || info.LastWriteTime < feed.Since.AddSeconds(-5)) continue;
                var from = feed.Read.GetValueOrDefault(file, 0);
                if (info.Length < from) from = 0; // recriado
                if (info.Length == from) continue;
                using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (!feed.Unicode.ContainsKey(file))
                {
                    var head = new byte[2];
                    feed.Unicode[file] = f.Read(head, 0, 2) == 2 && head[0] == 0xFF && head[1] == 0xFE; // Tee-Object do PowerShell 5
                }
                var unicode = feed.Unicode[file];
                if (from == 0 && unicode) from = 2;
                // muito texto novo de uma vez (primeira leitura de um arquivo grande, ou a volta depois de a janela ficar
                // escondida durante o jogo): só o fim
                if (info.Length - from > ConsoleReadMax) from = info.Length - ConsoleReadMax;
                if (unicode && (from & 1) == 1) from++;
                f.Seek(from, SeekOrigin.Begin);
                var bytes = new byte[info.Length - from];
                var n = f.Read(bytes, 0, bytes.Length);
                // só até a última linha completa (o resto vem na próxima)
                var text = (unicode ? Encoding.Unicode : Encoding.UTF8).GetString(bytes, 0, n);
                var cut = text.LastIndexOf('\n');
                if (cut < 0 && n < 4096) continue;
                if (cut >= 0) { text = text[..(cut + 1)]; n = (unicode ? Encoding.Unicode : Encoding.UTF8).GetByteCount(text); }
                feed.Read[file] = from + n;
                if (feed.LastFile != file)
                {
                    if (feed.Text.Length > 0) feed.Text.Append('\n');
                    feed.Text.Append("── ").Append(System.IO.Path.GetFileName(file)).Append(" ──\n");
                    feed.LastFile = file;
                }
                feed.Text.Append(ShaderPreload.StripAnsi(text.Replace("\r", ""))); // sem os códigos de cor da janela preta
                if (feed.Text.Length > ConsoleMax) feed.Text.Remove(0, feed.Text.Length - ConsoleMax);
                feed.Version++;
            }
            catch { /* arquivo preso: na próxima */ }
        }
    }

    /// <summary>O terminal do port escolhido: a atividade de agora, ou o fim do último log dele.</summary>
    private void ShowConsole()
    {
        var port = PortKey;
        if (_feeds.GetValueOrDefault(port) is not { } feed)
        {
            if (_consoleShownPort == port && _consoleShownVersion == -2) return;
            _consoleShownPort = port;
            _consoleShownVersion = -2;
            var last = NewestConsoleFile(port);
            ConsoleDot.Fill = new SolidColorBrush(Color.Parse("#66FFFFFF"));
            ConsoleTitle.Text = last is not null ? F("· da última vez ({0})", File.GetLastWriteTime(last).ToString("g", Tr.Culture)) : "";
            ConsoleText.Text = last is not null ? Tail(last) : T("Nada ainda. Quando você jogar ou pré-compilar, o que o port escrever aparece aqui (sem abrir janela preta).");
            return;
        }
        if (_consoleShownPort == port && _consoleShownVersion == feed.Version) return;
        var atEnd = ConsoleScroll.Offset.Y >= ConsoleScroll.Extent.Height - ConsoleScroll.Viewport.Height - 24;
        _consoleShownPort = port;
        _consoleShownVersion = feed.Version;
        ConsoleDot.Fill = feed.Live ? Green : new SolidColorBrush(Color.Parse("#66FFFFFF"));
        ConsoleTitle.Text = $"· {feed.Title} · {feed.Since.ToString("t", Tr.Culture)}" + (feed.Live ? "" : " · " + T("terminou"));
        ConsoleText.Text = feed.Text.Length == 0 ? T("Esperando o port escrever...")
            : feed.Text.Length > ConsoleShow ? feed.Text.ToString(feed.Text.Length - ConsoleShow, ConsoleShow) : feed.Text.ToString();
        if (atEnd) Dispatcher.UIThread.Post(() => ConsoleScroll.Offset = new Vector(0, Math.Max(0, ConsoleScroll.Extent.Height - ConsoleScroll.Viewport.Height)),
            DispatcherPriority.Background);
    }

    /// <summary>O arquivo mais novo do terminal de um port (para mostrar a última vez ao abrir a página).</summary>
    private string? NewestConsoleFile(string port)
    {
        try
        {
            return new[] { GameLogFile(port), PreloadLogFile(port) }.Where(File.Exists)
                .OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
        }
        catch { return null; }
    }

    private static string Tail(string file)
    {
        try
        {
            using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var head = new byte[2];
            var unicode = f.Read(head, 0, 2) == 2 && head[0] == 0xFF && head[1] == 0xFE;
            var start = Math.Max(unicode ? 2 : 0, f.Length - 32768);
            if (unicode && (start & 1) == 1) start++;
            f.Seek(start, SeekOrigin.Begin);
            using var r = new StreamReader(f, unicode ? Encoding.Unicode : Encoding.UTF8, detectEncodingFromByteOrderMarks: !unicode);
            return r.ReadToEnd().Replace("\r", "");
        }
        catch { return ""; }
    }

    /// <summary>
    /// Abre o programa do port: sem janela preta, com a saída no arquivo do TERMINAL (o padrão), ou do jeito antigo, com
    /// a janela de console dele (PASTAS → "Abrir os ports sem janela preta" desligado), se algum port não se der bem.
    /// </summary>
    /// <summary>
    /// Os ports da família do Victory (sixmoon, Donnie, Darner, Whiplash NVIDIA) perguntam dentro do jogo se é para
    /// pré-compilar, e voltam a perguntar quando a lista de pipelines dobra, mesmo com tudo já feito pelo launcher
    /// ("pede para fazer de novo"). Com a pré-compilação completa feita pelo launcher para esta versão e este driver
    /// (pipelines montados, não só os shaders), a pergunta do jogo fica desligada ("--set X_PRELOAD_ASK=0"). Só se o
    /// .exe conhece a opção e o "--set"; versão nova do port ou driver novo: a pergunta volta.
    /// </summary>
    private void QuietPreloadQuestion(ProcessStartInfo psi, string port)
    {
        if (psi.UseShellExecute || psi.ArgumentList.FirstOrDefault() != "play") return;
        var prefix = port switch { "sixmoon" => "SIXMOON_", Donnie.Key => "DONNIE_", Darner.Key => "DARNER_", Whiplash.NvidiaKey => "VICTORY_", _ => null };
        if (prefix is null || PreloadRec is not { PipelinesPending: false } || PreloadStaleReason() is not null) return;
        var name = prefix + "PRELOAD_ASK";
        try
        {
            if (!PreloadGuard.ExeMentions(psi.FileName, name) || !PreloadGuard.ExeMentions(psi.FileName, "NAME=VALUE")) return;
            if (psi.ArgumentList.Any(x => x.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))) return; // já veio do AVANÇADO
            psi.ArgumentList.Add("--set");
            psi.ArgumentList.Add(name + "=0");
        }
        catch { /* sem conseguir ler o .exe: o jogo pergunta como antes */ }
    }

    private Process? StartPort(ProcessStartInfo psi, string port)
    {
        QuietPreloadQuestion(psi, port);
        // no Linux (VIctory xmem) não há cmd.exe nem CreateProcessW: o run.sh já grava a partida no log dele e não abre
        // janela preta, então abre direto (report #45: "An error occurred trying to start process 'cmd.exe'")
        if (!_settings.HideConsoleWindows || !OperatingSystem.IsWindows()) return Process.Start(psi);
        // filho direto do launcher, sem janela, saída no arquivo (o Windows deixa o jogo ficar na frente com o foco);
        // se o Windows recusar esse jeito, o cmd escondido (a janela do jogo é posta na frente depois, de qualquer forma)
        try
        {
            var (started, p) = DirectRun.StartToFile(psi, GameLogFile(port));
            if (started) return p; // abriu (mesmo que já tenha saído: abrir de novo daria dois)
        }
        catch { /* não abriu: segue pelo cmd */ }
        return Process.Start(HiddenRun.ToFile(psi, GameLogFile(port)));
    }

    /// <summary>Os arquivos que o JOGAR de cada port escreve (o terminal mostra estes).</summary>
    private (List<string> Files, List<(string, string)> Dirs) GameConsoleSources(string port)
    {
        var files = new List<string> { GameLogFile(port) };
        var dirs = new List<(string, string)>();
        switch (port)
        {
            case "foxhound": // a janela dele grava o log da partida e o da preparação
                files = [Foxhound.PrepareLog];
                dirs.Add((Foxhound.LogDir, "foxhound-*.log"));
                break;
            case "vamd" or Donnie.AmdKey: // a preparação e o jogo (saída e erros) e o log do jogo em logs\run-<hora>.log
                files = [GameLogFile(port + "-preparo"), GameLogFile(port + "-preparo-erros"), GameLogFile(port), GameLogFile(port + "-erros")];
                if (PortLogDir(port) is { } vl) dirs.Add((vl, "run-*.log"));
                break;
            case "xmem": // o run.sh grava cada partida em local\run\<modo>-<hora>.log
                dirs.Add((Xmem.LogDir, "*.log"));
                break;
            case OldWolf.Key: // a saída do victory.exe (vai para jogo-oldwolf.log) e o crashes.log em %LOCALAPPDATA%\victory-rx580\data
                dirs.Add((OldWolf.DataDir, "crashes.log"));
                break;
            case Belobug.Key: // a saída do victory.exe (vai para jogo-belobug.log) e o crashes.log em %LOCALAPPDATA%\victory-belobug\data
                dirs.Add((Belobug.DataDir, "crashes.log"));
                break;
            case Larp.Key or Larp.AmdKey: // a saída do larp.exe (vai para jogo-larp.log); os registros dele ficam em data
                dirs.Add((Larp.Of(port).DataDir, "*.log"));
                break;
            case SandBar.Key: // o play grava o log da partida (e o crashes.log) em %LOCALAPPDATA%\victory-sandbar\logs
                dirs.Add((SandBar.LogDir, SandBar.LogPattern));
                break;
            case MiniVi.Key: // o play grava o log da partida em %LOCALAPPDATA%\victory-minivi\logs (minivi-play-<hora>-<pid>.log)
                dirs.Add((MiniVi.LogDir, MiniVi.LogPattern));
                break;
            case Turing.Key: // o play grava o log da partida em %LOCALAPPDATA%\victory-turing\logs (victory-nvidia-play-<hora>-<pid>.log)
                dirs.Add((Turing.LogDir, Turing.LogPattern));
                break;
            case "revictory": // a saída do victory.exe e o log da partida em %LOCALAPPDATA%\revictory\logs\play-<hora>.log
                dirs.Add((ReVictory.LogDir, "play-*.log"));
                break;
            case Leila.Key: // o log da partida em %LOCALAPPDATA%\Leila\logs\game-<hora>.log (VICTORY_LOG_FILE)
                dirs.Add((Leila.LogDir, "game-*.log"));
                break;
            case Darner.Key: // o play grava o log da partida em <pasta dele>\logs\darner-play-<data>-<hora>-<pid>.log
                dirs.Add((Darner.LogDir, "darner-play-*.log"));
                break;
            case Whiplash.NvidiaKey: // o play grava o log da partida em <pasta dele>\logs\whiplash-nvidia-play-<hora>.log
                dirs.Add((Whiplash.LogDir(Whiplash.NvidiaKey), "whiplash-nvidia-play-*.log"));
                break;
            case "mandy": // o que o script escreve (a preparação) e o log do jogo
                files = [Mandy.StartOutput];
                dirs.Add((Mandy.LogDir, "*.log"));
                break;
            case JaxeNvidia.Key: // o que o play-nvidia.ps1 escreve (a preparação) e o log do jogo em %LOCALAPPDATA%\jaxe\logs\play-<hora>.log
                files = [JaxeNvidia.StartOutput];
                dirs.Add((JaxeNvidia.LogDir, JaxeNvidia.LogPattern));
                break;
        }
        return (files, dirs);
    }
}
