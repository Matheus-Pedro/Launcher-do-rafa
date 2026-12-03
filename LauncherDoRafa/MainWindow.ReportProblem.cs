using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

namespace LauncherDoRafa;

/// <summary>
/// A página Reports, aba REPORTAR UM PROBLEMA: a pessoa conta o que aconteceu, anexa até 4 prints (arrastando, colando
/// com Ctrl+V ou escolhendo) e o launcher manda junto o que ajuda a resolver: o PC (sem nada da pessoa), o port e a
/// versão, as configurações, as últimas partidas e o fim do log do jogo (e do mod menu). Vai para o painel
/// (servidor-online/reportes.py, aba REPORTS), e a resposta volta em MEUS REPORTS.
///
/// Contra spam, o servidor decide (texto mínimo, sem repetir, ritmo por PC e por internet, PC bloqueado); aqui o
/// launcher só confere o básico antes, para a pessoa não perder o que escreveu, e trava o botão enquanto manda.
/// </summary>
public partial class MainWindow
{
    private const int MaxReportPrints = 4;
    private const int MaxPrintBytes = 7_500_000;
    private readonly List<(byte[] Png, Bitmap Thumb)> _reportPrints = [];
    private bool _reportSending;
    private string _reportsTab = "new";
    private string[] _reportPorts = [];

    private string ReportsBase => $"{_cfg.OnlineUrl.TrimEnd('/')}/reportes";

    private void InitReportProblem()
    {
        ReportsTabNew.Click += (_, _) => ShowReportsTab("new");
        ReportsTabMine.Click += (_, _) => ShowReportsTab("mine");
        ReportsTabCommon.Click += (_, _) => ShowReportsTab("common");
        ReportText.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty) return;
            var n = ReportText.Text?.Length ?? 0;
            ReportCount.Text = $"{n}/3000";
            ReportCount.Foreground = new SolidColorBrush(Color.Parse(n > 2800 ? "#FFD166" : "#66FFFFFF"));
        };
        ReportPort.SelectionChanged += (_, _) => BuildReportAutoList();
        ReportSendBtn.Click += async (_, _) => await SendReportAsync();
        ReportMineRefreshBtn.Click += async (_, _) => await LoadMyReportsAsync(markSeen: true);

        // os prints: clicar escolhe, arrastar solta, Ctrl+V cola
        ReportDrop.PointerReleased += async (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Left || e.Source is Button || IsInsideButton(e.Source)) return;
            await PickReportPrintsAsync();
        };
        ReportDrop.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None;
            ReportDropEdge.Stroke = new SolidColorBrush(Color.Parse("#FF2A6D"));
        });
        ReportDrop.AddHandler(DragDrop.DragLeaveEvent, (_, _) => ReportDropEdge.Stroke = new SolidColorBrush(Color.Parse("#40FFFFFF")));
        ReportDrop.AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            ReportDropEdge.Stroke = new SolidColorBrush(Color.Parse("#40FFFFFF"));
            if (e.Data.GetFiles() is { } files) await AddReportFilesAsync(files);
        });
        AddHandler(KeyDownEvent, async (_, e) =>
        {
            if (e.Key == Key.V && e.KeyModifiers.HasFlag(KeyModifiers.Control) && ReportsOverlay.IsVisible && _reportsTab == "new"
                && await PasteReportPrintAsync())
                e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        // respostas novas: confere uma vez, um pouco depois de abrir (não atrasa a abertura)
        Avalonia.Threading.DispatcherTimer.RunOnce(async () => await LoadMyReportsAsync(markSeen: false), TimeSpan.FromSeconds(20));
    }

    private static bool IsInsideButton(object? source)
    {
        for (var v = source as Avalonia.Visual; v is not null; v = Avalonia.VisualTree.VisualExtensions.GetVisualParent(v))
            if (v is Button) return true;
        return false;
    }

    /// <summary>Abre a página Reports: na aba de reportar (ou em MEUS REPORTS, se tem resposta nova).</summary>
    private void OpenReports()
    {
        ReportsOverlay.IsVisible = true;
        _reportPorts = AllPorts.ToArray();
        ReportPort.ItemsSource = _reportPorts.Select(p => InfoOf(p).Name).ToList();
        ReportPort.SelectedIndex = Math.Max(0, Array.IndexOf(_reportPorts, PortKey));
        BuildReportAutoList();
        ShowReportsTab(ReportsMineBadge.IsVisible ? "mine" : "new");
        _ = LoadMyReportsAsync(markSeen: _reportsTab == "mine");
    }

    private void ShowReportsTab(string tab)
    {
        _reportsTab = tab;
        ReportsTabNew.Classes.Set("selected", tab == "new");
        ReportsTabMine.Classes.Set("selected", tab == "mine");
        ReportsTabCommon.Classes.Set("selected", tab == "common");
        ReportNewPanel.IsVisible = tab == "new";
        ReportMinePanel.IsVisible = tab == "mine";
        ReportsCommonPanel.IsVisible = tab == "common";
        if (tab == "common") OpenCommonProblems();
        if (tab == "mine") _ = LoadMyReportsAsync(markSeen: true);
        if (tab == "new") Avalonia.Threading.Dispatcher.UIThread.Post(() => ReportText.Focus(), Avalonia.Threading.DispatcherPriority.Background);
    }

    private string ReportPortKey => ReportPort.SelectedIndex >= 0 && ReportPort.SelectedIndex < _reportPorts.Length ? _reportPorts[ReportPort.SelectedIndex] : PortKey;

    // ------------------------------------------------------------------ o que vai junto

    /// <summary>A lista "vai junto, sozinho", do port escolhido (só o que existe de verdade neste PC).</summary>
    private void BuildReportAutoList()
    {
        ReportAutoList.Children.Clear();
        var port = ReportPortKey;
        var ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        var installed = HasFolder ? _settings.InstalledFor(_settings.GamePath, port)?.Tag : null;
        var sessions = _settings.Sessions.Count(s => s.Port == port);
        var items = new List<string>
        {
            F("Seu PC: {0}", string.Join(" · ", new[] { ErrorReports.MainGpu(), ram > 0 ? F("{0} GB", Math.Round(ram / (double)(1L << 30))) : "" }.Where(x => x.Length > 0))),
            F("{0} {1}", InfoOf(port).Name, installed ?? T("(não instalado)")),
        };
        if (port == PortKey) items.Add(T("As configurações do port"));
        if (sessions > 0) items.Add(F("As últimas partidas ({0})", Math.Min(5, sessions)));
        if (File.Exists(GameLogFile(port))) items.Add(T("O fim do log do jogo"));
        if (PortPlayLog(port) is not null) items.Add(T("O log da última partida"));
        if (_settings.ModMenuOn && ModLogs(port).Count > 0) items.Add(ModMenuEngine switch { ModMenu.EngineZrox => T("O log do Z-ROX"), ModMenu.EngineLrafa => T("O log do LDR Menu"), _ => T("O log do mod menu") });
        foreach (var text in items)
            ReportAutoList.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 7,
                Children =
                {
                    new TextBlock { Text = "✓", FontSize = 11, FontWeight = FontWeight.Black, Foreground = new SolidColorBrush(Color.Parse("#7EF0BD")) },
                    new TextBlock { Text = text, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#CCFFFFFF")), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 },
                },
            });
    }

    /// <summary>O contexto do report: configurações, últimas partidas, mod menu.</summary>
    private Dictionary<string, object?> ReportContext(string port)
    {
        var ctx = new Dictionary<string, object?>
        {
            ["instalado"] = HasFolder ? _settings.InstalledFor(_settings.GamePath, port)?.Tag : null,
            ["mod_menu"] = _settings.ModMenuOn,
            ["mod_menu_engine"] = ModMenuEngine,
            ["canal"] = AppInfo.IsBeta ? "beta" : "normal",
        };
        if (port == PortKey)
            ctx["configuracoes"] = PortSettingsNow().Where(p => p.Value.Length is > 0 and <= 60 && !p.Value.Contains('\\') && !p.Value.Contains(':'))
                                                    .Take(50).ToDictionary(p => p.Key, p => p.Value);
        ctx["partidas"] = _settings.Sessions.Where(s => s.Port == port).TakeLast(5).Reverse().Select(s => new Dictionary<string, object?>
        {
            ["quando"] = s.When.ToString("yyyy-MM-dd HH:mm"), ["versao"] = s.Version, ["minutos"] = Math.Round(s.Minutes, 1),
            ["fps"] = s.Avg is { } a ? Math.Round(a, 1) : null, ["fps_baixo"] = s.Low is { } l ? Math.Round(l, 1) : null,
            ["resultado"] = s.Result, ["erro_conhecido"] = s.Known,
        }).ToList();
        return ctx;
    }

    /// <summary>O log mais novo que o port gravou na pasta dele nos últimos 3 dias (o da última partida). null = não tem.</summary>
    private string? PortPlayLog(string port)
    {
        try
        {
            var log = ErrorReports.NewestLog(PortLogDir(port));
            if (log is null || File.GetLastWriteTime(log) < DateTime.Now.AddDays(-3)) return null;
            return Path.GetFullPath(log).Equals(Path.GetFullPath(GameLogFile(port)), StringComparison.OrdinalIgnoreCase) ? null : log;
        }
        catch { return null; }
    }

    /// <summary>O fim do log do jogo (e do mod menu, se ligado), sem o nome da pessoa.</summary>
    private string ReportLog(string port)
    {
        var sb = new StringBuilder();
        if (File.Exists(GameLogFile(port))) sb.Append(ErrorReports.Tail(GameLogFile(port)));
        // o log que o port grava na pasta dele: no VIctory AMD, no Donnie e no Donnie AMD o JOGAR só mostra o começo (as
        // linhas do jogo vão para esse arquivo), e o report chegava sem o motivo da queda (reports #16 a #20, 03/12)
        if (PortPlayLog(port) is { } play)
            sb.Append($"\n\n===== log da partida ({Path.GetFileName(play)}) =====\n").Append(ErrorReports.Tail(play));
        if (_settings.ModMenuOn)
            foreach (var file in ModLogs(port))
            {
                var mod = ErrorReports.Tail(file);
                sb.Append($"\n\n===== mod menu ({Path.GetFileName(file)}) =====\n").Append(mod.Length > 120_000 ? mod[^120_000..] : mod);
            }
        var text = ErrorReports.Redact(sb.ToString());
        return text.Length > 400_000 ? text[^400_000..] : text;
    }

    /// <summary>Os logs do mod menu escolhido que existem: o shvi.log (Menu do Rafa), ou o zrox_rafa.log / lrafa_menu.log e o
    /// zrox.log (Z-ROX / LDR Menu).</summary>
    private List<string> ModLogs(string port)
    {
        if (!HasFolder) return [];
        var game = _settings.GamePath;
        var files = ModMenu.ZroxFamily(ModMenuEngine)
            ? new[] { Path.Combine(ModMenu.ZroxDir(game), ModMenuEngine == ModMenu.EngineLrafa ? "lrafa_menu.log" : "zrox_rafa.log"),
                      Path.Combine(ModMenu.PortDir(port, game) ?? game, "zrox.log") }
            : new[] { Path.Combine(ModMenu.ShviDir(game), "shvi.log") };
        return files.Where(File.Exists).ToList();
    }

    // ------------------------------------------------------------------ prints

    private async Task PickReportPrintsAsync()
    {
        if (_reportPrints.Count >= MaxReportPrints) { ReportSay(F("No máximo {0} prints.", MaxReportPrints), "#FFD166"); return; }
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Escolha os prints"), AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType(T("Imagens")) { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp", "*.gif"] }],
        });
        await AddReportFilesAsync(files);
    }

    private async Task AddReportFilesAsync(IEnumerable<IStorageItem> items)
    {
        foreach (var item in items.OfType<IStorageFile>())
        {
            if (_reportPrints.Count >= MaxReportPrints) { ReportSay(F("No máximo {0} prints.", MaxReportPrints), "#FFD166"); break; }
            try
            {
                await using var s = await item.OpenReadAsync();
                if (s.CanSeek && s.Length > 40_000_000) { ReportSay(T("Esse arquivo é grande demais para um print."), "#FFD166"); continue; }
                using var ms = new MemoryStream();
                await s.CopyToAsync(ms);
                AddReportPrint(ms.ToArray());
            }
            catch { ReportSay(T("Não deu para abrir esse arquivo como imagem."), "#FFD166"); }
        }
    }

    /// <summary>Cola um print da área de transferência (Win+Shift+S, PrintScreen, ou arquivos copiados). true = colou.</summary>
    private async Task<bool> PasteReportPrintAsync()
    {
        if (Clipboard is not { } cb) return false;
        try
        {
            var formats = await cb.GetFormatsAsync();
            foreach (var f in new[] { "PNG", "image/png" })
                if (formats.Contains(f) && await cb.GetDataAsync(f) is byte[] png && png.Length > 0) { AddReportPrint(png); return true; }
            if (formats.Contains(DataFormats.Files) && await cb.GetDataAsync(DataFormats.Files) is IEnumerable<IStorageItem> files)
            {
                await AddReportFilesAsync(files);
                return true;
            }
            // o print do Windows (PrintScreen) vem como bitmap sem cabeçalho de arquivo (DIB): vira um .bmp
            foreach (var f in formats.Where(x => x.Contains("DeviceIndependentBitmap", StringComparison.OrdinalIgnoreCase) || x.Contains("DIB", StringComparison.OrdinalIgnoreCase)))
                if (await cb.GetDataAsync(f) is byte[] dib && DibToBmp(dib) is { } bmp) { AddReportPrint(bmp); return true; }
        }
        catch { /* área de transferência ocupada ou sem imagem */ }
        return false;
    }

    /// <summary>Um bitmap da área de transferência (CF_DIB) com o cabeçalho de arquivo .bmp na frente.</summary>
    private static byte[]? DibToBmp(byte[] dib)
    {
        if (dib.Length < 40) return null;
        var headerSize = BitConverter.ToInt32(dib, 0);
        if (headerSize < 12 || headerSize > dib.Length) return null;
        int bits = BitConverter.ToInt16(dib, 14), compression = headerSize >= 20 ? BitConverter.ToInt32(dib, 16) : 0;
        var colors = headerSize >= 36 ? BitConverter.ToInt32(dib, 32) : 0;
        if (colors == 0 && bits <= 8) colors = 1 << bits;
        var masks = compression == 3 && headerSize == 40 ? 12 : 0;
        var offset = 14 + headerSize + masks + colors * 4;
        var file = new byte[14 + dib.Length];
        file[0] = (byte)'B'; file[1] = (byte)'M';
        BitConverter.GetBytes(file.Length).CopyTo(file, 2);
        BitConverter.GetBytes(offset).CopyTo(file, 10);
        dib.CopyTo(file, 14);
        return file;
    }

    /// <summary>Guarda o print (em PNG, no máximo 1920 px e 7,5 MB) e mostra a miniatura.</summary>
    private void AddReportPrint(byte[] raw)
    {
        if (_reportPrints.Count >= MaxReportPrints) { ReportSay(F("No máximo {0} prints.", MaxReportPrints), "#FFD166"); return; }
        Bitmap bmp;
        try { using var ms = new MemoryStream(raw); bmp = new Bitmap(ms); }
        catch { ReportSay(T("Não deu para abrir esse arquivo como imagem."), "#FFD166"); return; }
        var scale = Math.Min(1.0, Math.Min(1920.0 / bmp.PixelSize.Width, 1920.0 / bmp.PixelSize.Height));
        byte[] png;
        while (true)
        {
            var img = scale < 1 ? bmp.CreateScaledBitmap(new PixelSize(Math.Max(1, (int)(bmp.PixelSize.Width * scale)), Math.Max(1, (int)(bmp.PixelSize.Height * scale))), BitmapInterpolationMode.HighQuality) : bmp;
            using var outMs = new MemoryStream();
            img.Save(outMs);
            png = outMs.ToArray();
            if (img != bmp) img.Dispose();
            if (png.Length <= MaxPrintBytes || scale < 0.2) break;
            scale *= 0.75;
        }
        _reportPrints.Add((png, bmp));
        RenderReportPrints();
        ReportSay(F("{0} de {1} prints.", _reportPrints.Count, MaxReportPrints), "#7EF0BD");
    }

    private void RenderReportPrints()
    {
        ReportPrints.Children.Clear();
        ReportDropHint.IsVisible = _reportPrints.Count == 0;
        for (var i = 0; i < _reportPrints.Count; i++)
        {
            var index = i;
            var remove = new Button
            {
                Classes = { "win", "close" }, Width = 22, Height = 22, Padding = new Thickness(0), CornerRadius = new CornerRadius(11),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(4),
                Background = new SolidColorBrush(Color.Parse("#CC07020F")),
                Content = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7"), Stroke = Brushes.White, StrokeThickness = 1.4, Width = 7, Height = 7 },
            };
            ToolTip.SetTip(remove, T("Tirar este print"));
            remove.Click += (_, _) => { _reportPrints.RemoveAt(index); RenderReportPrints(); };
            ReportPrints.Children.Add(new Border
            {
                Width = 119, Height = 72, CornerRadius = new CornerRadius(9), ClipToBounds = true, Margin = new Thickness(0, 0, 8, 8),
                BorderBrush = new SolidColorBrush(Color.Parse("#33FFFFFF")), BorderThickness = new Thickness(1), Background = Brushes.Black,
                Child = new Panel { Children = { new Image { Source = _reportPrints[i].Thumb, Stretch = Stretch.UniformToFill }, remove } },
            });
        }
        if (_reportPrints.Count is > 0 and < MaxReportPrints)
            ReportPrints.Children.Add(new Border
            {
                Width = 119, Height = 72, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.Parse("#14FFFFFF")),
                Child = new TextBlock { Text = T("+ ADICIONAR"), FontSize = 10.5, FontWeight = FontWeight.Black, Foreground = new SolidColorBrush(Color.Parse("#B3FFFFFF")),
                                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
    }

    // ------------------------------------------------------------------ enviar

    private void ReportSay(string text, string color)
    {
        ReportNote.Text = text;
        ReportNoteDot.Fill = new SolidColorBrush(Color.Parse(color));
    }

    private static readonly JsonSerializerOptions ReportJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private async Task SendReportAsync()
    {
        if (_reportSending) return;
        var text = (ReportText.Text ?? "").Trim();
        // o básico antes (o servidor confere de novo, e confere o resto): não perde o que a pessoa escreveu
        if (text.Count(char.IsLetter) < 15 || System.Text.RegularExpressions.Regex.Matches(text, @"\w{2,}").Count < 3)
        {
            ReportSay(T("Conte um pouco mais o que aconteceu (pelo menos uma frase)."), "#FFD166");
            ReportText.Focus();
            return;
        }
        if (!Online.Enabled(_cfg)) { ReportSay(T("Sem o servidor do launcher: mande no Discord, no canal de ajuda."), "#FF9AA5"); return; }
        var port = ReportPortKey;
        _reportSending = true;
        ReportSendBtn.IsEnabled = false;
        ReportSendText.Text = T("ENVIANDO...");
        ReportSay(T("Juntando as informações e mandando..."), "#FFD166");
        try
        {
            var body = new Dictionary<string, object?>
            {
                ["uid"] = _settings.InstallId,
                ["port"] = port,
                ["version"] = HasFolder ? _settings.InstalledFor(_settings.GamePath, port)?.Tag ?? "" : "",
                ["launcher"] = AppInfo.Version.ToString(3),
                ["texto"] = text,
                ["contato"] = (ReportContact.Text ?? "").Trim(),
                ["pc"] = await Task.Run(ErrorReports.PcSummary),
                ["contexto"] = ReportContext(port),
                ["log"] = await Task.Run(() => ReportLog(port)),
                ["prints"] = _reportPrints.Count,
            };
            using var content = new StringContent(JsonSerializer.Serialize(body, ReportJson), Encoding.UTF8, "application/json");
            using var resp = await GitHub.Http.PostAsync($"{ReportsBase}/enviar", content, _cts.Token);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(_cts.Token));
            if (!resp.IsSuccessStatusCode)
            {
                var why = doc.RootElement.TryGetProperty("erro", out var e) ? e.GetString() : null;
                ReportSay(why is { Length: > 0 } ? char.ToUpper(why[0]) + why[1..] + "." : T("Não deu para mandar agora. Tente de novo daqui a pouco."), "#FF9AA5");
                return;
            }
            var id = doc.RootElement.GetProperty("id").GetInt64();
            var token = doc.RootElement.GetProperty("token").GetString();
            var failed = 0;
            for (var i = 0; i < _reportPrints.Count; i++)
            {
                ReportSay(F("Mandando os prints ({0} de {1})...", i + 1, _reportPrints.Count), "#FFD166");
                using var img = new ByteArrayContent(_reportPrints[i].Png);
                img.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
                using var r = await GitHub.Http.PostAsync($"{ReportsBase}/print?id={id}&token={token}&n={i}", img, _cts.Token);
                if (!r.IsSuccessStatusCode) failed++;
            }
            ReportText.Text = "";
            _reportPrints.Clear();
            RenderReportPrints();
            ReportSay(failed == 0 ? F("Recebido! Report #{0}. A resposta aparece em MEUS REPORTS.", id)
                                  : F("Report #{0} recebido, mas {1} print(s) não foram. A resposta aparece em MEUS REPORTS.", id, failed), "#7EF0BD");
            _ = LoadMyReportsAsync(markSeen: false);
        }
        catch (OperationCanceledException) { }
        catch { ReportSay(T("Não deu para mandar agora (sem internet?). O que você escreveu continua aqui."), "#FF9AA5"); }
        finally
        {
            _reportSending = false;
            ReportSendBtn.IsEnabled = true;
            ReportSendText.Text = T("ENVIAR REPORT");
        }
    }

    // ------------------------------------------------------------------ meus reports

    private async Task LoadMyReportsAsync(bool markSeen)
    {
        if (!Online.Enabled(_cfg) || PreviewMode) return;
        try
        {
            using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{ReportsBase}/meus?uid={Uri.EscapeDataString(_settings.InstallId)}", _cts.Token);
            if (doc is null) return;
            RenderMyReports(doc.RootElement, markSeen);
        }
        catch (OperationCanceledException) { }
        catch { if (ReportMinePanel.IsVisible) ReportMineNote.Text = T("Não deu para carregar os seus reports agora."); }
    }

    private void RenderMyReports(JsonElement root, bool markSeen)
    {
        var reps = root.GetProperty("reportes").EnumerateArray().ToList();
        double newest = 0;
        var unread = 0;
        ReportMineList.Children.Clear();
        foreach (var r in reps)
        {
            var answerTs = r.TryGetProperty("resposta_ts", out var at) && at.ValueKind == JsonValueKind.Number ? at.GetDouble() : 0;
            var answer = r.GetProperty("resposta").GetString() ?? "";
            if (answer.Length > 0 && answerTs > _settings.ReportsSeenAt) unread++;
            newest = Math.Max(newest, answerTs);
            ReportMineList.Children.Add(MyReportCard(r, answer, answerTs, answer.Length > 0 && answerTs > _settings.ReportsSeenAt));
        }
        if (reps.Count == 0)
            ReportMineList.Children.Add(new TextBlock
            {
                Text = T("Você ainda não mandou nenhum report. Quando mandar, ele aparece aqui, com a resposta."),
                FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF")), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8),
            });
        ReportMineNote.Text = reps.Count == 0 ? "" : F("{0} report(s) · a resposta da equipe aparece em verde.", reps.Count);
        if (markSeen && newest > _settings.ReportsSeenAt) { _settings.ReportsSeenAt = newest; _settings.Save(); unread = 0; }
        ReportsMineBadge.IsVisible = unread > 0;
        ReportsMineBadgeText.Text = unread.ToString();
        if (unread > 0 && !ReportsOverlay.IsVisible && !Progress.IsVisible)
            SetStatus(unread == 1 ? T("💬 Responderam o seu report: veja em Reports, no menu.") : F("💬 {0} respostas nos seus reports: veja em Reports, no menu.", unread), Green);
    }

    private Control MyReportCard(JsonElement r, string answer, double answerTs, bool isNew)
    {
        var status = r.GetProperty("status").GetString();
        var (label, color) = status == "resolvido" ? (T("RESOLVIDO"), "#7EF0BD") : answer.Length > 0 ? (T("RESPONDIDO"), "#FF7AA2") : (T("NA FILA"), "#FFD166");
        var port = r.GetProperty("port").GetString() ?? "";
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(new TextBlock
        {
            Text = $"#{r.GetProperty("id").GetInt64()}  ·  {InfoOf(port).Name}  ·  {Ago(r.GetProperty("ts").GetDouble())}"
                   + (r.GetProperty("prints").GetInt32() is var n and > 0 ? "  ·  " + F("{0} print(s)", n) : ""),
            FontSize = 11, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#B3FFFFFF")), VerticalAlignment = VerticalAlignment.Center,
        });
        var pill = new Border
        {
            Background = new SolidColorBrush(Color.Parse(color)) { Opacity = 0.16 }, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2),
            Child = new TextBlock { Text = isNew ? T("NOVA RESPOSTA") : label, FontSize = 9.5, FontWeight = FontWeight.Black, LetterSpacing = 0.8, Foreground = new SolidColorBrush(Color.Parse(color)) },
        };
        Grid.SetColumn(pill, 1);
        head.Children.Add(pill);
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(head);
        body.Children.Add(new TextBlock { Text = r.GetProperty("texto").GetString(), FontSize = 12.5, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, MaxHeight = 90, TextTrimming = TextTrimming.CharacterEllipsis });
        if (answer.Length > 0)
            body.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#173DDC97")), BorderBrush = new SolidColorBrush(Color.Parse("#7EF0BD")),
                BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 9),
                Child = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = T("RESPOSTA DA EQUIPE") + (answerTs > 0 ? "  ·  " + Ago(answerTs) : ""), FontSize = 9.5, FontWeight = FontWeight.Black, LetterSpacing = 1.2, Foreground = new SolidColorBrush(Color.Parse("#7EF0BD")) },
                        new SelectableTextBlock { Text = answer, FontSize = 12.5, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap },
                    },
                },
            });
        return new Border
        {
            Background = new SolidColorBrush(Color.Parse(isNew ? "#1AFF2A6D" : "#0FFFFFFF")), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12),
            BorderBrush = new SolidColorBrush(Color.Parse(isNew ? "#66FF2A6D" : "#14FFFFFF")), BorderThickness = new Thickness(1),
            Child = body,
        };
    }

    /// <summary>Para as prévias: a aba de reportar (com 2 prints de exemplo) ou MEUS REPORTS com respostas.</summary>
    internal void DemoReportProblem(bool mine)
    {
        OpenPage(ReportsOverlay, OpenReports);
        if (!mine)
        {
            ShowReportsTab("new");
            ReportText.Text = "O jogo fecha uns 10 minutos depois de entrar no carro. Acontece sempre, com o DLSS ligado ou não.";
            ReportContact.Text = "ruffilo";
            if (Cover() is { } c)
                for (var i = 0; i < 2; i++)
                {
                    using var ms = new MemoryStream();
                    c.Save(ms);
                    AddReportPrint(ms.ToArray());
                }
            ReportSay(T("Quanto mais detalhe, mais rápido a gente resolve."), "#66FFFFFF");
            return;
        }
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var json = $$"""
        {"reportes":[
          {"id":42,"ts":{{now - 5400}},"port":"sixmoon","texto":"F4 aqui não está abrindo o mod menu, mas o F5 cria o carro e o F7 tira a polícia.","status":"aberto","resposta":"Valeu! O mod menu está ligado, só o desenho do F4 não aparece. Desliga o overlay do Discord e do MSI Afterburner e testa de novo.","resposta_ts":{{now - 1200}},"prints":2},
          {"id":37,"ts":{{now - 260000}},"port":"nvidia","texto":"Tela preta depois do logo, o som do jogo toca normal.","status":"resolvido","resposta":"Era o driver antigo: atualizado, resolveu.","resposta_ts":{{now - 200000}},"prints":1},
          {"id":51,"ts":{{now - 600}},"port":"foxhound","texto":"A geração de quadros não liga na minha RTX 5060.","status":"aberto","resposta":"","resposta_ts":null,"prints":0}]}
        """;
        using var doc = JsonDocument.Parse(json);
        _settings.ReportsSeenAt = now - 3000;
        ShowReportsTab("mine");
        RenderMyReports(doc.RootElement, markSeen: false);
    }
}
