using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace LauncherDoRafa;

public partial class MainWindow : Window
{
    private static readonly IBrush Pink = new SolidColorBrush(Color.Parse("#FF2A6D"));
    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#3DDC97"));
    private static readonly IBrush Yellow = new SolidColorBrush(Color.Parse("#FFD166"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#FF5C5C"));
    private const string PlayIcon = "M0,0 L14,8 L0,16 Z";
    private const string FolderIcon = "M0,2 C0,0.9 0.9,0 2,0 L6,0 L8,2 L14,2 C15.1,2 16,2.9 16,4 L16,11 C16,12.1 15.1,13 14,13 L2,13 C0.9,13 0,12.1 0,11 Z";
    private const string RetryIcon = "M8,0 A8,8 0 1 0 16,8 L14,8 A6,6 0 1 1 8,2 L8,5 L12,1 L8,-3 Z";

    private readonly Config _cfg = Config.Load();
    private readonly Settings _settings = Settings.Load();
    private readonly Updater _updater;
    private readonly SelfUpdater _selfUpdater;
    private readonly Dictionary<string, ComboBox> _settingsCombos = new();
    private readonly CancellationTokenSource _cts = new();
    private ReleaseInfo? _latest;
    private Func<Task>? _primaryAction;

    public MainWindow() : this(autoStart: true) { }

    public MainWindow(bool autoStart)
    {
        InitializeComponent();
        _updater = new Updater(_cfg);
        _selfUpdater = new SelfUpdater(_cfg);
        SelfUpdater.CleanupOld();
        LauncherVersion.Text = $"v{AppInfo.Version.ToString(3)}";
        BuildScenery();
        BuildSettingsPanel();

        TopBar.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        MinBtn.Click += (_, _) => WindowState = WindowState.Minimized;
        CloseBtn.Click += (_, _) => Close();
        ChangeFolderBtn.Click += async (_, _) => await PickFolderAsync();
        PrimaryBtn.Click += async (_, _) => { if (_primaryAction != null) await _primaryAction(); };
        Closing += (_, _) => _cts.Cancel();
        SettingsBtn.Click += (_, _) => OpenSettings();
        SettingsHintBtn.Click += (_, _) => OpenSettings();
        SettingsHintIcon.Data = ((Avalonia.Controls.Shapes.Path)SettingsBtn.Content!).Data; // a mesma engrenagem da barra de cima
        SettingsCloseBtn.Click += (_, _) => SettingsOverlay.IsVisible = false;
        SettingsCancelBtn.Click += (_, _) => SettingsOverlay.IsVisible = false;
        SettingsSaveBtn.Click += (_, _) => SaveSettings();
        SettingsResetBtn.Click += (_, _) => ResetSettings();
        ShortcutsBtn.IsVisible = Shortcuts.Supported;
        ShortcutsBtn.Click += (_, _) => OpenShortcuts(firstTime: false);
        ShortcutsCancelBtn.Click += (_, _) => CloseShortcuts();
        ShortcutsSaveBtn.Click += (_, _) => SaveShortcuts();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && ShortcutsOverlay.IsVisible) CloseShortcuts();
            else if (e.Key == Key.Escape && SettingsOverlay.IsVisible) SettingsOverlay.IsVisible = false;
            else if (e.Key == Key.F1) OpenSettings();
        };

        RefreshPath();
        if (autoStart) Opened += async (_, _) => await StartAsync();
    }

    // ------------------------------------------------------------------ fluxo

    private bool HasFolder => !string.IsNullOrWhiteSpace(_settings.GamePath) && Directory.Exists(_settings.GamePath);
    private InstallRecord? Installed => HasFolder ? _settings.InstalledFor(_settings.GamePath) : null;

    private bool HasGame => HasFolder && GameLocator.LooksLikeGameFolder(_cfg, _settings.GamePath);

    private async Task StartAsync()
    {
        if (await TrySelfUpdateAsync()) return;

        Shortcuts.Refresh();
        if (!_settings.ShortcutsAsked && Shortcuts.Supported) OpenShortcuts(firstTime: true);

        if (!HasFolder)
        {
            var found = await Task.Run(() => GameLocator.Detect(_cfg));
            if (found != null) { _settings.GamePath = found; _settings.Save(); }
        }
        RefreshPath();
        await CheckAndUpdateAsync();
    }

    private async Task CheckAndUpdateAsync()
    {
        SetBusy("Procurando atualizações...", indeterminate: true);
        try
        {
            _latest = await _updater.GetLatestAsync(_cts.Token);
            ShowRelease(_latest);
        }
        catch (OperationCanceledException) { return; }
        catch
        {
            _latest = null;
            ChangelogText.Text = "Não foi possível carregar as novidades.";
            if (HasFolder && ResolveLaunchExe() != null)
            {
                if (!await EnsureExtrasAsync()) return;
                SetReady("Sem conexão com o GitHub. Usando a versão instalada.", warn: true);
            }
            else
                SetError("Não foi possível conectar ao GitHub. Verifique sua internet.", CheckAndUpdateAsync);
            return;
        }

        if (!HasFolder) { SetNeedFolder(); return; }

        if (!await EnsureExtrasAsync()) return;
        if (!await EnsureTorrentsAsync()) return;

        if (IsUpToDate(_latest))
        {
            SetReady("Tudo certo! Você já está na versão mais recente.");
            return;
        }
        await InstallAsync();
    }

    /// <summary>Atualiza o próprio launcher. true = vai reabrir na versão nova (esta janela fecha).</summary>
    private async Task<bool> TrySelfUpdateAsync()
    {
        SetBusy("Conferindo se há um Launcher do Rafa mais novo...", indeterminate: true);
        try
        {
            var rel = await _selfUpdater.CheckAsync(_cts.Token);
            if (rel is null) return false;

            var progress = new Progress<(long done, long total)>(p =>
            {
                Progress.IsIndeterminate = false;
                Progress.Value = p.total > 0 ? p.done * 100.0 / p.total : 0;
                StatusText.Text = $"Atualizando o launcher para v{rel.Version.ToString(3)}  ·  {Mb(p.done)} de {Mb(p.total)} MB";
            });
            await _selfUpdater.ApplyAsync(rel, progress, _cts.Token);
            SetBusy($"Launcher atualizado para v{rel.Version.ToString(3)}. Reabrindo...", true);
            await Task.Delay(800);
            Close();
            return true;
        }
        catch (OperationCanceledException) { return true; }
        catch
        {
            // Sem internet, sem permissão na pasta etc.: segue com a versão atual.
            return false;
        }
    }

    private async Task InstallAsync()
    {
        if (_latest is null) { await CheckAndUpdateAsync(); return; }
        var rel = _latest;
        SetBusy($"Preparando {rel.Tag}...", indeterminate: true);

        var sw = Stopwatch.StartNew();
        var progress = new Progress<(long done, long total)>(p =>
        {
            Progress.IsIndeterminate = false;
            Progress.Value = p.total > 0 ? p.done * 100.0 / p.total : 0;
            var speed = p.done / Math.Max(sw.Elapsed.TotalSeconds, 0.1) / 1048576.0;
            StatusText.Text = $"Baixando {rel.Tag}  ·  {Mb(p.done)} de {Mb(p.total)} MB  ·  {speed:0.0} MB/s";
        });

        try
        {
            var exe = await _updater.InstallAsync(rel, _settings.GamePath, progress, _cts.Token);
            _settings.SetInstalled(_settings.GamePath, new InstallRecord { Tag = rel.Tag, Exe = exe, Size = rel.Asset.Size });
            _settings.Save();
            SetReady($"Atualizado para {rel.Tag}! Pronto para jogar.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (!rel.FromMirror && IsDownloadFailure(ex))
        {
            // Download da origem falhou: tenta o backup da mesma versão no repositório do launcher.
            var mirror = await _updater.GetMirrorOfAsync(rel.Tag, _cts.Token);
            if (mirror is null) { SetError($"Erro ao baixar: {ex.Message}", InstallAsync); return; }
            _latest = mirror;
            ShowRelease(mirror);
            await InstallAsync();
        }
        catch (UnauthorizedAccessException)
        {
            if (!Elevation.IsAdmin)
            {
                SetBusy("Essa pasta precisa de permissão de administrador. Confirme no aviso do Windows...", true);
                if (Elevation.RelaunchAsAdmin()) { Close(); return; }
            }
            SetError("Sem permissão para gravar na pasta do jogo.", InstallAsync);
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 32 or 33)
        {
            SetError("O programa está aberto. Feche-o e clique em tentar novamente.", InstallAsync);
        }
        catch (Exception ex)
        {
            SetError($"Erro ao atualizar: {ex.Message}", InstallAsync);
        }
    }

    /// <summary>
    /// Copia para a pasta do jogo os arquivos embutidos (pasta Extras) que ainda não estão lá.
    /// Retorna false se deu erro (a tela já fica mostrando o erro com "tentar novamente").
    /// </summary>
    private async Task<bool> EnsureExtrasAsync()
    {
        if (!HasFolder) return true;
        var dir = _settings.GamePath;
        var missing = ExtraFiles.Missing(dir);
        if (missing.Count == 0) return true;

        SetBusy(missing.Count == 1 ? $"Copiando {System.IO.Path.GetFileName(missing[0].RelPath)}..."
                                   : $"Copiando {missing.Count} arquivos extras...", indeterminate: true);
        try
        {
            await Task.Run(() => ExtraFiles.EnsureInstalled(dir), _cts.Token);
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (UnauthorizedAccessException)
        {
            if (!Elevation.IsAdmin)
            {
                SetBusy("Essa pasta precisa de permissão de administrador. Confirme no aviso do Windows...", true);
                if (Elevation.RelaunchAsAdmin()) { Close(); return false; }
            }
            SetError("Sem permissão para gravar na pasta do jogo.", CheckAndUpdateAsync);
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 32 or 33)
        {
            SetError("Um arquivo está em uso. Feche o programa e clique em tentar novamente.", CheckAndUpdateAsync);
        }
        catch (Exception ex)
        {
            SetError($"Erro ao copiar arquivos extras: {ex.Message}", CheckAndUpdateAsync);
        }
        return false;
    }

    private bool _torrentsSkipped;

    /// <summary>
    /// Baixa para a pasta do jogo os torrents embutidos (Extras/*.torrent, Extras/magnet.txt) que ainda faltam.
    /// O botão PULAR deixa para depois (continua de onde parou na próxima vez que abrir).
    /// Retorna false se deu erro (a tela já fica mostrando o erro com "tentar novamente").
    /// </summary>
    private async Task<bool> EnsureTorrentsAsync()
    {
        if (_torrentsSkipped || !HasGame || TorrentDownloads.Sources.Count == 0) return true;
        var dir = _settings.GamePath;
        var pending = TorrentDownloads.Pending(_settings, dir);
        if (pending.Count == 0) return true;

        using var skip = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        SetBusy("Conectando para baixar os mods e pacotes...", indeterminate: true);
        SetPrimary("PULAR", PlayIcon, () => { _torrentsSkipped = true; skip.Cancel(); return Task.CompletedTask; });

        var progress = new Progress<TorrentProgress>(p =>
        {
            var name = p.Count > 1 ? $"{p.Name} ({p.Index}/{p.Count})" : p.Name;
            if (!p.HasMetadata)
            {
                Progress.IsIndeterminate = true;
                StatusText.Text = $"Buscando informações de {name}  ·  {p.Peers} fontes";
                return;
            }
            Progress.IsIndeterminate = false;
            Progress.Value = p.Percent;
            var speed = p.BytesPerSecond / 1048576.0;
            StatusText.Text = p.Peers == 0 && p.BytesPerSecond == 0
                ? $"Baixando {name}  ·  {p.Percent:0}%  ·  procurando fontes..."
                : $"Baixando {name}  ·  {p.Percent:0}%  ·  {Gb(p.Done)} de {Gb(p.Total)}  ·  {speed:0.0} MB/s  ·  {p.Peers} fontes";
        });

        try
        {
            await TorrentDownloads.DownloadAsync(_settings, dir, pending, progress, skip.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return !_cts.IsCancellationRequested; // PULAR: segue o fluxo; fechando a janela: para
        }
        catch (UnauthorizedAccessException)
        {
            if (!Elevation.IsAdmin)
            {
                SetBusy("Essa pasta precisa de permissão de administrador. Confirme no aviso do Windows...", true);
                if (Elevation.RelaunchAsAdmin()) { Close(); return false; }
            }
            SetError("Sem permissão para gravar na pasta do jogo.", CheckAndUpdateAsync);
        }
        catch (Exception ex)
        {
            SetError($"Erro ao baixar os mods: {ex.Message}", CheckAndUpdateAsync);
        }
        return false;
    }

    private static string Gb(long bytes) => bytes >= 1L << 30
        ? (bytes / 1073741824.0).ToString("0.00", CultureInfo.InvariantCulture) + " GB"
        : (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";

    private async Task LaunchAsync()
    {
        if (!HasGame) { SetNeedGame(); return; }
        if (!await EnsureExtrasAsync()) return;
        var exe = ResolveLaunchExe();
        if (exe is null) { SetError("Não encontramos o executável instalado.", InstallAsync); return; }
        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(exe)! });
            SetBusy("Iniciando... bom jogo!", true);
            await Task.Delay(1200);
            Close();
        }
        catch (Exception ex)
        {
            SetError($"Não foi possível abrir: {ex.Message}", LaunchAsync);
        }
    }

    /// <summary>
    /// Atualizado = mesma versão registrada E o arquivo do Victory ainda está na pasta com o tamanho certo
    /// (se alguém apagou ou trocou por um exe antigo na mão, baixa de novo).
    /// </summary>
    private bool IsUpToDate(ReleaseInfo latest)
    {
        var rec = Installed;
        if (rec is null || rec.Tag != latest.Tag || ResolveLaunchExe() is null) return false;

        if (latest.Asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && latest.Asset.Size > 0)
        {
            var file = System.IO.Path.Combine(_settings.GamePath, latest.Asset.Name);
            if (!File.Exists(file) || new FileInfo(file).Length != latest.Asset.Size) return false;
        }
        return true;
    }

    private string? ResolveLaunchExe()
    {
        if (!HasFolder) return null;
        var rel = !string.IsNullOrWhiteSpace(_cfg.LaunchExe) ? _cfg.LaunchExe : Installed?.Exe;
        if (string.IsNullOrWhiteSpace(rel)) return null;
        var full = System.IO.Path.Combine(_settings.GamePath, rel);
        return File.Exists(full) ? full : null;
    }

    private async Task PickFolderAsync()
    {
        IStorageFolder? start = null;
        if (HasFolder) start = await StorageProvider.TryGetFolderFromPathAsync(_settings.GamePath);

        var result = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Selecione a pasta onde o jogo está instalado",
            AllowMultiple = false,
            SuggestedStartLocation = start
        });
        var path = result.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;

        // Escolheu a pasta de cima (ex.: F:\)? Procura o build logo abaixo.
        var below = await Task.Run(() => GameLocator.FindBelow(_cfg, path));
        if (below != null) path = below;

        _settings.GamePath = path;
        _settings.Save();
        RefreshPath();
        await CheckAndUpdateAsync();
    }

    // ------------------------------------------------------------------ UI

    private void RefreshPath()
    {
        PathText.Text = HasFolder ? _settings.GamePath : "Nenhuma pasta selecionada";
        PathText.Foreground = HasFolder ? Brushes.White : new SolidColorBrush(Color.Parse("#80FFFFFF"));
        ToolTip.SetTip(PathText, HasFolder ? _settings.GamePath : null);
        PathHint.IsVisible = HasFolder && !HasGame;
        VersionInstalled.Text = Installed?.Tag is { Length: > 0 } t ? t : "—";
    }

    private void ShowRelease(ReleaseInfo rel)
    {
        VersionLatest.Text = rel.Tag;
        ChangelogTitle.Text = rel.FromMirror ? $"NOVIDADES  ·  {rel.Tag}  ·  BACKUP" : $"NOVIDADES  ·  {rel.Tag}";
        ChangelogDate.Text = rel.Published?.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "";
        var notes = CleanMarkdown(rel.Notes);
        ChangelogText.Text = string.IsNullOrWhiteSpace(notes) ? "Sem notas para esta versão." : notes;
    }

    private void SetPrimary(string text, string icon, Func<Task>? action, bool enabled = true)
    {
        PrimaryText.Text = text;
        PrimaryIcon.Data = Geometry.Parse(icon);
        PrimaryIcon.IsVisible = enabled;
        _primaryAction = action;
        PrimaryBtn.IsEnabled = enabled;
    }

    private void SetStatus(string text, IBrush dot)
    {
        StatusText.Text = text;
        StatusDot.Fill = dot;
    }

    private void SetBusy(string text, bool indeterminate)
    {
        SetStatus(text, Pink);
        Progress.IsVisible = true;
        Progress.IsIndeterminate = indeterminate;
        Progress.Value = 0;
        ChangeFolderBtn.IsEnabled = false;
        SetPrimary("AGUARDE", PlayIcon, null, enabled: false);
    }

    private void SetReady(string text, bool warn = false)
    {
        if (!HasGame) { SetNeedGame(); return; }
        SetStatus(text, warn ? Yellow : Green);
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        RefreshPath();
        SetPrimary("JOGAR", PlayIcon, LaunchAsync);
    }

    private void SetNeedFolder()
    {
        SetStatus("Selecione a pasta onde o Victory deve ficar para começar.", Yellow);
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        SetPrimary("ESCOLHER PASTA", FolderIcon, PickFolderAsync);
    }

    private static bool IsDownloadFailure(Exception ex) =>
        ex is HttpRequestException
        || ex is IOException io && (io.HResult & 0xFFFF) is not (32 or 33) && ex is not UnauthorizedAccessException;

    /// <summary>O Victory está na pasta, mas falta o jogo (o dump de cada um, que o launcher não fornece).</summary>
    private void SetNeedGame()
    {
        SetStatus("Victory pronto. Falta só apontar a pasta com o seu dump do jogo.", Yellow);
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        RefreshPath();
        SetPrimary("ESCOLHER PASTA", FolderIcon, PickFolderAsync);
    }

    // ------------------------------------------------------------------ configurações (as do F1)

    private void BuildSettingsPanel()
    {
        var help = new SolidColorBrush(Color.Parse("#8CFFFFFF"));
        foreach (var opt in VictorySettings.Options)
        {
            var combo = new ComboBox
            {
                ItemsSource = opt.Values.Select(v => v.Label).ToList(),
                Width = 210, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12, Tag = opt
            };
            combo.SelectionChanged += (_, _) => { SettingsNote.Text = ""; UpdateSettingsVisibility(); };
            _settingsCombos[opt.Var] = combo;

            var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            text.Children.Add(new TextBlock { Text = opt.Label, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White });
            if (opt.Help.Length > 0)
                text.Children.Add(new TextBlock { Text = opt.Help, FontSize = 10.5, Foreground = help, TextWrapping = TextWrapping.Wrap });

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Tag = opt };
            row.Children.Add(text);
            Grid.SetColumn(combo, 1);
            row.Children.Add(combo);
            SettingsList.Children.Add(row);
        }
    }

    private void OpenSettings()
    {
        var current = VictorySettings.Current();
        foreach (var (key, combo) in _settingsCombos)
        {
            var opt = (VictoryOption)combo.Tag!;
            combo.SelectedIndex = Math.Max(0, Array.FindIndex(opt.Values, v => v.Value == current[key]));
        }
        SettingsNote.Text = "";
        UpdateSettingsVisibility();
        SettingsOverlay.IsVisible = true;
    }

    private Dictionary<string, string> SelectedSettings() =>
        _settingsCombos.ToDictionary(p => p.Key,
            p => ((VictoryOption)p.Value.Tag!).Values[Math.Max(0, p.Value.SelectedIndex)].Value);

    private void UpdateSettingsVisibility()
    {
        if (_settingsCombos.Count < VictorySettings.Options.Length) return;
        var sel = SelectedSettings();
        foreach (var row in SettingsList.Children.OfType<Grid>())
        {
            var opt = (VictoryOption)row.Tag!;
            row.IsVisible = opt.OnlyWhenVar is null || sel.GetValueOrDefault(opt.OnlyWhenVar) == opt.OnlyWhenValue;
        }
    }

    private void SaveSettings()
    {
        try
        {
            VictorySettings.Save(SelectedSettings());
            SettingsNote.Foreground = Green;
            SettingsNote.Text = "Salvo. Vale no próximo início do jogo.";
        }
        catch (Exception ex)
        {
            SettingsNote.Foreground = Red;
            SettingsNote.Text = $"Não deu para salvar: {ex.Message}";
        }
    }

    private void ResetSettings()
    {
        try
        {
            VictorySettings.Reset();
            OpenSettings();
            SettingsNote.Foreground = Green;
            SettingsNote.Text = "Tudo de volta ao padrão do Victory.";
        }
        catch (Exception ex)
        {
            SettingsNote.Foreground = Red;
            SettingsNote.Text = $"Não deu para restaurar: {ex.Message}";
        }
    }

    // ------------------------------------------------------------------ atalhos

    /// <summary>Na primeira vez as duas opções já vêm marcadas; depois mostram o que existe de fato.</summary>
    private void OpenShortcuts(bool firstTime)
    {
        ShortcutDesktopCheck.IsChecked = firstTime || Shortcuts.Exists(ShortcutPlace.Desktop);
        ShortcutStartCheck.IsChecked = firstTime || Shortcuts.Exists(ShortcutPlace.StartMenu);
        ShortcutsCancelBtn.Content = firstTime ? "AGORA NÃO" : "FECHAR";
        ShortcutsNote.Text = "";
        ShortcutsOverlay.IsVisible = true;
    }

    /// <summary>Fechar sem salvar também conta como respondido: não pergunta de novo.</summary>
    private void CloseShortcuts()
    {
        ShortcutsOverlay.IsVisible = false;
        if (_settings.ShortcutsAsked) return;
        _settings.ShortcutsAsked = true;
        _settings.Save();
    }

    private void SaveShortcuts()
    {
        try
        {
            Shortcuts.Set(ShortcutPlace.Desktop, ShortcutDesktopCheck.IsChecked == true);
            Shortcuts.Set(ShortcutPlace.StartMenu, ShortcutStartCheck.IsChecked == true);
            CloseShortcuts();
        }
        catch (Exception ex)
        {
            ShortcutsNote.Foreground = Red;
            ShortcutsNote.Text = $"Não deu para criar o atalho: {ex.Message}";
        }
    }

    private void SetError(string text, Func<Task> retry)
    {
        SetStatus(text, Red);
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        RefreshPath();
        SetPrimary("TENTAR NOVAMENTE", RetryIcon, retry);
    }

    private static string Mb(long bytes) => (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture);

    private static string CleanMarkdown(string md)
    {
        if (string.IsNullOrWhiteSpace(md)) return "";
        var sb = new StringBuilder();
        foreach (var raw in md.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            line = Regex.Replace(line, @"^#{1,6}\s*", "");
            line = Regex.Replace(line, @"^[-*+]\s+", "•  ");
            line = Regex.Replace(line, @"\*\*(.+?)\*\*|__(.+?)__", "$1$2");
            line = Regex.Replace(line, @"\[(.+?)\]\((.+?)\)", "$1");
            line = line.Replace("`", "");
            sb.AppendLine(line);
        }
        return Regex.Replace(sb.ToString().Trim(), @"\n{3,}", "\n\n");
    }

    // ------------------------------------------------------------------ cenário

    private void BuildScenery()
    {
        var rnd = new Random(7);

        // estrelas
        for (var i = 0; i < 90; i++)
        {
            var size = 0.8 + rnd.NextDouble() * 1.8;
            var star = new Ellipse
            {
                Width = size, Height = size, Fill = Brushes.White,
                Opacity = 0.15 + rnd.NextDouble() * 0.75
            };
            Canvas.SetLeft(star, rnd.NextDouble() * 980);
            Canvas.SetTop(star, rnd.NextDouble() * 230);
            StarsLayer.Children.Add(star);
        }

        // skyline (prédios + janelinhas acesas)
        const double horizon = 380;
        var building = new SolidColorBrush(Color.Parse("#260A40"));
        var windowColors = new[] { "#FFD166", "#FF7AA2", "#7AE2FF" };
        double x = 440;
        while (x < 980)
        {
            var w = 12 + rnd.Next(18);
            var h = 10 + rnd.Next(42);
            if (rnd.NextDouble() < 0.18) h += 30 + rnd.Next(40);
            AddRect(CityLights, x, horizon - h, w, h, building, 1);
            if (h > 55 && rnd.NextDouble() < 0.6)
                AddRect(CityLights, x + w / 2.0 - 1, horizon - h - 14, 2, 14, building, 1);
            for (var k = 0; k < h / 7; k++)
            {
                if (rnd.NextDouble() > 0.4) continue;
                var c = new SolidColorBrush(Color.Parse(windowColors[rnd.Next(windowColors.Length)]));
                AddRect(CityLights, x + 3 + rnd.Next(Math.Max(1, w - 6)), horizon - h + 5 + rnd.Next(Math.Max(1, h - 8)),
                        2, 2, c, 0.35 + rnd.NextDouble() * 0.5);
            }
            x += w + rnd.Next(3);
        }

        // reflexo do sol no mar
        for (var i = 0; i < 14; i++)
        {
            var width = 250 - i * 15 + rnd.Next(20);
            var line = new Rectangle
            {
                Width = width, Height = 2 + i * 0.3,
                Fill = new SolidColorBrush(Color.Parse(i < 5 ? "#FFB36B" : "#FF6B9D")),
                Opacity = 0.6 - i * 0.04,
                RadiusX = 2, RadiusY = 2
            };
            Canvas.SetLeft(line, 720 - width / 2.0 + rnd.Next(-8, 8));
            Canvas.SetTop(line, horizon + 6 + i * 4 + i * i * 0.9);
            ReflectLayer.Children.Add(line);
        }
    }

    private static void AddRect(Canvas canvas, double x, double y, double w, double h, IBrush fill, double opacity)
    {
        var r = new Rectangle { Width = w, Height = h, Fill = fill, Opacity = opacity };
        Canvas.SetLeft(r, x);
        Canvas.SetTop(r, y);
        canvas.Children.Add(r);
    }

    // ------------------------------------------------------------------ prévia (usado só para gerar screenshots)

    public void DemoState(string state)
    {
        _settings.GamePath = "";
        var rel = new ReleaseInfo("v2026.11.28.01", "Victory NVIDIA",
            "## Novidades (exemplo)\n- Menu **F1** com mais opções\n- Correções na água\n- Ajustes de geração de quadros",
            DateTimeOffset.Now, new ReleaseAsset("victory.exe", "", 0));
        _latest = rel;
        ShowRelease(rel);
        PathHint.IsVisible = false;
        PathText.Foreground = Brushes.White;
        PathText.Text = @"D:\Jogos\MeuBuild";
        switch (state)
        {
            case "download":
                VersionInstalled.Text = "v2026.11.27.6";
                SetBusy("", false);
                Progress.Value = 62;
                StatusText.Text = "Baixando v2026.11.28.01  ·  6.9 de 11.1 MB  ·  8.4 MB/s";
                break;
            case "nogame":
                VersionInstalled.Text = "v2026.11.28.01";
                PathHint.IsVisible = true;
                SetStatus("Victory pronto. Falta só apontar a pasta com o seu dump do jogo.", Yellow);
                Progress.IsVisible = false;
                SetPrimary("ESCOLHER PASTA", FolderIcon, null);
                break;
            case "settings":
                VersionInstalled.Text = "v2026.11.28.01";
                SetStatus("Tudo certo! Você já está na versão mais recente.", Green);
                Progress.IsVisible = false;
                SetPrimary("JOGAR", PlayIcon, null);
                OpenSettings();
                break;
            case "shortcuts":
                VersionInstalled.Text = "v2026.11.28.01";
                SetStatus("Tudo certo! Você já está na versão mais recente.", Green);
                Progress.IsVisible = false;
                SetPrimary("JOGAR", PlayIcon, null);
                OpenShortcuts(firstTime: true);
                break;
            case "folder":
                PathText.Text = "Nenhuma pasta selecionada";
                PathText.Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF"));
                VersionInstalled.Text = "—";
                SetNeedFolder();
                break;
            default:
                VersionInstalled.Text = "v2026.11.28.01";
                SetStatus("Tudo certo! Você já está na versão mais recente.", Green);
                Progress.IsVisible = false;
                SetPrimary("JOGAR", PlayIcon, null);
                break;
        }
    }
}
