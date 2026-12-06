using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
    private readonly Updater _sixmoon;
    private readonly Updater _donnie;
    private readonly Updater _darner;
    private readonly Updater _coolfox;
    private readonly Updater _foxhound;
    private readonly Updater _vamd;
    private readonly Updater _donnieAmd;
    private readonly Updater _mandy;
    private readonly Updater _jaxeNv;
    private readonly Updater _scarlett;
    private readonly Updater _revictory;
    private readonly Updater _oldwolf;
    private readonly Updater _belobug;
    private readonly Updater _larp;
    private readonly Updater _larpAmd;
    private readonly Updater _sandbar;
    private readonly Updater _minivi;
    private readonly Updater _turing;
    private readonly Updater _leila;
    private readonly Updater _whipAmd, _whipNv;
    private readonly XmemUpdater _xmem = new();
    private readonly XenUpdater _xen;
    private readonly SelfUpdater _selfUpdater;
    private readonly Dictionary<string, ComboBox> _settingsCombos = new();
    private readonly CancellationTokenSource _cts = new();
    private ReleaseInfo? _latest;
    private Func<Task>? _primaryAction;

    public MainWindow() : this(autoStart: true) { }

    /// <summary>Ligado pela prévia (imagens e verificador de layout): a janela não lê nem grava as preferências de tamanho.</summary>
    public static bool PreviewMode { get; set; }

    private bool _closed;

    public MainWindow(bool autoStart)
    {
        Tr.Init(_settings.Language);
        PortData.Apply(_settings); // pasta de dados do Victory/sixmoon escolhida em PASTAS (VICTORY_HOME / SIXMOON_HOME)
        if (!PreviewMode) _ = FixBadSaveDirsAsync(); // pasta do jogo escolhida como a dos saves: volta à automática
        _settings.MigrateSaveSourceDir(Sixmoon.Home); // pasta dos saves escolhida à mão: agora uma por port
        InitializeComponent();
        Tr.Apply(this);
        _updater = new Updater(_cfg, PortSource.Victory(_cfg));
        _sixmoon = new Updater(_cfg, PortSource.Sixmoon(_cfg));
        _donnie = new Updater(_cfg, PortSource.Donnie(_cfg));
        _darner = new Updater(_cfg, PortSource.Darner(_cfg));
        _coolfox = new Updater(_cfg, PortSource.CoolFox(_cfg));
        _foxhound = new Updater(_cfg, PortSource.Foxhound(_cfg));
        _vamd = new Updater(_cfg, PortSource.Vamd(_cfg));
        _donnieAmd = new Updater(_cfg, PortSource.DonnieAmd(_cfg));
        _mandy = new Updater(_cfg, PortSource.Mandy(_cfg));
        _jaxeNv = new Updater(_cfg, PortSource.JaxeNv(_cfg));
        _scarlett = new Updater(_cfg, PortSource.Scarlett(_cfg));
        _revictory = new Updater(_cfg, PortSource.ReVictory(_cfg));
        _oldwolf = new Updater(_cfg, PortSource.OldWolf(_cfg));
        _belobug = new Updater(_cfg, PortSource.Belobug(_cfg));
        _larp = new Updater(_cfg, PortSource.Larp(_cfg));
        _larpAmd = new Updater(_cfg, PortSource.LarpAmd(_cfg));
        _sandbar = new Updater(_cfg, PortSource.SandBar(_cfg));
        _minivi = new Updater(_cfg, PortSource.MiniVi(_cfg));
        _turing = new Updater(_cfg, PortSource.Turing(_cfg));
        _leila = new Updater(_cfg, PortSource.Leila(_cfg));
        _whipAmd = new Updater(_cfg, PortSource.WhipAmd(_cfg));
        _whipNv = new Updater(_cfg, PortSource.WhipNv(_cfg));
        _xen = new XenUpdater(_cfg);
        // no Linux só o VIctory xmem roda (os outros são programas de Windows); no Windows ele não aparece
        // o que o launcher já conferiu da placa (mesh shaders), para os avisos de erro (GpuInfo lê o DXGI: fora da tela)
        if (!PreviewMode)
            _ = Task.Run(() => ErrorReports.GpuMeshChecked = _settings.MeshShaderChecks.TryGetValue(GpuInfo.Current, out var hasMesh) ? (hasMesh ? "1" : "0") : null);
        if (!PreviewMode && (Xmem.Available ? _settings.Gpu != "xmem" : _settings.Gpu == "xmem")) { _settings.Gpu = Xmem.Available ? "xmem" : SuggestedGpu() ?? "nvidia"; _settings.Save(); }
        if (_settings.Gpu is not ("nvidia" or "amd" or "sixmoon" or Donnie.Key or Donnie.AmdKey or Darner.Key or "coolfox" or "foxhound" or "vamd" or "mandy" or JaxeNvidia.Key or "scarlett" or "revictory" or OldWolf.Key or Belobug.Key or Larp.Key or Larp.AmdKey or SandBar.Key or MiniVi.Key or Turing.Key or Leila.Key or Whiplash.AmdKey or Whiplash.NvidiaKey or "xmem"))
        {
            // primeira vez: sugere pela placa (dá para trocar no seletor NVIDIA | AMD)
            _settings.Gpu = SuggestedGpu() ?? "nvidia";
            _settings.Save();
        }
        _selfUpdater = new SelfUpdater(_cfg);
        SelfUpdater.CleanupOld();
        LauncherVersion.Text = $"v{AppInfo.Version.ToString(3)}";
        BuildScenery();
        BuildSettingsPanel();
        VendorNvidiaBtn.Click += async (_, _) => await SwitchVendorAsync("nvidia");
        VendorAmdBtn.Click += async (_, _) => await SwitchVendorAsync("amd");
        VendorSixmoonBtn.Click += async (_, _) => await SwitchVendorAsync("sixmoon");
        VendorDonnieBtn.Click += async (_, _) => await SwitchVendorAsync(DonnieTarget()); // o NVIDIA ou o AMD (a troca da página dele)
        WireDonnieFlavor();
        VendorDarnerBtn.Click += async (_, _) => await SwitchVendorAsync(Darner.Key);
        SidebarVendorBtn.Click += (_, _) => CycleSidebarVendor();
        VendorCoolFoxBtn.Click += async (_, _) => await SwitchVendorAsync("coolfox");
        VendorFoxhoundBtn.Click += async (_, _) => await SwitchVendorAsync("foxhound");
        VendorVamdBtn.Click += async (_, _) => await SwitchVendorAsync("vamd");
        VendorMandyBtn.Click += async (_, _) => await SwitchVendorAsync("mandy");
        VendorJaxeNvBtn.Click += async (_, _) => await SwitchVendorAsync(JaxeNvidia.Key);
        VendorScarlettBtn.Click += async (_, _) => await SwitchVendorAsync("scarlett");
        VendorReVictoryBtn.Click += async (_, _) => await SwitchVendorAsync("revictory");
        VendorOldWolfBtn.Click += async (_, _) => await SwitchVendorAsync(OldWolf.Key);
        VendorBelobugBtn.Click += async (_, _) => await SwitchVendorAsync(Belobug.Key);
        VendorLarpBtn.Click += async (_, _) => await SwitchVendorAsync(Larp.Key);
        VendorLarpAmdBtn.Click += async (_, _) => await SwitchVendorAsync(Larp.AmdKey);
        VendorSandBarBtn.Click += async (_, _) => await SwitchVendorAsync(SandBar.Key);
        VendorMiniViBtn.Click += async (_, _) => await SwitchVendorAsync(MiniVi.Key);
        VendorTuringBtn.Click += async (_, _) => await SwitchVendorAsync(Turing.Key);
        VendorLeilaBtn.Click += async (_, _) => await SwitchVendorAsync(Leila.Key);
        VendorWhipAmdBtn.Click += async (_, _) => await SwitchVendorAsync(Whiplash.AmdKey);
        VendorWhipNvBtn.Click += async (_, _) => await SwitchVendorAsync(Whiplash.NvidiaKey);
        VendorXmemBtn.Click += async (_, _) => await SwitchVendorAsync("xmem");
        ApplyVendorUi();

        TopBar.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        MinBtn.Click += (_, _) => WindowState = WindowState.Minimized;
        SetupWindowSizing(remember: !PreviewMode); // a prévia não lê nem grava o tamanho da janela
        SetupGamepad();
        SetupChecks();
        ModMenu.SetForNextLaunch(false); // o port só liga o mod menu no JOGAR COM MOD MENU
        // a chavinha do MOD MENU: lembra a escolha; ligada, o JOGAR abre com o mod menu
        ModToggle.IsChecked = _settings.ModMenuOn;
        InitModEngine();
        ModPlayBtn.BorderBrush = new SolidColorBrush(Color.Parse(_settings.ModMenuOn ? "#FF2A6D" : "#38FFFFFF"));
        ModToggle.IsCheckedChanged += (_, _) =>
        {
            _settings.ModMenuOn = ModToggle.IsChecked == true;
            _settings.Save();
            ModPlayBtn.BorderBrush = new SolidColorBrush(Color.Parse(_settings.ModMenuOn ? "#FF2A6D" : "#38FFFFFF"));
            if (_primaryIsPlay) SetStatus(_settings.ModMenuOn ? T("Mod menu ligado: o JOGAR abre com ele (no jogo, F4 ou RB + seta esquerda).")
                                                              : T("Mod menu desligado: o JOGAR abre o jogo normal."), Green);
        };
        // a versão mais estável para o mod menu (pelos dados): usar e jogar, ou jogar com a instalada (não pergunta mais)
        ModVersionUseBtn.Click += async (_, _) =>
        {
            ModVersionOverlay.IsVisible = false;
            if (_modVersion is not { } adv) return;
            await ChooseVersionAsync(adv.Best); // fixa e instala (VERSÕES volta para a mais recente quando quiser)
            if (Installed?.Tag == adv.Best) await LaunchAsync(withMods: true, skipVersionCheck: true);
        };
        ModVersionKeepBtn.Click += async (_, _) =>
        {
            ModVersionOverlay.IsVisible = false;
            if (_modVersion is { } adv && Installed?.Tag is { } mine) { _settings.AdviceDismissed.Add($"mod|{adv.Port}|{mine}|{adv.Best}"); _settings.Save(); }
            await LaunchAsync(withMods: true, skipVersionCheck: true);
        };
        ModVersionCloseBtn.Click += (_, _) => ModVersionOverlay.IsVisible = false;
        if (!PreviewMode) _ = CheckModMenuAsync();
        CloseBtn.Click += (_, _) => RequestClose();
        Program.BringBack = BringBack;
        Closed += (_, _) =>
        {
            _closed = true;
            if (Program.BringBack == BringBack) Program.BringBack = null; // a próxima janela (troca de idioma) põe a dela
        };
        GitHub.CleanOldPartials();
        ChangeFolderBtn.Click += async (_, _) => await PickFolderAsync();
        PrimaryBtn.Click += async (_, _) => { if (_primaryAction != null) await _primaryAction(); };
        Closing += OnClosing;
        SettingsBtn.Click += (_, _) => OpenSettings();
        SettingsHintBtn.Click += (_, _) => OpenSettings();
        SettingsHintIcon.Data = ((Avalonia.Controls.Shapes.Path)SettingsBtn.Content!).Data; // a mesma engrenagem da barra de cima
        SettingsCloseBtn.Click += (_, _) => CloseSettings();
        SettingsSaveBtn.Click += (_, _) => CloseSettings();
        SettingsResetBtn.Click += (_, _) => ResetSettings();
        ShortcutsBtn.IsVisible = Shortcuts.Supported;
        ShortcutsBtn.Click += (_, _) => OpenShortcuts(firstTime: false);
        ShortcutsCancelBtn.Click += (_, _) => CloseShortcuts();
        ShortcutsSaveBtn.Click += (_, _) => SaveShortcuts();
        ModsBtn.Click += (_, _) => OpenPage(ModsOverlay, OpenMods);
        ModsCloseBtn.Click += (_, _) => ModsOverlay.IsVisible = false;
        ModsDlCloseBtn.Click += (_, _) => ModsOverlay.IsVisible = false;
        ModsHideBtn.Click += (_, _) => ModsOverlay.IsVisible = false;
        ModsSkipBtn.Click += (_, _) => SkipMods();
        ModsDownloadBtn.Click += (_, _) => StartMods(_modsPath);
        ModsPathBtn.Click += async (_, _) => await PickModsFolderAsync();
        ModsExternalBtn.Click += async (_, _) => await OpenModsExternalAsync();
        ModsVerifyBtn.Click += async (_, _) => await VerifyModsExternalAsync();
        ModsPauseBtn.Click += (_, _) => PauseOrResumeMods();
        ModsOpenFolderBtn.Click += (_, _) => OpenFolder(_modsPath);
        BuildLanguageMenu();
        StartControllerWatch();
        BuildStars();
        BuildPortCards(); // a lista dos ports na barra lateral e o banner do port (MainWindow.PortPage)
        NavSavesBtn.Click += (_, _) => OpenPage(SavesOverlay, OpenSaves);
        NavFoldersBtn.Click += (_, _) => OpenPage(FoldersOverlay, OpenFolders);
        NavReportsBtn.Click += (_, _) => OpenPage(ReportsOverlay, OpenReports);
        InitStarsNag();
        InitLibrary();
        InitReportProblem();
        InitPages();
        InitAfterGame();
        InitConsole();
        InitDonate();
        InitDonateNudge();
        InitMural();
        InitVideos();
        ShowLibrary(); // a primeira tela é a biblioteca
        ReportsCloseBtn.Click += (_, _) => ReportsOverlay.IsVisible = false;
        ReportsDoneBtn.Click += (_, _) => ReportsOverlay.IsVisible = false;
        NavSettingsBtn.Click += (_, _) => OpenSettings();
        IntroOverlay.PointerPressed += (_, e) => { if (e.Source is not Button && !IsInside<Button>(e.Source)) EndIntro(); };
        IntroSoundBtn.Click += (_, _) =>
        {
            _settings.IntroSound = !_settings.IntroSound;
            _settings.Save();
            if (_settings.IntroSound) SirenSound.Play(Math.Max(0.5, IntroLength - (DateTime.Now - _introStart).TotalSeconds));
            else SirenSound.Stop();
            IntroSoundBtn.Content = _settings.IntroSound ? T("SEM SOM") : T("COM SOM");
        };
        IntroSkipAlways.Click += (_, _) => { _settings.IntroEnabled = false; _settings.Save(); EndIntro(); };
        AddHandler(KeyDownEvent, (_, e) => { if (IntroOverlay.IsVisible) { EndIntro(); e.Handled = true; } },
            Avalonia.Interactivity.RoutingStrategies.Tunnel);
        NoticeOkBtn.Click += (_, _) => AcceptNotice();
        NoticeVersion.Text = $"Launcher do Rafa v{AppInfo.Version.ToString(3)}";
        SavesBtn.Click += (_, _) => OpenPage(SavesOverlay, OpenSaves);
        FoldersBtn.Click += (_, _) => OpenPage(FoldersOverlay, OpenFolders);
        SetupEasterEgg();
        WhatsNewOkBtn.Click += (_, _) => WhatsNewOverlay.IsVisible = false;
        VersionsBtn.Click += async (_, _) => await OpenVersionsAsync();
        DiscordBtn.Click += (_, _) => OpenUrl(_cfg.DiscordInvite);
        // a faixa da Tropa do Juvitando em cima do sol: clicar abre o canal dele no YouTube
        JuvitandoBanner.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Left) OpenUrl(JuvitandoUrl); };
        if (_settings.InstallId.Length != 32) { _settings.InstallId = Guid.NewGuid().ToString("N"); _settings.Save(); }
        StartOnline();
        Closed += (_, _) => { if (Online.Enabled(_cfg) && _settings.InstallId.Length > 0) Online.Bye(_cfg, _settings.InstallId); };
        ErrorReportsCheck.IsChecked = _settings.SendErrorReports;
        HideConsolesCheck.IsChecked = _settings.HideConsoleWindows;
        HideConsolesCheck.IsCheckedChanged += (_, _) => { _settings.HideConsoleWindows = HideConsolesCheck.IsChecked == true; _settings.Save(); };
        ErrorReportsCheck.IsCheckedChanged += (_, _) =>
        {
            _settings.SendErrorReports = ErrorReportsCheck.IsChecked == true;
            _settings.Save();
        };
        SetupChannelPicker();
        VersionsCloseBtn.Click += (_, _) => VersionsOverlay.IsVisible = false;
        VersionsLatestBtn.Click += async (_, _) => await ChooseVersionAsync(null);
        LauncherVersion.PointerPressed += (_, e) => { e.Handled = true; OpenWhatsNew(Changelog.All().Take(6).ToList(), updated: false); };
        ReadySaveTipUseBtn.Click += async (_, _) => await UseReadySaveFromTipAsync();
        SavesAllPortsBtn.Click += async (_, _) => await ReadySaveToOtherPortsAsync();
        ReadySaveTipHideBtn.Click += (_, _) => HideReadySaveTip();
        SetupPortSaveTip();
        StreamlineTipUseBtn.Click += async (_, _) => await InstallStreamlineAsync();
        StreamlineTipHideBtn.Click += (_, _) =>
        {
            _settings.AdviceDismissed.Add("streamline");
            _settings.Save();
            StreamlineTip.IsVisible = false;
            SetStatus(T("Ok! Sem o Streamline o foxhound roda sem DLSS."), Green);
        };
        InstallPickBtn.Click += async (_, _) => await PickInstallFolderAsync();
        InstallLaterBtn.Click += (_, _) => CloseInstall();
        InstallBtn.Click += async (_, _) => await RunInstallAsync();
        FoldersCloseBtn.Click += (_, _) => CloseFolders();
        FoldersDoneBtn.Click += (_, _) => CloseFolders();
        SavesCloseBtn.Click += (_, _) => SavesOverlay.IsVisible = false;
        SavesDoneBtn.Click += (_, _) => SavesOverlay.IsVisible = false;
        SavesNowBtn.Click += async (_, _) => await BackupNowAsync();
        SavesImportBtn.Click += (_, _) =>
        {
            SavesImportChoice.IsVisible = !SavesImportChoice.IsVisible;
            SavesNote.Foreground = new SolidColorBrush(Color.Parse("#B3FFFFFF"));
            SavesNote.Text = SavesImportChoice.IsVisible ? T("De onde vem o save? Um .zip que mandaram, ou a pasta do save de outro PC ou launcher (pode ser a pasta \"data\" inteira: o launcher acha o save dentro).") : "";
        };
        SavesImportZipBtn.Click += async (_, _) => await ImportSaveAsync(fromZip: true);
        SavesImportDirBtn.Click += async (_, _) => await ImportSaveAsync(fromZip: false);
        SavesSourceBtn.Click += async (_, _) => await PickSaveFolderAsync(source: true);
        SavesDestBtn.Click += async (_, _) => await PickSaveFolderAsync(source: false);
        SavesAutoBtn.Click += (_, _) => { _settings.SetCustomSaveDir(SavePortKey, ""); _settings.Save(); RefreshSaves(); };
        SavesOpenBtn.Click += (_, _) => { Directory.CreateDirectory(SaveDest); OpenFolder(SaveDest); };
        SavesAutoCheck.IsCheckedChanged += (_, _) =>
        {
            if (!SavesOverlay.IsVisible) return;
            _settings.AutoSaveBackup = SavesAutoCheck.IsChecked == true;
            _settings.Save();
        };
        UpdateBannerBtn.Click += async (_, _) => await ApplyBannerUpdateAsync();
        UpdateBannerClose.Click += (_, _) => DismissBanner();
        PreloadOpenBtn.Click += async (_, _) => await PreloadButtonAsync();
        PreloadCloseBtn.Click += (_, _) => PreloadOverlay.IsVisible = false;
        PreloadStartBtn.Click += async (_, _) => await StartOrStopPreloadAsync();
        PreloadBeforePlayCheck.IsCheckedChanged += (_, _) => { _settings.PreloadBeforePlayOn = PreloadBeforePlayCheck.IsChecked == true; _settings.Save(); };
        BindingsOpenBtn.Click += (_, _) => { if (IsFoxhound || IsVamdLike) OpenPortWindow(); else OpenBindings(); };
        ControlsKeysBtn.Click += (_, _) => OpenBindings();
        BindingsPortBtn.Click += (_, _) => OpenFoxhoundWindow("");
        BindingsCloseBtn.Click += (_, _) => CloseBindings();
        BindingsDoneBtn.Click += (_, _) => CloseBindings();
        BindingsResetBtn.Click += (_, _) => ResetBindings();
        BindingsMnkOnBtn.Click += (_, _) => TurnOnMnk();
        SensitivitySlider.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) OnSensitivityChanged(); };
        // Capturando uma tecla: pega antes de qualquer outra coisa (Esc, F1, Tab, Enter...).
        AddHandler(KeyDownEvent, OnCaptureKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnCapturePointer, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && WhatsNewOverlay.IsVisible) WhatsNewOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && VersionsOverlay.IsVisible) VersionsOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && PcCheckOverlay.IsVisible) PcCheckOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && InstallOverlay.IsVisible) CloseInstall();
            else if (e.Key == Key.Escape && FoldersOverlay.IsVisible) CloseFolders();
            else if (e.Key == Key.Escape && SavesOverlay.IsVisible) SavesOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && ReportsOverlay.IsVisible) ReportsOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && StarsNagOverlay.IsVisible) CloseStarsNag();
            else if (e.Key == Key.Escape && DonateOverlay.IsVisible) DonateOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && PreloadOverlay.IsVisible) PreloadOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && BindingsOverlay.IsVisible) CloseBindings();
            else if (e.Key == Key.Escape && ModsOverlay.IsVisible) ModsOverlay.IsVisible = false;
            else if (e.Key == Key.Escape && ShortcutsOverlay.IsVisible) CloseShortcuts();
            else if (e.Key == Key.Escape && SettingsOverlay.IsVisible) CloseSettings();
            else if (e.Key == Key.F1) OpenSettings();
        };

        RefreshPath();
        if (autoStart)
        {
            // a primeira tela já é a da abertura (ou a cena sem os botões, que entram depois): nada pisca antes
            var intro = _settings.IntroEnabled;
            if (intro) { IntroOverlay.IsVisible = true; SetIntroAt(0); }
            PrepareReveal();
            if (intro && _settings.IntroSound) _ = Task.Run(SirenSound.Prepare); // o som pronto antes de precisar
            // a abertura (o relógio e o som) só começa quando a janela já está na tela: o som não toca antes da imagem.
            // Dois quadros: o primeiro desenha, o segundo garante que ele já foi mostrado.
            Opened += (_, _) => RequestAnimationFrame(_ => RequestAnimationFrame(_ =>
            {
                if (intro) PlayIntro(); else StartReveal();
                // o resto da abertura do launcher (rede, pastas) depois do primeiro quadro, sem travar a animação
                Avalonia.Threading.Dispatcher.UIThread.Post(async () => await StartAsync(), Avalonia.Threading.DispatcherPriority.Background);
            }));
        }
    }

    private static string T(string pt) => Tr.T(pt);
    private static string F(string pt, params object?[] args) => Tr.F(pt, args);

    // ------------------------------------------------------------------ fluxo

    private bool HasFolder => !string.IsNullOrWhiteSpace(_settings.GamePath) && Directory.Exists(_settings.GamePath);
    private InstallRecord? Installed => HasFolder ? _settings.InstalledFor(_settings.GamePath, _settings.Gpu) : null;

    /// <summary>AMD = RAZDA4A XEN; NVIDIA = Victory NVIDIA (o de sempre); SIXMOON = sixmoon (placas NVIDIA).</summary>
    private bool IsAmd => _settings.Gpu == "amd";
    private bool IsSixmoon => _settings.Gpu == "sixmoon";
    /// <summary>Donnie: o port do próprio launcher (o sixmoon com outro nome), aberto como o sixmoon.</summary>
    private bool IsDonnie => _settings.Gpu == Donnie.Key;
    /// <summary>Darner: o VIctory NVIDIA com o nome novo, em &lt;jogo&gt;\darner, aberto com "darner.exe play" e a pasta dele (DARNER_HOME).</summary>
    private bool IsDarner => _settings.Gpu == Darner.Key;
    private string? DarnerExe => HasFolder && IsDarner ? Darner.Exe(_settings.GamePath, Installed?.Exe) : null;
    /// <summary>cool_fox: NVIDIA e AMD, com perfis por placa (os scripts Play-VIctory*.cmd dele).</summary>
    private bool IsCoolFox => _settings.Gpu == "coolfox";
    /// <summary>foxhound: fork do VIctory para NVIDIA RTX, aberto pelo launcher dele (Foxhound.exe --play).</summary>
    private bool IsFoxhound => _settings.Gpu == "foxhound";
    /// <summary>VIctory AMD (hoje jaxe): fork do XEN para AMD, aberto pelo launcher dele (jaxe.ps1 -NoGui).</summary>
    private bool IsVamd => _settings.Gpu == "vamd";
    /// <summary>O Donnie AMD (Donnie.AmdKey): o port Donnie com a escolha AMD.</summary>
    private bool IsDonnieAmd => _settings.Gpu == Donnie.AmdKey;
    /// <summary>O Donnie, NVIDIA ou AMD: a mesma marca na tela.</summary>
    private bool IsDonnieAny => IsDonnie || IsDonnieAmd;
    /// <summary>Os ports do jeito do VIctory AMD (o script dele, o .ini, data/cache/logs na pasta): ele e o Donnie AMD.</summary>
    private bool IsVamdLike => IsVamd || IsDonnieAmd;
    /// <summary>A pasta do VIctory AMD, ou a do Donnie AMD com ele escolhido.</summary>
    private string VamdDir => VamdDirFor(IsDonnieAmd ? Donnie.AmdKey : "vamd");
    /// <summary>A pasta de um dos dois ("vamd" ou Donnie.AmdKey), seja qual for o port escolhido agora.</summary>
    private string VamdDirFor(string port) => port == Donnie.AmdKey
        ? VictoryAmd.Dir(_settings.GamePath, _settings.InstalledFor(_settings.GamePath, Donnie.AmdKey)?.Exe, Donnie.AmdFolder)
        : VictoryAmd.Dir(_settings.GamePath, _settings.InstalledFor(_settings.GamePath, "vamd")?.Exe);
    /// <summary>mandy (Leonida Continued): compilado pelo launcher, aberto pelo script dele (scripts\play-d3d12.ps1).</summary>
    private bool IsMandy => _settings.Gpu == "mandy";
    private string MandyDir => Mandy.Dir(_settings.GamePath);
    /// <summary>jaxe NVIDIA: o zip NVIDIA da release do jaxe, aberto pelo script dele (scripts\play-nvidia.ps1) com as escolhas do CONFIGURAR.</summary>
    private bool IsJaxeNv => _settings.Gpu == JaxeNvidia.Key;
    private string JaxeNvDir => JaxeNvidia.Dir(_settings.GamePath);
    /// <summary>ScarlettPort: a engine dele aberta direto (ScarlettPort-Runtime.exe play ...).</summary>
    private bool IsScarlett => _settings.Gpu == "scarlett";
    /// <summary>ReVIctory: o victory.exe dele (compilado pelo launcher) aberto direto, com as variáveis do launcher dele.</summary>
    private bool IsReVictory => _settings.Gpu == "revictory";
    private bool IsOldWolf => _settings.Gpu == OldWolf.Key;
    /// <summary>Belobug (VIctory-Belobug-AMD): o victory.exe dele (compilado pelo launcher) aberto direto, como o play.ps1 deles.</summary>
    private bool IsBelobug => _settings.Gpu == Belobug.Key;
    /// <summary>larp (gamingwithhomie/larp): o larp.exe do pacote deles aberto direto, como o launch.ps1. Dois ports: NVIDIA e AMD.</summary>
    private bool IsLarp => _settings.Gpu == Larp.Key;
    private bool IsLarpAmd => _settings.Gpu == Larp.AmdKey;
    private bool IsLarpAny => Larp.Is(_settings.Gpu);
    private LarpPort CurLarp => Larp.Of(_settings.Gpu);
    private bool IsSandBar => _settings.Gpu == SandBar.Key;
    private bool IsMiniVi => _settings.Gpu == MiniVi.Key;
    private bool IsTuring => _settings.Gpu == Turing.Key;
    private bool IsLeila => _settings.Gpu == Leila.Key;
    /// <summary>VIctory xmem (só no Linux): o run.sh dele, com o Mesa e o Wine que o setup.sh dele compila.</summary>
    private bool IsXmem => _settings.Gpu == "xmem";
    /// <summary>Whiplash (AMD ou NVIDIA): o .exe dele (compilado pelo launcher) aberto direto, com as escolhas do CONFIGURAR.</summary>
    private bool IsWhiplash => Whiplash.IsWhiplash(_settings.Gpu);
    private bool IsWhipNv => _settings.Gpu == Whiplash.NvidiaKey;
    private bool _demoWhiplashV2;
    private bool IsWhiplashV2 => IsWhiplash && (WhiplashV2.IsV2(WhiplashExe) || PreviewMode && _demoWhiplashV2);
    private string WhiplashHome(string port) => WhiplashV2.ActiveHome(port, _settings);
    private string WhiplashStreamlineDir => IsWhiplashV2 ? WhiplashV2.StreamlineDir : Whiplash.StreamlineDir;
    private string SavePortKey => IsWhiplashV2 ? PortKey + "-v2" : PortKey;
    private string CustomSaveFor(string port) => _settings.CustomSaveDir(Whiplash.IsWhiplash(port) && WhiplashV2.Installed(port, _settings) ? port + "-v2" : port);
    private void RefreshWhiplashGeneration(bool wasV2)
    {
        if (!IsWhiplash || IsWhiplashV2 == wasV2) return;
        BuildSettingsPanel();
        ApplyVendorUi();
    }
    private string? WhiplashExe => HasFolder && IsWhiplash ? Whiplash.Exe(PortKey, _settings.GamePath, Installed?.Exe) : null;
    private string? ReVictoryExe => HasFolder ? ReVictory.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? OldWolfExe => HasFolder ? OldWolf.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? BelobugExe => HasFolder ? Belobug.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? LarpExe => HasFolder && IsLarpAny ? CurLarp.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? SandBarExe => HasFolder ? SandBar.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? MiniViExe => HasFolder ? MiniVi.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? TuringExe => HasFolder ? Turing.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? LeilaExe => HasFolder ? Leila.Exe(_settings.GamePath, Installed?.Exe) : null;
    private string? ScarlettExe => HasFolder ? Scarlett.Exe(_settings.GamePath, Installed?.Exe) : null;
    private bool IsVictory => !IsAmd && !IsSixmoon && !IsDonnieAny && !IsDarner && !IsCoolFox && !IsFoxhound && !IsVamd && !IsMandy && !IsJaxeNv && !IsScarlett && !IsReVictory && !IsOldWolf && !IsBelobug && !IsLarpAny && !IsSandBar && !IsMiniVi && !IsTuring && !IsLeila && !IsXmem && !IsWhiplash;
    private string EngineName => IsAmd ? "RAZDA4A XEN" : IsSixmoon ? "sixmoon" : IsDonnie ? "Donnie" : IsDonnieAmd ? "Donnie AMD" : IsDarner ? "Darner" : IsCoolFox ? "cool_fox" : IsFoxhound ? "foxhound" : IsVamd ? "VIctory AMD" : IsMandy ? "mandy" : IsJaxeNv ? "jaxe NVIDIA" : IsScarlett ? "ScarlettPort" : IsReVictory ? "ReVIctory" : IsOldWolf ? "Old Wolf" : IsBelobug ? "Belobug" : IsLarpAny ? CurLarp.Name : IsSandBar ? "SandBar" : IsMiniVi ? "MiniVI" : IsTuring ? "Turing" : IsLeila ? "Leila" : IsWhiplash ? (IsWhipNv ? "Whiplash NVIDIA" : "Whiplash AMD") : IsXmem ? "VIctory xmem" : "Victory";
    /// <summary>A marca de placa do port escolhido (o sixmoon é para NVIDIA, como o Victory).</summary>
    private string PortVendor => IsAmd || IsVamdLike || IsReVictory || IsOldWolf || IsBelobug || IsLarpAmd || IsXmem || (IsWhiplash && !IsWhipNv) ? "amd" : IsCoolFox || IsMandy || IsScarlett || IsLeila || IsMiniVi ? SuggestedGpu() ?? "nvidia" : "nvidia"; // o cool_fox, o mandy e o MiniVI servem para as duas
    private string? XenDir => HasFolder ? Xen.Dir(_settings.GamePath) : null;

    /// <summary>
    /// A versão que o port escolhido deve ter: a fixada na tela VERSÕES, se houver; senão a mais nova
    /// (Victory, sixmoon e cool_fox: release; XEN: commit do main).
    /// </summary>
    private Task<ReleaseInfo> LatestAsync(CancellationToken ct) =>
        IsXmem ? (PinnedTag is { } p ? _xmem.GetVersionAsync(p, ct) : _xmem.GetLatestAsync(ct))
        : PinnedTag is { } pinned ? (IsAmd ? _xen.GetVersionAsync(pinned, ct) : PortUpdater!.GetVersionAsync(pinned, ct))
        : IsAmd ? _xen.GetLatestAsync(ct) : PortUpdater!.GetLatestAsync(ct);

    /// <summary>O atualizador do port escolhido (null no XEN, que não sai em releases).</summary>
    private Updater? PortUpdater => IsAmd || IsXmem ? null : IsSixmoon ? _sixmoon : IsDonnie ? _donnie : IsDonnieAmd ? _donnieAmd : IsDarner ? _darner : IsCoolFox ? _coolfox : IsFoxhound ? _foxhound : IsVamd ? _vamd : IsMandy ? _mandy : IsJaxeNv ? _jaxeNv : IsScarlett ? _scarlett : IsReVictory ? _revictory : IsOldWolf ? _oldwolf : IsBelobug ? _belobug : IsLarp ? _larp : IsLarpAmd ? _larpAmd : IsSandBar ? _sandbar : IsMiniVi ? _minivi : IsTuring ? _turing : IsLeila ? _leila : IsWhiplash ? (IsWhipNv ? _whipNv : _whipAmd) : _updater;

    /// <summary>A versão fixada do port escolhido (tela VERSÕES; no XEN, uma wave). null = sempre a mais recente.</summary>
    private string? PinnedTag => _settings.PinnedVersion.GetValueOrDefault(_settings.Gpu) is { Length: > 0 } t ? t : null;

    private bool HasGame => HasFolder && GameLocator.LooksLikeGameFolder(_cfg, _settings.GamePath);

    private async Task StartAsync()
    {
        if (await TrySelfUpdateAsync()) return;

        Shortcuts.Refresh();
        if (!_settings.NoticeSeen) ShowNotice();
        else if (!_settings.InstallAsked && Installer.Drives().Count > 0) OpenInstall(firstTime: true); // uma vez, também para quem já usava
        else if (!_settings.ShortcutsAsked && Shortcuts.Supported) OpenShortcuts(firstTime: true);
        ShowWhatsNewIfUpdated(); // por cima das outras: quem atualizou vê o que mudou primeiro
        ShowPersianWelcomeOnce(); // em persa: as boas-vindas, uma vez, por cima de tudo

        // sixmoon com a pasta mudada antes desta versão: os saves tinham ido para a pasta padrão; traz para a escolhida
        if (!SaveBackups.GameRunning() && await Task.Run(() => PortData.FixSixmoonStrays(_settings)) is > 0 and var brought)
            SetStatus(F("Saves do sixmoon trazidos para a pasta escolhida ({0}). O que estava lá virou backup.", brought), Green);

        // pasta salva é a do XEN (escolha errada de antes): passa para a do jogo, logo acima dela
        if (HasFolder && GameLocator.FixPortFolder(_cfg, _settings.GamePath) is var fixedPath && fixedPath != _settings.GamePath)
        {
            _settings.GamePath = fixedPath;
            _settings.Save();
        }
        if (!HasFolder)
        {
            var found = await Task.Run(() => GameLocator.Detect(_cfg));
            if (found != null) { _settings.GamePath = found; _settings.Save(); }
        }
        RefreshPath();
        RefreshModsButton();
        _ = Task.Run(ReportPendingProblems); // a queda do launcher da última vez e a do jogo, se o log mostrar
        _ = LoadCompatAsync();
        _ = LoadRecommendAsync();
        _ = LoadPortHealthAsync(); // a bolinha de saúde de cada port e a etiqueta da página
        _ = LoadPortOriginsAsync(); // os ports cujo repositório oficial saiu do ar (só pelo backup)
        _ = SyncServerExtrasAsync(); // os extras publicados pelo painel (em segundo plano)
        await CheckAndUpdateAsync();
        if (_settings.PendingTip.Length > 0)
        {
            SetStatus(F("⚠ Da última vez: {0}", _settings.PendingTip), Yellow);
            ShowStatusAction(_settings.PendingTipFix, _settings.PendingTipFixLabel);
            _settings.PendingTip = "";
            _settings.PendingTipFix = FixAction.None;
            _settings.Save();
        }
        OfferModsIfNew(); // só pergunta; não baixa sozinho
        StartUpdateWatch(); // daqui em diante: só avisa, não troca nada sozinho
    }

    private Task CheckAndUpdateAsync() => CheckAndUpdateAsync(installNew: false);

    /// <param name="installNew">
    /// Instalar também um port que ainda não está na pasta. Sem isso ele só baixa quando a pessoa clica em INSTALAR
    /// (report #31, 04/12: "às vezes só quero olhar as especificações do port"). Atualizar um port já instalado
    /// continua automático: é por ali que chegam as correções.
    /// </param>
    private async Task CheckAndUpdateAsync(bool installNew)
    {
        // foxhound sem o perfil do título: fica na v0.8.2 do backup do launcher, a última com os dados do jogo dentro
        // (Discord, 04/12: "antes eu conseguia jogar, mas agora não deixa mais"). Uma vez só; depois vale o que a pessoa
        // escolher em VERSÕES. Com o perfil, segue a mais nova.
        // O perfil do título feito pelo launcher (FoxhoundProfile): fica instalado para as versões novas que a pessoa
        // escolher em VERSÕES. Não tira ninguém da 0.8.2.
        if (IsFoxhound && HasFolder && !PreviewMode)
            await FoxhoundProfile.EnsureAsync(_cfg, _settings, _settings.GamePath, _cts.Token);
        if (IsFoxhound && !_settings.FoxhoundNoProfilePinned && PinnedTag is null && HasFolder && !PreviewMode
            && !Foxhound.HasTitleProfile(_settings.GamePath, official: true))
        {
            _settings.PinnedVersion[_settings.Gpu] = Foxhound.NoProfileTag;
            _settings.FoxhoundNoProfilePinned = true;
            _settings.Save();
        }
        SetBusy(T("Procurando atualizações..."), indeterminate: true);
        try
        {
            _latest = await LatestAsync(_cts.Token);
            ShowRelease(_latest);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            _latest = null;
            ChangelogText.Text = T("Não foi possível carregar as novidades.");
            if (HasFolder && ResolveLaunchExe() != null)
            {
                if (!await EnsureExtrasAsync()) return;
                SetReady(T("Sem conexão com o GitHub. Usando a versão instalada."), warn: true);
            }
            else if (ex is NoReleaseYetException) // o Donnie antes da primeira release: não é falta de internet
            {
                ChangelogText.Text = "";
                SetError(F("O {0} ainda não tem versão publicada. Tente de novo mais tarde.", EngineName), CheckAndUpdateAsync);
            }
            else
                SetError(T("Não foi possível conectar ao GitHub. Verifique sua internet."), CheckAndUpdateAsync);
            return;
        }

        if (!HasFolder) { SetNeedFolder(); return; }

        if (!await EnsureExtrasAsync()) return;

        if (IsUpToDate(_latest))
        {
            SetReady(PinnedTag is { } pin ? F("Tudo certo! Fixado na {0} (para voltar à mais recente: VERSÕES).", pin)
                                          : T("Tudo certo! Você já está na versão mais recente."));
            return;
        }
        if (!installNew && ResolveLaunchExe() == null)
        {
            SetNeedInstall();
            return;
        }
        // foxhound: quem tem uma versão de antes da 0.8.3 (com os dados do jogo dentro) e não tem o perfil do título não
        // é atualizado sozinho. A versão nova sem o perfil perde 1440p, DLSS, FSR e geração de quadros, e as de antes
        // da 0.8.3 sumiram (a equipe dele apagou as releases): atualizando, não daria mais para voltar.
        if (IsFoxhound && PinnedTag is null && _latest is { } fnew && Foxhound.NeedsTitleProfile(fnew.Tag)
            && Installed?.Tag is { Length: > 0 } fold && !Foxhound.NeedsTitleProfile(fold) && ResolveLaunchExe() != null
            // o perfil do launcher conta aqui: sem fixação, quem escolheu a mais nova em VERSÕES (isso tira a fixação)
            // ou "voltar a atualizar sozinho" quer a versão nova, e ela já tem o perfil (Discord, 04/12: escolher a
            // 0.8.3.5 não fazia nada). A 0.8.2 continua o padrão pela fixação de uma vez só lá em cima.
            && !Foxhound.HasTitleProfile(_settings.GamePath))
        {
            SetReady(F("O launcher manteve a sua {0} do foxhound, que funciona e já tem tudo dentro. Para usar a {1}: VERSÕES (o launcher já instalou o perfil do título que ela pede, feito por nós e ainda em teste).", fold, fnew.Tag));
            return;
        }
        await InstallAsync();
    }

    /// <summary>O port escolhido ainda não está na pasta: mostra o que vai baixar e espera o clique em INSTALAR.</summary>
    private void SetNeedInstall()
    {
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        RefreshPath();
        SetStatus(_latest is { } rel ? F("{0} {1} disponível. Clique em INSTALAR para baixar.", EngineName, rel.Tag)
                                     : F("{0} ainda não está instalado. Clique em INSTALAR para baixar.", EngineName), Yellow);
        SetPrimary(T("INSTALAR"), PlayIcon, InstallAsync);
    }

    /// <summary>Atualiza o próprio launcher. true = vai reabrir na versão nova (esta janela fecha).</summary>
    /// <summary>
    /// VISUAL DO LAUNCHER, em PASTAS: o clássico (versão estável) ou o novo (versão beta). Trocar guarda a escolha e já
    /// procura a versão do outro canal: baixa, troca o .exe e reabre (TrySelfUpdateAsync). Sem a outra publicada ou sem
    /// internet, avisa e fica como está (a escolha vale na próxima vez que abrir).
    /// </summary>
    private void SetupChannelPicker()
    {
        void Paint()
        {
            var beta = AppInfo.IsBeta;
            ChannelClassicBtn.Classes.Set("selected", !beta);
            ChannelBetaBtn.Classes.Set("selected", beta);
            foreach (var (b, on) in new[] { (ChannelClassicBtn, !beta), (ChannelBetaBtn, beta) })
            {
                b.Background = on ? new SolidColorBrush(Color.Parse("#55FF2A6D")) : null;
                b.BorderBrush = on ? Pink : null;
            }
        }
        async Task Choose(bool beta)
        {
            if (beta == AppInfo.IsBeta && (_settings.LauncherChannel == "beta") == beta) return;
            _settings.LauncherChannel = beta ? "beta" : "";
            _settings.Save();
            if (beta == AppInfo.IsBeta) { Paint(); return; } // já está nela
            if (SaveBackups.GameRunning()) { ChannelNote.Text = T("Feche o jogo antes de trocar o visual."); return; }
            ChannelNote.Text = beta ? T("Baixando o visual novo (beta)...") : T("Voltando para o visual clássico...");
            FoldersOverlay.IsVisible = false;
            if (!await TrySelfUpdateAsync())
            {
                SetReady(beta ? T("O visual novo (beta) ainda não está disponível para baixar. Tente mais tarde.")
                              : T("Não deu para baixar o visual clássico agora (sem internet?). Ele volta na próxima vez que o launcher abrir."), warn: true);
            }
        }
        Paint();
        ChannelClassicBtn.Click += async (_, _) => await Choose(false);
        ChannelBetaBtn.Click += async (_, _) => await Choose(true);
    }

    private async Task<bool> TrySelfUpdateAsync()
    {
        SetBusy(T("Conferindo se há um Launcher do Rafa mais novo..."), indeterminate: true);
        try
        {
            var rel = await _selfUpdater.CheckAsync(_settings.LauncherChannel == "beta", _cts.Token);
            if (rel is null) return false;

            var progress = new Progress<(long done, long total)>(p =>
            {
                Progress.IsIndeterminate = false;
                Progress.Value = p.total > 0 ? p.done * 100.0 / p.total : 0;
                StatusText.Text = F("Atualizando o launcher para v{0}  ·  {1} de {2} MB", rel.Version.ToString(3), Mb(p.done), Mb(p.total));
            });
            await _selfUpdater.ApplyAsync(rel, progress, _cts.Token);
            SetBusy(F("Launcher atualizado para v{0}. Reabrindo...", rel.Version.ToString(3)), true);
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

    private async Task InstallCoreAsync()
    {
        if (_latest is null) { await CheckAndUpdateAsync(installNew: true); return; }
        var rel = _latest;
        var before = Installed;
        if (!await GuardSaveBeforeInstallAsync(before, rel)) return;
        SetBusy(F("Preparando {0}...", rel.Tag), indeterminate: true);

        var sw = Stopwatch.StartNew();
        var progress = new Progress<(long done, long total)>(p =>
        {
            if (p.total == XmemUpdater.Building)
            {
                // o setup.sh do xmem compilando (Mesa, vkd3d-proton, Wine, o VIctory): a última linha que ele escreveu
                Progress.IsIndeterminate = true;
                StatusText.Text = F("Preparando o VIctory xmem (na primeira vez demora bastante) · {0}", _xmem.Step);
                return;
            }
            if (p.total == XenUpdater.Installing)
            {
                // baixou: agora confere o SHA256 e copia (o XEN são uns 160 MB)
                Progress.IsIndeterminate = true;
                StatusText.Text = F("Conferindo os arquivos e instalando {0}...", rel.Tag);
                return;
            }
            var speed = (p.done / Math.Max(sw.Elapsed.TotalSeconds, 0.1) / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture);
            // o GitHub não diz o tamanho do zip do XEN: sem total, barra animada e só o que já baixou
            Progress.IsIndeterminate = p.total <= 0;
            Progress.Value = p.total > 0 ? p.done * 100.0 / p.total : 0;
            StatusText.Text = p.total > 0
                ? F("Baixando {0}  ·  {1} de {2} MB  ·  {3} MB/s", rel.Tag, Mb(p.done), Mb(p.total), speed)
                : F("Baixando {0}  ·  {1} MB  ·  {2} MB/s", rel.Tag, Mb(p.done), speed);
        });

        try
        {
            var port = _settings.Gpu;
            var amd = IsAmd;
            var wasWhiplashV2 = IsWhiplashV2;
            var exe = IsXmem ? await _xmem.InstallAsync(rel, progress, _cts.Token)
                : amd ? await _xen.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsSixmoon ? await _sixmoon.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsDonnie ? await _donnie.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsDarner ? await _darner.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsCoolFox ? await _coolfox.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsFoxhound ? await _foxhound.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsVamd ? await _vamd.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsDonnieAmd ? await _donnieAmd.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsMandy ? await _mandy.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsJaxeNv ? await _jaxeNv.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsScarlett ? await _scarlett.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsReVictory ? await _revictory.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsOldWolf ? await _oldwolf.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsBelobug ? await _belobug.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsLarp ? await _larp.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsLarpAmd ? await _larpAmd.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsSandBar ? await _sandbar.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsMiniVi ? await _minivi.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsTuring ? await _turing.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsLeila ? await _leila.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : IsWhiplash ? await PortUpdater!.InstallAsync(rel, _settings.GamePath, progress, _cts.Token)
                : await _updater.InstallAsync(rel, _settings.GamePath, progress, _cts.Token);
            if (amd) Xen.WriteOptionFiles(Xen.Dir(_settings.GamePath), Xen.Current(_settings)); // as escolhas do CONFIGURAR
            if (IsVamd && exe.Length > 0) // jaxe e VIctory na mesma pasta: fica só o programa da versão instalada
                VictoryAmd.RemoveOtherGeneration(System.IO.Path.GetDirectoryName(System.IO.Path.Combine(_settings.GamePath, exe))!, exe);
            // a anterior fica guardada (VOLTAR PARA A ANTERIOR); reinstalar a mesma versão não apaga a de antes
            var previous = before is null ? "" : before.Tag == rel.Tag ? before.Previous : before.Tag;
            _settings.SetInstalled(_settings.GamePath, new InstallRecord
            {
                Tag = rel.Tag, Exe = exe, Size = rel.Asset.Size, Previous = previous,
                When = before?.Tag == rel.Tag ? before.When : DateTime.Now,
            }, port);
            _settings.Save();
            RefreshWhiplashGeneration(wasWhiplashV2);
            ApplyDefaultPreset(); // port novo: já com o preset de todos os ports
            if (IsDonnie) _ = RefreshDonnieMenuAsync(); // as opções do F1 da versão instalada
            SetReady(F("Atualizado para {0}! Pronto para jogar.", rel.Tag));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (!rel.FromMirror && !IsXmem && IsDownloadFailure(ex))
        {
            // Download da origem falhou: tenta o backup da mesma versão no repositório do launcher.
            var mirror = IsAmd ? await _xen.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsSixmoon ? await _sixmoon.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsDonnie ? await _donnie.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsDarner ? await _darner.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsCoolFox ? await _coolfox.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsFoxhound ? await _foxhound.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsVamd ? await _vamd.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsDonnieAmd ? await _donnieAmd.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsMandy ? await _mandy.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsJaxeNv ? await _jaxeNv.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsScarlett ? await _scarlett.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsReVictory ? await _revictory.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsOldWolf ? await _oldwolf.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsBelobug ? await _belobug.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsLarp ? await _larp.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsLarpAmd ? await _larpAmd.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsSandBar ? await _sandbar.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsMiniVi ? await _minivi.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsTuring ? await _turing.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsLeila ? await _leila.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : IsWhiplash ? await PortUpdater!.GetMirrorOfAsync(rel.Tag, _cts.Token)
                : await _updater.GetMirrorOfAsync(rel.Tag, _cts.Token);
            if (mirror is null) { SetError(F("Erro ao baixar: {0}", ex.Message), InstallAsync); return; }
            _latest = mirror;
            ShowRelease(mirror);
            await InstallAsync();
        }
        catch (UnauthorizedAccessException)
        {
            if (!Elevation.IsAdmin)
            {
                SetBusy(T("Essa pasta precisa de permissão de administrador. Confirme no aviso do Windows..."), true);
                if (Elevation.RelaunchAsAdmin()) { Close(); return; }
            }
            SetError(T("Sem permissão para gravar na pasta do jogo."), InstallAsync);
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 32 or 33)
        {
            SetError(T("O programa está aberto. Feche-o e clique em tentar novamente."), InstallAsync);
        }
        catch (Exception ex)
        {
            SetError(F("Erro ao atualizar: {0}", ex.Message), InstallAsync);
            ReportLauncherError(F("Erro ao instalar o {0}", EngineName), ex);
        }
    }

    /// <summary>"ATUALIZAR SEM BACKUP": a próxima instalação não para pelo backup do save que falhou.</summary>
    private bool _skipSaveGuard;

    /// <summary>
    /// Antes de trocar a versão de um port já instalado: faz o backup do save e confere o zip arquivo por arquivo. Se não
    /// der (disco cheio, pasta sem permissão), não troca nada e oferece ATUALIZAR SEM BACKUP. Não faz nada na primeira
    /// instalação nem sem save. false = parou aqui.
    /// </summary>
    private async Task<bool> GuardSaveBeforeInstallAsync(InstallRecord? before, ReleaseInfo rel)
    {
        if (_skipSaveGuard) { _skipSaveGuard = false; return true; }
        if (before is not { Tag.Length: > 0 } || before.Tag == rel.Tag || SaveSource is not { } src || !SaveBackups.HasSomething(src)) return true;
        SetBusy(F("Guardando o seu save antes de trocar para {0}...", rel.Tag), indeterminate: true);
        var dest = SaveDest;
        var safeTag = string.Concat(rel.Tag.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));
        var label = SaveBackups.AutoPrefix + "antes da " + safeTag + " ";
        string? zip = null;
        var ok = false;
        try
        {
            (zip, ok) = await Task.Run(() =>
            {
                var z = SaveBackups.Create(src, dest, auto: true, label: label);
                return (z, SaveBackups.Verify(z, src));
            });
        }
        catch (SaveBackups.TooBigException) { return true; } // a pasta não é de save (gigas): não segura a atualização
        catch { ok = false; }
        if (ok) return true;
        try { if (zip is not null && File.Exists(zip)) File.Delete(zip); } catch { /* fica, e a limpeza dos automáticos apaga um dia */ }
        SetError(F("Não deu para fazer o backup do seu save antes de trocar para {0} (disco cheio ou pasta sem permissão?). Nada foi trocado: a sua versão continua a mesma.", rel.Tag),
            InstallAsync);
        ShowStatusAction(FixAction.SkipSaveBackup, T("ATUALIZAR SEM BACKUP"));
        return false;
    }

    /// <summary>Pela placa do Windows: "amd" se for Radeon, "nvidia" se for GeForce/RTX; null se não der para saber.</summary>
    private static string? SuggestedGpu()
    {
        var g = GpuInfo.Current;
        var nv = g.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || g.Contains("GeForce", StringComparison.OrdinalIgnoreCase);
        var amd = g.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || g.Contains("AMD", StringComparison.OrdinalIgnoreCase);
        return nv && !amd ? "nvidia" : amd && !nv ? "amd" : null;
    }

    /// <summary>
    /// A placa, sem a versão do driver (ex.: "AMD Radeon RX 7600"). Com duas (vídeo integrado + placa),
    /// mostra a da marca escolhida, para o "Sua placa" não apontar o vídeo do processador.
    /// </summary>
    private string GpuName()
    {
        var cards = GpuInfo.Current.Split(" | ", StringSplitOptions.RemoveEmptyEntries)
                                   .Select(c => Regex.Replace(c, @"\s+[\d.]+$", "").Trim()).ToList();
        if (cards.Count == 0) return "";
        var mine = IsAmd ? new[] { "Radeon", "AMD" } : new[] { "NVIDIA", "GeForce" };
        return cards.FirstOrDefault(c => mine.Any(k => c.Contains(k, StringComparison.OrdinalIgnoreCase))) ?? cards[0];
    }

    /// <summary>Troca entre NVIDIA, AMD e sixmoon: cada um tem a sua versão, as suas configurações e a sua pré-compilação.</summary>
    private async Task SwitchVendorAsync(string gpu)
    {
        ShowPortView(); // escolher um port abre a tela dele
        ClosePages();
        if (_settings.Gpu == gpu) return;
        if (Progress.IsVisible || _preloadRunning)
        {
            WarnWhileBusy(T("Espere terminar o que está rodando para trocar."));
            return;
        }
        _settings.Gpu = gpu;
        _settings.PortUsedAt[gpu] = DateTime.Now;
        _settings.Save();
        OnlineStateChanged();
        _ = LoadCompatAsync();
        _ = LoadRecommendAsync();
        _latest = null;
        _victoryNew = null;
        ChangelogText.Text = "";
        ChangelogTitle.Text = T("NOVIDADES");
        ChangelogDate.Text = "";
        BuildSettingsPanel();
        _preloadRows.Clear();
        ApplyVendorUi();
        RefreshPath();
        ShowControllers();
        await CheckAndUpdateAsync();
    }

    /// <summary>Tudo o que muda na tela entre NVIDIA e AMD (nomes, seletor, dicas).</summary>
    private void ApplyVendorUi()
    {
        ShowPortPage();
        ShowLastSession();
        RefreshTerminalMode(); // o terminal do port que ficou escolhido (se ele tem algo rodando)
        Avalonia.Threading.Dispatcher.UIThread.Post(ApplyDefaultPreset); // o preset de todos os ports, se este ainda não recebeu
        var amd = IsAmd;
        var six = IsSixmoon;
        var don = IsDonnieAny; // o Donnie, NVIDIA ou AMD: a mesma marca
        var donAmd = IsDonnieAmd;
        var vlike = IsVamdLike; // o VIctory AMD e o Donnie AMD funcionam igual (o script e a janela do port)
        var dar = IsDarner;
        var fox = IsCoolFox;
        var hound = IsFoxhound;
        var vamd = IsVamd;
        var mandy = IsMandy;
        var jnv = IsJaxeNv;
        var scarlett = IsScarlett;
        var rev = IsReVictory;
        var wolf = IsOldWolf;
        var belo = IsBelobug;
        var larp = IsLarpAny;
        var sand = IsSandBar;
        var mini = IsMiniVi;
        var turing = IsTuring;
        var leila = IsLeila;
        var xmem = IsXmem;
        var whip = IsWhiplash;
        var whipNv = IsWhipNv;
        VendorWhipAmdBtn.Classes.Set("selected", whip && !whipNv);
        VendorWhipNvBtn.Classes.Set("selected", whipNv);
        VendorVamdBtn.Classes.Set("selected", vamd);
        VendorMandyBtn.Classes.Set("selected", mandy);
        VendorJaxeNvBtn.Classes.Set("selected", jnv);
        VendorScarlettBtn.Classes.Set("selected", scarlett);
        VendorReVictoryBtn.Classes.Set("selected", rev);
        VendorOldWolfBtn.Classes.Set("selected", wolf);
        VendorBelobugBtn.Classes.Set("selected", belo);
        VendorLarpBtn.Classes.Set("selected", IsLarp);
        VendorLarpAmdBtn.Classes.Set("selected", IsLarpAmd);
        VendorSandBarBtn.Classes.Set("selected", sand);
        VendorMiniViBtn.Classes.Set("selected", mini);
        VendorTuringBtn.Classes.Set("selected", turing);
        VendorLeilaBtn.Classes.Set("selected", leila);
        VendorXmemBtn.Classes.Set("selected", xmem);
        Title = amd ? "Launcher do Rafa · RAZDA4A XEN (AMD)" : six ? "Launcher do Rafa · sixmoon" : don ? (donAmd ? "Launcher do Rafa · Donnie AMD (beta)" : "Launcher do Rafa · Donnie (beta)") : dar ? "Launcher do Rafa · Darner" : fox ? "Launcher do Rafa · cool_fox"
            : hound ? "Launcher do Rafa · foxhound" : vamd ? "Launcher do Rafa · VIctory AMD" : mandy ? "Launcher do Rafa · mandy" : jnv ? "Launcher do Rafa · jaxe NVIDIA" : scarlett ? "Launcher do Rafa · ScarlettPort" : rev ? "Launcher do Rafa · ReVIctory" : wolf ? "Launcher do Rafa · Old Wolf (RX 580)" : belo ? "Launcher do Rafa · Belobug" : larp ? "Launcher do Rafa · " + CurLarp.Name : sand ? "Launcher do Rafa · SandBar" : mini ? "Launcher do Rafa · MiniVI" : turing ? "Launcher do Rafa · Turing (RTX 20)" : leila ? "Launcher do Rafa · Leila" : whip ? (whipNv ? "Launcher do Rafa · Whiplash NVIDIA" : "Launcher do Rafa · Whiplash AMD") : xmem ? "Launcher do Rafa · VIctory xmem (Linux)" : "Launcher do Rafa · Victory NVIDIA";
        VendorFoxhoundBtn.Classes.Set("selected", hound);
        VendorNvidiaBtn.Classes.Set("selected", IsVictory);
        VendorAmdBtn.Classes.Set("selected", amd);
        VendorSixmoonBtn.Classes.Set("selected", six);
        VendorDonnieBtn.Classes.Set("selected", don);
        VendorDarnerBtn.Classes.Set("selected", dar);
        VendorCoolFoxBtn.Classes.Set("selected", fox);
        HeroTitle.Text = amd ? "RAZDA4A" : six ? "SIXMOON" : don ? "DONNIE" : dar ? "DARNER" : fox ? "COOL FOX" : hound ? "FOXHOUND" : mandy ? "MANDY" : jnv ? "JAXE" : scarlett ? "SCARLETT" : rev ? "REVICTORY" : wolf ? "OLD WOLF" : belo ? "BELOBUG" : larp ? "LARP" : sand ? "SANDBAR" : mini ? "MINIVI" : turing ? "TURING" : leila ? "LEILA" : whip ? "WHIPLASH" : "VICTORY";
        HeroLogo.Source = mandy ? MandyLogo() : null;
        HeroLogo.IsVisible = mandy && HeroLogo.Source is not null;
        // o Donnie com a arte dele no banner (o nome já está na arte: o título some e fica só o BETA)
        _sceneDefault ??= SceneArt.Source;
        SceneArt.Source = don && DonnieBanner() is { } donnieArt ? donnieArt : _sceneDefault;
        HeroTitle.IsVisible = !(don && DonnieBanner() is not null);
        HeroTitle.FontSize = hound || vamd || jnv || scarlett || rev || wolf || belo || sand || whip ? 52 : amd || fox ? 56 : 64;
        HeroSub.Text = amd ? "XEN" : vamd || belo || IsLarpAmd ? "AMD" : jnv || IsLarp ? "NVIDIA" : don ? "BETA" : scarlett ? "PORT" : xmem ? "XMEM" : whip ? (whipNv ? "NVIDIA" : "AMD") : "";
        HeroSub.IsVisible = amd || vamd || belo || larp || jnv || (don && DonnieBanner() is null) || scarlett || xmem || whip; // Donnie: a etiqueta BETA basta
        VersionLabel.Text = amd ? "RAZDA4A XEN" : six ? "SIXMOON" : don ? (donAmd ? "DONNIE AMD" : "DONNIE") : dar ? "DARNER" : fox ? "COOL FOX" : hound ? "FOXHOUND" : vamd ? "VICTORY AMD" : mandy ? "MANDY" : jnv ? "JAXE NVIDIA" : scarlett ? "SCARLETTPORT" : rev ? "REVICTORY" : wolf ? "OLD WOLF" : belo ? "BELOBUG" : larp ? (IsLarpAmd ? "LARP AMD" : "LARP") : sand ? "SANDBAR" : mini ? "MINIVI" : turing ? "TURING" : leila ? "LEILA" : whip ? (whipNv ? "WHIPLASH NVIDIA" : "WHIPLASH AMD") : xmem ? "VICTORY XMEM" : "VICTORY";
        SettingsHintText.Text = IsWhipNv && IsWhiplashV2 ? T("F10 no jogo, ou configure a abertura aqui:") : amd || vlike ? T("F2 ou ~ liga o mouse. Ou configure:") : fox ? T("Escolha o perfil da sua placa:") : T("F1 no jogo, ou configure já aqui:");
        ToolTip.SetTip(SettingsHintBtn, amd ? T("Perfil, geração de quadros e as opções do XEN") : T("Abre as mesmas opções do F1 (também na engrenagem lá em cima)"));
        ToolTip.SetTip(SettingsBtn, amd ? T("Configurações do RAZDA4A XEN") : six ? T("Configurações do sixmoon (as mesmas do F1)") : donAmd ? T("Configurações do Donnie AMD") : don ? T("Configurações do Donnie (as mesmas do F1)") : dar ? T("Configurações do Darner (as mesmas do F1)") : fox ? T("Perfil do cool_fox") : mandy ? T("Configurações do mandy") : jnv ? T("Configurações do jaxe NVIDIA") : sand ? T("Configurações do SandBar (as mesmas do F1)") : mini ? T("Configurações do MiniVI (as mesmas do F1)") : turing ? T("Configurações do Turing (as mesmas do F1)") : T("Configurações do Victory (as mesmas do F1)"));
        SettingsTitle.Text = amd ? T("CONFIGURAÇÕES DO RAZDA4A XEN") : six ? T("CONFIGURAÇÕES DO SIXMOON") : donAmd ? T("CONFIGURAÇÕES DO DONNIE AMD") : don ? T("CONFIGURAÇÕES DO DONNIE") : dar ? T("CONFIGURAÇÕES DO DARNER") : fox ? T("CONFIGURAÇÕES DO COOL FOX") : mandy ? T("CONFIGURAÇÕES DO MANDY") : jnv ? T("CONFIGURAÇÕES DO JAXE NVIDIA")
            : hound ? T("CONFIGURAÇÕES DO FOXHOUND") : vamd ? T("CONFIGURAÇÕES DO VICTORY AMD") : scarlett ? T("CONFIGURAÇÕES DO SCARLETTPORT") : rev ? T("CONFIGURAÇÕES DO REVICTORY") : wolf ? T("CONFIGURAÇÕES DO OLD WOLF") : belo ? T("CONFIGURAÇÕES DO BELOBUG") : larp ? T("CONFIGURAÇÕES DO LARP") : sand ? T("CONFIGURAÇÕES DO SANDBAR") : mini ? T("CONFIGURAÇÕES DO MINIVI") : turing ? T("CONFIGURAÇÕES DO TURING") : leila ? T("CONFIGURAÇÕES DO LEILA") : whip ? (whipNv ? T("CONFIGURAÇÕES DO WHIPLASH NVIDIA") : T("CONFIGURAÇÕES DO WHIPLASH AMD")) : xmem ? T("CONFIGURAÇÕES DO VICTORY XMEM") : T("CONFIGURAÇÕES DO VICTORY");
        SettingsSub.Text = IsWhiplashV2
            ? IsWhipNv ? T("Whiplash NVIDIA v2: opções de abertura. No jogo, F10 abre as opções gráficas e F9 mostra o desempenho.") : T("Whiplash AMD v2: opções de abertura com os padrões da equipe. O cache e as configurações ficam separados da versão anterior.")
            : scarlett
            ? T("As opções de imagem do ScarlettPort (as mesmas do launcher dele). Cada mudança já fica salva e vale quando você clicar em JOGAR.")
            : xmem
            ? T("As opções do run.sh do VIctory xmem (as mesmas do README dele). Cada mudança já fica salva e vale quando você clicar em JOGAR.")
            : whipNv
            ? T("As mesmas opções do menu F1 do Whiplash NVIDIA (o mesmo arquivo: mudou aqui, muda lá). Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu, F3 o painel.")
            : whip
            ? T("As escolhas do launcher do Whiplash AMD, aqui no launcher. Cada mudança já fica salva e vale quando você clicar em JOGAR.")
            : leila
            ? T("As opções do launcher do Leila, aqui no launcher, com os mesmos padrões. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre os saves e as teclas, F4 o mod menu dele.")
            : turing
            ? T("As mesmas opções do menu F1 do Turing (o mesmo arquivo: mudou aqui, muda lá), mais os ajustes de 6 GB e os gráficos do próprio jogo, que o launcher liga como o script deles. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu, F3 o painel.")
            : mini
            ? T("As mesmas opções do menu F1 do MiniVI (o mesmo arquivo: mudou aqui, muda lá). Ele se ajusta sozinho à memória da placa. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu, F3 o painel.")
            : sand
            ? T("As mesmas opções do menu F1 do SandBar (o mesmo arquivo: mudou aqui, muda lá). Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu, F3 o painel.")
            : wolf
            ? T("As opções da janela do Old Wolf, aqui no launcher, com os mesmos padrões. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F3 mostra o painel; com o MOD MENU ligado, F4 abre o LDR Menu.")
            : larp
            ? T("Diferente dos outros ports: os gráficos do larp se ajustam DENTRO do jogo, apertando F10 (DLSS ou FSR, geração de quadros, Reflex e idioma; fica salvo para as próximas partidas). Aqui ficam só as opções de abertura, que valem no próximo JOGAR.")
            : belo
            ? T("As opções do scripts\\play.ps1 do Belobug, aqui no launcher, com os mesmos padrões. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: com o MOD MENU ligado, F4 abre o LDR Menu.")
            : rev
            ? T("As opções do launcher do ReVIctory, aqui no launcher. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu dele, F3 o painel.")
            : hound || vlike
            ? T("As mesmas opções da janela do port, aqui no launcher. Cada mudança já fica salva e vale quando você clicar em JOGAR. As opções avançadas continuam na janela dele (botão JANELA DO PORT).")
            : jnv
            ? T("As escolhas do launcher do jaxe NVIDIA (jaxe.ps1), aqui no launcher. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu dele, F3 o painel.")
            : mandy
            ? T("As opções de abertura do mandy (as mesmas do launcher dele). Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu completo, F3 o painel e F4 o trainer dele.")
            : amd
            ? T("As mesmas opções do launcher do XEN. Cada mudança já fica salva e vale quando você clicar em JOGAR. \"Padrão do perfil\" deixa valer o que o perfil escolhido define. No jogo: F2 ou ~ liga o mouse na câmera, F3 mostra o painel.")
            : fox ? T("O cool_fox não tem menu F1: cada perfil liga as opções que ele recomenda para um tipo de placa. Vale quando você clicar em JOGAR.")
            : T("São as mesmas opções do menu F1. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu completo, F3 mostra o painel de estatísticas.");
        SettingsResetBtn.Content = amd ? T("PADRÃO DO XEN") : six ? T("PADRÃO DO SIXMOON") : don ? T("PADRÃO DO DONNIE") : dar ? T("PADRÃO DO DARNER") : fox ? T("PADRÃO DO COOL FOX") : mandy ? T("PADRÃO DO MANDY")
            : whip ? T("PADRÃO DO WHIPLASH") : hound || vamd || jnv || scarlett || rev || wolf || belo || larp || sand || mini || turing || leila || xmem ? T("PADRÃO") : T("PADRÃO DO VICTORY");
        BindingsOpenBtn.Content = hound || vlike ? T("JANELA DO PORT") : T("TECLAS E MOUSE");
        ToolTip.SetTip(BindingsOpenBtn, hound || vlike ? T("Abre a janela do próprio port: opções avançadas, teclas, consertar shaders, logs") : T("Escolher as teclas do mouse e teclado do Victory"));
        ToolTip.SetTip(SettingsResetBtn, amd ? T("Volta todas as opções do XEN ao padrão (perfil Principal)")
            : fox ? T("Volta para o perfil automático (pela placa) e tira as opções escolhidas aqui")
            : mandy ? T("Volta todas as opções do mandy ao padrão dele")
            : jnv ? T("Volta todas as opções do jaxe NVIDIA ao padrão (o menu F1 dele fica como está)")
            : six ? T("Apaga o sixmoon-settings.txt e volta tudo ao padrão (inclusive as opções avançadas do F1)")
            : donAmd ? T("Volta todas as opções do Donnie AMD ao padrão dele")
            : don ? T("Apaga o donnie-settings.txt e volta tudo ao padrão (inclusive as opções avançadas do F1)")
            : dar ? T("Apaga o darner-settings.txt e volta tudo ao padrão (inclusive as opções avançadas do F1)")
            : T("Apaga o victory-settings.txt e volta tudo ao padrão (inclusive as opções avançadas do F1)"));
        // NVIDIA: troca as teclas (bindings.ini); AMD: mostra as teclas fixas do XEN; sixmoon: as teclas ficam no F1 dele (CONTROLES)
        BindingsOpenBtn.IsVisible = true; // Victory: troca as teclas; os outros: as teclas deles (foxhound/VIctory AMD: a janela do port)
        PreloadIntro.Text = amd
            ? T("Monta os pipelines das partidas anteriores e guarda na biblioteca, para o jogo não travar montando eles enquanto você joga. Jogue um pouco antes (a primeira partida ensina quais são), feche o jogo e pré-compile. Se parar no meio, o que já foi feito fica guardado. Uma versão nova do XEN ou do driver de vídeo pode pedir de novo.")
            : fox ? T("Traduz todos os shaders do jogo e monta os pipelines das partidas anteriores, com as opções do perfil escolhido, para o jogo não parar para fazer isso enquanto você joga. Os pipelines só aparecem depois de jogar um pouco pelo launcher. Se parar no meio, o que já foi feito fica guardado. Uma versão nova do cool_fox, outro perfil ou um driver novo podem pedir de novo.")
            : six ? T("Traduz todos os shaders do jogo e monta os pipelines das partidas anteriores (a mesma do PRÉ-TRADUZIR do F1 do sixmoon), para o jogo não parar para fazer isso enquanto você joga. Pode demorar bastante (depende mais do processador). Se parar no meio, o que já foi feito fica guardado e a próxima vez continua dali. Uma versão nova do sixmoon ou do driver de vídeo pode pedir de novo.")
            : donAmd ? T("Traduz os shaders do jogo e monta os pipelines das partidas anteriores (a mesma preparação da janela do Donnie AMD), para o jogo não parar para fazer isso enquanto você joga. Se parar no meio, o que já foi feito fica guardado. Uma versão nova do Donnie AMD ou do driver de vídeo pode pedir de novo.")
            : don ? T("Traduz todos os shaders do jogo e monta os pipelines das partidas anteriores (a mesma do PRÉ-TRADUZIR do F1 do Donnie), para o jogo não parar para fazer isso enquanto você joga. Pode demorar bastante (depende mais do processador). Se parar no meio, o que já foi feito fica guardado e a próxima vez continua dali. Uma versão nova do Donnie ou do driver de vídeo pode pedir de novo.")
            : jnv ? T("Traduz todos os shaders do jogo e monta os pipelines com o jaxe NVIDIA (do jeito escolhido em CONFIGURAR, \"Pré-compilar antes de jogar\"), sem abrir o jogo. O JOGAR também prepara o que faltar. Uma versão nova do jaxe ou do driver de vídeo pode pedir de novo.")
            : dar ? T("Traduz todos os shaders do jogo e monta todos os pipelines que as partidas anteriores criaram (o mesmo do PRELOAD SHADERS do F1 do Darner), para o jogo não parar para fazer isso enquanto você joga. Pode demorar bastante (depende mais do processador). Se parar no meio, o que já foi feito fica guardado e a próxima vez continua dali. Uma versão nova do Darner ou do driver de vídeo pode pedir de novo.")
            : T("Traduz todos os shaders do jogo e monta os pipelines das partidas anteriores, para o jogo não parar para fazer isso enquanto você joga. Pode demorar bastante (depende mais do processador). Se parar no meio, o que já foi feito fica guardado e a próxima vez continua dali. Uma versão nova do Victory ou do driver de vídeo pode pedir de novo.");

        // a placa do PC: avisa se parece ser da outra marca
        var name = GpuName();
        var suggested = SuggestedGpu();
        var mismatch = suggested is not null && suggested != PortVendor;
        GpuHint.Text = name.Length == 0 ? ""
            : mismatch ? (amd || vlike ? F("⚠ Sua placa: {0}. Para NVIDIA, escolha NVIDIA.", name) : F("⚠ Sua placa: {0}. Para AMD, escolha AMD.", name))
            : F("Sua placa: {0}", name);
        GpuHint.Foreground = mismatch ? Yellow : new SolidColorBrush(Color.Parse("#80FFFFFF"));
        GpuHint.IsVisible = name.Length > 0;
        ToolTip.SetTip(VendorNvidiaBtn, T("Victory NVIDIA: para placas GeForce RTX e GTX 16"));
        ToolTip.SetTip(VendorAmdBtn, T("RAZDA4A XEN: para placas Radeon RX 6000, 7000 e 9000 (RDNA2 ou mais nova)"));
        ToolTip.SetTip(VendorSixmoonBtn, T("sixmoon: outro port para placas NVIDIA RTX, com menu F1 próprio"));
        ShowDonnieFlavor();
        ToolTip.SetTip(VendorDonnieBtn, T("Donnie (beta): o port do próprio Launcher do Rafa, nascido do sixmoon, para placas NVIDIA RTX, com menu F1 próprio"));
        ToolTip.SetTip(VendorDarnerBtn, T("Darner (novo): o VIctory NVIDIA com o nome novo e o trabalho mais recente, para placas NVIDIA RTX, numa pasta só dele"));
        ToolTip.SetTip(VendorCoolFoxBtn, T("cool_fox: outro port da família do Victory, para NVIDIA e AMD, com perfis para placas de 4 GB, 8 GB e AMD"));
        ToolTip.SetTip(VendorVamdBtn, T("VIctory AMD: fork do RAZDA4A XEN para placas AMD RX 6000 ou mais novas, com FSR 4 também nas RX 6000/7000, ajuste automático e mouse e teclado no carro."));
        ToolTip.SetTip(VendorJaxeNvBtn, T("jaxe NVIDIA (em teste): o jaxe com DLSS, geração de quadros e NVIDIA Reflex para placas NVIDIA RTX. Sai na mesma release do VIctory AMD, numa pasta só dele."));
        ToolTip.SetTip(VendorMandyBtn, T("mandy (em teste): a continuação do Leonida, da família do Victory, para NVIDIA e AMD, com menu F1, trainer no F4 e Frame Generation. Compilado pelo launcher a partir do código deles."));
        ToolTip.SetTip(VendorScarlettBtn, T("ScarlettPort (em teste): runtime próprio com a engine baseada no Victory NVIDIA, para NVIDIA e AMD, com DLSS, geração de quadros e importação de save do PS5."));
        ToolTip.SetTip(VendorFoxhoundBtn, T("foxhound (em teste): port novo para placas NVIDIA RTX, com DLSS e Frame Generation."));
        ToolTip.SetTip(VendorXmemBtn, T("VIctory xmem (Linux, em teste): o VIctory no Linux com placa AMD, com um driver Mesa modificado. O launcher baixa e prepara tudo pelo setup.sh dele."));
        ToolTip.SetTip(VendorReVictoryBtn, T("ReVIctory: fork do VIctory para placas AMD RX 9000, com FSR 4, geração de quadros e ray tracing. Compilado pelo launcher a partir do código dele."));
        ToolTip.SetTip(VendorLeilaBtn, T("Leila: o VIctory NVIDIA com os patches do Leila (de tshado), mais leve no processador, com DLSS e mod menu F4. Compilado pelo launcher a partir do código dele."));
    }

    /// <summary>
    /// Copia para a pasta do jogo os arquivos embutidos (pasta Extras) que ainda não estão lá.
    /// Retorna false se deu erro (a tela já fica mostrando o erro com "tentar novamente").
    /// </summary>
    private async Task<bool> EnsureExtrasAsync()
    {
        if (!HasFolder) return true;
        // os extras do painel ainda baixando: espera (na primeira partida já estão lá, como os de dentro do .exe)
        if (!_extrasSync.IsCompleted)
        {
            SetBusy(T("Baixando os arquivos extras..."), indeterminate: true);
            try { await _extrasSync; } catch { /* sem eles: joga assim mesmo */ }
        }
        var dir = _settings.GamePath;
        var missing = ExtraFiles.Missing(dir);
        if (missing.Count == 0) return true;

        SetBusy(missing.Count == 1 ? F("Copiando {0}...", System.IO.Path.GetFileName(missing[0].RelPath))
                                   : F("Copiando {0} arquivos extras...", missing.Count), indeterminate: true);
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
                SetBusy(T("Essa pasta precisa de permissão de administrador. Confirme no aviso do Windows..."), true);
                if (Elevation.RelaunchAsAdmin()) { Close(); return false; }
            }
            SetError(T("Sem permissão para gravar na pasta do jogo."), CheckAndUpdateAsync);
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 32 or 33)
        {
            SetError(T("Um arquivo está em uso. Feche o programa e clique em tentar novamente."), CheckAndUpdateAsync);
        }
        catch (Exception ex)
        {
            SetError(F("Erro ao copiar arquivos extras: {0}", ex.Message), CheckAndUpdateAsync);
            ReportLauncherError("Erro ao copiar os arquivos extras", ex);
        }
        return false;
    }

    private bool _extrasSyncing;
    /// <summary>A conferência dos extras do painel em andamento (o JOGAR espera ela terminar, como espera os de dentro do .exe).</summary>
    private Task _extrasSync = Task.CompletedTask;

    /// <summary>
    /// Os extras publicados pelo painel (ServerExtras): baixa em segundo plano o que falta ou mudou na pasta do jogo e as
    /// receitas de torrent do presente. Sem servidor ou sem internet: fica para a próxima abertura.
    /// </summary>
    private Task SyncServerExtrasAsync()
    {
        if (_extrasSyncing || PreviewMode) return _extrasSync;
        return _extrasSync = SyncServerExtrasCoreAsync();
    }

    private async Task SyncServerExtrasCoreAsync()
    {
        _extrasSyncing = true;
        try
        {
            var installed = new Dictionary<string, string>(_settings.ServerExtrasInstalled); // uma cópia: o original é da tela
            var game = HasFolder ? _settings.GamePath : null;
            var (files, recipes) = await Task.Run(() => ServerExtras.SyncAsync(_cfg, game, installed, _cts.Token));
            if (!installed.SequenceEqual(_settings.ServerExtrasInstalled)) { _settings.ServerExtrasInstalled = installed; _settings.Save(); }
            if (recipes) { TorrentDownloads.Reload(); RefreshModsButton(); } // um presente novo (ou que saiu do ar)
        }
        catch (OperationCanceledException) { }
        catch { /* servidor fora do ar: tenta na próxima abertura */ }
        finally { _extrasSyncing = false; }
    }

    /// <summary>O JOGAR: com o mod menu quando a chavinha está ligada (e o port tem mod menu).</summary>
    private Task LaunchAsync() => LaunchAsync(withMods: _settings.ModMenuOn && ModPlayBtn.IsVisible);

    /// <summary>O JOGAR que esperou o preparar antes de jogar (com ou sem mod menu). null = nenhum esperando.</summary>
    private bool? _playAfterPreload;
    /// <summary>O preparar antes de jogar já rodou para este JOGAR (não roda de novo se acabou sem nada para montar).</summary>
    private bool _preloadDoneForPlay;

    /// <summary>Os ports que preparam os shaders sozinhos a cada JOGAR (foxhound, mandy e jaxe NVIDIA) não precisam do launcher.</summary>
    private bool PortPreparesOnPlay => IsFoxhound || IsMandy || IsJaxeNv || IsLarpAny || IsWhipNv && IsWhiplashV2;

    private bool NeedsPreloadBeforePlay()
    {
        if (_preloadDoneForPlay) { _preloadDoneForPlay = false; return false; }
        if (!_settings.PreloadBeforePlayOn || PortPreparesOnPlay || PreviewMode || ResolveLaunchExe() is null) return false;
        // feito sem pipelines para montar ainda (nunca jogou por ele): não força de novo; o jogo anota, e o próximo
        // PRÉ-COMPILAR (ou a próxima versão) monta. Antes, sem registro, o preparar rodava a cada JOGAR (report #3, 02/12).
        if (PreloadRec is not null && PreloadStaleReason() is null) return false;
        // Uma vez só por versão do port e driver: se o preparar deu erro ou foi parado, não fica registro de feito, e
        // ele voltava a cada JOGAR ("toda hora pede para fazer os shaders"). Depois da primeira tentativa o JOGAR abre
        // o jogo; a linha SHADERS continua dizendo que falta, e o PRÉ-COMPILAR segue à mão.
        if (_settings.PreloadAsked.GetValueOrDefault(PreloadRecKey) is { } asked)
        {
            var at = asked.IndexOf('|'); // a versão não tem '|'; a lista de placas tem
            if (at >= 0 && asked[..at] == (Installed?.Tag ?? "") && (GpuInfo.Current.Length == 0 || GpuInfo.SameDrivers(asked[(at + 1)..], GpuInfo.Current)))
                return false;
        }
        if (HasFolder)
        {
            _settings.PreloadAsked[PreloadRecKey] = $"{Installed?.Tag}|{GpuInfo.Current}";
            _settings.Save();
        }
        return true;
    }

    /// <param name="withMods">JOGAR COM MOD MENU: instala o mod menu se faltar (ou se tem um mais novo) e liga o carregador.</param>
    private async Task LaunchAsync(bool withMods, bool skipVersionCheck = false)
    {
        if (_launching) return; // já está abrindo: o segundo clique não abre outro jogo
        if (!HasGame) { SetNeedGame(); return; }
        if (_preloadRunning) { OpenPreload(); return; } // os dois juntos disputariam os mesmos arquivos
        // o Foxhound.exe que ficou aberto depois de uma partida (sem jogo): fecha, para o novo abrir com o mod menu e as
        // opções de agora (um Play nele abriria sem o mod menu)
        if (IsFoxhound && !PreviewMode) await Task.Run(Foxhound.CloseIdleLauncher);
        if (SaveBackups.GameRunning()) { SetGameRunning(); return; }
        if (PcBlockers().Count > 0) { OpenPcCheck(beforePlay: true); return; } // algo vermelho: avisa antes (dá para jogar mesmo assim)
        // VIctory AMD, Donnie AMD e jaxe NVIDIA leem o executável do jogo no MicrosoftGame.Config da pasta do jogo: vazio
        // ou sem a linha do executável, o script deles quebrava com "Exceção ao chamar Match ... Valor não pode ser nulo"
        // (report #26, 03/12). Aqui o aviso diz o que fazer.
        if ((IsVamdLike || IsJaxeNv) && GameConfigProblem(_settings.GamePath) is { } why) { SetError(why, () => LaunchAsync(withMods, skipVersionCheck)); return; }
        // VIctory AMD: uma vez, desfaz o Qualidade + detalhe Alto que a v3.1.10/v3.1.11 gravaram (volta a ser como na v3.1.7)
        if (IsVamd && !_settings.VamdLookUndone && !PreviewMode)
        {
            _settings.VamdLookUndone = true;
            _settings.Save();
            try { VamdSettings.UndoRestoredLook(VamdDir); }
            catch { /* sem acesso ao jaxe.ini: fica como está */ }
        }
        if (withMods && !skipVersionCheck && ShowModVersionAdvice()) return; // tem uma versão mais estável para o mod menu
        if (NeedsPreloadBeforePlay())
        {
            // preparar antes de jogar (ligado em PRÉ-COMPILAR): versão nova do port, driver novo ou nunca feito. Abre a
            // tela com as etapas e, quando terminar, o JOGAR continua sozinho.
            _playAfterPreload = withMods;
            if (!PreparePreload()) { _playAfterPreload = null; UpdatePreloadButtons(); PreloadOverlay.IsVisible = true; return; }
            await StartOrStopPreloadAsync();
            return;
        }
        _launching = true;
        try { await LaunchCoreAsync(withMods); }
        finally { _launching = false; ModMenu.SetForNextLaunch(false); }
    }

    private async Task LaunchCoreAsync(bool withMods)
    {
        SetBusy(T("Abrindo o jogo..."), true);
        SetPrimary(T("CARREGANDO..."), PlayIcon, null, enabled: false);
        if (!await EnsureExtrasAsync()) return;
        // o carregador do mod menu fica ao lado do .exe do port: não abre o jogo no meio da atualização dele
        try { await _modMenuUpdate; } catch { /* segue */ }
        if (withMods && !await EnsureModMenuAsync()) return;
        if (IsLeila && !await EnsureLeilaD3d12Async()) return;
        if (IsDarner) await EnsureDarnerSdksAsync();
        if (IsJaxeNv) await EnsureJaxeNvFilesAsync();
        var exe = ResolveLaunchExe();
        if (exe is null) { SetError(T("Não encontramos o executável instalado."), InstallAsync); return; }
        // geração de quadros do DLSS numa placa que não faz (RTX 20/30): vira a do FSR 3, que roda nela (FrameGenCard)
        var fgFix = IsVictory ? FrameGenCard.Apply(VictorySettings.FilePath, "VICTORY_", GpuInfo.Current)
            : IsSixmoon ? FrameGenCard.Apply(SixmoonSettings.FilePath, "SIXMOON_", GpuInfo.Current)
            : IsDonnie ? FrameGenCard.Apply(DonnieSettings.FilePath, "DONNIE_", GpuInfo.Current)
            : IsDarner ? FrameGenCard.Apply(DarnerSettings.FilePath, "DARNER_", GpuInfo.Current)
            : IsSandBar ? FrameGenCard.Apply(SandBar.SettingsFilePath, "VICTORY_", GpuInfo.Current)
            // o MiniVI com o MFG Unlocker ligado no F1 dele faz a do DLSS nas RTX 20 e 30: aí não mexe
            : IsMiniVi && !MiniVi.MfgUnlocker() ? FrameGenCard.Apply(MiniVi.SettingsFilePath, "VICTORY_", GpuInfo.Current)
            // o Turing também (é o mesmo F1 do VIctory NVIDIA, com o mesmo MFG Unlocker)
            : IsTuring && !Turing.MfgUnlocker() ? FrameGenCard.Apply(Turing.SettingsFilePath, "VICTORY_", GpuInfo.Current)
            : null;
        if (fgFix is not null) SetBusy(T("Abrindo o jogo... (sua placa não faz a geração de quadros do DLSS: o launcher trocou para a do FSR 3, que roda nela)"), true);
        if (IsVictory) ApplyControllerMnk();
        if (IsSixmoon) ApplySixmoonControllerMnk(Controllers.Scan(), restore: true);
        if (IsDonnie) ApplyDonnieControllerMnk(Controllers.Scan(), restore: true);
        await AutoBackupSavesAsync();
        try
        {
            // o port herda a variável do launcher na hora em que abre: "1" só durante esse Start
            ModMenu.SetForNextLaunch(withMods && ModMenu.Supported(PortKey), ModMenuEngine);
            // o LDR Menu no idioma do launcher (zrox.toml ao lado do .exe do port)
            if (withMods && ModMenuEngine == ModMenu.EngineLrafa) ModMenu.WriteLanguage(PortKey, _settings.GamePath, Tr.Lang);
            _gameWithMods = withMods && ModMenu.Supported(PortKey);
            _gameModEngine = ModMenuEngine;
            GameSplash.AllowGameToTakeFocus(); // o jogo (aberto sem janela preta) pode ficar na frente, com o controle respondendo
            _ = GameSplash.FocusGameWindowAsync(TimeSpan.FromMinutes(10), _cts.Token);
            var (consoleFiles, consoleDirs) = GameConsoleSources(PortKey);
            StartConsole(PortKey, T("JOGAR"), consoleFiles, consoleDirs); // o TERMINAL da página mostra o que o port escreve
            if (IsAmd) StartXen();
            else if (IsSixmoon) StartSixmoon(exe);
            else if (IsDonnie) StartDonnie(exe);
            else if (IsDarner) StartDarner(exe);
            else if (IsCoolFox) StartCoolFox();
            else if (IsFoxhound) StartFoxhound("--play");
            else if (IsVamdLike) StartVamd("-NoGui");
            else if (IsMandy) StartMandy();
            else if (IsJaxeNv) StartJaxeNv();
            else if (IsScarlett) StartScarlett();
            else if (IsReVictory) StartReVictory();
            else if (IsOldWolf) StartOldWolf();
            else if (IsBelobug) StartBelobug();
            else if (IsLarpAny) await StartLarpAsync();
            else if (IsSandBar) StartSandBar();
            else if (IsMiniVi) StartMiniVi();
            else if (IsTuring) StartTuring();
            else if (IsLeila) StartLeila();
            else if (IsWhiplash) StartWhiplash();
            else if (IsXmem) await StartXmemAsync();
            else
            {
                // sem janela preta: o que o Victory escreve vai para o TERMINAL da página (e as variáveis extras do AVANÇADO)
                var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(exe)! };
                PortEnv.Clean(psi, "nvidia");
                ApplyExtraEnv(psi, "nvidia");
                TrackStarter(StartPort(psi, "nvidia"));
            }
            ModMenu.SetForNextLaunch(false);
            WatchGame();
            if (ModsRunning || _settings.ReturnAfterGame || Online.Enabled(_cfg)) // com o contador: fica para contar "jogando"
            {
                // não fecha: fica perto do relógio (o download do presente continua) e volta quando o jogo fechar
                SetBusy(T("Iniciando... bom jogo!"), true);
                SetPrimary(T("CARREGANDO..."), PlayIcon, null, enabled: false);
                await Task.Delay(1200);
                SetGameRunning(ModsRunning ? "Jogo aberto. O download do Presente de Natal continua aqui perto do relógio."
                    : withMods ? T("Jogo aberto com o mod menu (em teste): no modo história, F4 (ou RB + seta esquerda no controle) abre o menu.") : null);
                GoToBackground();
                _ = ShowGameSplashAsync();
                return;
            }
            SetBusy(T("Iniciando... bom jogo!"), true);
            SetPrimary(T("CARREGANDO..."), PlayIcon, null, enabled: false);
            await Task.Delay(1200);
            if (_settings.GameSplash && OperatingSystem.IsWindows())
            {
                // o launcher some e fica esperando a janela do jogo para mostrar o "LRafa"; depois fecha
                Hide();
                await ShowGameSplashAsync();
                if (IsVisible) { SetReady(T("Tudo certo! Você já está na versão mais recente.")); return; } // abriram o launcher de novo nesse meio tempo
            }
            Close();
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 4551)
        {
            // ERROR_SYSTEM_INTEGRITY_POLICY: o Controle Inteligente de Aplicativos (Smart App Control) ou uma política
            // de controle de aplicativos do Windows bloqueou o .exe do port (programa novo, sem assinatura digital)
            SetError(F("O Windows bloqueou o {0} (Controle Inteligente de Aplicativos): ele não deixa abrir programas novos sem assinatura digital. Os ports não têm assinatura.", EngineName), LaunchAsync);
            ShowStatusAction(FixAction.SmartAppControl, T("ABRIR A SEGURANÇA DO WINDOWS"));
            ReportLauncherError(F("O {0} não abriu", EngineName), ex);
        }
        catch (Exception ex)
        {
            SetError(F("Não foi possível abrir: {0}", ex.Message), LaunchAsync);
            ReportLauncherError(F("O {0} não abriu", EngineName), ex);
        }
    }

    /// <summary>
    /// Abre o jogo pelo XEN: escreve onde está o jogo (config.bat) e as escolhas do CONFIGURAR, e roda o script
    /// dele ("RAZDA4A XEN.bat --no-gui", com as opções avançadas por cima). A janela de console é a do XEN.
    /// </summary>
    private void StartXen()
    {
        var dir = XenDir ?? throw new InvalidOperationException(T("Escolha a pasta do jogo."));
        if (Xen.RuntimeRunning()) throw new InvalidOperationException(T("O RAZDA4A XEN já está aberto. Feche o jogo antes de abrir de novo."));
        var game = Xen.GameExe(_cfg, _settings.GamePath) ?? throw new InvalidOperationException(T("Não achei o executável do jogo nesta pasta."));
        Xen.WriteConfig(dir, _settings.GamePath, game);
        Xen.WriteOptionFiles(dir, Xen.Current(_settings));
        var bat = Xen.PrepareLaunchBat(dir) ? Xen.RafaLaunchBat : Xen.LaunchBat;
        var psi = Xen.BatStartInfo(dir, bat, "--no-gui");
        PortEnv.Clean(psi, "amd"); // nada do Victory NVIDIA nem do sixmoon (ele usa a pasta e as opções dele)
        ApplyExtraEnv(psi, "amd");
        TrackStarter(StartPort(psi, "amd")); // sem a janela do console: vai para o TERMINAL
    }

    // ------------------------------------------------------------------ pastas (tudo do port num lugar só)

    private CancellationTokenSource? _foldersCts;

    /// <param name="IsFile">Um arquivo: ABRIR mostra a pasta dele com o arquivo selecionado.</param>
    /// <param name="Measure">Mostrar o tamanho (somado em segundo plano: o cache pode ter milhares de arquivos).</param>
    /// <param name="Actions">Botões além do ABRIR (MUDAR, LIMPAR...).</param>
    private sealed record FolderItem(string Label, string Help, string? Path, bool IsFile = false, bool Measure = true,
        (string Text, string Tip, Func<Task> Run)[]? Actions = null);

    private bool _foldersBusy;
    /// <summary>LIMPAR pede um segundo clique (CONFIRMAR): guarda qual está armado.</summary>
    private string? _clearArmed;

    /// <summary>
    /// As pastas do port escolhido, as mesmas que ele usa (o launcher não move nada), mais as do launcher.
    /// Victory e sixmoon: %LOCALAPPDATA%\victory ou \sixmoon (ou %VICTORY_HOME% / %SIXMOON_HOME%);
    /// XEN: tudo dentro da pasta dele, na pasta do jogo.
    /// </summary>
    private List<FolderItem> FolderItems()
    {
        string P(params string[] parts) => System.IO.Path.Combine(parts);
        var game = HasFolder ? _settings.GamePath : null;
        var list = new List<FolderItem>();
        if (IsAmd)
        {
            var xen = XenDir;
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? (xen is null ? null : P(xen, "data"))));
            list.Add(new(T("CONFIGURAÇÕES"), T("As escolhas do CONFIGURAR, no formato do launcher do XEN."), xen is null ? null : P(xen, Xen.PrefsFile), IsFile: true, Measure: false));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), xen is null ? null : P(xen, "logs")));
            list.Add(CacheItem(xen is null ? null : P(xen, "cache"), "amd"));
            list.Add(new(T("PORT INSTALADO"), "RAZDA4A XEN", xen));
        }
        else if (IsXmem)
        {
            list.Add(new(F("DADOS DO {0}", "XMEM"), T("Saves, cache de shaders e logs do VIctory xmem (a pasta local dele)."), Xmem.StateDir));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? Xmem.DataDir));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), Xmem.LogDir));
            list.Add(CacheItem(Xmem.CacheDir, "xmem"));
            list.Add(new(T("PORT INSTALADO"), "VIctory xmem", Xmem.Root));
        }
        else if (IsWhiplash)
        {
            var wname = IsWhipNv ? "Whiplash NVIDIA" : "Whiplash AMD";
            list.Add(new(F("DADOS DO {0}", wname.ToUpperInvariant()), F("Saves, cache de shaders e logs do {0} (numa pasta só dele: não mistura com os do Victory).", wname), WhiplashHome(PortKey)));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? System.IO.Path.Combine(WhiplashHome(PortKey), "data", SaveBackups.TitleFolderFor(_settings.GamePath), "saves")));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), IsWhipNv && !IsWhiplashV2 ? Whiplash.LogDir(PortKey) : LauncherLogDir));
            list.Add(CacheItem(System.IO.Path.Combine(WhiplashHome(PortKey), "cache"), PortKey));
            list.Add(new(T("PORT INSTALADO"), wname, game is null ? null : System.IO.Path.Combine(game, Whiplash.Folder(PortKey))));
        }
        else if (IsReVictory)
        {
            list.Add(new(F("DADOS DO {0}", "REVICTORY"), T("Saves, cache de shaders e logs do ReVIctory (os mesmos do launcher dele)."), ReVictory.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? ReVictory.DataDir));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), ReVictory.LogDir));
            list.Add(CacheItem(ReVictory.CacheDir, "revictory"));
            list.Add(new(T("PORT INSTALADO"), "ReVIctory", game is null ? null : System.IO.Path.Combine(game, ReVictory.Folder)));
        }
        else if (IsOldWolf)
        {
            list.Add(new(F("DADOS DO {0}", "OLD WOLF"), T("Saves, cache de shaders, teclas e o skip.txt do Old Wolf (os mesmos do launcher dele)."), OldWolf.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? OldWolf.DataDir));
            list.Add(CacheItem(OldWolf.CacheDir, OldWolf.Key));
            list.Add(new(T("PORT INSTALADO"), "Old Wolf", game is null ? null : System.IO.Path.Combine(game, OldWolf.Folder)));
        }
        else if (IsBelobug)
        {
            list.Add(new(F("DADOS DO {0}", "BELOBUG"), T("Saves e cache de shaders do Belobug (só dele: não se misturam com o Victory NVIDIA)."), Belobug.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? Belobug.DataDir));
            list.Add(CacheItem(Belobug.CacheDir, Belobug.Key));
            list.Add(new(T("PORT INSTALADO"), "Belobug", game is null ? null : System.IO.Path.Combine(game, Belobug.Folder)));
        }
        else if (IsLarpAny)
        {
            var lp = CurLarp;
            list.Add(new(F("DADOS DO {0}", lp.Name.ToUpperInvariant()), F("Saves, ajustes do F10 e cache de shaders do {0} (só dele: uma versão nova não apaga).", lp.Name), lp.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? lp.DataDir));
            list.Add(CacheItem(lp.CacheDir, lp.Key));
            list.Add(new(T("PORT INSTALADO"), lp.Name, game is null ? null : System.IO.Path.Combine(game, lp.Folder)));
        }
        else if (IsSandBar)
        {
            list.Add(new(F("DADOS DO {0}", "SANDBAR"), T("Saves, cache de shaders, logs, teclas, as escolhas do F1 e o Streamline do SandBar (numa pasta só dele: não mistura com os do Victory)."), SandBar.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? SandBar.DataDir));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), SandBar.LogDir));
            list.Add(CacheItem(SandBar.CacheDir, SandBar.Key));
            list.Add(new(T("PORT INSTALADO"), "SandBar", game is null ? null : System.IO.Path.Combine(game, SandBar.Folder)));
        }
        else if (IsMiniVi)
        {
            list.Add(new(F("DADOS DO {0}", "MINIVI"), T("Saves, cache de shaders, logs, teclas, as escolhas do F1 e o Streamline do MiniVI (numa pasta só dele: não mistura com os do Victory)."), MiniVi.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? MiniVi.DataDir));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), MiniVi.LogDir));
            list.Add(CacheItem(MiniVi.CacheDir, MiniVi.Key));
            list.Add(new(T("PORT INSTALADO"), "MiniVI", game is null ? null : System.IO.Path.Combine(game, MiniVi.Folder)));
        }
        else if (IsTuring)
        {
            list.Add(new(F("DADOS DO {0}", "TURING"), T("Saves, cache de shaders, logs, teclas, as escolhas do F1 e o Streamline do Turing (numa pasta só dele: não mistura com os do Victory)."), Turing.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? Turing.DataDir));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), Turing.LogDir));
            list.Add(CacheItem(Turing.CacheDir, Turing.Key));
            list.Add(new(T("PORT INSTALADO"), "Turing", game is null ? null : System.IO.Path.Combine(game, Turing.Folder)));
        }
        else if (IsLeila)
        {
            list.Add(new(F("DADOS DO {0}", "LEILA"), T("Saves, cache de shaders, logs, teclas e o Streamline do Leila (os mesmos do launcher dele)."), Leila.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? Leila.DataDir));
            list.Add(new(T("SAVES EM JSON"), T("Cada save da história também em JSON, para ler ou guardar."), System.IO.Path.Combine(Leila.Home, "saves-json")));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), Leila.LogDir));
            list.Add(CacheItem(Leila.CacheDir, Leila.Key));
            list.Add(new(T("PORT INSTALADO"), "Leila", game is null ? null : System.IO.Path.Combine(game, Leila.Folder)));
        }
        else if (IsScarlett)
        {
            list.Add(new(F("DADOS DO {0}", "SCARLETTPORT"), T("Saves, cache de shaders, logs e teclas do ScarlettPort (os mesmos do launcher dele)."), Scarlett.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? Scarlett.DataDir));
            list.Add(new(T("TECLAS"), T("As teclas do mouse e teclado (TECLAS, na linha CONTROLE)."), System.IO.Path.Combine(Scarlett.Home, "bindings.ini"), IsFile: true, Measure: false));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), Scarlett.LogDir));
            list.Add(CacheItem(Scarlett.CacheDir, "scarlett"));
            list.Add(new(T("PORT INSTALADO"), "ScarlettPort", game is null ? null : System.IO.Path.Combine(game, Scarlett.Folder)));
        }
        else if (IsMandy)
        {
            list.Add(new(F("DADOS DO {0}", "MANDY"), T("Saves e cache de shaders do mandy (os mesmos do launcher dele)."), Mandy.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? Mandy.DataDir));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), Mandy.LogDir));
            list.Add(CacheItem(Mandy.CacheDir, "mandy"));
            list.Add(new(T("PORT INSTALADO"), "mandy", game is null ? null : MandyDir));
        }
        else if (IsJaxeNv)
        {
            var jd = game is null ? null : JaxeNvDir;
            list.Add(new(T("SAVES"), T("O progresso do jogo (na pasta do jaxe NVIDIA, separado do VIctory AMD)."), SaveSource ?? (jd is null ? null : JaxeNvidia.DataDir(jd))));
            list.Add(new(T("MENU F1"), T("As escolhas do menu F1 dentro do jogo."), jd is null ? null : JaxeNvidia.MenuFile(jd), IsFile: true, Measure: false));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), JaxeNvidia.LogDir));
            list.Add(CacheItem(JaxeNvidia.CacheDir, JaxeNvidia.Key));
            list.Add(new(T("PORT INSTALADO"), "jaxe NVIDIA", jd));
        }
        else if (IsVamdLike)
        {
            var vd = game is null ? null : VamdDir;
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? (vd is null ? null : VictoryAmd.DataDir(vd))));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), vd is null ? null : VictoryAmd.LogDir(vd)));
            list.Add(CacheItem(vd is null ? null : VictoryAmd.CacheDir(vd), PortKey));
            list.Add(new(T("PORT INSTALADO"), IsDonnieAmd ? "Donnie AMD" : "VIctory AMD", vd));
        }
        else if (IsFoxhound)
        {
            list.Add(new(F("DADOS DO {0}", "FOXHOUND"), T("Saves, cache de shaders, opções e logs do foxhound (separados dos do Victory NVIDIA)."), Foxhound.Home));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? Foxhound.DataDir));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), Foxhound.LogDir));
            list.Add(CacheItem(Foxhound.CacheDir, "foxhound"));
            list.Add(new(T("PORT INSTALADO"), "foxhound", game is null ? null : P(game, Foxhound.Folder)));
        }
        else if (IsCoolFox)
        {
            var home = CoolFox.Home;
            var custom = _settings.PortHomes.ContainsKey("coolfox");
            var dataActions = new List<(string, string, Func<Task>)>
            {
                (T("MUDAR"), T("Leva tudo (saves e o cache de shaders) para outra pasta, por exemplo em outro disco"), () => PickPortHomeAsync("coolfox")),
            };
            if (custom) dataActions.Add((T("PADRÃO"), T("Traz de volta para a pasta padrão, no disco do Windows"), () => MovePortHomeAsync("coolfox", null)));
            list.Add(new(F("DADOS DO {0}", "COOL FOX"), T("Saves e o cache de shaders do cool_fox (separados dos do Victory NVIDIA)."), home, Actions: dataActions.ToArray()));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? P(home, "data")));
            var foxDir = game is null ? null : P(game, CoolFox.Folder);
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), foxDir is null ? null : P(foxDir, "logs")));
            list.Add(CacheItem(CoolFox.CacheDir, "coolfox"));
            list.Add(new(T("PORT INSTALADO"), "cool_fox", foxDir));
        }
        else
        {
            var six = IsSixmoon;
            var don = IsDonnie;
            var dar = IsDarner;
            var port = six ? "sixmoon" : don ? Donnie.Key : dar ? Darner.Key : "nvidia";
            var home = six ? Sixmoon.Home : don ? Donnie.Home : dar ? Darner.Home : VictorySettings.Home;
            var custom = _settings.PortHomes.ContainsKey(port);
            var dataActions = new List<(string, string, Func<Task>)>
            {
                (T("MUDAR"), T("Leva tudo (saves, configurações e o cache de shaders) para outra pasta, por exemplo em outro disco"), () => PickPortHomeAsync(port)),
            };
            if (custom) dataActions.Add((T("PADRÃO"), T("Traz de volta para a pasta padrão, no disco do Windows"), () => MovePortHomeAsync(port, null)));
            list.Add(new(F("DADOS DO {0}", (six ? "sixmoon" : don ? "Donnie" : dar ? "Darner" : "Victory").ToUpperInvariant()),
                custom ? T("Saves, configurações, logs e o cache de shaders, na pasta que você escolheu.")
                       : T("Saves, configurações, logs e o cache de shaders. O cache passa de 10 GB: dá para mudar para outro disco."),
                home, Actions: dataActions.ToArray()));
            list.Add(new(T("SAVES"), T("O progresso do jogo."), SaveSource ?? P(home, "data")));
            list.Add(new(T("CONFIGURAÇÕES"), T("As mesmas opções do F1 (o launcher grava aqui também)."),
                six ? SixmoonSettings.FilePath : don ? DonnieSettings.FilePath : dar ? DarnerSettings.FilePath : VictorySettings.FilePath, IsFile: true, Measure: false));
            if (!six && !don) list.Add(new(T("TECLAS"), T("As teclas do mouse e teclado (TECLAS E MOUSE, nas configurações)."), dar ? System.IO.Path.Combine(Darner.Home, "bindings.ini") : Bindings.FilePath, IsFile: true, Measure: false));
            list.Add(new(T("LOGS"), T("Mande estes arquivos quando pedir ajuda com um erro."), P(home, "logs")));
            list.Add(CacheItem(P(home, "cache"), port));
            list.Add(new(T("PORT INSTALADO"), six ? "sixmoon" : don ? "Donnie" : dar ? "Darner" : "Victory NVIDIA",
                game is null ? null : six ? P(game, "sixmoon") : don ? P(game, Donnie.Folder) : dar ? P(game, Darner.Folder) : ResolveLaunchExe() ?? P(game, "victory.exe"), IsFile: !six && !don && !dar, Measure: six || don || dar));
        }
        list.Add(new(T("PASTA DO JOGO"), T("O seu dump (a pasta com o game_scarlett_master.exe)."), game, Measure: false));
        list.Add(new(T("BACKUPS DOS SAVES"), T("Os zips do botão de backup dos saves."), SaveDest));
        var installed = _settings.InstallDir is { Length: > 0 } inst && Directory.Exists(inst) ? inst : null;
        list.Add(new(T("LAUNCHER DO RAFA"),
            installed is not null ? T("Onde o launcher está instalado, com os dados dos ports e os backups.")
                                  : T("Onde o launcher está agora. Instale numa pasta com espaço para juntar tudo lá."),
            installed ?? (Environment.ProcessPath is { } me ? System.IO.Path.GetDirectoryName(me) : null), Measure: false,
            Actions: [(installed is not null ? T("MUDAR") : T("INSTALAR"), T("Escolher onde fica o Launcher do Rafa"), () => { CloseFolders(); OpenInstall(firstTime: false); return Task.CompletedTask; })]));
        list.Add(new(T("PREFERÊNCIAS DO LAUNCHER"), T("As preferências do launcher (pasta do jogo, idioma, o que já foi baixado)."), Settings.Dir));
        return list;
    }

    private FolderItem CacheItem(string? dir, string port) =>
        new(T("CACHE DE SHADERS"), T("Shaders e pipelines já montados. Apagar libera o espaço, mas o jogo monta tudo de novo (engasga até lá; pré-compilar resolve)."),
            dir, Actions: dir is null ? null : [(_clearArmed == dir ? T("CONFIRMAR") : T("LIMPAR"), T("Apaga o cache de shaders deste port"), () => ClearCacheAsync(dir, port))]);

    /// <summary>Jogo, pré-compilação, instalação ou download do port rodando: não dá para mexer nas pastas dele.</summary>
    private string? FoldersBlockedReason() =>
        SaveBackups.GameRunning() ? T("Feche o jogo antes: ele está usando essas pastas.")
        : _preloadRunning ? T("Espere a pré-compilação terminar.")
        : _installs > 0 || Progress.IsVisible && !_launching ? T("Espere terminar o que está rodando.")
        : null;

    private async Task PickPortHomeAsync(string port)
    {
        var result = await PickFoldersAsync(new FolderPickerOpenOptions
        {
            Title = T("Escolha onde guardar os dados do port (de preferência outro disco, com espaço)"),
            AllowMultiple = false,
        });
        var path = result.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        await MovePortHomeAsync(port, PortData.TargetFor(port, path));
    }

    private async Task MovePortHomeAsync(string port, string? target)
    {
        if (_foldersBusy) return;
        if (FoldersBlockedReason() is { } why) { FoldersNote.Foreground = Yellow; FoldersNote.Text = why; return; }
        _foldersBusy = true;
        FoldersList.IsEnabled = false;
        FoldersNote.Foreground = Yellow;
        FoldersNote.Text = T("Movendo... não feche o launcher.");
        var progress = new Progress<(long Done, long Total)>(p =>
            FoldersNote.Text = F("Movendo... {0} de {1}. Não feche o launcher.", Size(p.Done), Size(p.Total)));
        try
        {
            await PortData.MoveAsync(_settings, port, target, progress, _cts.Token);
            OpenFolders();
            FoldersNote.Foreground = Green;
            FoldersNote.Text = target is null ? T("✓ De volta à pasta padrão.") : F("✓ Pronto. Agora o port usa {0}", target);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            FoldersNote.Foreground = Red;
            FoldersNote.Text = F("Não deu para mover: {0}", ex.Message);
        }
        finally
        {
            _foldersBusy = false;
            FoldersList.IsEnabled = FoldersSummary.IsEnabled = true;
        }
    }

    private async Task ClearCacheAsync(string dir, string port)
    {
        if (Whiplash.IsWhiplash(port) && !System.IO.Path.GetFullPath(dir).Equals(System.IO.Path.Combine(WhiplashHome(port), "cache"), StringComparison.OrdinalIgnoreCase))
        { FoldersNote.Text = T("A pasta selecionada não é o cache de shaders."); return; }
        if (_foldersBusy) return;
        if (FoldersBlockedReason() is { } why) { FoldersNote.Foreground = Yellow; FoldersNote.Text = why; return; }
        if (_clearArmed != dir)
        {
            _clearArmed = dir;
            OpenFolders();
            FoldersNote.Foreground = Yellow;
            FoldersNote.Text = T("Clique em CONFIRMAR para apagar o cache de shaders. O jogo vai montar tudo de novo.");
            return;
        }
        _clearArmed = null;
        _foldersBusy = true;
        FoldersList.IsEnabled = FoldersSummary.IsEnabled = false;
        FoldersNote.Foreground = Yellow;
        FoldersNote.Text = T("Apagando...");
        try
        {
            var freed = await PortData.ClearAsync(dir);
            // sem cache, a pré-compilação feita com esse port não vale mais (em qualquer pasta do jogo)
            foreach (var key in _settings.Preloads.Keys.Where(k => port switch
                     {
                         "amd" => k.Contains("|amd", StringComparison.Ordinal),
                         "nvidia" => !k.Contains('|'),
                         _ when Whiplash.IsWhiplash(port) => k.EndsWith("|" + port + (WhiplashV2.Installed(port, _settings) ? "|v2" : ""), StringComparison.Ordinal),
                         _ => k.EndsWith("|" + port, StringComparison.Ordinal), // sixmoon, coolfox, foxhound, vamd, mandy
                     }).ToList())
                _settings.Preloads.Remove(key);
            _settings.Save();
            RefreshPreloadStatus();
            OpenFolders();
            FoldersNote.Foreground = Green;
            FoldersNote.Text = F("✓ {0} liberados.", Size(freed));
        }
        catch (Exception ex)
        {
            FoldersNote.Foreground = Red;
            FoldersNote.Text = F("Não deu para apagar: {0}", ex.Message);
        }
        finally
        {
            _foldersBusy = false;
            FoldersList.IsEnabled = FoldersSummary.IsEnabled = true;
        }
    }

    private void OpenFolders()
    {
        FoldersTitle.Text = F("PASTAS · {0}", PortDisplayName.ToUpperInvariant());
        FoldersNote.Text = "";
        FoldersList.Children.Clear();
        _foldersCts?.Cancel();
        _foldersCts = new CancellationTokenSource();
        var ct = _foldersCts.Token;
        var first = true;
        foreach (var item in FolderItems())
        {
            if (!first) FoldersList.Children.Add(new Rectangle { Classes = { "rowLine" } });
            first = false;
            FoldersList.Children.Add(FolderRow(item, ct));
        }
        FoldersPortTitle.Text = F("PORT ESCOLHIDO · {0}", PortDisplayName.ToUpperInvariant());
        FoldersTitle.Text = T("PASTAS E ESPAÇO");
        BuildSpaceSummary(ct);
        FoldersOverlay.IsVisible = true;
    }

    // ------------------------------------------------------------------ instalar (onde fica o Launcher do Rafa)

    private string _installBase = "";
    private bool _installFirstTime, _installing;

    private void OpenInstall(bool firstTime)
    {
        _installFirstTime = firstTime;
        _installBase = _settings.InstallDir is { Length: > 0 } d ? d : Installer.Suggested();
        InstallNote.Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF"));
        InstallNote.Text = "";
        InstallProgressPanel.IsVisible = false;
        InstallLaterBtn.Content = firstTime ? T("AGORA NÃO") : T("CANCELAR");
        RefreshInstall();
        InstallOverlay.IsVisible = true;
    }

    /// <summary>Os cartões dos discos (o escolhido aceso), a pasta e o que vai para lá.</summary>
    private void RefreshInstall()
    {
        InstallDrives.Children.Clear();
        var chosenRoot = System.IO.Path.GetPathRoot(_installBase) ?? "";
        foreach (var d in Installer.Drives())
        {
            var used = d.Total > 0 ? (d.Total - d.Free) * 100.0 / d.Total : 0;
            var label = d.Root.TrimEnd('\\', '/') + (d.Label.Length > 0 ? "  " + d.Label : "") + (d.IsSystem ? "  · Windows" : "");
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Value = used, Height = 5, MinHeight = 5, Margin = new Thickness(0, 4, 0, 0) };
            bar.Classes.Add("neon");
            var card = new Button
            {
                Width = 172, Margin = new Thickness(0, 0, 8, 8), HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = F("{0} livres", Size(d.Free)), FontSize = 11.5, Foreground = d.Free < (20L << 30) ? Yellow : Green },
                        new TextBlock { Text = F("de {0}", Size(d.Total)), FontSize = 10, Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")) },
                        bar,
                    }
                }
            };
            card.Classes.Add("preset");
            card.Classes.Set("chosen", d.Root.Equals(chosenRoot, StringComparison.OrdinalIgnoreCase));
            var root = d.Root;
            card.Click += (_, _) =>
            {
                if (_installing) return;
                _installBase = System.IO.Path.Combine(root, Installer.FolderName);
                RefreshInstall();
            };
            InstallDrives.Children.Add(card);
        }
        InstallPathText.Text = _installBase;
        ToolTip.SetTip(InstallPathText, _installBase);
        var here = Installer.RunningFrom(_installBase);
        InstallWhat.Text = string.Join("\n", new[]
        {
            here ? T("• O Launcher do Rafa (já está aqui)") : T("• O Launcher do Rafa (os atalhos passam a abrir daqui)"),
            T("• Os dados do Victory e do sixmoon: saves, configurações e o cache de shaders"),
            T("• Os backups dos saves"),
            T("O RAZDA4A XEN continua na pasta do jogo, como sempre."),
        });
        InstallBtn.Content = here && _settings.InstallDir.Length > 0 ? T("PRONTO") : T("INSTALAR AQUI");
    }

    private async Task PickInstallFolderAsync()
    {
        if (_installing) return;
        var result = await PickFoldersAsync(new FolderPickerOpenOptions
        {
            Title = T("Escolha onde instalar o Launcher do Rafa"),
            AllowMultiple = false,
        });
        var path = result.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        _installBase = Installer.BaseFor(path);
        RefreshInstall();
    }

    private void CloseInstall()
    {
        if (_installing) return;
        InstallOverlay.IsVisible = false;
        if (!_installFirstTime) return;
        _settings.InstallAsked = true; // depois dá pelo PASTAS
        _settings.Save();
        if (!_settings.ShortcutsAsked && Shortcuts.Supported) OpenShortcuts(firstTime: true);
    }

    private async Task RunInstallAsync()
    {
        if (_installing) return;
        if (FoldersBlockedReason() is { } why) { InstallNote.Foreground = Yellow; InstallNote.Text = why; return; }
        _installing = true;
        InstallBtn.IsEnabled = InstallLaterBtn.IsEnabled = InstallPickBtn.IsEnabled = InstallDrives.IsEnabled = false;
        InstallProgressPanel.IsVisible = true;
        InstallProgress.IsIndeterminate = true;
        InstallNote.Foreground = Yellow;
        InstallNote.Text = T("Instalando... não feche o launcher.");
        var step = new Progress<string>(t => { InstallNote.Text = t; InstallProgress.IsIndeterminate = true; });
        var bytes = new Progress<(long Done, long Total)>(p =>
        {
            InstallProgress.IsIndeterminate = false;
            InstallProgress.Value = p.Total > 0 ? p.Done * 100.0 / p.Total : 0;
            InstallNote.Text = F("Levando os dados... {0} de {1}", Size(p.Done), Size(p.Total));
        });
        try
        {
            var exe = await Installer.InstallAsync(_settings, _installBase, step, bytes, _cts.Token);
            if (exe is not null)
            {
                InstallNote.Foreground = Green;
                InstallNote.Text = T("✓ Instalado! Abrindo o launcher da pasta nova...");
                await Task.Delay(900);
                Installer.Relaunch(exe);
                Close();
                return;
            }
            InstallNote.Foreground = Green;
            InstallNote.Text = F("✓ Tudo em {0}", _installBase);
            InstallProgressPanel.IsVisible = false;
            await Task.Delay(1200);
            _installing = false;
            CloseInstall();
        }
        catch (UnauthorizedAccessException)
        {
            InstallNote.Foreground = Red;
            InstallNote.Text = T("Sem permissão para gravar nessa pasta. Escolha outra (por exemplo D:\\Launcher do Rafa).");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            InstallNote.Foreground = Red;
            InstallNote.Text = F("Não deu para instalar: {0}", ex.Message);
        }
        finally
        {
            _installing = false;
            InstallBtn.IsEnabled = InstallLaterBtn.IsEnabled = InstallPickBtn.IsEnabled = InstallDrives.IsEnabled = true;
            if (InstallNote.Foreground != Green) InstallProgressPanel.IsVisible = false;
        }
    }

    // ---- espaço usado (gestão): quanto cada port ocupa, com LIMPAR mesmo no port que não está escolhido

    private sealed record SpacePart(string Name, string? Dir, IBrush Color, string? CacheDir, string Port, string[]? Extra = null);

    private List<SpacePart> SpaceParts()
    {
        string P(params string[] parts) => System.IO.Path.Combine(parts);
        var xen = HasFolder ? Xen.Dir(_settings.GamePath) : null;
        var me = Environment.ProcessPath;
        return
        [
            new("Victory NVIDIA", PortData.Home("nvidia"), Pink, P(PortData.Home("nvidia"), "cache"), "nvidia"),
            new("sixmoon", PortData.Home("sixmoon"), new SolidColorBrush(Color.Parse("#B07CFF")), P(PortData.Home("sixmoon"), "cache"), "sixmoon"),
            new("Donnie", PortData.Home(Donnie.Key), new SolidColorBrush(Color.Parse("#FF2F93")), P(PortData.Home(Donnie.Key), "cache"), Donnie.Key),
            new("Darner", PortData.Home(Darner.Key), new SolidColorBrush(Color.Parse("#5CEBFF")), P(PortData.Home(Darner.Key), "cache"), Darner.Key),
            new("cool_fox", CoolFox.Home, new SolidColorBrush(Color.Parse("#3DB5FF")), CoolFox.CacheDir, "coolfox"),
            new("foxhound", Foxhound.Home, new SolidColorBrush(Color.Parse("#FFD166")), Foxhound.CacheDir, "foxhound"),
            new("VIctory AMD", HasFolder ? VamdDirFor("vamd") : null, new SolidColorBrush(Color.Parse("#D8434F")), HasFolder ? VictoryAmd.CacheDir(VamdDirFor("vamd")) : null, "vamd"),
            new("Donnie AMD", HasFolder ? VamdDirFor(Donnie.AmdKey) : null, new SolidColorBrush(Color.Parse("#FF8A2A")), HasFolder ? VictoryAmd.CacheDir(VamdDirFor(Donnie.AmdKey)) : null, Donnie.AmdKey),
            new("RAZDA4A XEN", xen, new SolidColorBrush(Color.Parse("#FF8A3D")), xen is null ? null : P(xen, "cache"), "amd"),
            new("mandy", Mandy.Home, new SolidColorBrush(Color.Parse("#E236AA")), Mandy.CacheDir, "mandy"),
            new("jaxe NVIDIA", JaxeNvidia.Home, new SolidColorBrush(Color.Parse("#76B900")), JaxeNvidia.CacheDir, JaxeNvidia.Key),
            new("ScarlettPort", Scarlett.Home, new SolidColorBrush(Color.Parse("#FF2D95")), Scarlett.CacheDir, "scarlett"),
            new("ReVIctory", ReVictory.Home, new SolidColorBrush(Color.Parse("#9B5CFF")), ReVictory.CacheDir, "revictory"),
            new("Old Wolf", OldWolf.Home, new SolidColorBrush(Color.Parse("#C0C8D8")), OldWolf.CacheDir, OldWolf.Key),
            new("Belobug", Belobug.Home, new SolidColorBrush(Color.Parse("#E5484D")), Belobug.CacheDir, Belobug.Key),
            new("larp", Larp.NvidiaPort.Home, new SolidColorBrush(Color.Parse("#4FB0FF")), Larp.NvidiaPort.CacheDir, Larp.Key),
            new("larp AMD", Larp.AmdPort.Home, new SolidColorBrush(Color.Parse("#FF8A3D")), Larp.AmdPort.CacheDir, Larp.AmdKey),
            new("SandBar", SandBar.Home, new SolidColorBrush(Color.Parse("#E2B866")), SandBar.CacheDir, SandBar.Key),
            new("MiniVI", MiniVi.Home, new SolidColorBrush(Color.Parse("#FFB4A2")), MiniVi.CacheDir, MiniVi.Key),
            new("Turing", Turing.Home, new SolidColorBrush(Color.Parse("#7FE0C2")), Turing.CacheDir, Turing.Key),
            new("Leila", Leila.Home, new SolidColorBrush(Color.Parse("#E8A33D")), Leila.CacheDir, Leila.Key),
            new("Whiplash AMD", WhiplashHome(Whiplash.AmdKey), new SolidColorBrush(Color.Parse("#F0532D")), System.IO.Path.Combine(WhiplashHome(Whiplash.AmdKey), "cache"), Whiplash.AmdKey),
            new("Whiplash NVIDIA", WhiplashHome(Whiplash.NvidiaKey), new SolidColorBrush(Color.Parse("#5BC236")), System.IO.Path.Combine(WhiplashHome(Whiplash.NvidiaKey), "cache"), Whiplash.NvidiaKey),
            new("VIctory xmem", Xmem.StateDir, new SolidColorBrush(Color.Parse("#2EC4B6")), Xmem.CacheDir, "xmem"),
            new(T("Backups dos saves"), SaveDest, Green, null, ""),
            new(T("Launcher do Rafa"), Settings.Dir, Yellow, null, "", me is null ? null : [me]),
        ];
    }

    /// <summary>O topo da tela PASTAS: o total em GB, uma barra com a parte de cada um e uma linha por port (LIMPAR o cache).</summary>
    private void BuildSpaceSummary(CancellationToken ct)
    {
        FoldersSummary.Children.Clear();
        var parts = SpaceParts();
        var total = new TextBlock { Text = T("Somando o espaço..."), FontSize = 22, FontWeight = FontWeight.Black, Foreground = Brushes.White };
        var sub = new TextBlock { FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")), TextWrapping = TextWrapping.Wrap };
        var bar = new Grid { Height = 8, ClipToBounds = true };
        var barBox = new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Background = new SolidColorBrush(Color.Parse("#1FFFFFFF")), Child = bar };
        FoldersSummary.Children.Add(new TextBlock { Text = T("ESPAÇO USADO"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2,
                                                    Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")) });
        FoldersSummary.Children.Add(total);
        FoldersSummary.Children.Add(barBox);

        var sizes = new TextBlock[parts.Count];
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var exists = part.Dir is not null && Directory.Exists(part.Dir);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(0, 2, 0, 0) };
            row.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = part.Color, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            var name = new TextBlock { Text = part.Name, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(name, part.Dir);
            Grid.SetColumn(name, 1);
            row.Children.Add(name);
            sizes[i] = new TextBlock { Text = exists || part.Extra is not null ? "…" : T("nada"), FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#CCFFFFFF")),
                                       VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0), MinWidth = 70, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(sizes[i], 2);
            row.Children.Add(sizes[i]);
            if (part.CacheDir is { } cache && Directory.Exists(cache))
            {
                var clear = new Button { Content = _clearArmed == cache ? T("CONFIRMAR") : T("LIMPAR CACHE"), Padding = new Thickness(10, 5), FontSize = 10 };
                clear.Classes.Add("ghost");
                ToolTip.SetTip(clear, T("Apaga o cache de shaders deste port (o jogo monta de novo)"));
                clear.Click += async (_, _) => await ClearCacheAsync(cache, part.Port);
                Grid.SetColumn(clear, 3);
                row.Children.Add(clear);
            }
            FoldersSummary.Children.Add(row);
        }
        FoldersSummary.Children.Add(sub);

        _ = Task.Run(() => parts.Select(p =>
                (p.Dir is not null && Directory.Exists(p.Dir) ? FolderSize(p.Dir, ct) : 0)
                + (p.Extra ?? []).Where(File.Exists).Sum(f => new FileInfo(f).Length)).ToArray(), ct)
            .ContinueWith(t =>
            {
                if (!t.IsCompletedSuccessfully || ct.IsCancellationRequested) return;
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    var values = t.Result;
                    var sum = values.Sum();
                    total.Text = F("{0} no total", Size(sum));
                    bar.ColumnDefinitions.Clear();
                    bar.Children.Clear();
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 0 || parts[i].Extra is not null) sizes[i].Text = Size(values[i]);
                        if (values[i] <= 0 || sum <= 0) continue;
                        bar.ColumnDefinitions.Add(new ColumnDefinition(values[i], GridUnitType.Star));
                        var seg = new Border { Background = parts[i].Color };
                        Grid.SetColumn(seg, bar.ColumnDefinitions.Count - 1);
                        bar.Children.Add(seg);
                    }
                    // espaço livre no disco onde está o que mais pesa
                    var biggest = Array.IndexOf(values, values.Max());
                    if (parts[biggest].Dir is { } dir && System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(dir)) is { Length: > 0 } root)
                    {
                        try
                        {
                            var d = new DriveInfo(root);
                            sub.Text = F("O que mais ocupa é o {0}, no disco {1} ({2} livres).", parts[biggest].Name, root.TrimEnd('\\', '/'), Size(d.AvailableFreeSpace));
                        }
                        catch { /* disco que não responde */ }
                    }
                });
            }, TaskScheduler.Default);
    }

    private void CloseFolders()
    {
        if (_foldersBusy) return; // movendo: fechar no meio deixaria a pessoa sem ver o fim
        _clearArmed = null;
        _foldersCts?.Cancel();
        FoldersOverlay.IsVisible = false;
    }

    private Control FolderRow(FolderItem item, CancellationToken ct)
    {
        var exists = item.Path is { Length: > 0 } p && (item.IsFile ? File.Exists(p) : Directory.Exists(p));
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1, Margin = new Thickness(0, 0, 10, 0) };
        var label = new TextBlock { Text = item.Label };
        label.Classes.Add("rowLabel");
        var path = new TextBlock
        {
            Text = item.Path ?? T("Escolha a pasta do jogo primeiro"),
            FontSize = 11.5, TextTrimming = TextTrimming.LeadingCharacterEllipsis,
            Foreground = exists ? Brushes.White : Yellow,
        };
        ToolTip.SetTip(path, item.Path);
        var help = new TextBlock
        {
            Text = exists || item.Path is null ? item.Help : item.Help + "  ·  " + T("ainda não existe (aparece depois de jogar)"),
            FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")), TextWrapping = TextWrapping.Wrap,
        };
        text.Children.Add(label);
        text.Children.Add(path);
        text.Children.Add(help);

        var size = new TextBlock { FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")), VerticalAlignment = VerticalAlignment.Center,
                                   Margin = new Thickness(0, 0, 10, 0), MinWidth = 60, TextAlignment = TextAlignment.Right };
        // os botões de mudar/limpar: o LIMPAR só com algo para apagar
        if (!exists && item.Actions is not null) item = item with { Actions = item.Actions.Where(a => a.Text != T("LIMPAR") && a.Text != T("CONFIRMAR")).ToArray() };
        if (exists && item.Measure && !item.IsFile)
        {
            size.Text = "…";
            var dir = item.Path!;
            _ = Task.Run(() => FolderSize(dir, ct), ct).ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully && !ct.IsCancellationRequested)
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => size.Text = Size(t.Result));
            }, TaskScheduler.Default);
        }
        else if (exists && item.Measure && item.IsFile)
            size.Text = Size(new FileInfo(item.Path!).Length);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (label2, tip, run) in item.Actions ?? [])
        {
            var b = new Button { Content = label2, Padding = new Thickness(10, 6), FontSize = 10.5 };
            b.Classes.Add("ghost");
            ToolTip.SetTip(b, tip);
            b.Click += async (_, _) => await run();
            buttons.Children.Add(b);
        }
        var open = new Button { Content = T("ABRIR"), IsEnabled = exists };
        open.Classes.Add("ghost");
        open.Classes.Add("rowBtn");
        open.Click += (_, _) => RevealPath(item.Path!, item.IsFile);
        buttons.Children.Add(open);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 8) };
        row.Children.Add(text);
        Grid.SetColumn(size, 1);
        row.Children.Add(size);
        Grid.SetColumn(buttons, 2);
        row.Children.Add(buttons);
        return row;
    }

    /// <summary>Soma o tamanho dos arquivos (para no meio se a tela fechar).</summary>
    private static long FolderSize(string dir, CancellationToken ct)
    {
        long total = 0;
        try
        {
            foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                ct.ThrowIfCancellationRequested();
                total += f.Length;
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { /* sem acesso a alguma: fica o que deu para somar */ }
        return total;
    }

    /// <summary>Abre a pasta no Explorer; para um arquivo, a pasta dele com o arquivo selecionado.</summary>
    private void RevealPath(string path, bool isFile)
    {
        try
        {
            if (isFile && OperatingSystem.IsWindows())
            {
                var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
                psi.ArgumentList.Add($"/select,{path}");
                Process.Start(psi);
            }
            else OpenFolder(isFile ? System.IO.Path.GetDirectoryName(path)! : path);
        }
        catch (Exception ex)
        {
            FoldersNote.Foreground = Red;
            FoldersNote.Text = F("Não deu para abrir: {0}", ex.Message);
        }
    }

    // ------------------------------------------------------------------ jogo aberto (sem JOGAR duas vezes)

    private bool _launching;
    private Avalonia.Threading.DispatcherTimer? _gameWatch;
    private DateTime _gameStarted;
    private bool _gameSeen;
    private DateTime _gameSeenAt;
    private Process[] _gameProcs = [];

    /// <summary>
    /// O jogo está aberto? Guarda os processos do jogo e confere se ainda estão vivos (barato), em vez de listar todos
    /// os programas do PC a cada 2 s. Só lista de novo quando nenhum dos guardados está mais aberto.
    /// </summary>
    private bool GameRunningCheap()
    {
        if (_gameProcs.Any(Alive)) return true;
        foreach (var p in _gameProcs) { NoteExit(p); p.Dispose(); }
        _gameProcs = SaveBackups.GameProcesses();
        return _gameProcs.Length > 0;

        static bool Alive(Process p)
        {
            try { return !p.HasExited; } catch { return false; }
        }
    }

    /// <summary>
    /// Como o jogo saiu (o código de saída do processo): null = não deu para saber. Um código de queda do Windows
    /// (0xC00000xx, 0x80000003, 0x887A0005 placa removida) vale mais que um 0 de um processo auxiliar.
    /// </summary>
    private int? _gameExitCode;

    private void NoteExit(Process p)
    {
        try
        {
            if (!p.HasExited) return;
            var code = p.ExitCode;
            if (_gameExitCode is null || ErrorReports.CrashExitCode(code) || !ErrorReports.CrashExitCode(_gameExitCode.Value) && code != 0)
                _gameExitCode = code;
        }
        catch { /* sem permissão para ler: fica o log */ }
    }

    /// <summary>O programa que o JOGAR abriu para o port abrir o jogo (script, launcher do port). null = abriu o jogo direto.</summary>
    private Process? _starter;

    /// <summary>O jogo sumiu com o script do port ainda aberto (o mandy entre preparar os shaders e abrir o jogo).</summary>
    private bool _gameGap;
    /// <summary>
    /// Quando o jogo sumiu (null = está aberto). O Victory e a família se reiniciam sozinhos: o aquecimento da primeira
    /// abertura de uma versão nova (VICTORY_WARMUP_RESTART: joga alguns segundos, fecha e abre de novo) e o menu F1 depois
    /// de uma opção que pede reinício (fecha e abre outro 3 s depois). Sem esperar, a partida acabava "curta" no reinício e
    /// a de verdade ficava sem acompanhar (sem FPS, sem relatório de queda, sem "jogando").
    /// </summary>
    private DateTime? _gameGoneSince;
    /// <summary>Quanto o launcher espera o jogo voltar antes de dar a partida por encerrada.</summary>
    private static readonly TimeSpan RestartGrace = TimeSpan.FromSeconds(10);

    private void TrackStarter(Process? p)
    {
        try { _starter?.Dispose(); } catch { /* já foi */ }
        _starter = p;
    }

    private bool StarterAlive()
    {
        try { return _starter is { HasExited: false }; } catch { return false; }
    }

    private IEnumerable<int> GamePids() => _gameProcs.Select(p => { try { return p.HasExited ? 0 : p.Id; } catch { return 0; } }).Where(id => id > 0);

    /// <summary>Modo jogo (QuietMode): para as animações e as buscas, e o launcher fica sem tirar nada do jogo.</summary>
    private void EnterQuietMode()
    {
        _starTimer?.Stop();
        _padTimer?.Stop();
        _updTimer?.Stop();
        _eggChance?.Stop();
        QuietMode.Enter();
    }

    private void LeaveQuietMode()
    {
        if (!QuietMode.Active) return;
        QuietMode.Leave();
        _starTimer?.Start();
        _padTimer?.Start();
        _updTimer?.Start();
        _eggChance?.Start();
    }
    private readonly List<(double Fps, double? Draws, double? FrameGen)> _fpsSamples = new();
    private int _fpsTick;

    /// <summary>
    /// O jogo está abrindo ou aberto: o botão vira CARREGANDO... (até o programa do jogo aparecer) e depois
    /// JOGO ABERTO, sem clique. Quando o jogo fecha, volta o JOGAR.
    /// </summary>
    private void SetGameRunning(string? text = null)
    {
        var loading = _gameWatch is not null && !_gameSeen;
        SetStatus(text ?? (loading ? T("Abrindo o jogo...")
            : IsLarpAny ? T("O jogo está aberto. As configurações do larp ficam no jogo: aperte F10. Para abrir de novo, feche o jogo primeiro.")
            : T("O jogo está aberto. Para abrir de novo, feche o jogo primeiro.")), Green);
        Progress.IsVisible = loading;
        Progress.IsIndeterminate = true;
        ChangeFolderBtn.IsEnabled = !loading;
        // aberto: o botão fecha o jogo (o Alt+F4 não fecha a janela do jogo em vários ports; pedido de 02/12)
        if (loading) SetPrimary(T("CARREGANDO..."), PlayIcon, null, enabled: false);
        else SetPrimary(T("FECHAR O JOGO"), StopIcon, CloseGameAsync);
        WatchGame(restart: false);
    }

    private const string StopIcon = "M3,3 H13 V13 H3 Z";

    private int _hiddenTick;
    private DateTime? _noWindowSince;
    private bool _noWindowShown;

    /// <summary>
    /// O port rodando sem janela nenhuma (Discord, 03/12: "O jogo está aberto" com o Donnie sumido do Gerenciador de
    /// Tarefas na lista de aplicativos; report #17, Donnie AMD "funciona em segundo plano"). Depois de 2 minutos aberto e 1
    /// minuto sem janela, o status diz isso e lembra do FECHAR O JOGO; a janela voltando, volta ao normal. A cada 10 s.
    /// </summary>
    private void CheckHiddenGame()
    {
        if (++_hiddenTick % 5 != 0 || !_gameSeen || DateTime.Now - _gameSeenAt < TimeSpan.FromMinutes(2) || _portLoadingShown) return;
        if (GameSplash.HasGameWindow(GamePids()))
        {
            _noWindowSince = null;
            if (_noWindowShown) { _noWindowShown = false; SetGameRunning(); }
            return;
        }
        _noWindowSince ??= DateTime.Now;
        if (_noWindowShown || DateTime.Now - _noWindowSince < TimeSpan.FromMinutes(1)) return;
        _noWindowShown = true;
        SetGameRunning(F("O {0} está aberto, mas sem janela: pode ter travado ao abrir. Clique em FECHAR O JOGO para encerrar e depois abra de novo.", EngineName));
        StatusDot.Fill = Yellow;
    }
    private DateTime _closeAskedAt = DateTime.MinValue;
    /// <summary>A pessoa fechou o jogo pelo launcher: a partida não conta como queda.</summary>
    private bool _userClosedGame;

    /// <summary>
    /// FECHAR O JOGO: o primeiro clique pede confirmação (o que não foi salvo se perde); o segundo, em até 5 s, fecha o
    /// jogo e o que ele abriu, como a proteção de memória faz.
    /// </summary>
    private Task CloseGameAsync()
    {
        if (DateTime.Now - _closeAskedAt > TimeSpan.FromSeconds(5))
        {
            _closeAskedAt = DateTime.Now;
            SetStatus(T("Clique de novo em FECHAR O JOGO para confirmar. O que não foi salvo no jogo se perde."), Yellow);
            PrimaryText.Text = T("CONFIRMAR: FECHAR");
            _ = Task.Delay(5000).ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (_gameWatch is not null && _gameSeen && PrimaryText.Text == T("CONFIRMAR: FECHAR")) PrimaryText.Text = T("FECHAR O JOGO");
            }));
            return Task.CompletedTask;
        }
        _closeAskedAt = DateTime.MinValue;
        _userClosedGame = true;
        foreach (var id in GamePids().ToList())
        {
            try { using var p = System.Diagnostics.Process.GetProcessById(id); p.Kill(entireProcessTree: true); } catch { /* já fechou */ }
        }
        SetStatus(T("Fechando o jogo..."), Green);
        PrimaryBtn.IsEnabled = false;
        return Task.CompletedTask;
    }

    /// <summary>Confere a cada 2 s se o jogo ainda está aberto. O XEN demora uns segundos para o programa aparecer.</summary>
    private int _foxhoundIdleTicks;

    // ------------------------------------------------------------------ proteção de memória (do Whiplash Launcher)

    /// <summary>Abaixo disso de RAM livre, o jogo é fechado (o padrão do launcher do Whiplash: 0,6 GB).</summary>
    private const double MemoryGuardGb = 0.6;
    private int _memoryLowTicks;
    /// <summary>A partida foi fechada pela proteção de memória (o aviso do fim da partida diz por quê).</summary>
    private bool _memoryGuardTripped;

    /// <summary>
    /// A cada 2 s com o jogo aberto: com a RAM livre abaixo de 0,6 GB por 3 voltas seguidas (6 s), fecha o jogo (e o que
    /// ele abriu). Sem isso, o Windows trava inteiro e a pessoa perde tudo, não só a partida (o Whiplash Launcher faz o
    /// mesmo, ligado por padrão).
    /// </summary>
    private void MemoryGuardTick()
    {
        if (PcCheck.FreeRamGb() is not { } free || free >= MemoryGuardGb) { _memoryLowTicks = 0; return; }
        if (++_memoryLowTicks < 3 || _memoryGuardTripped) return;
        _memoryGuardTripped = true;
        foreach (var id in GamePids().ToList())
        {
            try { using var p = System.Diagnostics.Process.GetProcessById(id); p.Kill(entireProcessTree: true); } catch { /* já fechou */ }
        }
    }

    private void WatchGame(bool restart = true)
    {
        if (restart || _gameWatch is null)
        {
            _gameStarted = DateTime.Now;
            _gameExitCode = null;
            _userClosedGame = false;
            _memoryGuardTripped = false;
            _memoryLowTicks = 0;
            _gameGoneSince = null;
            _gameSeen = GameRunningCheap();
            // o programa do port já abre no JOGAR (Victory, sixmoon): a partida começa agora, não "quando aparecer"
            if (_gameSeen) { _gameSeenAt = DateTime.Now; _fpsSamples.Clear(); GameUsage.Reset(); _noWindowSince = null; _noWindowShown = false; }
        }
        if (_gameWatch is not null) return;
        _gameWatch = new Avalonia.Threading.DispatcherTimer(TimeSpan.FromSeconds(2), Avalonia.Threading.DispatcherPriority.Background, (_, _) =>
        {
            // foxhound: o jogo fechou, mas o Foxhound.exe ficou aberto (ele volta para a janela dele). Sem victory.exe
            // por 2 voltas seguidas (4 s), passado o começo: fecha ele, e o launcher volta como nos outros ports.
            if (IsFoxhound && _gameSeen && DateTime.Now - _gameSeenAt > TimeSpan.FromSeconds(30))
            {
                if (Foxhound.GameProcessRunning()) _foxhoundIdleTicks = 0;
                else if (++_foxhoundIdleTicks >= 2) { _foxhoundIdleTicks = 0; _ = Task.Run(Foxhound.CloseIdleLauncher); }
            }
            var running = GameRunningCheap();
            var wasSeen = _gameSeen;
            _gameSeen |= running;
            if (running)
            {
                if (!wasSeen || _gameGap) { _gameSeenAt = DateTime.Now; _fpsSamples.Clear(); GameUsage.Reset(); _noWindowSince = null; _noWindowShown = false; } // a partida começa no jogo de verdade
                _gameGap = false;
                _gameGoneSince = null; // voltou (um reinício dele mesmo): a mesma partida continua
                // FPS "em jogo", a cada 4 s: só com a janela do jogo na frente e a pessoa mexendo (teclado, mouse ou
                // controle nos últimos 5 s), e sem os 3 primeiros minutos (abertura, menu principal, a primeira
                // compilação de shaders: dão FPS de 300 no menu ou de 10 compilando). Os de menu e de tela de
                // carregamento (poucos desenhos) saem no fim (FpsStats).
                if (wasSeen && DateTime.Now - _gameSeenAt > FpsWarmup && (_fpsTick++ & 1) == 0 && _fpsSamples.Count < 20000)
                {
                    var pids = GamePids().ToList();
                    if (GameSplash.GameInFront(pids)
                        && (GameSplash.InputRecently(TimeSpan.FromSeconds(5)) || Gamepad.ControllerActiveRecently(TimeSpan.FromSeconds(5)))
                        && GameSplash.ReadCaption(pids) is { } cap)
                        _fpsSamples.Add(cap);
                }
                GameUsage.Tick(GamePids()); // RAM e memória de vídeo do jogo, a cada 10 s, fora desta thread
                CheckHiddenGame();
                if (IsWhiplash) MemoryGuardTick(); // o Whiplash reserva 30 a 45 GB: fecha antes de o Windows travar
                // o "warm" do mandy (e o do jaxe NVIDIA, do VIctory AMD e do Donnie AMD) aparece como jogo: mostra a preparação dele
                if (IsMandy || IsJaxeNv || IsDonnieAmd) UpdatePortLoading(); // o VIctory AMD como na v3.1.7
                if (_inBackground && !QuietMode.Active) EnterQuietMode(); // escondido com o jogo aberto: não tira nada dele
                if (!wasSeen) OnlineStateChanged(); // abriu: conta como "jogando" na hora
                if (!wasSeen && !_launching) SetGameRunning(); // apareceu: CARREGANDO... vira JOGO ABERTO
                return;
            }
            // ainda abrindo: até 60 s, ou enquanto o launcher do port (o script do XEN e do cool_fox, o do foxhound e do
            // VIctory AMD) estiver aberto preparando o jogo (até 10 minutos). Antes, um XEN que demorava mais de 60 s
            // para abrir virava "o jogo não abriu" com o jogo abrindo logo depois.
            var opening = DateTime.Now - _gameStarted;
            if (!_gameSeen) UpdatePortLoading(); // foxhound: a etapa da preparação dele, com a barra
            if (!_gameSeen && (opening < TimeSpan.FromSeconds(60) || StarterAlive() && opening < TimeSpan.FromMinutes(10))) return;
            // mandy: o script dele abre o leonida.exe duas vezes (primeiro só prepara os shaders, depois o jogo) e
            // espera o jogo fechar. Entre os dois, o jogo ainda não fechou: antes a partida virava "curta" e a queda
            // do jogo de verdade só aparecia na próxima abertura do launcher.
            // O jaxe NVIDIA é igual: o play-nvidia.ps1 roda "jaxe.exe shaders" e "jaxe.exe warm" antes do jogo.
            // O VIctory AMD e o Donnie AMD também: o script deles roda "shaders" e "warm" antes do jogo, com o mesmo .exe.
            if (_gameSeen && (IsMandy || IsJaxeNv || IsDonnieAmd) && StarterAlive()) { _gameGap = true; UpdatePortLoading(); return; }
            // Leila: fechou no aquecimento (gravou a marca): abre de novo, como o launcher dele, e a partida continua
            if (_gameSeen && IsLeila && _leilaWarmupMark is { } warmed && File.Exists(warmed))
            {
                _leilaWarmupMark = null;
                try
                {
                    StartLeila(afterWarmup: true);
                    SetStatus(T("Leila: reiniciando uma vez depois da primeira abertura desta versão (o aquecimento, como no launcher dele)."), Green);
                }
                catch (Exception ex) { Debug.WriteLine($"leila: o reinício do aquecimento falhou: {ex.Message}"); }
                _gameGoneSince ??= DateTime.Now;
                return;
            }
            // sumiu depois de aberto: espera uns segundos, o jogo pode estar se reiniciando sozinho (aquecimento, menu F1)
            if (_gameSeen)
            {
                _gameGoneSince ??= DateTime.Now;
                if (DateTime.Now - _gameGoneSince.Value < RestartGrace) return;
            }
            // fechou (ou nem chegou a abrir): JOGAR de novo
            _gameWatch?.Stop();
            _gameWatch = null;
            LeaveQuietMode();
            CheckGameEnded(_gameSeen, DateTime.Now - _gameStarted);
            OnlineStateChanged(); // fechou: sai de "jogando" na hora
            var busy = _launching || Progress.IsVisible && PrimaryText.Text != T("CARREGANDO..."); // outra coisa rodando: ela cuida da tela
            if (!busy && _memoryGuardTripped)
                SetReady(F("O launcher fechou o jogo: a memória livre do PC caiu abaixo de {0} GB, e o Windows ia travar. Feche o navegador, o Discord e outros programas, deixe a memória virtual ligada, ou use o perfil Series S em CONFIGURAR.", MemoryGuardGb.ToString("0.0", Tr.Culture)), warn: true);
            else if (!busy) SetReady(_gameSeen ? T("Jogo fechado. Pronto para jogar de novo.") : T("O jogo não abriu. Tente de novo."), warn: !_gameSeen);
            if (_inBackground)
            {
                // estava perto do relógio esperando o jogo: volta a janela (ou, se a pessoa desligou isso, sai)
                if (_settings.ReturnAfterGame) BringBack();
                else AfterLongTask();
            }
        });
        _gameWatch.Start();
    }

    // ------------------------------------------------------------------ tamanho da janela (redimensionar, maximizar, tela cheia)

    /// <summary>
    /// A janela de escolher pasta do Windows. Escolher algo que não é uma pasta de disco ("Este Computador", uma
    /// biblioteca, um celular conectado, um disco que sumiu) fazia o Avalonia lançar ArgumentException ("Directory must
    /// exist") e derrubava o launcher: agora só avisa e deixa escolher de novo.
    /// </summary>
    private async Task<IReadOnlyList<IStorageFolder>> PickFoldersAsync(FolderPickerOpenOptions options)
    {
        try { return await StorageProvider.OpenFolderPickerAsync(options); }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            SetStatus("⚠ " + T("Essa pasta não pode ser usada. Escolha uma pasta de um disco (por exemplo, C:\\Jogos)."), Yellow);
            return [];
        }
    }

    private const double DesignW = 980, DesignH = 580;

    /// <summary>
    /// Janela de qualquer tamanho: o conteúdo (desenhado em 980x580) ganha o formato da janela e o Viewbox amplia por
    /// igual. Bordas para puxar, MAXIMIZAR (ou clique duplo na barra de cima), F11 para tela cheia; abre como fechou.
    /// </summary>
    private void SetupWindowSizing(bool remember)
    {
        RootFrame.GetObservable(BoundsProperty).Subscribe(new Avalonia.Reactive.AnonymousObserver<Rect>(_ => FitDesign()));
        // a faixa do Juvitando: a cada layout (janela, atalho do save aparecendo, NOVIDADES maiores), confere o lugar
        LayoutUpdated += (_, _) => PlaceJuvitando();
        foreach (var grip in ResizeGrips.Children.OfType<Border>())
        {
            var edge = grip.Tag switch
            {
                "W" => WindowEdge.West, "E" => WindowEdge.East, "N" => WindowEdge.North, "S" => WindowEdge.South,
                "NW" => WindowEdge.NorthWest, "NE" => WindowEdge.NorthEast, "SW" => WindowEdge.SouthWest, _ => WindowEdge.SouthEast,
            };
            grip.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && WindowState == WindowState.Normal) BeginResizeDrag(edge, e);
            };
        }
        MaxBtn.Click += (_, _) => ToggleMaximize();
        TopBar.DoubleTapped += (_, e) => { if (e.Source is not Button && !IsInside<Button>(e.Source)) ToggleMaximize(); };
        KeyDown += (_, e) => { if (e.Key == Key.F11) { ToggleFullScreen(); e.Handled = true; } };
        this.GetObservable(WindowStateProperty).Subscribe(new Avalonia.Reactive.AnonymousObserver<WindowState>(_ => UpdateFrame()));

        if (!remember) return;
        // como estava da última vez
        if (_settings.WindowWidth >= MinWidth && _settings.WindowHeight >= MinHeight)
        {
            Width = _settings.WindowWidth;
            Height = _settings.WindowHeight;
        }
        Opened += (_, _) =>
        {
            WindowState = _settings.WindowMode switch { "maximized" => WindowState.Maximized, "fullscreen" => WindowState.FullScreen, _ => WindowState.Normal };
        };
        Closing += (_, _) =>
        {
            _settings.WindowMode = WindowState switch { WindowState.Maximized => "maximized", WindowState.FullScreen => "fullscreen", _ => "normal" };
            if (WindowState == WindowState.Normal) { _settings.WindowWidth = Width; _settings.WindowHeight = Height; }
            _settings.Save();
        };
    }

    /// <summary>
    /// O conteúdo com o formato da janela. Até o tamanho de desenho (980x580) ele só encolhe junto; acima disso cresce
    /// bem menos que a janela (40% do que sobra): numa tela cheia de 1920x1080 a letra fica uns 35% maior, não o dobro,
    /// e o resto vira espaço. Os textos ficam confortáveis de ler e a tela não parece um zoom.
    /// </summary>
    private void FitDesign()
    {
        var size = RootFrame.Bounds.Size;
        if (size.Width < 50 || size.Height < 50) return;
        var fit = Math.Min(size.Width / DesignW, size.Height / DesignH);
        var scale = fit <= 1 ? fit : 1 + (fit - 1) * 0.4;
        DesignRoot.Width = Math.Max(DesignW, Math.Round(size.Width / scale));
        DesignRoot.Height = Math.Max(DesignH, Math.Round(size.Height / scale));
        // o espaço a mais não fica todo no meio: um pouco vira margem, e o logo, o JOGAR e as novidades chegam mais
        // para dentro, em vez de grudar nas bordas da tela
        var extraW = DesignRoot.Width - DesignW; var extraH = DesignRoot.Height - DesignH;
        var side = Math.Round(extraW * 0.1);
        PortScroll.Margin = new Thickness(16 + side, 4 + Math.Round(extraH * 0.04), 16 + side, 14 + Math.Round(extraH * 0.08));
    }

    /// <summary>
    /// A faixa da Tropa do Juvitando: no céu do banner, ao lado do sol e da cabeça do mascote (o cenário é o desenho 980x580 esticado para cobrir a janela, então
    /// o sol muda de lugar com o formato da janela), do tamanho do cenário. Se ali ela tocaria na coluna da direita
    /// (atalho do save, NOVIDADES), na coluna da esquerda ou na barra de cima, ela sobe ou anda até caber, e encolhe se
    /// mesmo assim não couber. Nunca tapa nada.
    /// </summary>
    private void PlaceJuvitando() { /* a faixa fica no banner do port (no XAML): não precisa mais posicionar */ }

    private void ToggleMaximize() =>
        WindowState = WindowState is WindowState.Maximized or WindowState.FullScreen ? WindowState.Normal : WindowState.Maximized;

    private void ToggleFullScreen() =>
        WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;

    /// <summary>Cantos redondos e bordas de puxar só na janela normal; o ícone do botão mostra o que ele vai fazer.</summary>
    private void UpdateFrame()
    {
        var full = WindowState is WindowState.Maximized or WindowState.FullScreen;
        RootFrame.CornerRadius = new CornerRadius(full ? 0 : 16);
        RootFrame.BorderThickness = new Thickness(full ? 0 : 1);
        IntroOverlay.CornerRadius = RootFrame.CornerRadius;
        ResizeGrips.IsVisible = WindowState == WindowState.Normal;
        MaxIcon.Data = Geometry.Parse(full ? "M2,0 L10,0 L10,8 M0,2 L8,2 L8,10 L0,10 Z" : "M0,0 L10,0 L10,10 L0,10 Z");
        ToolTip.SetTip(MaxBtn, WindowState == WindowState.FullScreen ? T("Sair da tela cheia (F11)")
                              : full ? T("Restaurar (F11: tela cheia)") : T("Maximizar (F11: tela cheia)"));
    }

    // ------------------------------------------------------------------ online agora (servidor-online, na VPS)

    private Avalonia.Threading.DispatcherTimer? _onlineTimer;
    private bool _onlinePinging;
    private bool _onlineStreamAlive;

    /// <summary>Começa a mandar o "estou aqui" a cada minuto (e já na hora) e a mostrar as contas na barra de cima.</summary>
    private void StartOnline()
    {
        if (!Online.Enabled(_cfg) || _onlineTimer is not null) return;
        if (_settings.InstallId.Length != 32)
        {
            _settings.InstallId = Guid.NewGuid().ToString("N");
            _settings.Save();
        }
        _onlineTimer = new Avalonia.Threading.DispatcherTimer(Online.Every, Avalonia.Threading.DispatcherPriority.Background,
            async (_, _) => await PingOnlineAsync());
        _onlineTimer.Start();
        _ = PingOnlineAsync();
        // tempo real: as contas chegam na hora; cada (re)conexão manda o "estou aqui" de novo
        _ = Task.Run(() => Online.ListenAsync(_cfg, _settings.InstallId,
            c => Avalonia.Threading.Dispatcher.UIThread.Post(() => ShowOnline(c)),
            () => Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(PingOnlineAsync), _cts.Token));
    }

    /// <summary>O jogo abriu ou fechou, ou trocou de port: avisa na hora (a conta de todo mundo muda junto).</summary>
    private void OnlineStateChanged()
    {
        if (_onlineTimer is null) return;
        _ = PingOnlineAsync();
    }

    private async Task PingOnlineAsync()
    {
        if (_onlinePinging) return;
        _onlinePinging = true;
        try
        {
            var counts = await Online.PingAsync(_cfg, _settings.InstallId, PortKey, _gameWatch is not null ? _gameSeen : GameRunningCheap(), _cts.Token);
            ShowOnline(counts);
        }
        finally { _onlinePinging = false; }
    }

    private void ShowOnline(OnlineCounts? c)
    {
        if (c is null) { if (!_onlineStreamAlive) OnlineBox.IsVisible = false; return; } // servidor fora: some, sem aviso
        _onlineStreamAlive = true;
        _nagOnline = c.Online;
        if (c.Stars is { } stars) // as estrelas que o servidor acompanha: iguais para todo mundo e sempre em dia
        {
            _nagStars = stars;
            StarsCount.Text = stars.ToString("N0", Tr.Culture);
            StarsCount.IsVisible = true;
        }
        if (StarsNagOverlay.IsVisible) UpdateStarsNag(); // os números chegaram com a tela aberta
        OnlineText.Text = c.Playing > 0 ? F("{0} online · {1} jogando", c.Online.ToString("N0", Tr.Culture), c.Playing.ToString("N0", Tr.Culture))
                                        : F("{0} online", c.Online.ToString("N0", Tr.Culture));
        string Name(string p) => p switch { "amd" => "RAZDA4A XEN", "sixmoon" => "sixmoon", Donnie.Key => "Donnie", Donnie.AmdKey => "Donnie AMD", Darner.Key => "Darner", "coolfox" => "cool_fox", "foxhound" => "foxhound", "vamd" => "VIctory AMD", "mandy" => "mandy", JaxeNvidia.Key => "jaxe NVIDIA", "scarlett" => "ScarlettPort", "revictory" => "ReVIctory", OldWolf.Key => "Old Wolf", Belobug.Key => "Belobug", Larp.Key => "larp", Larp.AmdKey => "larp AMD", SandBar.Key => "SandBar", MiniVi.Key => "MiniVI", Turing.Key => "Turing", Leila.Key => "Leila", Whiplash.AmdKey => "Whiplash AMD", Whiplash.NvidiaKey => "Whiplash NVIDIA", "xmem" => "VIctory xmem", _ => "Victory NVIDIA" };
        var lines = c.Ports.Where(p => p.Value.Online > 0).OrderByDescending(p => p.Value.Online)
                     .Select(p => F("{0}: {1} online, {2} jogando", Name(p.Key), p.Value.Online, p.Value.Playing));
        ToolTip.SetTip(OnlineBox, string.Join("\n", new[] { T("Com o Launcher do Rafa aberto agora") }.Concat(lines)));
        OnlineBox.IsVisible = true;
    }

    // ------------------------------------------------------------------ erros para o canal do Discord (ErrorReports)

    /// <summary>A pasta de logs de cada port (onde ele escreve o log da partida). null = não dá para saber.</summary>
    private string? PortLogDir(string port)
    {
        try
        {
            return port switch
            {
                "amd" => HasFolder ? System.IO.Path.Combine(Xen.Dir(_settings.GamePath), "logs") : null,
                "coolfox" => HasFolder ? System.IO.Path.Combine(_settings.GamePath, CoolFox.Folder, "logs") : null,
                "foxhound" => Foxhound.LogDir,
                "vamd" or Donnie.AmdKey => HasFolder ? VictoryAmd.LogDir(VamdDirFor(port)) : null,
                "mandy" => Mandy.LogDir,
                JaxeNvidia.Key => JaxeNvidia.LogDir, // só play-*.log (o VIctory AMD grava os dele na pasta dele)
                "scarlett" => Scarlett.LogDir,
                "revictory" => ReVictory.LogDir,
                OldWolf.Key => OldWolf.LogDir,
                Belobug.Key => Belobug.LogDir,
                Larp.Key or Larp.AmdKey => Larp.Of(port).DataDir,
                SandBar.Key => SandBar.LogDir,
                MiniVi.Key => MiniVi.LogDir,
                Turing.Key => Turing.LogDir,
                Leila.Key => Leila.LogDir,
                Whiplash.AmdKey or Whiplash.NvidiaKey => WhiplashV2.Installed(port, _settings) ? LauncherLogDir : Whiplash.LogDir(port),
                "xmem" => Xmem.LogDir,
                "sixmoon" => System.IO.Path.Combine(Sixmoon.Home, "logs"),
                Donnie.Key => Donnie.LogDir,
                Darner.Key => Darner.LogDir,
                _ => System.IO.Path.Combine(VictorySettings.Home, "logs"),
            };
        }
        catch { return null; }
    }

    private string PortKey => _settings.Gpu is { Length: > 0 } g ? g : "nvidia";

    private string PortWithVersion => Installed?.Tag is { Length: > 0 } t ? $"{PortDisplayName} {t}" : PortDisplayName;

    /// <summary>Manda em segundo plano; se foi, avisa embaixo do status (sem trocar a mensagem de erro).</summary>
    private void Report(ErrorReport report)
    {
        if (!_settings.SendErrorReports) return;
        _ = Task.Run(async () =>
        {
            if (!await ErrorReports.SendAsync(_settings, _cfg, report)) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var note = T("📨 O log do erro foi enviado para a equipe (dá para desligar em PASTAS). Ajuda também no Discord.");
                if (!StatusText.Text?.Contains(note) ?? true) StatusText.Text = $"{StatusText.Text}\n{note}";
            });
        });
    }

    private void ReportLauncherError(string kind, Exception ex)
    {
        var known = ErrorReports.Classify(ex.Message);
        Report(new ErrorReport(kind, ex.ToString(), PortWithVersion, PortLogDir(PortKey) is { } d ? ErrorReports.NewestLog(d) : null,
                               Signature: kind + "|" + ex.GetType().Name + "|" + ex.Message)
               { PortKey = PortKey, Version = Installed?.Tag ?? "", Known = known?.Code });
        if (known is not null) ShowKnownProblem(known);
    }

    /// <summary>As configurações do port escolhido agora (as do CONFIGURAR / F1), para a partida levar junto.</summary>
    private Dictionary<string, string> PortSettingsNow()
    {
        try
        {
            if (IsFoxhound) return Foxhound.MainSettings(); // as do launcher.ini dele
            if (IsVamdLike) return VictoryAmd.MainSettings(VamdDir); // as do jaxe.ini (victory.ini) dele
            if (IsMandy) return Mandy.MainSettings(_settings); // as do CONFIGURAR (parâmetros do script dele)
            if (IsJaxeNv) return JaxeNvidia.MainSettings(_settings); // as do CONFIGURAR (parâmetros e variáveis do play-nvidia.ps1)
            if (IsScarlett) return Scarlett.MainSettings(_settings); // as do CONFIGURAR (parâmetros do "play")
            if (IsReVictory) return ReVictory.MainSettings(_settings); // as do CONFIGURAR (viram as VICTORY_* da partida)
            if (IsOldWolf) return OldWolf.MainSettings(_settings);
            if (IsBelobug) return Belobug.MainSettings(_settings);
            if (IsLarpAny) return CurLarp.MainSettings(_settings);
            if (IsSandBar) return SandBar.MainSettings();
            if (IsMiniVi) return MiniVi.MainSettings();
            if (IsTuring) return Turing.MainSettings(_settings);
            if (IsLeila) return Leila.MainSettings(_settings);
            if (IsWhiplash) return Whiplash.MainSettings(PortKey, _settings);
            if (IsXmem) return Xmem.MainSettings(_settings);
            var current = IsAmd ? Xen.Current(_settings) : IsSixmoon ? SixmoonSettings.Current() : IsDonnie ? DonnieSettings.Current() : IsDarner ? DarnerSettings.Current()
                : IsCoolFox ? CoolFoxSettings.Current(_settings) : VictorySettings.Current();
            var copy = new Dictionary<string, string>(current);
            if (IsCoolFox) copy["COOLFOX_PROFILE_RESOLVED"] = CoolFoxProfileNow; // "auto" vira o perfil de verdade
            return copy;
        }
        catch { return new Dictionary<string, string>(); }
    }

    /// <summary>Quanto esperar depois que o jogo abre para começar a medir o FPS em jogo.</summary>
    private static readonly TimeSpan FpsWarmup = TimeSpan.FromMinutes(3);
    /// <summary>Acima disso não é jogando (os ports rodam o jogo bem abaixo; o menu passa de 300).</summary>
    private const double MaxPlausibleFps = 240;
    /// <summary>Desenhos por quadro de uma cena do jogo, no mínimo (menu e carregamento ficam em dezenas ou poucas centenas).</summary>
    private const double MinWorldDraws = 300;

    /// <summary>
    /// FPS médio e o "mínimo típico" (os 10% piores) das amostras em jogo, e quantas valeram. Tira as de menu e de
    /// tela de carregamento: com o mundo na tela o jogo faz muitos desenhos por quadro; abaixo da metade do normal
    /// daquela partida (o percentil 75), não é o jogo de verdade. Sem amostras suficientes: nada. FrameGen: a média do
    /// FPS na tela com a geração de quadros, nas mesmas amostras (só se ela esteve ligada na maior parte delas).
    /// </summary>
    private static (double? Avg, double? Low, double? FrameGen, int Used) FpsStats(List<(double Fps, double? Draws, double? FrameGen)> samples)
    {
        // impossível jogando esses ports hoje (é menu, pausa ou tela preta)
        var kept = samples.Where(s => s.Fps <= MaxPlausibleFps).ToList();
        var draws = kept.Where(s => s.Draws is > 0).Select(s => s.Draws!.Value).OrderBy(x => x).ToList();
        if (draws.Count >= kept.Count / 2 && draws.Count >= 5)
        {
            // o mundo na tela: pelo menos 60% do normal daquela partida (percentil 75) e nunca menos que o mínimo de uma
            // cena do jogo (menu e tela de carregamento desenham bem menos que isso)
            var normal = draws[(int)(draws.Count * 0.75)];
            var floor = Math.Max(normal * 0.6, MinWorldDraws);
            kept = kept.Where(s => s.Draws is not { } d || d >= floor).ToList();
        }
        if (kept.Count < 3) return (null, null, null, kept.Count);
        var sorted = kept.Select(s => s.Fps).OrderBy(x => x).ToList();
        var fg = kept.Where(s => s.FrameGen is not null).Select(s => s.FrameGen!.Value).ToList();
        return (kept.Average(s => s.Fps), sorted[(int)(sorted.Count * 0.1)], fg.Count * 2 > kept.Count ? fg.Average() : null, kept.Count);
    }

    /// <summary>
    /// Um erro conhecido: diz o que fazer. Com a janela aberta, já mostra; com ela escondida (o jogo fechou e o launcher
    /// sai sozinho), guarda para mostrar na próxima vez que abrir.
    /// </summary>
    private void ShowKnownProblem(KnownProblem p)
    {
        if (IsVisible && !_inBackground) { SetStatus("⚠ " + p.Advice, Yellow); ShowStatusAction(p.Fix, p.FixLabel); }
        else { _settings.PendingTip = p.Advice; _settings.PendingTipFix = p.Fix; _settings.PendingTipFixLabel = p.FixLabel; _settings.Save(); }
    }

    // ------------------------------------------------------------------ "na sua placa": a conta de compatibilidade

    private string _compatFor = "";

    /// <summary>
    /// Embaixo de "Sua placa": quantos PCs com essa placa já jogaram o port escolhido e o FPS médio (do servidor).
    /// Uma consulta por placa e port; sem servidor ou sem ninguém com essa placa ainda, não mostra nada.
    /// </summary>
    private async Task LoadCompatAsync()
    {
        var gpu = GpuName();
        var key = gpu + "|" + PortKey;
        if (!Online.Enabled(_cfg) || gpu.Length == 0 || key == _compatFor) return;
        _compatFor = key;
        CompatHint.IsVisible = false;
        try
        {
            using var doc = await GitHub.Http.GetFromJsonAsync<System.Text.Json.JsonDocument>(
                _cfg.OnlineUrl.TrimEnd('/') + "/compat?gpu=" + Uri.EscapeDataString(gpu), _cts.Token);
            if (_compatFor != key || doc is null) return; // trocou de port enquanto isso
            if (!doc.RootElement.GetProperty("ports").TryGetProperty(PortKey, out var p)) return;
            int ok = p.GetProperty("pcs_ok").GetInt32(), fail = p.GetProperty("pcs_fail").GetInt32();
            static double? Num(System.Text.Json.JsonElement e, string name) =>
                e.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Number ? v.GetDouble() : null;
            var fps = Num(p, "fps");
            var fpsLow = Num(p, "fps_low");
            var hours = Num(p, "hours") ?? 0; // servidor antigo: sem as horas, sem quedas por hora
            if (ok == 0 && fail == 0) return;
            // cai muito com essa placa (10 partidas ou mais, 30% ou mais caindo no meio): avisa antes de jogar
            int sessions = p.TryGetProperty("sessions", out var se) ? se.GetInt32() : 0, crashes = p.TryGetProperty("crashes", out var cr) ? cr.GetInt32() : 0;
            var crashRate = sessions >= 10 ? (double)crashes / sessions : 0;
            CompatHint.Text = ok == 0
                ? F("⚠ {0} PCs com essa placa não conseguiram abrir", fail)
                : crashRate >= 0.3
                    ? F("⚠ Com essa placa, o jogo caiu em {0}% das partidas neste port", Math.Round(crashRate * 100))
                : (fps is { } v ? (fpsLow is { } lo ? F("✓ {0} PCs com essa placa já jogaram · ~{1} FPS (mín. {2})", ok, Math.Round(v), Math.Round(lo))
                                                   : F("✓ {0} PCs com essa placa já jogaram · ~{1} FPS", ok, Math.Round(v)))
                                : F("✓ {0} PCs com essa placa já jogaram", ok))
                  + (fail > 0 ? F(" · {0} não abriram", fail) : "")
                  // quedas por hora: só com horas suficientes para a conta valer (com poucas, uma queda vira "2 por hora")
                  + (hours >= 5 ? " · " + (crashes == 0 ? T("nenhuma queda") : CrashesPerHour(crashes / hours)) : "");
            ToolTip.SetTip(CompatHint, F("Nos últimos 60 dias, pelo launcher, com o {0}: {1} PCs com a {2} jogaram, {3} não conseguiram abrir.",
                EngineName, ok, gpu, fail) + (fps is { } a ? " " + F("FPS médio: {0}.", Math.Round(a)) : "")
                + (fpsLow is { } l ? " " + F("Mínimo típico (os 10% piores momentos): {0}.", Math.Round(l)) : "")
                + (hours >= 1 ? " " + F("{0} horas jogadas, {1} quedas.", Math.Round(hours).ToString("N0", Tr.Culture), crashes) : ""));
            CompatHint.Foreground = ok == 0 || crashRate >= 0.3 ? Yellow : new SolidColorBrush(Color.Parse("#993DDC97"));
            _myCompat = (PortKey, ok, fps);
            ShowPortPage();
            CompatHint.IsVisible = true;
        }
        catch { /* sem servidor: não mostra */ }
    }

    /// <summary>A última linha com texto de um log escrito desde "since" (o arquivo do TERMINAL). null = nada.</summary>
    private static string? LastMeaningfulLine(string file, DateTime since)
    {
        try
        {
            if (!File.Exists(file) || File.GetLastWriteTime(file) < since.AddSeconds(-5)) return null;
            var reason = ErrorReports.StartFailureReason(Tail(file));
            return reason is null ? null : reason.Length > 300 ? reason[..300] : reason;
        }
        catch { return null; }
    }

    /// <summary>"1 queda a cada 3 h" / "2 quedas por hora": o que se entende na hora.</summary>
    private static string CrashesPerHour(double perHour) =>
        perHour >= 1 ? F("{0} quedas por hora", Math.Round(perHour, perHour < 10 ? 1 : 0).ToString(Tr.Culture))
        : F("1 queda a cada {0} h", Math.Round(1 / perHour).ToString("N0", Tr.Culture));

    /// <summary>
    /// O jogo fechou (ou não abriu). Manda o log quando não abriu ou quando o log mostra uma queda (panic, falta de
    /// memória, exceção do Windows). Fechar cedo sem erro não é erro: vai só como partida (curta).
    /// </summary>
    private void CheckGameEnded(bool seen, TimeSpan since)
    {
        var port = PortKey;
        StopConsoleSoon(port);
        var started = _gameStarted;
        var portName = PortWithVersion;
        var version = Installed?.Tag ?? "";
        var dir = PortLogDir(port);
        // VIctory AMD e Donnie AMD (o jaxe): a pasta deles, para o crashes.log (data\<id>\crashes.log)
        var jaxeRoot = port is "vamd" or Donnie.AmdKey && HasFolder ? VamdDirFor(port) : null;
        var played = seen ? (_gameGoneSince ?? DateTime.Now) - _gameSeenAt : TimeSpan.Zero; // até o jogo sumir, sem a espera do reinício
        var settingsNow = PortSettingsNow(); // as do arquivo do port: inclui o que mudaram no F1 durante o jogo
        var samples = _fpsSamples.ToList();
        _fpsSamples.Clear();
        var usage = GameUsage.Take();
        var withMods = _gameWithMods;
        _gameWithMods = false;
        var gameDir = _settings.GamePath;
        var modTag = _settings.ModMenuTag;
        var exitCode = _gameExitCode;
        _gameExitCode = null;
        // fechado pelo FECHAR O JOGO: saída normal, não queda
        if (_userClosedGame) { exitCode = 0; _userClosedGame = false; }
        _ = Task.Run(async () =>
        {
            await Task.Delay(3000); // o port termina de escrever o log
            var log = ErrorReports.NewestLog(dir);
            var fresh = log is not null && File.GetLastWriteTime(log) >= started.AddSeconds(-5) ? log : null; // é desta partida
            var crash = fresh is null ? null : ErrorReports.CrashLine(fresh);
            // o jaxe (VIctory AMD) grava a queda só no crashes.log dele, não no log da partida: lida dali, a queda conta
            // como no Donnie AMD (que escreve nos dois desde a 0.1.6) e nos outros ports. Antes entrava como "ok".
            if (seen && crash is null && jaxeRoot is not null && VictoryAmd.CrashSince(jaxeRoot, started) is { } jaxeCrash)
            {
                crash = jaxeCrash.Line;
                fresh ??= jaxeCrash.File;
            }
            // o código de saída decide quando dá para ler: o mandy e o cool_fox escrevem "panicked at" de erros que eles
            // mesmos tratam (o jogo segue), e saída 0 é jogo fechado normal. Já uma queda que só foi para o stderr (o
            // arquivo do JOGAR) ou para o crashes.log não aparecia no log da partida e passava como "ok".
            if (seen && exitCode is { } code)
            {
                if (code == 0 && crash is not null && !ErrorReports.HardCrash(crash)) crash = null;
                else if (crash is null && ErrorReports.CrashExitCode(code))
                {
                    var console = File.Exists(GameLogFile(port)) && File.GetLastWriteTime(GameLogFile(port)) >= started.AddSeconds(-5)
                        ? ErrorReports.CrashLine(GameLogFile(port)) : null;
                    crash = console ?? ErrorReports.ExitCodeText(code);
                    if (console is not null) fresh = GameLogFile(port);
                }
            }
            // queda grave que só foi para o terminal (o arquivo do JOGAR), com uma saída que não parece queda: o
            // Whiplash AMD caiu em "unhandled exception" e saiu "normal", e a partida entrava como ok (report #12, 02/12)
            if (seen && crash is null && File.Exists(GameLogFile(port)) && File.GetLastWriteTime(GameLogFile(port)) >= started.AddSeconds(-5)
                && ErrorReports.CrashLine(GameLogFile(port)) is { } fromConsole
                && (ErrorReports.HardCrash(fromConsole)
                    // uma exceção não tratada logo no começo não é o jogo fechando normal (essa vem perto do fechamento)
                    || fromConsole.Contains("unhandled exception", StringComparison.OrdinalIgnoreCase) && played < TimeSpan.FromMinutes(3)))
            {
                crash = fromConsole;
                fresh = GameLogFile(port);
            }
            // o port parou logo no começo, com a janela já aberta, e disse por quê no terminal ("Error: ..."): o Donnie
            // confere os arquivos .rpf do jogo antes de rodar e para se estão estragados. Antes isso virava "fechou
            // rapidinho, fechou normal", sem motivo (report #42, 04/12: 22 arquivos que não começam como RPF9)
            if (seen && crash is null && played < TimeSpan.FromMinutes(1) && File.Exists(GameLogFile(port))
                && File.GetLastWriteTime(GameLogFile(port)) >= started.AddSeconds(-5)
                && Tail(GameLogFile(port)).Split('\n').Any(l => l.TrimStart().StartsWith("Error:", StringComparison.Ordinal))
                && LastMeaningfulLine(GameLogFile(port), started) is { } stopped)
            {
                crash = stopped;
                fresh = GameLogFile(port);
            }
            // mandy que nem abriu o jogo: o motivo está no que o script dele escreveu (sem jogo, não tem log do jogo)
            if (!seen && port == "mandy" && crash is null && Mandy.StartProblem(started) is { } why)
            {
                crash = "mandy: " + why;
                fresh = Mandy.StartOutput;
            }
            // o mesmo no jaxe NVIDIA: o play-nvidia.ps1 para antes de abrir com o motivo (Windows 10 sem o D3D12 novo...)
            if (!seen && port == JaxeNvidia.Key && crash is null && JaxeNvidia.StartProblem(started) is { } jaxeWhy)
            {
                crash = "jaxe NVIDIA: " + jaxeWhy;
                fresh = JaxeNvidia.StartOutput;
            }
            // os outros que não abriram: o que o port escreveu no TERMINAL (o arquivo do JOGAR) diz o porquê. Antes, o
            // relatório dizia só "não apareceu em 60 segundos" (150 relatórios assim em 3 dias, sem pista nenhuma).
            if (!seen && crash is null && LastMeaningfulLine(GameLogFile(port), started) is { } said)
            {
                crash = said;
                fresh = GameLogFile(port);
            }
            var known = ErrorReports.Classify(crash, fresh);
            known = LarpAdvice(port, known);
            _settings.LogCheckedUntil[port] = DateTime.Now;
            _settings.PortUsedAt[port] = DateTime.Now; // jogou: vai para o começo da biblioteca
            _settings.Save();

            // a partida, para a conta de compatibilidade (funcionou ou não, e o FPS)
            var (avg, low, fg, used) = FpsStats(samples);
            var result = !seen ? "nao_abriu" : crash is not null ? "caiu" : "ok";
            var modReport = !withMods ? null
                : ModMenu.ZroxFamily(_gameModEngine) ? ModMenu.ReportZrox(port, gameDir, modTag, started, _gameModEngine)
                : ModMenu.Report(gameDir, modTag, started);
            _ = ErrorReports.SendSessionAsync(_settings, _cfg, new SessionReport(result, port, version, played.TotalMinutes, avg, low, known?.Code, settingsNow)
                { Samples = used, ActiveMinutes = used * 4 / 60.0, FpsFrameGen = fg, ModMenu = modReport, Usage = seen ? usage : null });
            var menuInvisible = ModMenu.MenuInvisible(modReport);

            ErrorReport? r =
                !seen ? new ErrorReport("O jogo não abriu", crash ?? "O programa do jogo não apareceu em 60 segundos.", portName, fresh,
                                        Signature: $"naoabriu|{portName}|{crash}")
                : crash is not null ? new ErrorReport("O jogo caiu", crash, portName, fresh, Signature: $"caiu|{portName}|{crash}")
                : null; // fechou cedo sem erro no log não é erro (fecham para abrir de novo): fica só na partida, curta
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                // SUA ÚLTIMA PARTIDA (fica só no PC)
                RecordSession(new SessionLog { Port = port, Version = version, When = started, Minutes = played.TotalMinutes,
                                               Avg = avg, Low = low, Result = result, Known = known?.Code });
                if (r is not null) Report(r with { PortKey = port, Version = version, Known = known?.Code,
                                                   GameSettings = settingsNow, ModMenuOn = withMods, Minutes = played.TotalMinutes });
                if (known is not null) ShowKnownProblem(known);
                // o mod menu ligou (os atalhos F5 a F9 funcionam), mas o menu não apareceu na tela: diz o porquê e o que fazer
                else if (menuInvisible && r is null)
                    SetStatus(T("Mod menu: ele ligou (F5 a F9 funcionam), mas o menu do F4 não conseguiu aparecer na tela. Desligue a geração de quadros e os overlays (MSI Afterburner / RivaTuner, Discord, Steam, GeForce) e jogue de novo."), Yellow);
                // fechou em menos de 3 minutos, sem erro: pergunta por quê (metade das partidas é assim; ninguém sabia a razão)
                if (r is null && seen && played < TimeSpan.FromMinutes(3) && port == PortKey && IsVisible && !_inBackground)
                    AskShortReason(port, version, played);
                // caiu ou não abriu: o que pode resolver (preset mais leve, ou voltar para a versão de antes)
                if (r is not null && port == PortKey && IsVisible && !_inBackground)
                    OfferAfterCrash(known, version, seen, BuildDiagnostic(port, version, result, played.TotalMinutes, avg, low, crash, known, settingsNow, fresh));
            });
        });
    }

    /// <summary>
    /// Ao abrir: o erro que derrubou o launcher da última vez, e quedas do jogo que ninguém viu (o launcher já tinha
    /// fechado quando o jogo caiu): o log mais novo de cada port, se mudou desde a última conferida e mostra queda.
    /// </summary>
    private void ReportPendingProblems()
    {
        try
        {
            if (File.Exists(ErrorReports.PendingCrashFile))
            {
                var text = File.ReadAllText(ErrorReports.PendingCrashFile);
                var copy = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "launcher-erro.log");
                File.WriteAllText(copy, text);
                File.Delete(ErrorReports.PendingCrashFile);
                var first = text.Split('\n').Skip(2).FirstOrDefault() ?? "";
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    Report(new ErrorReport("O launcher caiu", text.Length > 1000 ? text[..1000] : text, "", copy, Signature: "launcher|" + first)));
            }
        }
        catch { /* ignora */ }
        if (SaveBackups.GameRunning()) return; // log da partida de agora: ainda não terminou
        foreach (var port in AllPorts)
        {
            try
            {
                var log = ErrorReports.NewestLog(PortLogDir(port));
                var had = _settings.LogCheckedUntil.TryGetValue(port, out var until);
                _settings.LogCheckedUntil[port] = DateTime.Now;
                if (log is null || !had || File.GetLastWriteTime(log) <= until) continue; // primeira vez: só marca, não manda o passado
                if (ErrorReports.CrashLine(log) is not { } crash) continue;
                var rec = _settings.InstalledFor(_settings.GamePath, port);
                var name = port switch { "amd" => "RAZDA4A XEN", "sixmoon" => "sixmoon", Donnie.Key => "Donnie", Donnie.AmdKey => "Donnie AMD", Darner.Key => "Darner", "coolfox" => "cool_fox", "foxhound" => "foxhound", "vamd" => "VIctory AMD", "mandy" => "mandy", JaxeNvidia.Key => "jaxe NVIDIA", "scarlett" => "ScarlettPort", "revictory" => "ReVIctory", OldWolf.Key => "Old Wolf", Belobug.Key => "Belobug", Larp.Key => "larp", Larp.AmdKey => "larp AMD", SandBar.Key => "SandBar", MiniVi.Key => "MiniVI", Turing.Key => "Turing", Leila.Key => "Leila", Whiplash.AmdKey => "Whiplash AMD", Whiplash.NvidiaKey => "Whiplash NVIDIA", "xmem" => "VIctory xmem", _ => "Victory NVIDIA" };
                var portName = rec?.Tag is { Length: > 0 } t ? $"{name} {t}" : name;
                var known = LarpAdvice(port, ErrorReports.Classify(crash, log));
                var session = new SessionReport("caiu", port, rec?.Tag ?? "", 0, null, null, known?.Code);
                _ = ErrorReports.SendSessionAsync(_settings, _cfg, session); // conta como partida que caiu
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    Report(new ErrorReport("O jogo caiu (visto ao abrir o launcher)", crash, portName, log, Signature: $"caiu|{portName}|{crash}")
                           { PortKey = port, Version = rec?.Tag ?? "", Known = known?.Code }));
            }
            catch { /* esse port fica para a próxima */ }
        }
        _settings.Save();
    }

    /// <summary>Nome do port escolhido como aparece no "LRafa" por cima do jogo.</summary>
    private string PortDisplayName => IsAmd ? "RAZDA4A XEN" : IsSixmoon ? "sixmoon" : IsDonnie ? "Donnie" : IsDonnieAmd ? "Donnie AMD" : IsDarner ? "Darner" : IsCoolFox ? "cool_fox" : IsFoxhound ? "foxhound" : IsVamd ? "VIctory AMD" : IsMandy ? "mandy" : IsJaxeNv ? "jaxe NVIDIA" : IsScarlett ? "ScarlettPort" : IsReVictory ? "ReVIctory" : IsOldWolf ? "Old Wolf" : IsBelobug ? "Belobug" : IsLarpAny ? CurLarp.Name : IsSandBar ? "SandBar" : IsMiniVi ? "MiniVI" : IsTuring ? "Turing" : IsLeila ? "Leila" : IsWhiplash ? (IsWhipNv ? "Whiplash NVIDIA" : "Whiplash AMD") : IsXmem ? "VIctory xmem" : "Victory NVIDIA";

    /// <summary>Espera a janela do jogo e mostra "LRafa" no canto dela por alguns segundos.</summary>
    private async Task ShowGameSplashAsync()
    {
        if (!_settings.GameSplash) return;
        try
        {
            var subtitle = Installed?.Tag is { Length: > 0 } tag ? $"{PortDisplayName}  ·  {tag}" : PortDisplayName;
            if (IsLarpAny) subtitle += "  ·  " + T("F10: configurações"); // o larp se configura dentro do jogo, não no launcher
            var game = await GameSplash.WaitForGameWindowAsync(TimeSpan.FromMinutes(10), _cts.Token);
            if (game is null) return;
            await Task.Delay(1500, _cts.Token); // deixa o jogo desenhar a primeira imagem
            await GameSplash.ShowAsync(subtitle, game.Value);
        }
        catch { /* o aviso nunca atrapalha o jogo */ }
    }

    /// <summary>O perfil do cool_fox que vai valer agora (o escolhido, ou pela placa no Automático).</summary>
    private string CoolFoxProfileNow => CoolFox.Resolve(_settings.CoolFoxProfile, GpuName(), GpuInfo.VideoMemory);

    /// <summary>
    /// O Foxhound.exe do foxhound: "--play" abre o jogo com as opções salvas, "--prepare" só pré-compila, "" abre a
    /// janela de opções dele. Antes, garante os saves e o cache na pasta dele (separados do Victory NVIDIA).
    /// </summary>
    private Process? StartFoxhound(string mode)
    {
        var exe = System.IO.Path.Combine(Foxhound.InstallDir(_settings.GamePath), Foxhound.LauncherExe);
        if (!File.Exists(exe)) throw new InvalidOperationException(F("Não achei o {0} do foxhound. Clique em tentar de novo para baixar outra vez.", Foxhound.LauncherExe));
        Foxhound.EnsureSeparateFolders();
        Foxhound.EnsureStreamlineDir(_settings.GamePath); // o Streamline baixado pelo launcher marcado para o foxhound (DLSS e FG)
        var p = Process.Start(Foxhound.StartInfo(_settings.GamePath, mode));
        if (mode != "--prepare") TrackStarter(p); // a preparação tem o acompanhamento dela (o JOGAR não pode descartar esse processo)
        return p;
    }

    /// <summary>
    /// O launcher do VIctory AMD (jaxe.ps1, ou VIctory.ps1 nas versões antigas): "-NoGui" abre o jogo, "-Warm" só
    /// pré-compila, "" abre a janela de opções dele. Antes, põe a pasta do jogo no jaxe.ini (victory.ini) dele.
    /// </summary>
    /// <summary>O MicrosoftGame.Config da pasta do jogo falta, está vazio ou não diz qual é o executável (null = tudo certo).</summary>
    private static string? GameConfigProblem(string game)
    {
        try
        {
            var cfg = System.IO.Path.Combine(game, "MicrosoftGame.Config");
            if (!File.Exists(cfg))
                return T("Falta o arquivo MicrosoftGame.Config na pasta do jogo. Ele vem com o jogo: confira se a pasta escolhida é a do jogo (a que tem o game_scarlett_master.exe) ou copie o jogo de novo.");
            var text = File.ReadAllText(cfg);
            if (!System.Text.RegularExpressions.Regex.IsMatch(text, @"<Executable\s+Name=""[^""]+"""))
                return T("O arquivo MicrosoftGame.Config da pasta do jogo está vazio ou estragado (sem o nome do executável). Copie esse arquivo de novo do jogo original e clique em JOGAR.");
            return null;
        }
        catch { return null; } // sem conseguir ler: o port tenta como antes
    }

    private Process? StartVamd(string mode)
    {
        var dir = VamdDir;
        if (!File.Exists(VictoryAmd.ScriptPath(dir)))
            throw new InvalidOperationException(F("Não achei o {0} do {1}. Clique em tentar de novo para baixar outra vez.", System.IO.Path.GetFileName(VictoryAmd.ScriptPath(dir)), EngineName));
        VictoryAmd.SetGameDir(dir, _settings.GamePath);
        // JOGAR: o script dele sem janela, e o jogo e a preparação dele no console escondido (saída para o TERMINAL)
        var p = Process.Start(mode == "-NoGui" && _settings.HideConsoleWindows
            ? VictoryAmd.PlayHidden(dir, GameLogFile(PortKey), GameLogFile(PortKey + "-erros"), GameLogFile(PortKey + "-preparo"), GameLogFile(PortKey + "-preparo-erros"))
            : VictoryAmd.StartInfo(dir, mode));
        if (mode != "-Warm") TrackStarter(p); // a preparação tem o acompanhamento dela
        return p;
    }

    /// <summary>
    /// O script do mandy (scripts\play-d3d12.ps1): prepara os shaders que faltam numa janela e abre o jogo, com as
    /// opções do CONFIGURAR. No Windows 10, antes baixa o Direct3D 12 novo da Microsoft (o script de lá do mandy).
    /// </summary>
    private void StartMandy()
    {
        var dir = MandyDir;
        if (!File.Exists(System.IO.Path.Combine(dir, Mandy.Script)))
            throw new InvalidOperationException(T("Não achei o script do mandy. Clique em tentar de novo para baixar outra vez."));
        var psi = Mandy.StartInfo(dir, _settings.GamePath, Mandy.Current(_settings));
        ApplyExtraEnv(psi, "mandy");
        TrackStarter(Process.Start(psi));
    }

    /// <summary>
    /// JOGAR do jaxe NVIDIA: o scripts\play-nvidia.ps1 dele sem janela, com os parâmetros e as variáveis que o jaxe.ps1
    /// monta para as escolhas do CONFIGURAR (JaxeNvidia.StartInfo). Na primeira vez cria o jaxe-settings.txt do F1 com o
    /// limite de 40 quadros, como o jaxe.ps1.
    /// </summary>
    private void StartJaxeNv()
    {
        var dir = JaxeNvDir;
        if (!File.Exists(System.IO.Path.Combine(dir, JaxeNvidia.Script)))
            throw new InvalidOperationException(T("Não achei o script do jaxe NVIDIA. Clique em tentar de novo para baixar outra vez."));
        JaxeNvidia.EnsureMenuFile(dir);
        try { Directory.CreateDirectory(JaxeNvidia.DataDir(dir)); } catch { /* o jaxe.exe cria */ }
        var psi = JaxeNvidia.StartInfo(dir, _settings.GamePath, JaxeNvidia.Current(_settings), GpuName(),
            extra: ParseExtraEnv(JaxeNvidia.Key, ExtraEnvText(JaxeNvidia.Key)).Ok);
        TrackStarter(Process.Start(psi));
    }

    /// <summary>
    /// Antes do JOGAR do jaxe NVIDIA, uma vez: os arquivos do DLSS e da geração de quadros da NVIDIA (o Get-NVIDIA-DLSS.cmd
    /// dele, uns 70 MB, do GitHub da NVIDIA) e, no Windows 10, o Direct3D 12 novo da Microsoft (o Get-D3D12.cmd, uns 22
    /// MB), sem o qual o play-nvidia.ps1 para antes de abrir o jogo. O jaxe.ps1 pergunta antes de baixar o DLSS; aqui o
    /// launcher baixa direto, com o aviso na tela. Sem internet, o jogo abre assim mesmo (sem DLSS, imagem esticada).
    /// O que os scripts escreveram fica em &lt;pasta do port&gt;\launcher-&lt;script&gt;.log.
    /// </summary>
    /// <param name="forPlay">false: antes do PRÉ-COMPILAR (só o Direct3D 12, que a preparação também precisa).</param>
    private async Task EnsureJaxeNvFilesAsync(bool forPlay = true)
    {
        if (PreviewMode || !OperatingSystem.IsWindows() || !HasFolder) return;
        var dir = JaxeNvDir;
        var jobs = new List<(string Script, string Text)>();
        if (forPlay && !JaxeNvidia.HasDlss(dir))
            jobs.Add(("get-nvidia-sdks.ps1", T("Baixando os arquivos do DLSS da NVIDIA para o jaxe NVIDIA (uns 70 MB, uma vez só)...")));
        if (JaxeNvidia.NeedsAgility(dir))
            jobs.Add(("get-d3d12.ps1", T("Windows 10: baixando o Direct3D 12 novo da Microsoft para o jaxe NVIDIA (uns 22 MB, uma vez só)...")));
        foreach (var (script, text) in jobs)
        {
            if (!File.Exists(System.IO.Path.Combine(dir, "scripts", script))) continue;
            SetBusy(text, indeterminate: true);
            try
            {
                using var p = Process.Start(JaxeNvidia.FetchInfo(dir, script))!;
                p.StandardInput.Close();
                var output = p.StandardOutput.ReadToEndAsync();
                var errors = p.StandardError.ReadToEndAsync();
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                limit.CancelAfter(TimeSpan.FromMinutes(10));
                try { await p.WaitForExitAsync(limit.Token); }
                catch (OperationCanceledException) when (!_cts.IsCancellationRequested) { try { p.Kill(entireProcessTree: true); } catch { } }
                try
                {
                    await File.WriteAllTextAsync(System.IO.Path.Combine(dir, $"launcher-{System.IO.Path.GetFileNameWithoutExtension(script)}.log"),
                        $"{script}: {(p.HasExited ? p.ExitCode.ToString() : "parado depois de 10 min")}\n{await output}{await errors}");
                }
                catch { /* só o log */ }
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested) { return; }
            catch { /* sem os arquivos: o script diz o motivo ao abrir (e o relatório leva) */ }
        }
        if (jobs.Count == 0) return;
        if (forPlay) SetBusy(T("Abrindo o jogo..."), true);
        else SetReady(T("Pronto para jogar!"));
    }

    /// <summary>JOGAR do ScarlettPort: a engine dele direto, com as opções do CONFIGURAR (e o mouse e teclado se não tem controle).</summary>
    private void StartScarlett()
    {
        var exe = ScarlettExe ?? throw new InvalidOperationException(T("Não achei a engine do ScarlettPort. Clique em tentar de novo para baixar outra vez."));
        var scan = Controllers.Scan();
        var psi = Scarlett.PlayInfo(exe, _settings.GamePath, Scarlett.Current(_settings), scan.Xbox + scan.PlayStation.Count);
        ApplyExtraEnv(psi, "scarlett");
        TrackStarter(StartPort(psi, "scarlett"));
    }

    /// <summary>JOGAR do VIctory xmem: o run.sh play dele (antes, o "setup.sh fsr4" se o FSR 4 foi escolhido e falta).</summary>
    private async Task StartXmemAsync()
    {
        if (!Xmem.Built) throw new InvalidOperationException(T("O VIctory xmem ainda não foi preparado. Clique em tentar de novo para rodar o setup.sh."));
        var options = Xmem.Current(_settings);
        if (Xmem.NeedsFsr4(options))
        {
            SetBusy(T("Baixando o FSR 4 para o VIctory xmem..."), indeterminate: true);
            await _xmem.SetupFsr4Async(new Progress<(long, long)>(_ => StatusText.Text = F("Baixando o FSR 4 · {0}", _xmem.Step)), _cts.Token);
        }
        TrackStarter(StartPort(Xmem.PlayInfo(_settings.GamePath, options), "xmem"));
    }

    /// <summary>JOGAR do Whiplash: o .exe dele direto (AMD: "run"; NVIDIA: "play"), com as escolhas do CONFIGURAR.</summary>
    private void StartWhiplash()
    {
        var name = IsWhipNv ? "Whiplash NVIDIA" : "Whiplash AMD";
        var exe = WhiplashExe ?? throw new InvalidOperationException(F("Não achei o programa do {0}. Clique em tentar de novo para baixar outra vez.", name));
        Whiplash.EnsureHighDpi(exe);
        var psi = Whiplash.PlayInfo(PortKey, exe, _settings.GamePath, _settings);
        ApplyExtraEnv(psi, PortKey);
        TrackStarter(StartPort(psi, PortKey));
    }

    /// <summary>
    /// Leila no Windows 10: o Direct3D 12 do Windows recusa os shaders traduzidos (shader model 6.6) e o jogo fecha em
    /// segundos. O motor baixa o novo da Microsoft (o Agility SDK, do nuget.org, conferido) para a pasta D3D12 ao lado
    /// dele com "get-d3d12", uma vez. O "run" não faz isso sozinho: o launcher do Leila faz antes de jogar, e aqui também.
    /// </summary>
    private async Task<bool> EnsureLeilaD3d12Async()
    {
        if (!OperatingSystem.IsWindows() || Environment.OSVersion.Version.Build >= 22000) return true;
        var exe = LeilaExe;
        if (exe is null || File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exe)!, "D3D12", "D3D12Core.dll"))) return true;
        SetBusy(T("Baixando o Direct3D 12 da Microsoft para o Windows 10 (uns 22 MB, uma vez só)..."), indeterminate: true);
        try
        {
            var psi = Leila.GetD3d12Info(exe, Leila.Current(_settings));
            using var p = Process.Start(psi)!;
            await p.WaitForExitAsync(_cts.Token);
            if (p.ExitCode == 0 && File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exe)!, "D3D12", "D3D12Core.dll"))) return true;
            SetError(T("O Windows 10 precisa do Direct3D 12 novo da Microsoft ao lado do Leila, e não deu para baixar. Confira a internet e tente de novo."), () => LaunchAsync());
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { SetError(F("Não deu para baixar o Direct3D 12 da Microsoft: {0}", ex.Message), () => LaunchAsync()); }
        return false;
    }

    /// <summary>JOGAR do Leila: o victory.exe dele direto ("run"), com as variáveis e o settings.xml das escolhas do CONFIGURAR.</summary>
    /// <summary>O aquecimento do Leila em andamento: a marca que o motor grava antes de fechar (null = sem aquecimento).</summary>
    private string? _leilaWarmupMark;

    private void StartLeila(bool afterWarmup = false)
    {
        var exe = LeilaExe ?? throw new InvalidOperationException(T("Não achei o motor do Leila. Clique em tentar de novo para baixar outra vez."));
        // primeira abertura desta versão do motor: o aquecimento (ele fecha uma vez e o launcher abre de novo, no RestartGrace)
        var mark = afterWarmup ? null : Leila.WarmupMark(exe);
        _leilaWarmupMark = mark is not null && !File.Exists(mark) ? mark : null;
        var psi = Leila.PlayInfo(exe, _settings.GamePath, Leila.Current(_settings), withModMenu: _gameWithMods, warmupMark: _leilaWarmupMark);
        ApplyExtraEnv(psi, Leila.Key);
        TrackStarter(StartPort(psi, Leila.Key));
    }

    /// <summary>JOGAR do Old Wolf: o victory.exe compilado pelo launcher direto ("run"), com os ajustes do script deles.</summary>
    private void StartOldWolf()
    {
        var exe = OldWolfExe ?? throw new InvalidOperationException(T("Não achei o victory.exe do Old Wolf. Clique em tentar de novo para baixar outra vez."));
        var psi = OldWolf.PlayInfo(exe, _settings.GamePath, OldWolf.Current(_settings));
        ApplyExtraEnv(psi, OldWolf.Key);
        TrackStarter(StartPort(psi, OldWolf.Key));
    }

    /// <summary>JOGAR do Belobug: o victory.exe compilado pelo launcher direto ("run"), com os ajustes do play.ps1 deles.</summary>
    private void StartBelobug()
    {
        var exe = BelobugExe ?? throw new InvalidOperationException(T("Não achei o victory.exe do Belobug. Clique em tentar de novo para baixar outra vez."));
        var psi = Belobug.PlayInfo(exe, _settings.GamePath, Belobug.Current(_settings));
        ApplyExtraEnv(psi, Belobug.Key);
        TrackStarter(StartPort(psi, Belobug.Key));
    }

    /// <summary>
    /// JOGAR do larp: o larp.exe do pacote direto ("run"), como o launch.ps1 deles. No de NVIDIA, antes, o shader heap do
    /// driver (larp.exe nv-profile, como administrador): só quando muda, com o pedido do Windows na tela e o aviso aqui.
    /// </summary>
    private async Task StartLarpAsync()
    {
        var lp = CurLarp;
        var exe = LarpExe ?? throw new InvalidOperationException(F("Não achei o larp.exe do {0}. Clique em tentar de novo para baixar outra vez.", lp.Name));
        // o game_scarlett_master.exe de 32 bits é o instalador ou o atalho de um repack: o jogo de verdade costuma estar
        // numa subpasta. Achou: o larp abre com ele (só nesta partida; a pasta escolhida não muda).
        var game = _settings.GamePath;
        if (LarpPort.GameIs64Bit(game) == false && await Task.Run(() => LarpPort.FindRealGame(game)) is { } real)
        {
            game = real;
            SetStatus(F("O game_scarlett_master.exe da pasta escolhida é de 32 bits (instalador ou atalho do repack). O launcher achou o jogo de verdade em {0} e abriu com ele.", real), Green);
        }
        if (LarpPort.GameIs64Bit(game) == false)
            throw new InvalidOperationException(T("O game_scarlett_master.exe da pasta do jogo é de 32 bits, e o larp só abre o de 64 bits (o jogo de verdade, versão 1.0.2.1). Essa pasta deve ter o instalador ou o atalho de um repack no lugar do jogo: instale o jogo por completo e escolha a pasta onde ficou o game_scarlett_master.exe grande (cerca de 115 MB)."));
        var o = lp.Current(_settings);
        if (lp.HeapWanted(o) is { } mb && mb != _settings.LarpHeapApplied && mb != _settings.LarpHeapDeclined)
        {
            SetBusy(F("O Windows vai pedir permissão de administrador: o larp grava o shader heap de {0} MB no driver da NVIDIA (evita o travamento 0x887A0005). É só desta vez; em CONFIGURAR dá para mudar ou desligar.", mb), true);
            try
            {
                if (await LarpPort.ApplyHeapAsync(exe, mb)) { _settings.LarpHeapApplied = mb; _settings.LarpHeapDeclined = 0; }
                else _settings.LarpHeapDeclined = mb; // recusou: não pergunta de novo até mudar a opção
                _settings.Save();
            }
            catch (Exception ex)
            {
                // não pede de novo a cada JOGAR: só quando a opção mudar
                _settings.LarpHeapDeclined = mb;
                _settings.Save();
                SetBusy(F("Não deu para gravar o shader heap ({0}). O jogo abre do mesmo jeito.", ex.Message), true);
            }
        }
        var psi = lp.PlayInfo(exe, game, o);
        // o shader de sombra que enche a memória em alguns drivers da NVIDIA: o larp lê os substitutos de uma cópia sem ele
        if (lp.SkipHeavyShadow(o, _settings.LarpShadowOom))
        {
            try
            {
                if (await Task.Run(() => lp.ShadowlessReplaceDir(exe)) is { } noShadow) psi.Environment["LARP_SHADER_REPLACE"] = noShadow;
            }
            catch (Exception ex) { Debug.WriteLine($"larp: a cópia dos shaders sem a sombra falhou: {ex.Message}"); }
        }
        ApplyExtraEnv(psi, lp.Key);
        TrackStarter(StartPort(psi, lp.Key));
    }

    /// <summary>
    /// O que dizer quando o larp cai, onde a causa é conhecida dele (e não do PC):
    /// - larp NVIDIA sem memória: o compilador do driver enche a memória com o shader de sombra substituto (issues #230 e
    ///   #249 do larp). Marca para o automático abrir sem ele na próxima.
    /// - larp AMD numa Radeon RX 6000 (RDNA 2) com a placa recusando um comando ou caindo: o larp AMD ainda não entra no
    ///   mundo nessas placas (issue #4 do larp, aberta na v1.1.2).
    /// </summary>
    private KnownProblem? LarpAdvice(string port, KnownProblem? known)
    {
        if (known is null) return null;
        if (port == Larp.Key && known.Code == "sem_memoria")
        {
            _settings.LarpShadowOom = true;
            _settings.Save();
            var forcedOn = Larp.NvidiaPort.Current(_settings).GetValueOrDefault("LP_SOMBRA", "") == "on";
            return known with
            {
                Code = "larp_sombra",
                Advice = forcedOn
                    ? T("O PC ficou sem memória enquanto o driver da NVIDIA montava o shader de sombra do larp (um problema conhecido do larp em alguns drivers). Em CONFIGURAR > DRIVER, ponha \"Shader de sombra do larp\" em Automático ou Não usar, ou atualize o driver da NVIDIA (621 ou mais novo).")
                    : T("O PC ficou sem memória enquanto o driver da NVIDIA montava o shader de sombra do larp (um problema conhecido do larp em alguns drivers, não do seu PC). Na próxima partida o launcher já abre sem esse shader; se cair de novo, atualize o driver da NVIDIA (621 ou mais novo)."),
                Fix = FixAction.None,
                FixLabel = "",
            };
        }
        if (port == Larp.AmdKey && Larp.Rdna2(GpuInfo.Current) && known.Code is "comando_invalido" or "driver_caiu" or "port_placa")
            return known with
            {
                Code = "larp_rdna2",
                Advice = T("O larp AMD ainda não funciona nas Radeon RX 6000 (RDNA 2): a placa recusa um comando e o jogo fecha ao entrar no mundo. É um problema conhecido do larp, ainda aberto pelos autores (não é do seu PC). Até eles corrigirem, nessas placas use o VIctory AMD ou o Donnie AMD."),
                Fix = FixAction.None,
                FixLabel = "",
            };
        return known;
    }

    /// <summary>JOGAR do SandBar: o victory.exe compilado pelo launcher direto ("play"), com as escolhas do sandbar-settings.txt.</summary>
    private void StartSandBar()
    {
        var exe = SandBarExe ?? throw new InvalidOperationException(T("Não achei o victory.exe do SandBar. Clique em tentar de novo para baixar outra vez."));
        var psi = SandBar.PlayInfo(exe, _settings.GamePath);
        ApplyExtraEnv(psi, SandBar.Key);
        TrackStarter(StartPort(psi, SandBar.Key));
    }

    /// <summary>JOGAR do MiniVI: o MiniVI.exe compilado pelo launcher direto ("play"), com as escolhas do victory-settings.txt dele.</summary>
    private void StartMiniVi()
    {
        var exe = MiniViExe ?? throw new InvalidOperationException(T("Não achei o MiniVI.exe. Clique em tentar de novo para baixar outra vez."));
        var psi = MiniVi.PlayInfo(exe, _settings.GamePath);
        ApplyExtraEnv(psi, MiniVi.Key);
        TrackStarter(StartPort(psi, MiniVi.Key));
    }

    /// <summary>
    /// JOGAR do Turing: o victory.exe compilado pelo launcher direto ("play"), com as escolhas do victory-settings.txt
    /// dele, os ajustes de 6 GB pelo --set e os gráficos do próprio jogo acertados antes (como o script deles).
    /// </summary>
    private void StartTuring()
    {
        var exe = TuringExe ?? throw new InvalidOperationException(T("Não achei o victory.exe do Turing. Clique em tentar de novo para baixar outra vez."));
        Turing.ApplyGameSettings(_settings);
        var psi = Turing.PlayInfo(exe, _settings.GamePath, _settings);
        ApplyExtraEnv(psi, Turing.Key);
        TrackStarter(StartPort(psi, Turing.Key));
    }

    /// <summary>JOGAR do ReVIctory: o victory.exe dele direto ("run"), com as variáveis das escolhas do CONFIGURAR.</summary>
    private void StartReVictory()
    {
        var exe = ReVictoryExe ?? throw new InvalidOperationException(T("Não achei o victory.exe do ReVIctory. Clique em tentar de novo para baixar outra vez."));
        var psi = ReVictory.PlayInfo(exe, _settings.GamePath, ReVictory.Current(_settings));
        ApplyExtraEnv(psi, "revictory");
        TrackStarter(StartPort(psi, "revictory"));
    }

    /// <summary>JANELA DO PORT (do CONFIGURAR): a janela do próprio foxhound ou VIctory AMD, para o avançado.</summary>
    private void OpenPortWindow()
    {
        if (IsFoxhound) OpenFoxhoundWindow(""); else OpenVamdWindow("");
    }

    /// <summary>CONFIGURAR, PRÉ-COMPILAR e TECLAS do VIctory AMD: ficam na janela do launcher dele.</summary>
    private void OpenVamdWindow(string mode)
    {
        if (!HasGame) { SetNeedGame(); return; }
        if (SaveBackups.GameRunning()) { SetStatus(T("O jogo já está aberto. Feche ele antes."), Yellow); return; }
        try
        {
            var p = StartVamd(mode);
            if (mode == "-Warm") WatchExternalPrep(p); // acompanha até a janela fechar (e avisa)
            else SetStatus(T("A janela do VIctory AMD acabou de abrir: lá ficam as opções avançadas, consertar shaders e os logs."), Green);
        }
        catch (Exception ex) { SetError(F("Não foi possível abrir: {0}", ex.Message), InstallAsync); }
    }

    /// <summary>CONFIGURAR, PRÉ-COMPILAR e TECLAS do foxhound: tudo fica na janela do launcher dele.</summary>
    private void OpenFoxhoundWindow(string mode)
    {
        if (!HasGame) { SetNeedGame(); return; }
        if (SaveBackups.GameRunning()) { SetStatus(T("O foxhound já está aberto. Feche a janela dele (ou o jogo) antes."), Yellow); return; }
        try
        {
            var p = StartFoxhound(mode);
            if (mode == "--prepare") WatchExternalPrep(p); // acompanha até a janela fechar (e avisa)
            else SetStatus(T("A janela do foxhound acabou de abrir: lá ficam as opções avançadas, as teclas e os logs."), Green);
        }
        catch (Exception ex) { SetError(F("Não foi possível abrir: {0}", ex.Message), InstallAsync); }
    }

    /// <summary>Abre o jogo pelo cool_fox: o script do perfil, com a pasta do jogo e a pasta de dados dele.</summary>
    private void StartCoolFox()
    {
        var dir = System.IO.Path.Combine(_settings.GamePath, CoolFox.Folder);
        var script = CoolFox.ScriptIn(dir, CoolFoxProfileNow);
        if (!File.Exists(System.IO.Path.Combine(dir, script))) throw new InvalidOperationException(F("Não achei o {0} do cool_fox. Clique em tentar de novo para baixar outra vez.", script));
        var psi = CoolFox.StartInfo(dir, _settings.GamePath, script, CoolFoxSettings.Current(_settings));
        ApplyExtraEnv(psi, "coolfox");
        TrackStarter(StartPort(psi, "coolfox"));
    }

    /// <summary>Abre o jogo pelo sixmoon: "sixmoon.exe play &lt;game_scarlett_master.exe&gt;" (sem perguntar onde está o jogo).</summary>
    private void StartSixmoon(string exe)
    {
        var game = _cfg.GameExeNames.Select(n => System.IO.Path.Combine(_settings.GamePath, n)).FirstOrDefault(File.Exists)
                   ?? throw new InvalidOperationException(T("Não achei o executável do jogo nesta pasta."));
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(exe)! };
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(game);
        PortEnv.Clean(psi, "sixmoon"); // nada das VICTORY_* dos outros ports
        ApplyExtraEnv(psi, "sixmoon");
        TrackStarter(StartPort(psi, "sixmoon"));
    }

    /// <summary>
    /// Abre o jogo pelo Donnie: "donnie.exe play &lt;game_scarlett_master.exe&gt;", como o sixmoon. Ele só abre com
    /// LAUNCHERDORAFA_DONNIE=1 (Donnie.Allow), que o launcher põe depois de limpar as variáveis dos outros ports.
    /// </summary>
    private void StartDonnie(string exe)
    {
        var game = _cfg.GameExeNames.Select(n => System.IO.Path.Combine(_settings.GamePath, n)).FirstOrDefault(File.Exists)
                   ?? throw new InvalidOperationException(T("Não achei o executável do jogo nesta pasta."));
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(exe)! };
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(game);
        PortEnv.Clean(psi, Donnie.Key); // nada das VICTORY_* e SIXMOON_* dos outros ports
        ApplyExtraEnv(psi, Donnie.Key);
        Donnie.Allow(psi);
        TrackStarter(StartPort(psi, Donnie.Key));
    }

    /// <summary>
    /// Abre o jogo pelo Darner: "darner.exe play &lt;game_scarlett_master.exe&gt;", sempre com a DARNER_HOME do launcher
    /// (sem ela, a primeira abertura dele levaria a %LOCALAPPDATA%\victory do Victory NVIDIA embora: Darner.cs).
    /// </summary>
    private void StartDarner(string exe)
    {
        var game = _cfg.GameExeNames.Select(n => System.IO.Path.Combine(_settings.GamePath, n)).FirstOrDefault(File.Exists)
                   ?? throw new InvalidOperationException(T("Não achei o executável do jogo nesta pasta."));
        var psi = Darner.PlayInfo(exe, game); // nada das VICTORY_* e dos outros ports, e a DARNER_HOME
        ApplyExtraEnv(psi, Darner.Key); // as DARNER_* do AVANÇADO vão pelo --set (o play apaga as do ambiente)
        TrackStarter(StartPort(psi, Darner.Key));
    }

    /// <summary>
    /// Antes do JOGAR do Darner: os arquivos do DLSS da NVIDIA (e o FSR 3 da AMD, quando a geração de quadros vai usar
    /// ele) baixados pelo próprio Darner ("get-dlss" / "get-fsr"), uma vez. Aberto pelo launcher ele não tem terminal
    /// para perguntar e pularia o download calado, rodando sem DLSS. Sem internet, o jogo abre assim mesmo.
    /// </summary>
    private async Task EnsureDarnerSdksAsync()
    {
        if (PreviewMode || !OperatingSystem.IsWindows() || DarnerExe is not { } exe) return;
        var current = DarnerSettings.Current();
        var jobs = new List<(string Command, string Text)>();
        if (!Darner.HasDlss && Darner.NeedsDlss(current))
            jobs.Add(("get-dlss", T("Baixando os arquivos do DLSS da NVIDIA para o Darner (uns 70 MB, uma vez só)...")));
        if (!Darner.HasFsr && Darner.NeedsFsr(current, GpuName()))
            jobs.Add(("get-fsr", T("Baixando o FSR 3 da AMD para a geração de quadros do Darner (uns 30 MB, uma vez só)...")));
        foreach (var (command, text) in jobs)
        {
            SetBusy(text, indeterminate: true);
            try
            {
                using var p = Process.Start(Darner.FetchInfo(exe, command))!;
                p.StandardInput.Close();
                var output = p.StandardOutput.ReadToEndAsync();
                var errors = p.StandardError.ReadToEndAsync();
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                limit.CancelAfter(TimeSpan.FromMinutes(10));
                try { await p.WaitForExitAsync(limit.Token); }
                catch (OperationCanceledException) when (!_cts.IsCancellationRequested) { try { p.Kill(entireProcessTree: true); } catch { } }
                // o que ele escreveu fica em <pasta do Darner>\launcher-get-dlss.log (para quando o DLSS não vier); fora
                // da pasta logs, que o launcher lê como os logs das partidas
                try
                {
                    await File.WriteAllTextAsync(System.IO.Path.Combine(Darner.Home, $"launcher-{command}.log"),
                        $"darner {command}: {(p.HasExited ? p.ExitCode.ToString() : "parado depois de 10 min")}\n{await output}{await errors}");
                }
                catch { /* só o log */ }
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested) { return; }
            catch { /* sem os arquivos o Darner abre do mesmo jeito (com o upscaling do próprio jogo) */ }
        }
        if (jobs.Count > 0) SetBusy(T("Abrindo o jogo..."), true);
    }

    /// <summary>
    /// Atualizado = mesma versão registrada E o arquivo do Victory ainda está na pasta com o tamanho certo
    /// (se alguém apagou ou trocou por um exe antigo na mão, baixa de novo).
    /// </summary>
    private bool IsUpToDate(ReleaseInfo latest)
    {
        var rec = Installed;
        if (rec is null || rec.Tag != latest.Tag || ResolveLaunchExe() is null) return false;
        if (IsAmd) return XenDir is { } xd && Xen.LooksComplete(xd); // faltou algum arquivo do XEN: baixa de novo
        if (IsXmem) return Xmem.Built; // o setup.sh parou no meio: roda de novo

        if (latest.Asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && latest.Asset.Size > 0)
        {
            // o Darner guarda o .exe solto da release em <jogo>\darner\darner.exe (não na pasta do jogo)
            var file = IsDarner ? ResolveLaunchExe()! : System.IO.Path.Combine(_settings.GamePath, latest.Asset.Name);
            if (!File.Exists(file) || new FileInfo(file).Length != latest.Asset.Size) return false;
        }
        return true;
    }

    private string? ResolveLaunchExe()
    {
        if (!HasFolder) return null;
        var rel = IsVictory && !string.IsNullOrWhiteSpace(_cfg.LaunchExe) ? _cfg.LaunchExe : Installed?.Exe;
        if (string.IsNullOrWhiteSpace(rel)) return null;
        var full = System.IO.Path.Combine(_settings.GamePath, rel);
        return File.Exists(full) ? full : null;
    }

    private async Task PickFolderAsync()
    {
        IStorageFolder? start = null;
        if (HasFolder) start = await StorageProvider.TryGetFolderFromPathAsync(_settings.GamePath);

        var result = await PickFoldersAsync(new FolderPickerOpenOptions
        {
            Title = T("Selecione a pasta onde o jogo está instalado"),
            AllowMultiple = false,
            SuggestedStartLocation = start
        });
        var path = result.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;

        // Escolheu a pasta do XEN (dentro da pasta do jogo)? A do jogo é a de cima.
        path = GameLocator.FixPortFolder(_cfg, path);
        // Escolheu a pasta de cima (ex.: F:\)? Procura o build logo abaixo.
        var below = await Task.Run(() => GameLocator.FindBelow(_cfg, path));
        if (below != null) path = below;

        _settings.GamePath = path;
        _settings.Save();
        RefreshPath();
        _ = SyncServerExtrasAsync(); // pasta nova: os extras do painel vão para ela
        await CheckAndUpdateAsync(installNew: true); // escolheu a pasta para instalar: instala
    }

    // ------------------------------------------------------------------ mods e pacotes (torrents da pasta Extras)

    private Task? _modsTask;
    private CancellationTokenSource? _modsCts;
    private string _modsPath = "";
    private bool _modsOfferWaiting;
    private bool _closeAfterMods;
    private readonly List<(TextBlock Pct, ProgressBar Bar)> _modsFileRows = [];
    private bool ModsRunning => _modsTask is { IsCompleted: false };

    /// <summary>O botão de download lá em cima só aparece se tiver algo para baixar (ou baixando).</summary>
    private void RefreshModsButton()
    {
        var pending = TorrentDownloads.Pending(_settings);
        ModsBtn.IsVisible = pending.Count > 0 || ModsRunning;
        ModsBadge.IsVisible = pending.Count > 0 && !ModsRunning;
        if (!ModsRunning) { ModsBtnText.IsVisible = false; ModsBtnSub.Text = T("Clique para baixar"); }
        ToolTip.SetTip(ModsBtn, ModsRunning ? "Baixando o Presente de Natal (clique para ver os detalhes)"
                              : pending.Count > 1 ? $"Presente de Natal: {pending.Count} itens para baixar" : "Presente de Natal para baixar");
    }

    /// <summary>Ao abrir: se tem algo novo (não marcado "não perguntar de novo"), mostra a pergunta. Não baixa sozinho.</summary>
    private void OfferModsIfNew()
    {
        if (ModsRunning || ModsOverlay.IsVisible) return;
        if (!TorrentDownloads.Pending(_settings).Any(p => !_settings.TorrentsDismissed.Contains(p.Key))) return;
        if (ShortcutsOverlay.IsVisible || SettingsOverlay.IsVisible) { _modsOfferWaiting = true; return; }
        OpenMods();
    }

    private void OpenMods()
    {
        var pending = TorrentDownloads.Pending(_settings);
        // baixando, ou acabou de baixar/pausar: mostra os detalhes
        if (ModsRunning || (ModsProgressPanel.IsVisible && ModsPauseBtn.Content as string != "PAUSAR"))
        {
            if (ModsRunning || pending.Count > 0 || ModsDlTitle.Text == "CONCLUÍDO")
            {
                ShowModsPanel(progress: true);
                ModsOverlay.IsVisible = true;
                return;
            }
        }
        if (pending.Count == 0) { ModsBtn.IsVisible = false; return; }

        ModsList.Children.Clear();
        foreach (var src in pending)
        {
            var rec = _settings.TorrentFor(src.Key);
            var info = src.Size is > 0 ? Size(src.Size.Value) : "tamanho aparece ao começar";
            if (src.FileCount is > 1) info += $"  ·  {src.FileCount} arquivos";
            if (rec is { Complete: false }) info += "  ·  começou antes, continua de onde parou";
            else if (rec is { Complete: true }) info += "  ·  faltam arquivos, baixa só o que falta";
            ModsList.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#14FFFFFF")),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 8),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = src.Name, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White,
                                        TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = info, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")) }
                    }
                }
            });
        }

        // Pasta sugerida: onde já começou, senão a última escolhida, senão a pasta do jogo
        var resume = pending.Select(p => _settings.TorrentFor(p.Key))
                            .FirstOrDefault(r => r is { Complete: false } && Directory.Exists(r.SavePath));
        _modsPath = resume?.SavePath
                    ?? (Directory.Exists(_settings.TorrentSavePath) ? _settings.TorrentSavePath : HasFolder ? _settings.GamePath : "");
        RefreshModsPath();
        ModsDontAsk.IsChecked = pending.All(p => _settings.TorrentsDismissed.Contains(p.Key));
        ModsNote.Text = "";
        ShowModsPanel(progress: false);
        ModsOverlay.IsVisible = true;
    }

    private void RefreshModsPath()
    {
        var ok = !string.IsNullOrWhiteSpace(_modsPath);
        ModsPathText.Text = ok ? _modsPath : "Escolha uma pasta";
        ModsPathText.Foreground = ok ? Brushes.White : Yellow;
        ToolTip.SetTip(ModsPathText, ok ? _modsPath : null);
        ModsDownloadBtn.IsEnabled = ok;
        ModsPathNote.Text = !ok ? "Escolha onde salvar para poder baixar."
            : HasFolder && SamePath(_modsPath, _settings.GamePath) ? "Pasta do jogo. Os arquivos vão direto para dentro dela."
            : "Os arquivos vão direto para dentro desta pasta.";
    }

    private static bool SamePath(string a, string b)
    {
        try
        {
            return string.Equals(System.IO.Path.GetFullPath(a).TrimEnd('\\', '/'), System.IO.Path.GetFullPath(b).TrimEnd('\\', '/'),
                                 StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private void ShowModsPanel(bool progress)
    {
        ModsOfferPanel.IsVisible = !progress;
        ModsProgressPanel.IsVisible = progress;
    }

    private async Task PickModsFolderAsync()
    {
        IStorageFolder? start = null;
        if (Directory.Exists(_modsPath)) start = await StorageProvider.TryGetFolderFromPathAsync(_modsPath);
        var result = await PickFoldersAsync(new FolderPickerOpenOptions
        {
            Title = "Onde salvar o Presente de Natal?",
            AllowMultiple = false,
            SuggestedStartLocation = start
        });
        var path = result.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        _modsPath = path;
        ModsNote.Text = "";
        RefreshModsPath();
    }

    private void SkipMods()
    {
        if (ModsDontAsk.IsChecked == true)
        {
            foreach (var p in TorrentDownloads.Pending(_settings)) _settings.TorrentsDismissed.Add(p.Key);
            _settings.Save();
        }
        ModsOverlay.IsVisible = false;
        RefreshModsButton();
    }

    private void StartMods(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || ModsRunning) return;
        var pending = TorrentDownloads.Pending(_settings);
        if (pending.Count == 0) return;

        _modsPath = path;
        _settings.TorrentSavePath = path;
        if (ModsDontAsk.IsChecked == true) foreach (var p in pending) _settings.TorrentsDismissed.Add(p.Key);
        _settings.Save();

        _modsCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        ModsDlTitle.Text = "BAIXANDO O PRESENTE";
        ModsDlName.Text = pending[0].Name;
        ModsDlState.Text = "Conectando...";
        ModsDlDot.Fill = Pink;
        ModsDlPath.Text = path;
        ToolTip.SetTip(ModsDlPath, path);
        ModsDlBar.IsIndeterminate = true;
        ModsDlPercent.Text = "0%";
        ModsStatDone.Text = ModsStatDown.Text = ModsStatUp.Text = ModsStatEta.Text = "—";
        ModsStatElapsed.Text = ModsStatPeers.Text = ModsStatSession.Text = ModsStatItem.Text = "—";
        ModsDlNote.Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF"));
        ModsDlNote.Text = "Pode abrir o jogo ou até fechar o launcher: o download continua escondido perto do relógio do Windows.";
        ModsPauseBtn.Content = "PAUSAR";
        ModsPauseBtn.IsVisible = true;
        ModsHideBtn.Content = "ESCONDER";
        _modsFileRows.Clear();
        ModsFiles.Children.Clear();
        ModsFilesTitle.Text = "ARQUIVOS";
        ShowModsPanel(progress: true);
        ModsOverlay.IsVisible = true;

        _modsTask = RunModsAsync(path, pending, _modsCts.Token);
        RefreshModsButton();
    }

    private async Task RunModsAsync(string path, List<TorrentSource> pending, CancellationToken ct)
    {
        await Task.Yield(); // deixa o _modsTask ser atribuído antes de qualquer atualização da tela
        var progress = new Progress<TorrentStatus>(ShowModsStatus);
        try
        {
            await TorrentDownloads.DownloadAsync(_settings, path, pending, progress, ct);
            ModsDlTitle.Text = "CONCLUÍDO";
            ModsDlState.Text = pending.Count > 1 ? $"Os {pending.Count} itens foram baixados." : "Download concluído.";
            ModsDlDot.Fill = Green;
            ModsDlBar.IsIndeterminate = false;
            ModsDlBar.Value = 100;
            ModsDlPercent.Text = "100%";
            ModsStatDown.Text = ModsStatUp.Text = ModsStatEta.Text = "—";
            ModsDlNote.Foreground = Green;
            ModsDlNote.Text = "Presente entregue! Feliz Natal! 🎄";
            ModsPauseBtn.IsVisible = false;
            ModsHideBtn.Content = "FECHAR";
            foreach (var row in _modsFileRows) { row.Pct.Text = "100%"; row.Bar.Value = 100; }
        }
        catch (OperationCanceledException)
        {
            if (_cts.IsCancellationRequested || _closeAfterMods) return; // fechando o launcher
            ModsDlTitle.Text = "PAUSADO";
            ModsDlState.Text = "Pausado. Continua de onde parou quando você mandar (ou na próxima vez que abrir).";
            ModsDlDot.Fill = Yellow;
            ModsStatDown.Text = ModsStatUp.Text = ModsStatEta.Text = "—";
            ModsDlBar.IsIndeterminate = false;
            ModsPauseBtn.Content = "CONTINUAR";
        }
        catch (UnauthorizedAccessException)
        {
            _modsTask = null;
            ModsPauseBtn.Content = "CONTINUAR";
            OpenMods();
            ModsNote.Text = "Sem permissão para gravar nessa pasta. Escolha outra (ou abra o launcher como administrador).";
        }
        catch (Exception ex)
        {
            ModsDlTitle.Text = "ERRO";
            ModsDlState.Text = $"Erro no download: {ex.Message}";
            ModsDlDot.Fill = Red;
            ModsDlBar.IsIndeterminate = false;
            ModsStatDown.Text = ModsStatUp.Text = ModsStatEta.Text = "—";
            ModsPauseBtn.Content = "TENTAR DE NOVO";
        }
        finally
        {
            _modsTask = null;
            RefreshModsButton();
            if (ModsDlTitle.Text == "CONCLUÍDO") ModsBtn.IsVisible = ModsOverlay.IsVisible || TorrentDownloads.Pending(_settings).Count > 0;
            // Escondido perto do relógio: terminou = segue a regra das outras tarefas (sai se não tem mais nada);
            // deu erro = mostra a janela para a pessoa ver o que houve.
            if (_inBackground && !_closeAfterMods && !_cts.IsCancellationRequested && ModsDlTitle.Text != "CONCLUÍDO") BringBack();
            else AfterLongTask();
        }
    }

    // ---- baixar no programa de torrent da pessoa (uTorrent, qBittorrent...) e conferir depois

    private bool _modsVerifying;

    private async Task OpenModsExternalAsync()
    {
        if (ModsRunning || _modsVerifying) return;
        var pending = TorrentDownloads.Pending(_settings);
        if (pending.Count == 0) return;
        if (string.IsNullOrWhiteSpace(_modsPath)) { ModsNote.Foreground = Yellow; ModsNote.Text = T("Escolha antes a pasta em SALVAR EM."); return; }
        try { if (Clipboard is { } clip) await clip.SetTextAsync(_modsPath); } catch { /* sem área de transferência: tudo bem */ }
        if (!pending.All(TorrentDownloads.OpenInExternalClient))
        {
            ModsNote.Foreground = Red;
            ModsNote.Text = T("Não tem programa de torrent no PC. Instale o qBittorrent (gratuito) ou use o BAIXAR daqui mesmo.");
            return;
        }
        ModsNote.Foreground = Green;
        ModsNote.Text = F("Abrimos no seu programa de torrent. Salve em {0} (já copiamos, é só colar). Quando terminar, clique em JÁ BAIXEI.", _modsPath);
    }

    private async Task VerifyModsExternalAsync()
    {
        if (ModsRunning || _modsVerifying) return;
        var pending = TorrentDownloads.Pending(_settings);
        if (pending.Count == 0) { ModsNote.Foreground = Green; ModsNote.Text = T("✓ Já está tudo baixado."); return; }
        if (string.IsNullOrWhiteSpace(_modsPath) || !Directory.Exists(_modsPath))
        {
            ModsNote.Foreground = Yellow;
            ModsNote.Text = T("Escolha em SALVAR EM a pasta onde o seu programa de torrent salvou.");
            return;
        }
        _modsVerifying = true;
        ModsExternalBtn.IsEnabled = ModsVerifyBtn.IsEnabled = ModsDownloadBtn.IsEnabled = ModsPathBtn.IsEnabled = false;
        var lines = new List<string>();
        var allDone = true;
        try
        {
            foreach (var src in pending)
            {
                ModsNote.Foreground = Yellow;
                ModsNote.Text = F("Conferindo {0}... (arquivos grandes demoram um pouco)", src.Name);
                var r = await TorrentDownloads.VerifyAsync(_settings, src, _modsPath, _cts.Token);
                allDone &= r.Complete;
                lines.Add(r.Complete ? F("✓ {0}: completo", src.Name)
                    : r.Found ? F("{0}: {1}% conferido. Deixe o seu programa terminar e clique de novo.", src.Name, ((int)r.Percent).ToString(CultureInfo.InvariantCulture))
                    : F("{0}: não achei nesta pasta. Escolha em ALTERAR a pasta onde o seu programa salvou.", src.Name));
            }
            ModsNote.Foreground = allDone ? Green : Yellow;
            ModsNote.Text = allDone ? T("✓ Tudo conferido! O presente está na pasta. Pode fechar.") : string.Join("\n", lines);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            ModsNote.Foreground = Red;
            ModsNote.Text = F("Não deu para conferir: {0}", ex.Message);
        }
        finally
        {
            _modsVerifying = false;
            ModsExternalBtn.IsEnabled = ModsVerifyBtn.IsEnabled = ModsDownloadBtn.IsEnabled = ModsPathBtn.IsEnabled = true;
            RefreshModsButton();
            if (allDone && TorrentDownloads.Pending(_settings).Count == 0) ModsDownloadBtn.IsEnabled = false;
        }
    }

    private void PauseOrResumeMods()
    {
        if (ModsRunning) { _modsCts?.Cancel(); ModsPauseBtn.Content = "PAUSANDO..."; return; }
        StartMods(_modsPath);
    }

    private void ShowModsStatus(TorrentStatus s)
    {
        if (!ModsRunning) return;
        ModsDlName.Text = s.Name;
        ModsDlState.Text = s.State;
        ModsDlBar.IsIndeterminate = !s.HasMetadata;
        ModsDlBar.Value = s.Percent;
        ModsDlPercent.Text = s.HasMetadata ? $"{s.Percent:0.0}%" : "…";
        ModsStatDone.Text = s.Total > 0 ? $"{Size(s.Done)} de {Size(s.Total)}" : "—";
        ModsStatDown.Text = $"{Size(s.DownRate)}/s";
        ModsStatUp.Text = $"{Size(s.UpRate)}/s";
        ModsStatEta.Text = s.Remaining is { } r ? Duration(r) : s.Percent >= 100 ? "—" : "calculando...";
        ModsStatElapsed.Text = Duration(s.Elapsed);
        ModsStatPeers.Text = $"{s.Seeds} seeds · {s.Leechers} peers";
        ToolTip.SetTip(ModsStatPeers, $"Conectados: {s.Seeds + s.Leechers}  ·  Encontrados: {s.Available}");
        ModsStatSession.Text = Size(s.Downloaded);
        ModsStatItem.Text = $"{s.Index} de {s.Count}";

        ModsBtnText.IsVisible = true;
        ModsBtnSub.Text = T("Baixando");
        ModsBtnText.Text = s.HasMetadata ? $"{s.Percent:0}%" : "…";
        UpdateTrayText(); // escondido perto do relógio: o texto do ícone acompanha o download

        // lista de arquivos (até 100 na tela)
        const int max = 100;
        var files = s.Files;
        if (files.Count > 0 && _modsFileRows.Count != Math.Min(files.Count, max))
        {
            _modsFileRows.Clear();
            ModsFiles.Children.Clear();
            foreach (var f in files.Take(max))
            {
                var pct = new TextBlock { FontSize = 11, Foreground = Brushes.White, Width = 40, TextAlignment = TextAlignment.Right,
                                          VerticalAlignment = VerticalAlignment.Center };
                var bar = new ProgressBar { Minimum = 0, Maximum = 100, Width = 70, VerticalAlignment = VerticalAlignment.Center };
                bar.Classes.Add("neon");
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
                row.Children.Add(new TextBlock { Text = f.Path, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#CCFFFFFF")),
                                                 TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                var size = new TextBlock { Text = Size(f.Size), FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")),
                                           Margin = new Thickness(10, 0), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(size, 1);
                Grid.SetColumn(bar, 2);
                Grid.SetColumn(pct, 3);
                row.Children.Add(size);
                row.Children.Add(bar);
                row.Children.Add(pct);
                ModsFiles.Children.Add(row);
                _modsFileRows.Add((pct, bar));
            }
            ModsFilesTitle.Text = files.Count > max ? $"ARQUIVOS ({files.Count}, mostrando {max})" : $"ARQUIVOS ({files.Count})";
        }
        for (var i = 0; i < _modsFileRows.Count && i < files.Count; i++)
        {
            _modsFileRows[i].Pct.Text = $"{files[i].Percent:0}%";
            _modsFileRows[i].Bar.Value = files[i].Percent;
        }
    }

    private static void OpenFolder(string path)
    {
        if (!Directory.Exists(path)) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { /* ignora */ }
    }

    /// <summary>Fechando com download rodando: pausa direito (salva o progresso) antes de fechar.</summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        // Alt+F4 / fechar pela barra de tarefas no meio de uma tarefa longa: vai para segundo plano
        if (!e.IsProgrammatic && LongTaskRunning)
        {
            e.Cancel = true;
            GoToBackground();
            return;
        }
        if (_modsTask is { IsCompleted: false } task && !_closeAfterMods)
        {
            e.Cancel = true;
            _closeAfterMods = true;
            _modsCts?.Cancel();
            await Task.WhenAny(task, Task.Delay(6000));
            Close();
            return;
        }
        if (_preloadRunning) _preload.Stop();
        _cts.Cancel();
    }

    private static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => (bytes / 1073741824.0).ToString("0.00", CultureInfo.InvariantCulture) + " GB",
        >= 1L << 20 => (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB",
        >= 1L << 10 => (bytes / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB",
        _ => bytes + " B"
    };

    private static string Duration(TimeSpan t) =>
        t.TotalDays >= 1 ? $"{(int)t.TotalDays}d {t.Hours}h"
        : t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}min"
        : t.TotalMinutes >= 1 ? $"{t.Minutes}min {t.Seconds:00}s"
        : $"{t.Seconds}s";

    // ------------------------------------------------------------------ UI

    private void RefreshPath()
    {
        // Pasta sem o jogo: o caminho fica amarelo com ⚠ e a explicação vai na dica (a linha de status já avisa).
        var noGame = HasFolder && (!HasGame || GameLocator.MissingFiles(_cfg, _settings.GamePath).Count > 0);
        PathText.Text = !HasFolder ? T("Nenhuma pasta selecionada") : noGame ? "⚠ " + _settings.GamePath : _settings.GamePath;
        PathText.Foreground = !HasFolder ? new SolidColorBrush(Color.Parse("#80FFFFFF")) : noGame ? Yellow : Brushes.White;
        ToolTip.SetTip(PathText, !HasFolder ? null
            : noGame ? _settings.GamePath + Environment.NewLine + (HasGame
                ? T("⚠ A pasta está incompleta: faltam arquivos do jogo ao lado do game_scarlett_master.exe. Copie o dump inteiro.")
                : T("⚠ Não achei o game_scarlett_master.exe nesta pasta. Escolha a pasta do seu build."))
            : _settings.GamePath);
        PathHint.IsVisible = false;
        VersionInstalled.Text = Installed?.Tag is { Length: > 0 } t ? t : "—";
        RefreshReadySaveTip();
        RefreshPortSaveTip();
        RefreshStreamlineTip();
        UpdateVersionRow();
        RefreshPreloadStatus();
        _ = RunPcCheckAsync(); // pasta, port ou placa podem ter mudado
    }

    /// <summary>Linha VICTORY do cartão: a instalada e, se houver, "→ nova disponível" em laranja.</summary>
    private void UpdateVersionRow()
    {
        var installed = Installed?.Tag;
        var latest = _latest?.Tag;
        var newer = latest is { Length: > 0 } && installed is { Length: > 0 } && latest != installed;
        VersionLatest.IsVisible = newer;
        if (newer) VersionLatest.Text = F("→ {0} disponível", latest);
        HeroTagline.Text = PinnedTag is { } pin ? F("Fixado na {0} (VERSÕES).", pin)
            : IsReVictory ? T("Mínimo: 32 GB de RAM e processador com AVX2 (64 GB recomendados). Feito na RX 9070 XT: 25 a 30 fps.")
            : IsOldWolf ? T("Feito para placas sem mesh shaders (RX 580 8 GB): 10 a 18 fps. Pede 32 GB de RAM e a memória virtual ligada num SSD. Os primeiros 10 a 20 minutos são lentos (ele monta os gráficos).")
            : IsBelobug ? T("Feito numa RX 7900 XTX: uns 22 fps na rua no Series S. Pede placa com mesh shaders, processador com AVX2 e 64 GB de RAM por enquanto (usa uns 30 GB).")
            : IsLarpAmd ? T("Configurações dentro do jogo: aperte F10 (FSR e geração de quadros). O larp compilado para Radeon, ainda em teste por eles. A primeira partida demora: ele monta os shaders.")
            : IsLarp ? T("Configurações dentro do jogo: aperte F10 (DLSS, geração de quadros e Reflex). Placas de 6 a 12 GB vão melhor no Series S. A primeira partida demora: ele monta os shaders.")
            : IsSandBar ? T("RTX 30 ou mais nova, Resizable BAR e Windows 11 24H2: a memória do jogo fica na placa. Sem isso roda igual, um pouco mais lento.")
            : IsMiniVi ? T("Para placas de 8 GB e 16 a 32 GB de RAM, NVIDIA ou AMD: ele se ajusta sozinho à placa.")
            : IsTuring ? T("Para RTX 20, placa de 6 GB e 16 GB de RAM. Pede memória virtual de 32 GB num SSD.")
            : IsLeila ? T("Mínimo: processador com AVX2, placa Direct3D 12 e 16 GB de RAM (32 GB recomendados, memória virtual de 24 GB com 16). DLSS nas NVIDIA RTX.")
            : IsDarner ? T("Mínimo: RTX com mesh shaders (GTX 10 e 16 não rodam) e processador com AVX2. 32 GB de RAM é o recomendado; com menos, ele se ajusta.")
            : IsJaxeNv ? T("Para NVIDIA RTX: DLSS, e geração de quadros nas RTX 40 e 50. No primeiro JOGAR o launcher baixa os arquivos do DLSS da NVIDIA (uns 70 MB).")
            : IsWhipNv && IsWhiplashV2 ? T("Whiplash v2: Windows x64 e placa NVIDIA RTX. O Agility SDK 620 vem junto; use F10 no jogo para configurar a imagem.")
            : IsWhipNv ? T("Mínimo: RTX com mesh shaders, 32 GB de RAM com a memória virtual ligada e processador com AVX2. Windows 10 precisa do D3D12 Agility (vem junto).")
            : IsWhiplashV2 ? T("Whiplash AMD v2: perfil da equipe para Radeon, FSR e cache separado da versão anterior. Ainda em teste.")
            : IsWhiplash ? T("Mínimo: Radeon RDNA 3 ou mais nova, processador com AVX2 e muita RAM (64 GB recomendados). Medido numa RX 7900 XTX.")
            : T("Sempre na última versão.");
        if (installed is { Length: > 0 } && latest == installed)
            VersionInstalled.Text = PinnedTag == installed ? F("{0} · fixada 📌", installed) : F("{0} · a mais recente ✓", installed);
        else if (newer) VersionInstalled.Text = installed!; // sem o "a mais recente ✓" de antes: tem uma nova
        ToolTip.SetTip(VersionInstalled, VersionInstalled.Text);
        ToolTip.SetTip(VersionLatest, newer ? VersionLatest.Text : null);
    }

    // ------------------------------------------------------------------ VERSÕES (escolher e fixar uma versão)

    /// <summary>
    /// Lista as versões do port (as da origem e os backups do launcher). Escolher uma fixa: o launcher instala essa
    /// e não troca sozinho pela mais nova, até VOLTAR PARA A MAIS RECENTE. Para quando uma versão nova não abre o jogo.
    /// </summary>
    private async Task OpenVersionsAsync()
    {
        VersionsTitle.Text = F("VERSÕES DO {0}", EngineName.ToUpperInvariant());
        VersionsSub.Text = IsAmd
            ? T("Uma wave nova não abriu o jogo? Escolha uma anterior: o launcher instala essa e não troca sozinho até você voltar para a mais recente.")
            : T("Uma versão nova não abriu o jogo? Escolha uma anterior: o launcher instala essa e não troca sozinho até você voltar para a mais recente.");
        VersionsLatestBtn.IsVisible = PinnedTag is not null;
        VersionsNote.Text = PinnedTag is { } p ? F("Fixada na {0}.", p) : T("Agora: sempre a mais recente.");
        VersionsList.Children.Clear();
        VersionsList.Children.Add(new TextBlock { Text = T("Carregando as versões..."), FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")) });
        VersionsOverlay.IsVisible = true;

        List<VersionChoice> list;
        try { list = IsXmem ? await _xmem.ListVersionsAsync(_cts.Token) : IsAmd ? await _xen.ListVersionsAsync(_cts.Token) : await PortUpdater!.ListVersionsAsync(_cts.Token); }
        catch (OperationCanceledException) { return; }
        catch
        {
            VersionsList.Children.Clear();
            VersionsList.Children.Add(new TextBlock { Text = T("Não deu para carregar as versões. Confira a internet e tente de novo."),
                                                      FontSize = 12, Foreground = Yellow, TextWrapping = TextWrapping.Wrap });
            return;
        }
        // A que o launcher instala sem nada fixado: a release marcada como "Latest" na origem. Nem sempre é a de
        // número mais alto (o foxhound publicou a v0.8.3 sem a marca e a "Latest" continuou a v0.8.2): escolher na
        // lista uma versão que não é ela fixa a versão, senão o clique voltava para a v0.8.2 (reports de 02/12).
        string? latest = null;
        if (PinnedTag is null && Installed?.Tag is { Length: > 0 } inst) latest = inst;
        try
        {
            using var quick = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            quick.CancelAfter(TimeSpan.FromSeconds(8));
            latest = (IsXmem ? await _xmem.GetLatestAsync(quick.Token) : IsAmd ? await _xen.GetLatestAsync(quick.Token) : await PortUpdater!.GetLatestAsync(quick.Token)).Tag;
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested) { return; }
        catch { /* sem resposta: fica a instalada (sem nada fixado ela é a "Latest"), ou nenhuma */ }
        ShowVersionList(list, latest);
    }

    private void ShowVersionList(List<VersionChoice> list, string? latest = null)
    {
        VersionsList.Children.Clear();
        var installed = Installed?.Tag;
        var newest = list.FirstOrDefault(v => v.Official)?.Tag ?? list.FirstOrDefault()?.Tag;
        latest ??= newest;
        foreach (var v in list.Take(40))
        {
            var tags = new List<string>();
            if (v.Tag == newest) tags.Add(T("a mais recente"));
            if (v.Tag == latest && latest != newest) tags.Add(T("a marcada como estável pelo autor"));
            if (!v.Official && !IsAmd) tags.Add(T("só no backup (a origem apagou)")); // no XEN, as waves antigas só ficam no backup mesmo
            else if (v.Backup) tags.Add(T("com backup"));
            var mine = v.Tag == installed;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock
            {
                Text = v.Tag + (PinnedTag == v.Tag ? "  📌" : ""), FontSize = 13, FontWeight = FontWeight.Bold,
                Foreground = mine ? Green : Brushes.White,
            });
            var date = v.Published?.ToLocalTime().ToString("g", Tr.Culture);
            text.Children.Add(new TextBlock
            {
                Text = string.Join("  ·  ", new[] { date }.Concat(tags).Where(x => !string.IsNullOrEmpty(x))),
                FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF")), TextWrapping = TextWrapping.Wrap,
            });
            row.Children.Add(text);
            // instalada mas não fixada (o launcher quer trocar por outra, ex.: a mais nova que não baixa): dá para ficar nela
            var keep = mine && PinnedTag != v.Tag && v.Tag != latest;
            var btn = new Button
            {
                Content = keep ? T("FICAR NESTA") : mine ? T("INSTALADA") : T("USAR ESTA"), IsEnabled = !mine || keep, Classes = { "ghost" },
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0),
            };
            var tag = v.Tag;
            // só a "Latest" da origem desfixa (volta ao "sempre a mais recente"); qualquer outra fica fixada
            btn.Click += async (_, _) => await ChooseVersionAsync(tag == latest ? null : tag);
            Grid.SetColumn(btn, 1);
            row.Children.Add(btn);
            VersionsList.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse(mine ? "#1A3DDC97" : "#0FFFFFFF")), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8), Child = row,
            });
        }
    }

    /// <summary>Fixa a versão (null = volta para a mais recente) e já instala.</summary>
    private async Task ChooseVersionAsync(string? tag)
    {
        if (UpdateBusy) { WarnWhileBusy(T("Espere terminar o que está rodando para trocar.")); return; }
        if (SaveBackups.GameRunning()) { SetStatus(T("Feche o jogo antes de trocar de versão."), Yellow); return; }
        if (tag is null) _settings.PinnedVersion.Remove(_settings.Gpu);
        else _settings.PinnedVersion[_settings.Gpu] = tag;
        _settings.Save();
        VersionsOverlay.IsVisible = false;
        _victoryNew = null;
        ShowUpdateBanner();
        await CheckAndUpdateAsync(); // pega a fixada (ou a mais nova) e instala se for outra
    }

    private void ShowRelease(ReleaseInfo rel)
    {
        VersionLatest.Text = rel.Tag;
        UpdateVersionRow();
        ChangelogTitle.Text = rel.FromMirror ? F("NOVIDADES  ·  {0}  ·  BACKUP", rel.Tag) : F("NOVIDADES  ·  {0}", rel.Tag);
        ChangelogDate.Text = rel.Published?.ToLocalTime().ToString("d", Tr.Culture) ?? "";
        var notes = CleanMarkdown(rel.Notes);
        ChangelogText.Text = string.IsNullOrWhiteSpace(notes) ? T("Sem notas para esta versão.") : notes;
    }

    private void SetPrimary(string text, string icon, Func<Task>? action, bool enabled = true)
    {
        PrimaryText.Text = text;
        // texto longo ("TENTAR NOVAMENTE", "CONFIRMAR: FECHAR", traduções): letra e espaçamento menores, o botão não estoura
        var longText = text.Length > 12;
        PrimaryText.FontSize = longText ? 17 : 21;
        PrimaryText.LetterSpacing = longText ? 2 : 4;
        PrimaryIcon.Data = Geometry.Parse(icon);
        PrimaryIcon.IsVisible = enabled;
        _primaryAction = action;
        PrimaryBtn.IsEnabled = enabled;
        // JOGAR COM MOD MENU: só quando o botão principal é o JOGAR (em todos os ports)
        var isPlay = action is not null ? action == (Func<Task>)LaunchAsync : PreviewMode && text == T("JOGAR"); // a prévia não tem ação
        _primaryIsPlay = enabled && isPlay;
        UpdateModPlay();
        if (LibraryShown) RefreshContinue(); // o "continuar jogando" espelha este botão
    }

    /// <summary>
    /// MOD MENU com uma versão do port mais estável para o mod menu (pelos dados do servidor) que a instalada: pergunta
    /// antes de abrir. Não pergunta se a pessoa já escolheu ficar com a dela para essa dupla de versões, nem se a
    /// instalada é tão boa quanto (até 1 ponto de diferença na taxa de falha). true = a pergunta está aberta.
    /// </summary>
    private bool ShowModVersionAdvice()
    {
        if (_modVersion is not { } adv || adv.Port != PortKey || Installed?.Tag is not { Length: > 0 } mine || mine == adv.Best) return false;
        if (_settings.AdviceDismissed.Contains($"mod|{adv.Port}|{mine}|{adv.Best}")) return false;
        if (adv.MineSessions >= 30 && adv.MineRate <= adv.BestRate + 0.01) return false;
        string Pct(double r) => (r * 100).ToString(r < 0.1 ? "0.0" : "0", Tr.Culture) + "%";
        ModVersionText.Text = F("Pelos dados de quem joga pelo launcher, o mod menu está mais estável na {0}: o jogo caiu ou não abriu em {1} das partidas ({2} partidas nos últimos 14 dias).",
            adv.Best, Pct(adv.BestRate), adv.BestSessions.ToString("N0", Tr.Culture));
        ModVersionMine.Text = adv.MineSessions >= 10
            ? F("Na sua ({0}): {1} das partidas.", mine, Pct(adv.MineRate))
            : F("A sua ({0}) ainda tem poucas partidas para comparar.", mine);
        ModVersionUseBtn.Content = F("USAR A {0} E JOGAR", adv.Best);
        ModVersionOverlay.IsVisible = true;
        return true;
    }

    private bool _primaryIsPlay;
    /// <summary>O jogo aberto agora foi pelo botão MOD MENU (a partida leva o resumo do menu para o painel).</summary>
    private bool _gameWithMods;
    /// <summary>O mod menu da partida em andamento (o que foi escolhido no JOGAR).</summary>
    private string _gameModEngine = ModMenu.EngineShvi;
    private string ModMenuEngine => _settings.ModMenuEngineChosen ? ModMenu.NormalizeEngine(_settings.ModMenuEngine) : ModMenu.EngineLrafa;
    /// <summary>Já existe uma release do mod menu para baixar (ou ele já está instalado): só então o botão aparece.</summary>
    private bool _modMenuAvailable;

    private void UpdateModPlay() =>
        ModPlayBtn.IsVisible = _primaryIsPlay && ModMenu.Supported(PortKey)
                               && (PreviewMode || _modMenuAvailable || (HasFolder && ModMenu.Installed(PortKey, _settings.GamePath, ModMenuEngine)));

    /// <summary>
    /// Ao abrir: tem mod menu publicado? (o endereço fixo da release "modmenu"; sem ele, a lista de releases). Se já
    /// está instalado e saiu um novo, atualiza sozinho. O clique no MOD MENU também confere de novo antes de abrir.
    /// </summary>
    private async Task CheckModMenuAsync()
    {
        try
        {
            var latest = await ModMenu.LatestAsync(_cfg, _cts.Token);
            _modMenuAvailable = latest is not null;
            UpdateModPlay();
            // já instalado e saiu um pacote novo: atualiza sozinho, em silêncio, para o MOD MENU já abrir com ele (sem
            // esperar o download no clique). Com o jogo aberto não mexe (os arquivos estão em uso): o clique atualiza.
            if (latest is { } l && l.Tag != _settings.ModMenuTag && HasFolder && !SaveBackups.GameRunning() && !_launching)
                await (_modMenuUpdate = UpdateModMenuQuietlyAsync());
        }
        catch { /* sem internet: aparece só se já estiver instalado */ }
    }

    /// <summary>A atualização em segundo plano em andamento (o clique no MOD MENU espera ela, para não baixar duas vezes).</summary>
    private Task _modMenuUpdate = Task.CompletedTask;

    private async Task UpdateModMenuQuietlyAsync()
    {
        var game = _settings.GamePath;
        foreach (var port in ModMenu.Ports.Where(p => ModMenu.Installed(p, game) || ModMenu.Installed(p, game, ModMenu.EngineZrox)
                                                      || ModMenu.Installed(p, game, ModMenu.EngineLrafa)))
        {
            try
            {
                _settings.ModMenuTag = await ModMenu.InstallAsync(_cfg, port, game, null, _cts.Token);
                _settings.Save();
            }
            catch (Exception ex) { Debug.WriteLine($"mod menu: atualização em segundo plano falhou ({port}): {ex.Message}"); }
        }
    }

    /// <summary>
    /// O mod menu no lugar antes de abrir: baixa se falta ou se saiu uma versão nova (sem internet, usa o que tem).
    /// false = não deu (o erro já está na tela).
    /// </summary>
    private async Task<bool> EnsureModMenuAsync()
    {
        if (!HasFolder || !ModMenu.Supported(PortKey)) return true;
        try { await _modMenuUpdate; } catch { /* falhou: confere de novo abaixo */ }
        var game = _settings.GamePath;
        var have = ModMenu.Installed(PortKey, game, ModMenuEngine);
        string? latest = null;
        try
        {
            latest = (await ModMenu.LatestAsync(_cfg, _cts.Token))?.Tag;
        }
        catch { /* sem internet: fica com o instalado */ }
        if (have && (latest is null || latest == _settings.ModMenuTag)) return true;
        if (!have && latest is null)
        {
            SetError(T("O mod menu ainda não está disponível para baixar. Tente de novo mais tarde."), LaunchAsync);
            return false;
        }
        try
        {
            SetBusy(T("Baixando o mod menu..."), false);
            var progress = new Progress<(long done, long total)>(p =>
            {
                if (p.total > 0) { Progress.IsIndeterminate = false; Progress.Value = 100.0 * p.done / p.total; }
            });
            _settings.ModMenuTag = await ModMenu.InstallAsync(_cfg, PortKey, game, progress, _cts.Token, ModMenuEngine);
            _settings.Save();
            return true;
        }
        catch (Exception ex) when (have)
        {
            Debug.WriteLine($"mod menu: atualização falhou, usando o instalado: {ex.Message}");
            return true;
        }
        catch (Exception ex)
        {
            SetError(F("Não foi possível instalar o mod menu: {0}", T(ex.Message)), () => LaunchAsync(withMods: true));
            return false;
        }
    }

    private void SetStatus(string text, IBrush dot)
    {
        StatusText.Text = text;
        StatusDot.Fill = dot;
        StatusActionBtn.IsVisible = false; // o botão de ação é do aviso anterior: quem mostra um novo põe o dele depois
        StatusAction2Btn.IsVisible = false;
        CopyDiagBtn.IsVisible = false;
        ShortReasonBox.IsVisible = false;
    }

    private int _warnSeq;

    /// <summary>
    /// Aviso rápido enquanto algo está rodando (trocar de port no meio de uma atualização): aparece por 3 s e o texto do
    /// andamento volta. Antes o aviso ficava no lugar do andamento para sempre, e ao voltar para o port que estava
    /// atualizando não dava mais para ver o que ele estava fazendo.
    /// </summary>
    private async void WarnWhileBusy(string text)
    {
        var seq = ++_warnSeq;
        var (before, dot) = StatusText.Text == text ? (_warnBefore, _warnDot) : (StatusText.Text, StatusDot.Fill);
        _warnBefore = before; _warnDot = dot;
        StatusText.Text = text;
        StatusDot.Fill = Yellow;
        await Task.Delay(3000);
        if (seq != _warnSeq || StatusText.Text != text) return; // outro texto já entrou (o andamento seguiu): fica ele
        StatusText.Text = before;
        StatusDot.Fill = dot;
    }
    private string? _warnBefore;
    private IBrush? _warnDot;

    private void SetBusy(string text, bool indeterminate)
    {
        SetStatus(text, Pink);
        Progress.IsVisible = true;
        Progress.IsIndeterminate = indeterminate;
        Progress.Value = 0;
        ChangeFolderBtn.IsEnabled = false;
        SetPrimary(T("AGUARDE"), PlayIcon, null, enabled: false);
    }

    private void SetReady(string text, bool warn = false)
    {
        if (!HasGame) { SetNeedGame(); return; }
        if (_gameWatch is not null || SaveBackups.GameRunning()) { SetGameRunning(); return; } // jogo aberto: nada de JOGAR de novo
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        RefreshPath();
        if (GameFolderProblem() is { } problem)
        {
            // dá para abrir assim mesmo (vai que um port novo traga o que falta), mas avisa antes do jogo cair num erro
            SetStatus(problem, Yellow);
            SetPrimary(T("JOGAR MESMO ASSIM"), PlayIcon, LaunchAsync);
            return;
        }
        // foxhound 0.8.3 ou mais nova sem o perfil do título: roda, mas sem 1440p, DLSS, FSR, geração de quadros e com
        // texturas lisas (Discord, 04/12: "antes eu conseguia jogar, mas agora não deixa mais"). A 0.8.2 não precisa dele.
        if (IsFoxhound && Foxhound.NeedsTitleProfile(Installed?.Tag) && !Foxhound.HasTitleProfile(_settings.GamePath))
        {
            SetStatus(T("Esta versão do foxhound precisa do perfil do título (profile.toml e bcpack-tables.bin), que a equipe dele distribui à parte (as versões de antes, que não precisavam, foram apagadas). Sem ele: sem 1440p, DLSS, FSR nem geração de quadros, e texturas lisas. Com o perfil em mãos, use \"Load title profile\" na janela do foxhound; sem ele, outro port roda melhor."), Yellow);
            SetPrimary(T("JOGAR"), PlayIcon, LaunchAsync);
            ShowStatusAction(FixAction.ChangePort, T("TROCAR DE PORT"));
            return;
        }
        SetStatus(text, warn ? Yellow : Green);
        SetPrimary(T("JOGAR"), PlayIcon, LaunchAsync);
    }

    /// <summary>
    /// A pasta do jogo tem o game_scarlett_master.exe mas não o resto do dump: o port abriria e pararia com
    /// "the title's own DLLs are missing". Diz o que fazer; null = a pasta parece completa.
    /// </summary>
    private string? GameFolderProblem()
    {
        if (!HasGame) return null;
        var missing = GameLocator.MissingFiles(_cfg, _settings.GamePath);
        if (missing.Count == 0) return null;
        if (GameLocator.IsPortFolder(_settings.GamePath))
            return T("⚠ Esta é a pasta do RAZDA4A XEN, não a do jogo. Escolha a pasta do seu dump (a de cima, com o game_scarlett_master.exe e as DLLs dele) em ALTERAR, e apague a cópia do game_scarlett_master.exe que está aqui.");
        if (GameLocator.LooksLikeSourceCode(_settings.GamePath))
            return T("⚠ Esta pasta é o código do port baixado do GitHub, não o jogo. Escolha a pasta do seu dump inteiro (a do game_scarlett_master.exe com todos os arquivos dele) em ALTERAR.");
        return F("⚠ A pasta do jogo está incompleta: faltam {0}. Copie o dump inteiro para ela, não só o game_scarlett_master.exe (ou escolha a pasta certa em ALTERAR).",
            string.Join(", ", missing));
    }

    private void SetNeedFolder()
    {
        SetStatus(IsAmd ? T("Selecione a pasta do jogo: o RAZDA4A XEN fica numa pasta dentro dela.")
            : IsSixmoon ? T("Selecione a pasta do jogo: o sixmoon fica numa pasta dentro dela.")
            : IsDonnieAny ? T("Selecione a pasta do jogo: o Donnie fica numa pasta dentro dela.")
            : IsDarner ? T("Selecione a pasta do jogo: o Darner fica numa pasta dentro dela.")
            : IsCoolFox ? T("Selecione a pasta do jogo: o cool_fox fica numa pasta dentro dela.")
            : IsFoxhound ? T("Selecione a pasta do jogo: o foxhound fica numa pasta dentro dela.")
            : IsVamd ? T("Selecione a pasta do jogo: o VIctory AMD fica numa pasta dentro dela.")
            : IsMandy ? T("Selecione a pasta do jogo: o mandy fica numa pasta dentro dela.")
            : IsJaxeNv ? T("Selecione a pasta do jogo: o jaxe NVIDIA fica numa pasta dentro dela.")
            : IsScarlett ? T("Selecione a pasta do jogo: o ScarlettPort fica numa pasta dentro dela.")
            : IsReVictory ? T("Selecione a pasta do jogo: o ReVIctory fica numa pasta dentro dela.")
            : IsOldWolf ? T("Selecione a pasta do jogo: o Old Wolf fica numa pasta dentro dela.")
            : IsBelobug ? T("Selecione a pasta do jogo: o Belobug fica numa pasta dentro dela.")
            : IsLarpAny ? T("Selecione a pasta do jogo: o larp fica numa pasta dentro dela.")
            : IsSandBar ? T("Selecione a pasta do jogo: o SandBar fica numa pasta dentro dela.")
            : IsMiniVi ? T("Selecione a pasta do jogo: o MiniVI fica numa pasta dentro dela.")
            : IsTuring ? T("Selecione a pasta do jogo: o Turing fica numa pasta dentro dela.")
            : IsLeila ? T("Selecione a pasta do jogo: o Leila fica numa pasta dentro dela.")
            : IsWhiplash ? T("Selecione a pasta do jogo: o Whiplash fica numa pasta dentro dela.")
            : IsXmem ? T("Selecione a pasta do jogo (o seu dump). O VIctory xmem fica na pasta do launcher.")
            : T("Selecione a pasta onde o Victory deve ficar para começar."), Yellow);
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        SetPrimary(T("ESCOLHER PASTA"), FolderIcon, PickFolderAsync);
    }

    private static bool IsDownloadFailure(Exception ex) =>
        ex is HttpRequestException
        || ex is IOException io && (io.HResult & 0xFFFF) is not (32 or 33) && ex is not UnauthorizedAccessException;

    /// <summary>O Victory está na pasta, mas falta o jogo (o dump de cada um, que o launcher não fornece).</summary>
    private void SetNeedGame()
    {
        SetStatus(F("{0} pronto. Falta só apontar a pasta com o seu dump do jogo.", EngineName), Yellow);
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        RefreshPath();
        SetPrimary(T("ESCOLHER PASTA"), FolderIcon, PickFolderAsync);
    }

    // ------------------------------------------------------------------ configurações (as do F1)

    /// <summary>As opções do que está escolhido: F1 do Victory (NVIDIA) ou as do launcher do XEN (AMD).</summary>
    private VictoryOption[] CurrentOptions =>
        IsWhiplashV2 ? WhiplashV2.Options(PortKey) : IsAmd ? Xen.Options : IsSixmoon ? SixmoonSettings.Options : IsDonnie ? DonnieSettings.Options : IsDarner ? DarnerSettings.Options : IsCoolFox ? CoolFoxSettings.Options : IsMandy ? Mandy.Options : IsJaxeNv ? JaxeNvidia.Options : IsScarlett ? Scarlett.Options : IsReVictory ? ReVictory.Options : IsOldWolf ? OldWolf.Options : IsBelobug ? Belobug.Options : IsLarpAny ? CurLarp.Options : IsSandBar ? SandBar.Options : IsMiniVi ? MiniVi.Options : IsTuring ? Turing.Options : IsLeila ? Leila.Options : IsWhipNv ? Whiplash.NvidiaOptions : IsWhiplash ? Whiplash.AmdOptions : IsXmem ? Xmem.Options : IsFoxhound ? FoxhoundSettings.Options : IsVamdLike ? VamdSettings.Options : VictorySettings.Options;

    private void BuildSettingsPanel()
    {
        var help = new SolidColorBrush(Color.Parse("#8CFFFFFF"));
        SettingsList.Children.Clear();
        _settingsCombos.Clear();
        _presetButtons.Clear();
        if (BuildRecommendedRow() is { } rec) SettingsList.Children.Add(rec); // o que roda melhor na placa da pessoa (do servidor)
        SettingsList.Children.Add(BuildPresetsRow()); // NVIDIA e AMD, cada um com os seus
        var first = true;
        foreach (var opt in CurrentOptions)
        {
            if (opt.Section is { } section)
            {
                SettingsList.Children.Add(new TextBlock
                {
                    Text = T(section), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2,
                    Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")), Margin = new Thickness(0, first ? 0 : 10, 0, 0)
                });
            }
            first = false;
            var combo = new ComboBox
            {
                ItemsSource = opt.Values.Select(v => T(v.Label)).ToList(),
                Width = 210, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12, Tag = opt
            };
            combo.SelectionChanged += (_, _) => OnSettingChanged(opt.Var);
            _settingsCombos[opt.Var] = combo;

            var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            text.Children.Add(new TextBlock { Text = T(opt.Label), FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White });
            if (opt.Help.Length > 0)
                text.Children.Add(new TextBlock { Text = T(opt.Help), FontSize = 10.5, Foreground = help, TextWrapping = TextWrapping.Wrap });

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Tag = opt };
            row.Children.Add(text);
            Grid.SetColumn(combo, 1);
            row.Children.Add(combo);
            SettingsList.Children.Add(row);
        }
        if (BuildExtraEnvRow() is { } extra) SettingsList.Children.Add(extra); // AVANÇADO: variáveis extras do port
    }

    /// <summary>Preenchendo as listas ao abrir: não conta como mudança.</summary>
    private bool _settingsLoading;
    /// <summary>O que estava valendo ao abrir (ou no último salvamento): só o que muda disso é gravado.</summary>
    private Dictionary<string, string> _settingsShown = new();

    /// <summary>As opções gravadas do port escolhido nas listas do CONFIGURAR (sem contar como mudança).</summary>
    private void LoadSettingsIntoCombos()
    {
        var current = IsFoxhound ? FoxhoundSettings.Current() : IsVamdLike ? VamdSettings.Current(VamdDir)
            : IsAmd ? Xen.Current(_settings) : IsSixmoon ? SixmoonSettings.Current() : IsDonnie ? DonnieSettings.Current() : IsDarner ? DarnerSettings.Current()
            : IsCoolFox ? CoolFoxSettings.Current(_settings)
            : IsMandy ? Mandy.Current(_settings)
            : IsJaxeNv ? JaxeNvidia.Current(_settings)
            : IsScarlett ? Scarlett.Current(_settings)
            : IsReVictory ? ReVictory.Current(_settings)
            : IsOldWolf ? OldWolf.Current(_settings)
            : IsBelobug ? Belobug.Current(_settings)
            : IsLarpAny ? CurLarp.Current(_settings)
            : IsSandBar ? SandBar.Current()
            : IsMiniVi ? MiniVi.Current()
            : IsTuring ? Turing.Current(_settings)
            : IsLeila ? Leila.Current(_settings)
            : IsWhiplashV2 ? WhiplashV2.Current(PortKey, _settings)
            : IsWhipNv ? Whiplash.NvidiaCurrent()
            : IsWhiplash ? Whiplash.AmdCurrent(_settings)
            : IsXmem ? Xmem.Current(_settings)
            : VictorySettings.Current();
        if (IsVictory && _settings.MnkSuspended) current["VICTORY_MNK"] = "1";
        if (IsSixmoon && _settings.SixmoonMnkSuspended) current["SIXMOON_MNK"] = "1";
        if (IsDonnie && _settings.DonnieMnkSuspended) current["DONNIE_MNK"] = "1";
        _settingsLoading = true;
        foreach (var (key, combo) in _settingsCombos)
        {
            var opt = (VictoryOption)combo.Tag!;
            combo.SelectedIndex = Math.Max(0, Array.FindIndex(opt.Values, v => v.Value == current.GetValueOrDefault(key, "")));
        }
        _settingsLoading = false;
        _settingsShown = SelectedSettings();
    }

    /// <summary>
    /// PRESET PARA TODOS OS PORTS: o port escolhido (instalado) que ainda não recebeu o preset padrão recebe agora, uma
    /// vez. Depois a pessoa pode mudar as opções dele à vontade: não volta sozinho.
    /// </summary>
    private void ApplyDefaultPreset()
    {
        if (PreviewMode || _settings.DefaultPreset is < 0 or > 2 || Presets.Length < 3 || Installed is null) return;
        if (_settings.PresetApplied.GetValueOrDefault(PortKey, -1) == _settings.DefaultPreset) return;
        try
        {
            if (_settingsCombos.Count == 0) BuildSettingsPanel();
            LoadSettingsIntoCombos();
            ApplyPreset(Presets[_settings.DefaultPreset].Values);
            _settings.PresetApplied[PortKey] = _settings.DefaultPreset;
            _settings.Save();
        }
        catch { /* arquivo do port sem permissão: fica para a próxima */ }
    }

    private void OpenSettings()
    {
        if (IsVamdLike && !PreviewMode && (!HasGame || Installed is null)) { SetStatus(F("Instale o {0} primeiro (o botão principal).", EngineName), Yellow); return; }
        LoadSettingsIntoCombos();
        SettingsNote.Text = "";
        if (IsCoolFox)
        {
            SettingsNote.Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            SettingsNote.Text = F("Perfil agora: {0}", CoolFox.ScriptFor(CoolFoxProfileNow));
            ToolTip.SetTip(SettingsNote, F("Com a sua placa ({0}), vai usar: {1}", GpuName() is { Length: > 0 } g ? g : "?", CoolFox.ScriptFor(CoolFoxProfileNow)));
        }
        UpdateSettingsVisibility();
        HighlightPreset();
        SettingsOverlay.IsVisible = true;
    }

    private void OnSettingChanged(string var)
    {
        UpdateSettingsVisibility();
        if (_settingsLoading) return;
        if (IsVictory) MatchSeriesS(var);
        SaveSettings();
        HighlightPreset();
    }

    // ------------------------------------------------------------------ presets (NVIDIA)

    private (string Name, string Detail, Dictionary<string, string> Values)[] Presets =>
        IsWhiplashV2 ? [] : IsAmd ? XenPresets : IsSixmoon ? SixmoonPresets : IsDonnie ? DonniePresets : IsDarner ? DarnerPresets : IsMandy ? MandyPresets : IsJaxeNv ? JaxeNvPresets : IsScarlett ? ScarlettPresets : IsReVictory ? ReVictoryPresets : IsOldWolf ? OldWolfPresets : IsBelobug ? BelobugPresets : IsLarpAny ? LarpPresets : IsSandBar ? SandBarPresets : IsMiniVi ? MiniViPresets : IsTuring ? TuringPresets : IsLeila ? LeilaPresets : IsWhipNv ? WhipNvPresets : IsWhiplash ? WhipAmdPresets : IsXmem ? XmemPresets : IsVamdLike ? VamdPresets : IsFoxhound ? FoxhoundPresets
        : IsCoolFox ? [] : VictoryPresets;

    /// <summary>VIctory xmem: o run.sh dele (1440p, ray tracing ligado e Series X são o padrão).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] XmemPresets =
    [
        ("Qualidade", "FSR 4 Qualidade até 4K", new() { ["VICTORY_FSR_4K"] = "quality", ["VICTORY_OUTPUT"] = "", ["VICTORY_BVH_BUILDER"] = "", ["CONSOLE"] = "" }),
        ("Equilíbrio", "o padrão dele · 1440p", new() { ["VICTORY_FSR_4K"] = "", ["VICTORY_OUTPUT"] = "", ["VICTORY_BVH_BUILDER"] = "", ["CONSOLE"] = "" }),
        ("Desempenho", "1080p sem ray tracing", new() { ["VICTORY_FSR_4K"] = "", ["VICTORY_OUTPUT"] = "1920x1080", ["VICTORY_BVH_BUILDER"] = "0", ["CONSOLE"] = "" }),
    ];

    /// <summary>Leila: as predefinições do launcher dele (Média, Series S e DLSS Qualidade são o padrão).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] LeilaPresets =
    [
        ("Qualidade", "Alta · Series X 1440p", new() { ["LEILA_PRESET"] = "high", ["LEILA_CONSOLE"] = "series-x", ["LEILA_RESOLUTION"] = "", ["LEILA_RT"] = "" }),
        ("Equilíbrio", "o padrão dele · Series S", new() { ["LEILA_PRESET"] = "", ["LEILA_CONSOLE"] = "", ["LEILA_RESOLUTION"] = "", ["LEILA_RT"] = "" }),
        ("Desempenho", "Baixa · Series S", new() { ["LEILA_PRESET"] = "low", ["LEILA_CONSOLE"] = "", ["LEILA_RESOLUTION"] = "", ["LEILA_RT"] = "" }),
    ];

    /// <summary>ReVIctory: as escolhas do launcher dele (30 fps e o upscaler do jogo são o padrão).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] ReVictoryPresets =
    [
        ("Qualidade", "FSR 4 Qualidade · 30 FPS", new() { ["REV_FSR"] = "quality", ["REV_FRAMEGEN"] = "", ["REV_SERIES_S"] = "", ["REV_CAP"] = "" }),
        ("Equilíbrio", "o padrão dele · 30 FPS", new() { ["REV_FSR"] = "", ["REV_FRAMEGEN"] = "", ["REV_SERIES_S"] = "", ["REV_CAP"] = "" }),
        ("Desempenho", "FSR 4 Desempenho + geração de quadros", new() { ["REV_FSR"] = "performance", ["REV_FRAMEGEN"] = "1", ["REV_SERIES_S"] = "", ["REV_CAP"] = "" }),
    ];

    /// <summary>Old Wolf: o Quality da janela deles (Balanced, o padrão, e Performance, a janela menor) e o jogo inteiro.</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] OldWolfPresets =
    [
        ("Qualidade", "1920x1080 · sem cortes", new() { ["OW_OUTPUT"] = "1920x1080", ["OW_SUN"] = "", ["OW_CUTS"] = "0" }),
        ("Equilíbrio", "o padrão dele · 1280x720", new() { ["OW_OUTPUT"] = "", ["OW_SUN"] = "", ["OW_CUTS"] = "" }),
        ("Desempenho", "1280x720 · sem sombra do sol", new() { ["OW_OUTPUT"] = "", ["OW_SUN"] = "0", ["OW_CUTS"] = "" }),
    ];

    /// <summary>Belobug: o padrão dele (Series S, patches desligados), o mais rápido que ele mediu e o FSR 4K.</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] BelobugPresets =
    [
        ("Qualidade", "FSR 4K Qualidade · ray tracing", new() { ["BB_CONSOLE"] = "", ["BB_FSR"] = "quality", ["BB_RT"] = "1", ["BB_PORTS"] = "", ["BB_SAFE"] = "" }),
        ("Equilíbrio", "o padrão dele · Series S", new() { ["BB_CONSOLE"] = "", ["BB_FSR"] = "", ["BB_RT"] = "", ["BB_PORTS"] = "", ["BB_SAFE"] = "" }),
        ("Desempenho", "Series S · patches do renderizador", new() { ["BB_CONSOLE"] = "", ["BB_FSR"] = "", ["BB_RT"] = "", ["BB_PORTS"] = "1", ["BB_SAFE"] = "" }),
    ];

    /// <summary>larp: Series X a 60, o automático (pela memória da placa) e Series S a 40 com menos memória para texturas.</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] LarpPresets =
    [
        ("Qualidade", "Series X · 60 fps", new() { ["LP_CONSOLE"] = "x", ["LP_FPS"] = "", ["LP_BUDGET"] = "" }),
        ("Equilíbrio", "automático pela placa · 60 fps", new() { ["LP_CONSOLE"] = "", ["LP_FPS"] = "", ["LP_BUDGET"] = "" }),
        ("Desempenho", "Series S · 40 fps · texturas 2000 MB", new() { ["LP_CONSOLE"] = "s", ["LP_FPS"] = "40", ["LP_BUDGET"] = "2000" }),
    ];

    /// <summary>
    /// MiniVI: como o launcher deles escolhe pela memória da placa (hardware.rs do MiniVI-Launcher): 10 GB ou mais, Series X
    /// 1440p com DLSS Qualidade (o padrão); 8 GB, Series S (o recomendado deles) ou o Series X de 1080p para 1440p. Os
    /// limites de memória das placas de 8 GB o próprio "play" liga, pela placa.
    /// </summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] MiniViPresets =
    [
        ("Qualidade", "placa de 10 GB ou mais: Series X 1440p · DLSS Qualidade", new() { ["VICTORY_MENU_DLSS"] = "", ["VICTORY_MENU_CONSOLE"] = "", ["VICTORY_MENU_RES"] = "", [MiniVi.RtVar] = "" }),
        ("Equilíbrio", "placa de 8 GB: Series X 1080p → 1440p · DLSS Equilibrado", new() { ["VICTORY_MENU_DLSS"] = "balanced", ["VICTORY_MENU_CONSOLE"] = "", ["VICTORY_MENU_RES"] = "1080to1440", [MiniVi.RtVar] = "" }),
        ("Desempenho", "placa de 8 GB: Series S · DLSS Qualidade", new() { ["VICTORY_MENU_DLSS"] = "", ["VICTORY_MENU_CONSOLE"] = "series-s", ["VICTORY_MENU_RES"] = "", [MiniVi.RtVar] = "" }),
    ];

    /// <summary>
    /// Turing: feito para a RTX 2060 de 6 GB, sempre no Series S (o README deles joga com Series S, DLSS Desempenho e 30
    /// FPS). Qualidade é o Series S com o DLSS Qualidade (720p por dentro), Equilíbrio o jeito do autor, Desempenho o
    /// DLSS Ultra desempenho (360p por dentro: na 2060, 77 para 72 ms por quadro, imagem mais mole).
    /// </summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] TuringPresets =
    [
        ("Qualidade", "Series S · DLSS Qualidade", new() { ["VICTORY_MENU_DLSS"] = "", ["VICTORY_MENU_CONSOLE"] = "series-s", [Turing.RtVar] = "", ["VICTORY_MENU_FPS"] = "30" }),
        ("Equilíbrio", "Series S · DLSS Desempenho · 30 FPS (o do autor)", new() { ["VICTORY_MENU_DLSS"] = "performance", ["VICTORY_MENU_CONSOLE"] = "series-s", [Turing.RtVar] = "", ["VICTORY_MENU_FPS"] = "30" }),
        ("Desempenho", "Series S · DLSS Ultra desempenho · 30 FPS", new() { ["VICTORY_MENU_DLSS"] = "ultraperformance", ["VICTORY_MENU_CONSOLE"] = "series-s", [Turing.RtVar] = "", ["VICTORY_MENU_FPS"] = "30" }),
    ];

    /// <summary>SandBar: o padrão dele (Series X 1440p, DLSS Qualidade), o DLAA e o Series S das placas de 8 GB (o LOW do F1 dele).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] SandBarPresets =
    [
        ("Qualidade", "Series X 1440p · DLAA", new() { ["VICTORY_MENU_DLSS"] = "dlaa", ["VICTORY_MENU_CONSOLE"] = "", ["VICTORY_MENU_RES"] = "", ["VICTORY_MENU_RT"] = "" }),
        ("Equilíbrio", "o padrão dele · DLSS Qualidade", new() { ["VICTORY_MENU_DLSS"] = "", ["VICTORY_MENU_CONSOLE"] = "", ["VICTORY_MENU_RES"] = "", ["VICTORY_MENU_RT"] = "" }),
        ("Desempenho", "placa de 8 GB: Series S · DLSS Desempenho", new() { ["VICTORY_MENU_DLSS"] = "performance", ["VICTORY_MENU_CONSOLE"] = "series-s", ["VICTORY_MENU_RES"] = "", ["VICTORY_MENU_RT"] = "" }),
    ];

    /// <summary>Whiplash AMD: os presets do launcher deles (o padrão da equipe é Series X com ray tracing).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] WhipAmdPresets =
    [
        ("Qualidade", "padrão da equipe · ray tracing · 1440p → 4K", new() { ["WA_MODE"] = "", ["WA_RT"] = "", ["WA_CONSOLE"] = "", ["WA_RES"] = "", ["WA_FSR"] = "" }),
        ("Equilíbrio", "sem ray tracing (mais rápido)", new() { ["WA_MODE"] = "", ["WA_RT"] = "0", ["WA_CONSOLE"] = "", ["WA_RES"] = "", ["WA_FSR"] = "" }),
        ("Desempenho", "Series S (pouca memória) · sem ray tracing", new() { ["WA_MODE"] = "", ["WA_RT"] = "0", ["WA_CONSOLE"] = "1", ["WA_RES"] = "", ["WA_FSR"] = "" }),
    ];

    /// <summary>Whiplash NVIDIA: o padrão dele (DLSS Qualidade, sem limite) e o perfil de 8 GB do README dele.</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] WhipNvPresets =
    [
        ("Qualidade", "DLAA · sem limite de FPS", new() { ["VICTORY_MENU_DLSS"] = "dlaa", ["VICTORY_MENU_CONSOLE"] = "", ["VICTORY_MENU_FRAMEGEN"] = "", ["VICTORY_MENU_FPS"] = "" }),
        ("Equilíbrio", "o padrão dele · DLSS Qualidade", new() { ["VICTORY_MENU_DLSS"] = "", ["VICTORY_MENU_CONSOLE"] = "", ["VICTORY_MENU_FRAMEGEN"] = "", ["VICTORY_MENU_FPS"] = "" }),
        ("Desempenho", "placa de 8 GB: Series S · 30 FPS", new() { ["VICTORY_MENU_DLSS"] = "off", ["VICTORY_MENU_CONSOLE"] = "series-s", ["VICTORY_MENU_FRAMEGEN"] = "", ["VICTORY_MENU_FPS"] = "30" }),
    ];

    /// <summary>ScarlettPort: os parâmetros do "play" (Series S é o padrão dele).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] ScarlettPresets =
    [
        ("Qualidade", "Series X · 1440p · DLSS Quality", new() { ["SCARLETT_CONSOLE"] = "X", ["SCARLETT_RES"] = "", ["SCARLETT_DLSS"] = "quality", ["SCARLETT_FRAMEGEN"] = "" }),
        ("Equilíbrio", "Series S · 1440p (o padrão dele)", new() { ["SCARLETT_CONSOLE"] = "", ["SCARLETT_RES"] = "", ["SCARLETT_DLSS"] = "", ["SCARLETT_FRAMEGEN"] = "" }),
        ("Desempenho", "Series S · 1080p a 1440p · DLSS Quality", new() { ["SCARLETT_CONSOLE"] = "", ["SCARLETT_RES"] = "1080to1440", ["SCARLETT_DLSS"] = "quality", ["SCARLETT_FRAMEGEN"] = "" }),
    ];

    /// <summary>mandy: os perfis do script dele (Series X é o padrão, de 1080 a 1440 linhas pelo próprio jogo).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] MandyPresets =
    [
        ("Qualidade", "Series X · 1440p fixo", new() { ["MANDY_PROFILE"] = "", ["MANDY_RESOLUTION"] = "1440", ["MANDY_LOWEST"] = "", ["MANDY_FRAMEGEN"] = "", ["MANDY_RAYTRACING"] = "" }),
        ("Equilíbrio", "Series X · 1080p a 1440p", new() { ["MANDY_PROFILE"] = "", ["MANDY_RESOLUTION"] = "", ["MANDY_LOWEST"] = "", ["MANDY_FRAMEGEN"] = "", ["MANDY_RAYTRACING"] = "" }),
        ("Desempenho", "Series S · 720p", new() { ["MANDY_PROFILE"] = "S", ["MANDY_RESOLUTION"] = "", ["MANDY_LOWEST"] = "", ["MANDY_FRAMEGEN"] = "", ["MANDY_RAYTRACING"] = "" }),
    ];

    /// <summary>jaxe NVIDIA: Desempenho é o padrão do jaxe.ps1 (Series S, 720p → 1080p DLSS, detalhe do mundo 0.5).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] JaxeNvPresets =
    [
        ("Qualidade", "Series S · 1080p DLAA · detalhe alto", new() { ["JNV_CONSOLE"] = "", ["JNV_PICTURE"] = "dlaa", ["JNV_LOD"] = "1.0", ["JNV_RAYTRACING"] = "" }),
        ("Equilíbrio", "Series S · 1080p DLSS 0.7 · detalhe equilibrado", new() { ["JNV_CONSOLE"] = "", ["JNV_PICTURE"] = "0.7", ["JNV_LOD"] = "0.75", ["JNV_RAYTRACING"] = "" }),
        ("Desempenho", "o padrão dele · 720p → 1080p DLSS", new() { ["JNV_CONSOLE"] = "", ["JNV_PICTURE"] = "", ["JNV_LOD"] = "", ["JNV_RAYTRACING"] = "" }),
    ];

    /// <summary>VIctory AMD: os valores do jaxe.ini (victory.ini) dele (os mesmos da janela do jaxe.ps1).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] VamdPresets =
    [
        ("Qualidade", "Series X · FSR 4 Quality · FG", new()
        {
            ["Quality"] = "High", ["Console"] = "Series X (heavier)", ["Upscaler"] = "FSR 4", ["UpscaleQuality"] = "Quality",
            ["FrameGen"] = "Auto (newest for this card)", ["Performance"] = "Off",
        }),
        ("Equilíbrio", "Automático (o padrão dele)", new()
        {
            ["Quality"] = "Auto", ["Console"] = "Auto", ["Upscaler"] = "Auto", ["UpscaleQuality"] = "Performance",
            ["FrameGen"] = "Off", ["Performance"] = "Off",
        }),
        ("Desempenho", "Series S · Baixa · modo desempenho", new()
        {
            ["Quality"] = "Low", ["Console"] = "Series S", ["Upscaler"] = "Auto", ["UpscaleQuality"] = "Performance",
            ["FrameGen"] = "Off", ["Performance"] = "On",
        }),
    ];

    /// <summary>foxhound: os valores do launcher.ini dele (os mesmos da janela do Foxhound.exe).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] FoxhoundPresets =
    [
        ("Qualidade", "1440p · DLSS Quality", new() { ["resolution"] = "1440", ["dlss"] = "quality", ["framegen"] = "0" }),
        ("Equilíbrio", "1440p · DLSS Balanced (o padrão dele)", new() { ["resolution"] = "1440", ["dlss"] = "balanced", ["framegen"] = "0" }),
        ("Desempenho", "Series S · DLSS Performance · 2x", new() { ["resolution"] = "1080", ["dlss"] = "performance", ["framegen"] = "1" }),
    ];

    /// <summary>Os mesmos três do Victory, com as opções do sixmoon (no Series S ele não tem resolução à parte).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] SixmoonPresets =
    [
        ("Qualidade", "Series X 1440p · DLSS Quality", new()
        {
            ["SIXMOON_MENU_CONSOLE"] = "series-x", ["SIXMOON_MENU_RES"] = "1440", ["SIXMOON_MENU_DLSS"] = "quality",
            ["SIXMOON_MENU_FRAMEGEN"] = "0", ["SIXMOON_MENU_FG_TYPE"] = "auto",
        }),
        ("Equilíbrio", "1080p → 1440p · DLSS Balanced · 2x", new()
        {
            ["SIXMOON_MENU_CONSOLE"] = "series-x", ["SIXMOON_MENU_RES"] = "1080to1440", ["SIXMOON_MENU_DLSS"] = "balanced",
            ["SIXMOON_MENU_FRAMEGEN"] = "2", ["SIXMOON_MENU_FG_TYPE"] = "auto",
        }),
        ("Desempenho", "Series S · DLSS Performance · 2x", new()
        {
            ["SIXMOON_MENU_CONSOLE"] = "series-s", ["SIXMOON_MENU_DLSS"] = "performance",
            ["SIXMOON_MENU_FRAMEGEN"] = "2", ["SIXMOON_MENU_FG_TYPE"] = "auto",
        }),
    ];

    /// <summary>Os mesmos três do Victory NVIDIA, com as opções do Darner (DARNER_ no lugar de VICTORY_).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] DarnerPresets =
    [
        ("Qualidade", "Series X 1440p · DLSS Quality", new()
        {
            ["DARNER_MENU_CONSOLE"] = "series-x", ["DARNER_MENU_RES"] = "1440", ["DARNER_MENU_DLSS"] = "quality",
            ["DARNER_MENU_FRAMEGEN"] = "0", ["DARNER_MENU_FG_TYPE"] = "auto",
        }),
        ("Equilíbrio", "1080p → 1440p · DLSS Balanced · 2x", new()
        {
            ["DARNER_MENU_CONSOLE"] = "series-x", ["DARNER_MENU_RES"] = "1080to1440", ["DARNER_MENU_DLSS"] = "balanced",
            ["DARNER_MENU_FRAMEGEN"] = "2", ["DARNER_MENU_FG_TYPE"] = "auto",
        }),
        ("Desempenho", "Series S · DLSS Performance · 2x", new()
        {
            // no Series S a resolução e o modo do DLSS andam juntos (540 = Performance), como no F1
            ["DARNER_MENU_CONSOLE"] = "series-s", ["DARNER_MENU_S_RES"] = "540", ["DARNER_MENU_DLSS"] = "performance",
            ["DARNER_MENU_FRAMEGEN"] = "2", ["DARNER_MENU_FG_TYPE"] = "auto",
        }),
    ];

    /// <summary>Os mesmos três do sixmoon, com as opções do Donnie (DONNIE_ no lugar de SIXMOON_).</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] DonniePresets =
    [
        ("Qualidade", "Series X 1440p · DLSS Quality", new()
        {
            ["DONNIE_MENU_CONSOLE"] = "series-x", ["DONNIE_MENU_RES"] = "1440", ["DONNIE_MENU_DLSS"] = "quality",
            ["DONNIE_MENU_FRAMEGEN"] = "0", ["DONNIE_MENU_FG_TYPE"] = "auto",
        }),
        ("Equilíbrio", "1080p → 1440p · DLSS Balanced · 2x", new()
        {
            ["DONNIE_MENU_CONSOLE"] = "series-x", ["DONNIE_MENU_RES"] = "1080to1440", ["DONNIE_MENU_DLSS"] = "balanced",
            ["DONNIE_MENU_FRAMEGEN"] = "2", ["DONNIE_MENU_FG_TYPE"] = "auto",
        }),
        ("Desempenho", "Series S · DLSS Performance · 2x", new()
        {
            ["DONNIE_MENU_CONSOLE"] = "series-s", ["DONNIE_MENU_DLSS"] = "performance",
            ["DONNIE_MENU_FRAMEGEN"] = "2", ["DONNIE_MENU_FG_TYPE"] = "auto",
        }),
    ];

    /// <summary>
    /// AMD (RAZDA4A XEN): o perfil e a geração de quadros (FSR). O XEN não tem opção de resolução: o perfil
    /// já decide. São os presets do próprio XEN na Wave 14: nativo sem atraso, FSR 2x suave e o modo seguro.
    /// </summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] XenPresets =
    [
        ("Qualidade", "Principal · sem geração de quadros", new() { ["XEN_PROFILE"] = "balanced", ["XEN_FRAMEGEN"] = "0" }),
        ("Equilíbrio", "Principal · FSR 2x", new() { ["XEN_PROFILE"] = "balanced", ["XEN_FRAMEGEN"] = "1" }),
        ("Modo seguro", "Placas de 8 a 12 GB", new() { ["XEN_PROFILE"] = "safe", ["XEN_FRAMEGEN"] = "0" }),
    ];

    /// <summary>Três combinações prontas das opções principais do Victory. As outras opções ficam como estão.</summary>
    private static readonly (string Name, string Detail, Dictionary<string, string> Values)[] VictoryPresets =
    [
        ("Qualidade", "Series X 1440p · DLSS Quality", new()
        {
            ["VICTORY_MENU_CONSOLE"] = "series-x", ["VICTORY_MENU_RES"] = "1440", ["VICTORY_MENU_DLSS"] = "quality",
            ["VICTORY_MENU_FRAMEGEN"] = "0", ["VICTORY_MENU_FG_TYPE"] = "auto",
        }),
        ("Equilíbrio", "1080p → 1440p · DLSS Balanced · 2x", new()
        {
            ["VICTORY_MENU_CONSOLE"] = "series-x", ["VICTORY_MENU_RES"] = "1080to1440", ["VICTORY_MENU_DLSS"] = "balanced",
            ["VICTORY_MENU_FRAMEGEN"] = "2", ["VICTORY_MENU_FG_TYPE"] = "auto",
        }),
        ("Desempenho", "Series S · DLSS Performance · 2x", new()
        {
            // no Series S a resolução e o modo do DLSS andam juntos (540 = Performance), como no F1
            ["VICTORY_MENU_CONSOLE"] = "series-s", ["VICTORY_MENU_S_RES"] = "540", ["VICTORY_MENU_DLSS"] = "performance",
            ["VICTORY_MENU_FRAMEGEN"] = "2", ["VICTORY_MENU_FG_TYPE"] = "auto",
        }),
    ];

    private readonly List<Button> _presetButtons = new();
    private CheckBox? _presetAll;

    /// <summary>O preset padrão de todos os ports (-1 = nenhum). O port escolhido já fica com ele; os outros, ao abrir.</summary>
    private void SetDefaultPreset(int index)
    {
        _settings.DefaultPreset = index;
        _settings.PresetApplied.Clear();
        if (index >= 0) _settings.PresetApplied[PortKey] = index;
        _settings.Save();
        SettingsNote.Foreground = Green;
        SettingsNote.Text = index >= 0 ? F("✓ {0} em todos os ports: cada um recebe quando você abrir ele.", T(Presets[index].Name)) : T("Cada port com as opções dele.");
    }
    private TextBlock? _presetNote;

    private Border BuildPresetsRow()
    {
        if (Presets.Length == 0) return new Border(); // cool_fox: o perfil já é o "preset"
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), Margin = new Thickness(0, 8, 0, 0) };
        for (var i = 0; i < Presets.Length; i++)
        {
            var (name, detail, values) = Presets[i];
            var content = new StackPanel { Spacing = 2 };
            content.Children.Add(new TextBlock { Text = T(name), FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center,
                                                 TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }); // "Производительность" não cabe numa linha
            content.Children.Add(new TextBlock { Text = T(detail), FontSize = 9.5, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")), HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
            var b = new Button { Content = content, Margin = new Thickness(i == 0 ? 0 : 4, 0, i == Presets.Length - 1 ? 0 : 4, 0) };
            b.Classes.Add("preset");
            var index = i;
            b.Click += (_, _) =>
            {
                ApplyPreset(values);
                if (_presetAll?.IsChecked == true) SetDefaultPreset(index); // o padrão de todos acompanha o escolhido
            };
            Grid.SetColumn(b, i);
            grid.Children.Add(b);
            _presetButtons.Add(b);
        }
        _presetNote = new TextBlock { FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#8CFFFFFF")), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        // o mesmo preset em todos os ports: cada port recebe na primeira vez que for aberto (depois pode mudar à vontade)
        _presetAll = new CheckBox
        {
            Content = new TextBlock { Text = T("Usar este preset em todos os ports (cada um recebe quando você abrir ele)"), FontSize = 10.5, TextWrapping = TextWrapping.Wrap },
            IsChecked = _settings.DefaultPreset >= 0, Margin = new Thickness(0, 4, 0, 0), Foreground = new SolidColorBrush(Color.Parse("#B3FFFFFF")),
        };
        _presetAll.IsCheckedChanged += (_, _) =>
        {
            if (_settingsLoading) return;
            var chosen = _presetButtons.FindIndex(b => b.Classes.Contains("chosen"));
            if (_presetAll.IsChecked == true && chosen < 0)
            {
                // nenhum preset aceso: precisa escolher um antes
                _settingsLoading = true; _presetAll.IsChecked = false; _settingsLoading = false;
                SettingsNote.Foreground = Yellow;
                SettingsNote.Text = T("Escolha um preset (Qualidade, Equilíbrio ou Desempenho) e marque de novo.");
                return;
            }
            SetDefaultPreset(_presetAll.IsChecked == true ? chosen : -1);
        };
        var box = new StackPanel();
        box.Children.Add(new TextBlock { Text = T("PRESET RÁPIDO"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2, Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")) });
        box.Children.Add(grid);
        box.Children.Add(_presetNote);
        if (Presets.Length >= 3) box.Children.Add(_presetAll);
        return new Border { Child = box, Margin = new Thickness(0, 0, 0, 6) };
    }

    private void ApplyPreset(Dictionary<string, string> values)
    {
        _settingsLoading = true;
        foreach (var (key, value) in values)
            if (_settingsCombos.TryGetValue(key, out var combo))
                combo.SelectedIndex = Math.Max(0, Array.FindIndex(((VictoryOption)combo.Tag!).Values, v => v.Value == value));
        _settingsLoading = false;
        UpdateSettingsVisibility();
        SaveSettings(); // grava só o que mudou
        if (SettingsNote.Foreground == Green) SettingsNote.Text = T("✓ Preset aplicado, vale no JOGAR");
        HighlightPreset();
    }

    /// <summary>Acende o preset que bate com as opções atuais (no Series S a resolução do X não conta, e vice-versa).</summary>
    private void HighlightPreset()
    {
        if (_presetButtons.Count == 0) return;
        var sel = SelectedSettings();
        var any = false;
        for (var i = 0; i < Presets.Length; i++)
        {
            var match = Presets[i].Values.All(p => sel.GetValueOrDefault(p.Key) == p.Value);
            _presetButtons[i].Classes.Set("chosen", match);
            any |= match;
        }
        if (_presetNote is not null)
            _presetNote.Text = any ? T("Muda várias opções de uma vez. Depois dá para ajustar uma por uma aqui embaixo.")
                                   : T("Personalizado: as opções não batem com nenhum preset.");
    }

    // ------------------------------------------------------------------ aviso da primeira abertura

    private void ShowNotice() => NoticeOverlay.IsVisible = true;

    private void AcceptNotice()
    {
        NoticeOverlay.IsVisible = false;
        _settings.NoticeSeen = true;
        _settings.Save();
        if (!_settings.InstallAsked && Installer.Drives().Count > 0) OpenInstall(firstTime: true);
        else if (!_settings.ShortcutsAsked && Shortcuts.Supported) OpenShortcuts(firstTime: true);
    }

    /// <summary>
    /// No Series S, resolução e modo do DLSS são uma escolha só (como no F1, match_series_s):
    /// mudar um ajusta o outro. Sem isso o Victory troca o DLSS pela resolução salva ao iniciar.
    /// </summary>
    private void MatchSeriesS(string changed)
    {
        const string dlss = "VICTORY_MENU_DLSS", res = "VICTORY_MENU_S_RES";
        var sel = SelectedSettings();
        if (sel.GetValueOrDefault("VICTORY_MENU_CONSOLE") != "series-s") return;
        if (changed == dlss)
            SelectValue(res, VictorySettings.SeriesSSizes.FirstOrDefault(m => m.Dlss == sel[dlss]).Height ?? "720");
        else if (changed == res && !(sel[dlss] == "off" && sel[res] == "720")
                 && VictorySettings.SeriesSSizes.FirstOrDefault(m => m.Height == sel[res]).Dlss is { } mode)
            SelectValue(dlss, mode);
    }

    private void SelectValue(string var, string value)
    {
        var combo = _settingsCombos[var];
        var i = Array.FindIndex(((VictoryOption)combo.Tag!).Values, v => v.Value == value);
        if (i < 0) return;
        _settingsLoading = true;
        combo.SelectedIndex = i;
        _settingsLoading = false;
    }

    /// <summary>Tudo já está salvo a cada mudança: fechar (X, Esc, PRONTO) só esconde a tela.</summary>
    private void CloseSettings()
    {
        SettingsOverlay.IsVisible = false;
        _ = RunPcCheckAsync(); // mudou o Frame Generation, por exemplo: confere de novo
    }

    private Dictionary<string, string> SelectedSettings() =>
        _settingsCombos.ToDictionary(p => p.Key,
            p => ((VictoryOption)p.Value.Tag!).Values[Math.Max(0, p.Value.SelectedIndex)].Value);

    private void UpdateSettingsVisibility()
    {
        if (_settingsCombos.Count < CurrentOptions.Length) return;
        var sel = SelectedSettings();
        foreach (var row in SettingsList.Children.OfType<Grid>())
        {
            if (row.Tag is not VictoryOption opt) continue;
            row.IsVisible = opt.OnlyWhenVar is null || sel.GetValueOrDefault(opt.OnlyWhenVar) == opt.OnlyWhenValue;
        }
    }

    /// <summary>
    /// Grava na hora só as opções que a pessoa mudou (como o F1 faz), para não sobrescrever
    /// o que foi escolhido no F1 com valores que o launcher não mostra.
    /// </summary>
    private void SaveSettings()
    {
        try
        {
            var selected = SelectedSettings();
            var changed = selected.Where(p => _settingsShown.GetValueOrDefault(p.Key) != p.Value)
                                  .ToDictionary(p => p.Key, p => p.Value);
            if (changed.Count == 0) return;
            if (IsAmd)
            {
                Xen.Save(_settings, XenDir, changed);
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsCoolFox)
            {
                _settings.CoolFoxProfile = selected[CoolFoxSettings.ProfileVar];
                foreach (var (k, v) in selected.Where(p => p.Key != CoolFoxSettings.ProfileVar))
                {
                    if (v.Length == 0) _settings.CoolFoxOptions.Remove(k);
                    else _settings.CoolFoxOptions[k] = v;
                }
                _settings.Save();
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = F("✓ Salvo. Vai usar o perfil: {0}", CoolFox.ScriptFor(CoolFoxProfileNow));
                return;
            }
            if (IsFoxhound || IsVamdLike)
            {
                // nos arquivos dos launchers deles (as janelas deles leem o mesmo)
                if (IsFoxhound) FoxhoundSettings.Save(changed); else VamdSettings.Save(VamdDir, changed);
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                // foxhound: a geração de quadros do DLSS marcada com o DLSS desligado não rodava (sem aviso): acerta junto
                if (IsFoxhound && FoxhoundSettings.Fix(selected, changed) is { } fix)
                {
                    FoxhoundSettings.Save(fix.Also);
                    LoadSettingsIntoCombos(); // a tela mostra o que ficou valendo
                    SettingsNote.Foreground = Yellow;
                    SettingsNote.Text = "✓ " + fix.Why;
                }
                return;
            }
            if (IsWhipNv)
            {
                if (IsWhiplashV2)
                {
                    foreach (var (key, value) in changed) WhiplashV2.Saved(PortKey, _settings)[key] = value;
                    _settings.Save();
                }
                else Whiplash.NvidiaSave(changed); // o mesmo arquivo do F1 dele
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsSandBar)
            {
                SandBar.Save(changed); // o mesmo arquivo do F1 dele (sandbar-settings.txt)
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsTuring)
            {
                Turing.Save(changed, _settings); // o mesmo arquivo do F1 dele (victory-settings.txt), mais as duas opções do launcher
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsMiniVi)
            {
                MiniVi.Save(changed); // o mesmo arquivo do F1 dele (victory-settings.txt, na pasta do MiniVI)
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsMandy || IsJaxeNv || IsScarlett || IsReVictory || IsOldWolf || IsBelobug || IsLarpAny || IsLeila || IsXmem || IsWhiplash)
            {
                var store = IsMandy ? _settings.MandyOptions : IsJaxeNv ? _settings.JaxeNvOptions : IsReVictory ? _settings.ReVictoryOptions : IsOldWolf ? _settings.OldWolfOptions : IsBelobug ? _settings.BelobugOptions : IsLarpAny ? CurLarp.Store(_settings) : IsLeila ? _settings.LeilaOptions : IsXmem ? _settings.XmemOptions : IsWhiplashV2 ? WhiplashV2.Saved(PortKey, _settings) : IsWhiplash ? _settings.WhipAmdOptions : _settings.ScarlettOptions;
                foreach (var (k, v) in selected)
                {
                    if (v.Length == 0) store.Remove(k);
                    else store[k] = v;
                }
                _settings.Save();
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsDarner)
            {
                DarnerSettings.Save(changed); // o mesmo arquivo do F1 dele (só escolhas do jogador)
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsDonnie)
            {
                if (changed.ContainsKey("DONNIE_MNK") && _settings.DonnieMnkSuspended)
                {
                    _settings.DonnieMnkSuspended = false; // a pessoa escolheu de novo: vale a escolha dela
                    _settings.Save();
                }
                DonnieSettings.Save(changed);
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (IsSixmoon)
            {
                if (changed.ContainsKey("SIXMOON_MNK") && _settings.SixmoonMnkSuspended)
                {
                    _settings.SixmoonMnkSuspended = false; // a pessoa escolheu de novo: vale a escolha dela
                    _settings.Save();
                }
                SixmoonSettings.Save(changed);
                _settingsShown = selected;
                SettingsNote.Foreground = Green;
                SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
                return;
            }
            if (changed.ContainsKey("VICTORY_MNK") && _settings.MnkSuspended)
            {
                _settings.MnkSuspended = false; // a pessoa escolheu de novo: vale a escolha dela
                _settings.Save();
            }
            VictorySettings.Save(changed);
            _settingsShown = selected;
            SettingsNote.Foreground = Green;
            SettingsNote.Text = T("✓ Salvo, vale no JOGAR");
        }
        catch (Exception ex)
        {
            SettingsNote.Foreground = Red;
            SettingsNote.Text = F("Não deu para salvar: {0}", ex.Message);
        }
    }

    private void ResetSettings()
    {
        try
        {
            if (IsAmd) Xen.Reset(_settings, XenDir);
            else if (IsSixmoon) SixmoonSettings.Reset();
            else if (IsDonnie) DonnieSettings.Reset();
            else if (IsDarner) DarnerSettings.Reset();
            else if (IsCoolFox) { _settings.CoolFoxProfile = "auto"; _settings.CoolFoxOptions.Clear(); _settings.Save(); }
            else if (IsMandy) { _settings.MandyOptions.Clear(); _settings.Save(); }
            else if (IsJaxeNv) { _settings.JaxeNvOptions.Clear(); _settings.Save(); }
            else if (IsScarlett) { _settings.ScarlettOptions.Clear(); _settings.Save(); }
            else if (IsReVictory) { _settings.ReVictoryOptions.Clear(); _settings.Save(); }
            else if (IsOldWolf) { _settings.OldWolfOptions.Clear(); _settings.Save(); }
            else if (IsBelobug) { _settings.BelobugOptions.Clear(); _settings.Save(); }
            else if (IsLarpAny) { CurLarp.Store(_settings).Clear(); _settings.Save(); }
            else if (IsSandBar) SandBar.Reset();
            else if (IsMiniVi) MiniVi.Reset();
            else if (IsTuring) Turing.Reset(_settings);
            else if (IsLeila) { _settings.LeilaOptions.Clear(); _settings.Save(); }
            else if (IsWhiplashV2) { WhiplashV2.Saved(PortKey, _settings).Clear(); _settings.Save(); }
            else if (IsWhipNv) Whiplash.NvidiaReset();
            else if (IsWhiplash) { _settings.WhipAmdOptions.Clear(); _settings.Save(); }
            else if (IsXmem) { _settings.XmemOptions.Clear(); _settings.Save(); }
            else if (IsFoxhound) FoxhoundSettings.Reset();
            else if (IsVamdLike) VamdSettings.Reset(VamdDir);
            else VictorySettings.Reset();
            OpenSettings();
            SettingsNote.Foreground = Green;
            SettingsNote.Text = IsMandy ? T("Tudo de volta ao padrão do mandy.") : IsFoxhound || IsVamdLike || IsJaxeNv || IsScarlett || IsReVictory || IsOldWolf || IsBelobug || IsLarpAny || IsSandBar || IsMiniVi || IsTuring || IsLeila || IsXmem || IsWhiplash ? F("Tudo de volta ao padrão do {0}.", EngineName) : IsAmd ? T("Tudo de volta ao padrão do XEN.") : IsSixmoon ? T("Tudo de volta ao padrão do sixmoon.") : IsDonnie ? T("Tudo de volta ao padrão do Donnie.") : IsDarner ? T("Tudo de volta ao padrão do Darner.") : IsCoolFox ? T("De volta ao perfil automático e às opções do perfil.") : T("Tudo de volta ao padrão do Victory.");
        }
        catch (Exception ex)
        {
            SettingsNote.Foreground = Red;
            SettingsNote.Text = F("Não deu para restaurar: {0}", ex.Message);
        }
    }

    // ------------------------------------------------------------------ aviso de versão nova (launcher aberto)

    private static readonly TimeSpan UpdateEvery = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan UpdateOnFocusAfter = TimeSpan.FromMinutes(5);
    private Avalonia.Threading.DispatcherTimer? _updTimer;
    private DateTime _lastUpdCheck;
    private bool _updChecking;
    private LauncherRelease? _launcherNew;
    private ReleaseInfo? _victoryNew;
    /// <summary>Versão que a pessoa mandou "depois": não avisa de novo dela até aparecer outra.</summary>
    private string? _updDismissed;

    /// <summary>
    /// Com o launcher aberto, confere de novo a cada 15 min e quando a janela volta ao foco (passados 5 min).
    /// Ao abrir ele já atualiza sozinho; aqui só mostra o aviso, e atualiza quando a pessoa clica.
    /// </summary>
    private void StartUpdateWatch()
    {
        _lastUpdCheck = DateTime.Now;
        StartRamGiveBack(); // parado, devolve a RAM que não está usando (MainWindow.Memory.cs)
        if (_updTimer is not null) return;
        _updTimer = new Avalonia.Threading.DispatcherTimer(UpdateEvery, Avalonia.Threading.DispatcherPriority.Background,
            async (_, _) => await CheckUpdatesQuietAsync());
        _updTimer.Start();
        Activated += async (_, _) =>
        {
            if (DateTime.Now - _lastUpdCheck > UpdateOnFocusAfter) await CheckUpdatesQuietAsync();
        };
    }

    /// <summary>Algo rodando (baixando, instalando, pré-compilando): não é hora de conferir nem de trocar.</summary>
    private bool UpdateBusy => Progress.IsVisible || _preloadRunning || ModsRunning;

    private async Task CheckUpdatesQuietAsync()
    {
        if (_updChecking || UpdateBusy) return;
        _updChecking = true;
        _lastUpdCheck = DateTime.Now;
        try
        {
            try { _launcherNew = await _selfUpdater.CheckAsync(_settings.LauncherChannel == "beta", _cts.Token); } catch { /* sem internet: tenta depois */ }
            try
            {
                var latest = await LatestAsync(_cts.Token);
                _victoryNew = HasFolder && Installed?.Tag is { Length: > 0 } tag && tag != latest.Tag ? latest : null;
                if (_victoryNew is not null) { _latest = latest; ShowRelease(latest); }
            }
            catch { /* idem */ }
        }
        finally { _updChecking = false; }
        ShowUpdateBanner();
    }

    private string? BannerKey =>
        _launcherNew is { } l ? "launcher:" + l.Tag
        : _victoryNew is { } v ? $"{_settings.Gpu}:" + v.Tag
        : _versionAdvice is { } va ? $"advice:{PortKey}:{va.Bad}"
        : !_preloadRunning && PreloadStaleReason() is { } why ? $"shaders:{why}:{Installed?.Tag}:{GpuInfo.Current}"
        : null;

    private void ShowUpdateBanner()
    {
        var key = BannerKey;
        if (key is null || key == _updDismissed) { UpdateBanner.IsVisible = false; return; }
        if (_launcherNew is { } l)
        {
            UpdateBannerTitle.Text = F("Launcher do Rafa v{0} disponível", l.Version.ToString(3));
            UpdateBannerText.Text = T("Atualiza e reabre em segundos.");
        }
        else if (_victoryNew is { } v)
        {
            UpdateBannerTitle.Text = F("{0} {1} disponível", EngineName, v.Tag);
            UpdateBannerText.Text = F("Você está na {0}. Veja as novidades ao lado.", Installed?.Tag ?? "—");
        }
        else if (_versionAdvice is { } va)
        {
            UpdateBannerTitle.Text = F("Muita gente está caindo na {0}", va.Bad);
            UpdateBannerText.Text = F("{0}% das partidas nela caíram ou não abriram. A {1} está bem melhor ({2}%).",
                Math.Round(va.BadRate * 100), va.Best, Math.Round(va.BestRate * 100));
        }
        else
        {
            UpdateBannerTitle.Text = T("Vale pré-compilar os shaders de novo");
            UpdateBannerText.Text = PreloadStaleReason() == "gpu"
                ? T("A placa ou o driver de vídeo mudou. Refaz só o que precisa.")
                : F("O {0} foi para a {1}. Refaz só o que mudou.", EngineName, Installed?.Tag ?? "—");
        }
        UpdateBannerBtn.Content = _launcherNew is not null || _victoryNew is not null ? T("ATUALIZAR")
            : _versionAdvice is { } adv ? F("USAR A {0}", adv.Best) : T("PRÉ-COMPILAR");
        UpdateBannerBtn.IsEnabled = true;
        UpdateBanner.IsVisible = true;
    }

    private void DismissBanner()
    {
        if (_launcherNew is null && _victoryNew is null && _versionAdvice is { } va)
        {
            _settings.AdviceDismissed.Add($"{PortKey}|{va.Bad}"); // não pergunta de novo sobre essa versão
            _settings.Save();
            _versionAdvice = null;
        }
        _updDismissed = BannerKey;
        UpdateBanner.IsVisible = false;
    }

    private async Task ApplyBannerUpdateAsync()
    {
        if (UpdateBusy) return;
        UpdateBanner.IsVisible = false;
        if (_launcherNew is not null)
        {
            // o mesmo da abertura: baixa, troca o .exe e reabre
            if (await TrySelfUpdateAsync()) return;
            _launcherNew = null;
            await CheckAndUpdateAsync();
        }
        else if (_victoryNew is { } v)
        {
            _latest = v;
            ShowRelease(v);
            _victoryNew = null;
            await InstallAsync();
        }
        else if (_versionAdvice is { } va)
        {
            _versionAdvice = null;
            await ChooseVersionAsync(va.Best); // fixa a melhor e instala (VERSÕES volta para a mais recente quando quiser)
        }
        else if (PreloadStaleReason() is not null)
        {
            OpenPreload();
            await StartOrStopPreloadAsync();
            return;
        }
        ShowUpdateBanner();
    }

    // ------------------------------------------------------------------ controle

    private ControllerScan? _pads;
    private Avalonia.Threading.DispatcherTimer? _padTimer;
    private bool _padScanning;

    /// <summary>A pessoa quer o mouse e teclado ligado (mesmo que o launcher tenha desligado por causa do controle)?</summary>
    private bool MnkWanted => IsVictory && (_settings.MnkSuspended || VictorySettings.Current().GetValueOrDefault("VICTORY_MNK") == "1");

    /// <summary>Confere os controles agora e a cada 3 s (pluga e despluga com o launcher aberto).</summary>
    private void StartControllerWatch()
    {
        _padTimer = new Avalonia.Threading.DispatcherTimer(TimeSpan.FromSeconds(3), Avalonia.Threading.DispatcherPriority.Background,
            async (_, _) => await ScanControllersAsync());
        _padTimer.Start();
        _ = ScanControllersAsync();
    }

    private async Task ScanControllersAsync()
    {
        if (_padScanning) return;
        _padScanning = true;
        try { _pads = await Task.Run(Controllers.Scan); }
        catch { /* sem detecção: a linha fica como estava */ }
        finally { _padScanning = false; }
        // controle de Xbox conectado: o sixmoon 1.x com o mouse e teclado ligado não deixaria ele jogar, nem aberto pelo
        // sixmoon.exe (o arquivo vale para os dois). Confere ao abrir o launcher e quando um controle é conectado.
        var xbox = _pads?.Xbox ?? 0;
        if (xbox > 0 && _lastXboxPads == 0 && !PreviewMode)
        {
            ApplySixmoonControllerMnk(_pads!, restore: false);
            ApplyDonnieControllerMnk(_pads!, restore: false); // o Donnie é o sixmoon 1.1.7: o mesmo caso, no arquivo dele
        }
        _lastXboxPads = xbox;
        ShowControllers();
    }

    private void ShowControllers()
    {
        if (_pads is not { } p) return;
        var mnk = MnkWanted;
        string text, tip;
        IBrush color;
        if (IsAmd && p.PlayStation.Count > 0 && p.Xbox == 0)
        {
            // o XEN lê controle de Xbox (XInput/GameInput), mas não tem o suporte a PlayStation que o Victory NVIDIA tem
            text = F("{0} · o XEN não lê", string.Join(", ", p.PlayStation.Concat(p.Unsupported)));
            color = Yellow;
            tip = T("O RAZDA4A XEN lê controles de Xbox (XInput). Para os de PlayStation e outros, abra pelo Steam com o Steam Input ligado, ou use o DS4Windows, para o controle aparecer como um de Xbox. No mouse e teclado: F2 ou ~ liga o mouse na câmera.");
        }
        else if (IsAmd && p.Xbox > 0)
        {
            text = p.Xbox == 1 ? T("controle de Xbox ✓") : F("{0} controles de Xbox ✓", p.Xbox);
            color = Green;
            tip = T("O RAZDA4A XEN lê esse controle direto. É só jogar. O mouse e teclado também funcionam: F2 ou ~ liga o mouse na câmera.");
        }
        else if (IsAmd && p.Unsupported.Count > 0)
        {
            text = F("{0} · o XEN não lê", string.Join(", ", p.Unsupported));
            color = Yellow;
            tip = T("O RAZDA4A XEN lê controles de Xbox (XInput). Para os outros, abra pelo Steam com o Steam Input ligado, ou use o DS4Windows ou o x360ce, para o controle aparecer como um de Xbox.");
        }
        else if (IsAmd)
        {
            text = T("Nenhum · joga no mouse e teclado");
            color = new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            tip = T("No jogo, F2 ou ~ liga o mouse na câmera (Esc solta o cursor). Pode conectar um controle de Xbox a qualquer momento.");
        }
        else if (IsCoolFox || IsFoxhound || IsVamdLike || IsMandy || IsJaxeNv || IsScarlett || IsReVictory || IsOldWolf || IsBelobug || IsLarpAny || IsSandBar || IsMiniVi || IsTuring || IsLeila || IsXmem || IsWhiplash)
        {
            var names = new List<string>();
            if (p.Xbox == 1) names.Add(T("controle de Xbox"));
            else if (p.Xbox > 1) names.Add(F("{0} controles de Xbox", p.Xbox));
            // Só alguns destes leem os controles de PlayStation direto (o leitor HID do Victory NVIDIA: cool_fox, Leila,
            // xmem). Nos outros (VIctory AMD, Donnie AMD, jaxe NVIDIA, foxhound, mandy, ReVIctory, ScarlettPort,
            // Whiplash) o DualSense aparecia com ✓ e não funcionava no jogo (report #27, 03/12).
            var readsSony = IsCoolFox || IsLeila || IsXmem || IsMiniVi || IsTuring; // o MiniVI: DualSense e DualShock 4 (README dele); o Turing: o leitor HID do VIctory NVIDIA (gameinput.rs)
            if (readsSony) names.AddRange(p.PlayStation);
            var sonyOff = readsSony ? [] : p.PlayStation;
            text = names.Count > 0 ? F("{0} ✓", string.Join(", ", names))
                : sonyOff.Count > 0 ? F("{0} · este port não lê direto", string.Join(", ", sonyOff))
                : p.Unsupported.Count > 0 ? F("{0} · pode não funcionar", string.Join(", ", p.Unsupported)) : T("Nenhum · joga no mouse e teclado");
            color = names.Count > 0 ? Green : sonyOff.Count > 0 || p.Unsupported.Count > 0 ? Yellow : new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            tip = readsSony
                ? F("O {0} lê controles de Xbox e de PlayStation 4 e 5. Para outros controles, use o Steam Input ou o DS4Windows.", EngineName)
                : F("O {0} lê só controles de Xbox. Para o DualSense e o DualShock, use o DS4Windows ou abra pelo Steam com o Steam Input ligado, para o controle aparecer como um de Xbox. No Donnie (NVIDIA), no Darner, no sixmoon e no Leila o controle de PlayStation funciona direto.", EngineName);
        }
        else if (IsSixmoon && (p.Any || p.Unsupported.Count > 0))
        {
            var names = new List<string>();
            if (p.Xbox == 1) names.Add(T("controle de Xbox"));
            else if (p.Xbox > 1) names.Add(F("{0} controles de Xbox", p.Xbox));
            names.AddRange(p.PlayStation);
            text = names.Count > 0 ? F("{0} ✓", string.Join(", ", names)) : F("{0} · pode não funcionar", string.Join(", ", p.Unsupported));
            color = names.Count > 0 ? Green : Yellow;
            tip = T("O sixmoon lê controles de Xbox e de PlayStation, e o mouse e teclado ao mesmo tempo. Para outros controles, use o Steam Input ou o DS4Windows.");
        }
        else if (IsSixmoon)
        {
            text = T("Nenhum · joga no mouse e teclado");
            color = new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            tip = T("O sixmoon joga no mouse e teclado (as teclas mudam no F1, CONTROLES). Pode conectar um controle a qualquer momento.");
        }
        else if (IsDonnie && (p.Any || p.Unsupported.Count > 0))
        {
            var names = new List<string>();
            if (p.Xbox == 1) names.Add(T("controle de Xbox"));
            else if (p.Xbox > 1) names.Add(F("{0} controles de Xbox", p.Xbox));
            names.AddRange(p.PlayStation);
            text = names.Count > 0 ? F("{0} ✓", string.Join(", ", names)) : F("{0} · pode não funcionar", string.Join(", ", p.Unsupported));
            color = names.Count > 0 ? Green : Yellow;
            tip = T("O Donnie lê controles de Xbox e de PlayStation, e o mouse e teclado ao mesmo tempo. Para outros controles, use o Steam Input ou o DS4Windows.");
        }
        else if (IsDonnie)
        {
            text = T("Nenhum · joga no mouse e teclado");
            color = new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            tip = T("O Donnie joga no mouse e teclado (as teclas mudam no F1, CONTROLES). Pode conectar um controle a qualquer momento.");
        }
        else if (IsDarner && (p.Any || p.Unsupported.Count > 0))
        {
            var names = new List<string>();
            if (p.Xbox == 1) names.Add(T("controle de Xbox"));
            else if (p.Xbox > 1) names.Add(F("{0} controles de Xbox", p.Xbox));
            names.AddRange(p.PlayStation);
            text = names.Count > 0 ? F("{0} ✓", string.Join(", ", names)) : F("{0} · pode não funcionar", string.Join(", ", p.Unsupported));
            color = names.Count > 0 ? Green : Yellow;
            tip = T("O Darner lê controles de Xbox e de PlayStation 4 e 5 (o DualSense também direto, em CONFIGURAR, Controles). Para outros controles, use o Steam Input ou o DS4Windows.");
        }
        else if (IsDarner)
        {
            text = T("Nenhum conectado");
            color = new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            tip = T("Pode conectar um controle de Xbox ou de PlayStation 4/5 a qualquer momento.");
        }
        else if (p.Any)
        {
            var names = new List<string>();
            if (p.Xbox == 1) names.Add(T("controle de Xbox"));
            else if (p.Xbox > 1) names.Add(F("{0} controles de Xbox", p.Xbox));
            names.AddRange(p.PlayStation);
            text = F("{0} ✓", string.Join(", ", names));
            color = Green;
            tip = p.Xbox > 0 && mnk
                ? T("O mouse e teclado está ligado, e com ele o Victory ignora o controle de Xbox. Ao clicar em JOGAR o launcher desliga o mouse e teclado enquanto o controle estiver conectado, e liga de novo quando não estiver.")
                : T("O Victory lê esse controle direto. É só jogar.");
        }
        else if (p.Unsupported.Count > 0)
        {
            text = F("{0} · o Victory não lê", string.Join(", ", p.Unsupported));
            color = Yellow;
            tip = T("O Victory lê controles de Xbox (XInput) e os de PlayStation 4 e 5. Para os outros, abra pelo Steam com o Steam Input ligado, ou use o DS4Windows ou o x360ce, para o controle aparecer como um de Xbox.");
        }
        else
        {
            text = mnk ? T("Nenhum · joga no mouse e teclado") : T("Nenhum conectado");
            color = new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            tip = T("Pode conectar um controle de Xbox ou de PlayStation 4/5 a qualquer momento.");
        }
        ControllerStatus.Text = text;
        ControllerStatus.Foreground = color;
        ToolTip.SetTip(ControllerStatus, tip);
        ToolTip.SetTip(ControllerIcon, tip);
    }

    /// <summary>
    /// Na hora do JOGAR: com o mouse e teclado ligado o Victory ignora controles de Xbox (gameinput.rs, xinput()).
    /// Com um conectado, desliga o mouse e teclado no arquivo e lembra; sem controle, liga de volta.
    /// </summary>
    private void ApplyControllerMnk()
    {
        try
        {
            var pads = Controllers.Scan();
            var inFile = VictorySettings.Current().GetValueOrDefault("VICTORY_MNK");
            if (inFile == "1" && pads.Xbox > 0)
            {
                VictorySettings.Save(new Dictionary<string, string> { ["VICTORY_MNK"] = "" });
                _settings.MnkSuspended = true;
                _settings.Save();
            }
            else if (_settings.MnkSuspended && pads.Xbox == 0)
            {
                VictorySettings.Save(new Dictionary<string, string> { ["VICTORY_MNK"] = "1" });
                _settings.MnkSuspended = false;
                _settings.Save();
            }
        }
        catch { /* não impede de jogar */ }
    }

    private int _lastXboxPads;

    /// <summary>
    /// sixmoon 1.x: com o mouse e teclado ligado (SIXMOON_MNK=1, que a configuração recomendada dele liga), o controle de
    /// Xbox vai só para o F1 e o jogo não recebe nada dele (gameinput.rs: "Mouse and keyboard owns the gameplay slot: no
    /// XInput pad there"). Na tela de início o PLAYER (A) fica sem responder. Com um controle conectado, desliga no
    /// arquivo e lembra; sem controle, no JOGAR, liga de volta (<paramref name="restore"/>).
    /// </summary>
    private void ApplySixmoonControllerMnk(ControllerScan pads, bool restore)
    {
        try
        {
            if (!File.Exists(SixmoonSettings.FilePath)) return; // sixmoon nunca aberto: nada gravado
            if (SixmoonSettings.Mnk() == "1" && pads.Xbox > 0)
            {
                SixmoonSettings.Save(new Dictionary<string, string> { ["SIXMOON_MNK"] = "" });
                _settings.SixmoonMnkSuspended = true;
                _settings.Save();
            }
            else if (restore && _settings.SixmoonMnkSuspended && pads.Xbox == 0)
            {
                SixmoonSettings.Save(new Dictionary<string, string> { ["SIXMOON_MNK"] = "1" });
                _settings.SixmoonMnkSuspended = false;
                _settings.Save();
            }
        }
        catch { /* não impede de jogar */ }
    }

    /// <summary>
    /// O mesmo do sixmoon para o Donnie (o sixmoon 1.1.7 com outro nome): DONNIE_MNK no donnie-settings.txt, com a
    /// marca separada (DonnieMnkSuspended), para um port não religar o mouse e teclado do outro.
    /// </summary>
    private void ApplyDonnieControllerMnk(ControllerScan pads, bool restore)
    {
        try
        {
            if (!File.Exists(DonnieSettings.FilePath)) return; // Donnie nunca aberto: nada gravado
            if (DonnieSettings.Mnk() == "1" && pads.Xbox > 0)
            {
                DonnieSettings.Save(new Dictionary<string, string> { ["DONNIE_MNK"] = "" });
                _settings.DonnieMnkSuspended = true;
                _settings.Save();
            }
            else if (restore && _settings.DonnieMnkSuspended && pads.Xbox == 0)
            {
                DonnieSettings.Save(new Dictionary<string, string> { ["DONNIE_MNK"] = "1" });
                _settings.DonnieMnkSuspended = false;
                _settings.Save();
            }
        }
        catch { /* não impede de jogar */ }
    }

    // ------------------------------------------------------------------ pré-compilar shaders

    private readonly ShaderPreload _preload = new();
    private bool _preloadRunning;
    private DateTime _preloadStarted;
    private Avalonia.Threading.DispatcherTimer? _preloadTimer;
    private PreloadState? _preloadLast;
    private readonly List<(TextBlock Name, TextBlock Info, ProgressBar Bar)> _preloadRows = new();

    private static readonly (PreloadStage Stage, string Name)[] VictorySteps =
    [
        (PreloadStage.Shaders, "1. Traduzir os shaders do jogo"),
        (PreloadStage.Pipelines, "2. Montar os pipelines das partidas anteriores"),
        (PreloadStage.Library, "3. Guardar na biblioteca de pipelines"),
    ];

    /// <summary>O XEN (warm --used) não tem a etapa de traduzir: monta os pipelines e guarda na biblioteca.</summary>
    private static readonly (PreloadStage Stage, string Name)[] XenSteps =
    [
        (PreloadStage.Pipelines, "1. Montar os pipelines das partidas anteriores"),
        (PreloadStage.Library, "2. Guardar na biblioteca de pipelines"),
    ];

    private (PreloadStage Stage, string Name)[] PreloadSteps => IsAmd ? XenSteps : VictorySteps;

    /// <summary>Cada marca tem a sua pré-compilação (pastas e programas diferentes).</summary>
    private string PreloadKey(string path) =>
        System.IO.Path.GetFullPath(path).TrimEnd('\\', '/').ToLowerInvariant() + (IsAmd ? "|amd" : IsSixmoon ? "|sixmoon" : IsDonnie ? "|donnie" : IsDonnieAmd ? "|donnieamd" : IsDarner ? "|darner" : IsCoolFox ? "|coolfox" : IsFoxhound ? "|foxhound" : IsVamd ? "|vamd" : IsMandy ? "|mandy" : IsJaxeNv ? "|" + JaxeNvidia.Key : IsScarlett ? "|scarlett" : IsReVictory ? "|revictory" : IsOldWolf ? "|" + OldWolf.Key : IsBelobug ? "|" + Belobug.Key : IsLarpAny ? "|" + _settings.Gpu : IsSandBar ? "|" + SandBar.Key : IsMiniVi ? "|" + MiniVi.Key : IsTuring ? "|" + Turing.Key : IsLeila ? "|leila" : IsWhiplash ? "|" + PortKey + (IsWhiplashV2 ? "|v2" : "") : IsXmem ? "|xmem" : "");

    /// <summary>NVIDIA e AMD na mesma pasta têm caches diferentes: cada um com o seu registro (o NVIDIA mantém a chave de antes).</summary>
    private string PreloadRecKey => PreloadKey(_settings.GamePath) + (IsAmd ? "|amd" : "");

    private PreloadRecord? PreloadRec => HasFolder ? _settings.Preloads.GetValueOrDefault(PreloadRecKey) : null;

    /// <summary>A linha da tela principal: feito (com esta versão do Victory), por fazer, ou rodando.</summary>
    private void RefreshPreloadStatus()
    {
        if (ShowExternalPrepRow()) return; // a janela do port está preparando agora
        if (IsLarpAny || IsWhipNv && IsWhiplashV2)
        {
            // o larp não tem pré-compilação separada: monta os shaders na primeira partida e guarda no cache
            PreloadStatus.Text = T("Montados ao jogar ✓");
            PreloadStatus.Foreground = Green;
            PreloadOpenBtn.Content = T("COMO FUNCIONA");
            ToolTip.SetTip(PreloadOpenBtn, null);
            return;
        }
        if ((IsMandy || IsJaxeNv && JaxeNvidia.Current(_settings)["JNV_PRECOMPILE"] != "0") && !_preloadRunning)
        {
            // o script do mandy (e o do jaxe NVIDIA) prepara os shaders sozinho antes de cada partida
            PreloadStatus.Text = T("Também no JOGAR ✓");
            PreloadStatus.Foreground = Green;
            PreloadOpenBtn.Content = T("PRÉ-COMPILAR");
            ToolTip.SetTip(PreloadOpenBtn, IsJaxeNv ? T("Prepara os shaders do jaxe NVIDIA agora, sem abrir o jogo (o JOGAR também prepara o que faltar).")
                : T("Prepara os shaders do mandy agora, sem abrir o jogo (o JOGAR também prepara o que faltar)."));
            return;
        }
        var rec = PreloadRec;
        if (_preloadRunning)
        {
            var st = _preloadLast;
            var steps = PreloadSteps;
            var step = st is null ? 1 : Math.Max(1, Array.FindIndex(steps, x => x.Stage == st.Stage) + 1);
            PreloadStatus.Text = st is { Total: > 0 }
                ? F("Pré-compilando · etapa {0} de {1} · {2}%", step, steps.Length, (int)(st.Count * 100 / st.Total))
                : st is { Stage: PreloadStage.Shaders, ShaderPct: { } pct }
                    ? F("Pré-compilando · etapa {0} de {1} · {2}%", step, steps.Length, pct)
                    : F("Pré-compilando · etapa {0} de {1}", step, steps.Length);
            PreloadStatus.Foreground = Pink;
            PreloadOpenBtn.Content = T("VER");
        }
        else if (rec is { PipelinesPending: true } && PreloadStaleReason() is null)
        {
            PreloadStatus.Text = T("Shaders prontos · pipelines depois de jogar");
            PreloadStatus.Foreground = Green;
            PreloadOpenBtn.Content = T("PRÉ-COMPILAR");
        }
        else if (rec is not null && PreloadStaleReason() is null)
        {
            PreloadStatus.Text = T("Pré-compilados ✓");
            PreloadStatus.Foreground = Green;
            PreloadOpenBtn.Content = T("REFAZER");
        }
        else
        {
            PreloadStatus.Text = PreloadStaleReason() switch
            {
                "victory" => F("{0} novo: refazer", IsAmd ? "XEN" : EngineName),
                "gpu" => T("Driver de vídeo novo: refazer"),
                _ => T("Não pré-compilados"),
            };
            PreloadStatus.Foreground = rec is not null ? Yellow : new SolidColorBrush(Color.Parse("#A6FFFFFF"));
            PreloadOpenBtn.Content = T("PRÉ-COMPILAR");
        }
        if (!_preloadRunning) ShowUpdateBanner(); // shaders desatualizados também viram aviso
    }

    /// <summary>
    /// Já foi pré-compilado, mas com outro Victory ("victory") ou outra placa/driver ("gpu"): vale refazer.
    /// O Victory refaz só o que mudou (warm.rs marca o feito por versão, programa e placa). null = em dia ou nunca feito.
    /// </summary>
    private string? PreloadStaleReason()
    {
        var rec = PreloadRec;
        if (rec is null || !HasGame || Installed?.Tag is not { Length: > 0 } tag) return null;
        if (rec.Tag != tag) return "victory";
        if (rec.Gpu.Length > 0 && GpuInfo.Current.Length > 0 && !GpuInfo.SameDrivers(rec.Gpu, GpuInfo.Current)) return "gpu";
        return null;
    }

    private void BuildPreloadSteps()
    {
        _preloadRows.Clear();
        PreloadStepsPanel.Children.Clear();
        foreach (var (_, name) in PreloadSteps)
        {
            var title = new TextBlock { Text = T(name), FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White };
            var info = new TextBlock { FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")), HorizontalAlignment = HorizontalAlignment.Right };
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            head.Children.Add(title);
            Grid.SetColumn(info, 1);
            head.Children.Add(info);
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Margin = new Thickness(0, 5, 0, 0) };
            bar.Classes.Add("neon");
            var box = new StackPanel();
            box.Children.Add(head);
            box.Children.Add(bar);
            PreloadStepsPanel.Children.Add(box);
            _preloadRows.Add((title, info, bar));
        }
    }

    private void OpenPreload()
    {
        if (IsWhipNv && IsWhiplashV2)
        {
            SetStatus(T("O Whiplash NVIDIA v2 monta os shaders ao jogar e guarda no cache. O primeiro carregamento pode demorar."), Green);
            return;
        }
        PreloadBeforePlayCheck.IsChecked = _settings.PreloadBeforePlayOn;
        PreloadBeforePlayCheck.IsVisible = !PortPreparesOnPlay;
        if (ExternalPrepRunning(PortKey)) { SetStatus(F("A janela do {0} ainda está aberta preparando os shaders · {1}. Espere ela terminar.", _prepName, PrepElapsed), Yellow); return; }
        if (IsFoxhound) { OpenFoxhoundWindow("--prepare"); return; } // ele mesmo prepara, na janela dele (o launcher lê o progresso)
        // VIctory AMD, mandy e ScarlettPort: a preparação deles roda aqui dentro, sem janela de terminal
        PreparePreload();
        UpdatePreloadButtons();
        PreloadOverlay.IsVisible = true;
    }

    /// <summary>
    /// O botão PRÉ-COMPILAR da linha SHADERS: começa direto, com as etapas na barra de baixo do JOGAR e o terminal no
    /// banner (VER DETALHES abre a tela com as três barras). Rodando, ele vira VER. Se faltar algo (o port não
    /// instalado), abre a tela com o aviso.
    /// </summary>
    private async Task PreloadButtonAsync()
    {
        if (IsWhipNv && IsWhiplashV2)
        {
            SetStatus(T("O Whiplash NVIDIA v2 monta os shaders ao jogar e guarda no cache. O primeiro carregamento pode demorar."), Green);
            return;
        }
        if (IsLarpAny)
        {
            SetStatus(T("O larp não tem pré-compilação separada: ele monta os shaders na primeira partida (o primeiro carregamento demora) e guarda no cache para as próximas."), Green);
            return;
        }
        if (_preloadRunning || IsFoxhound || ExternalPrepRunning(PortKey)) { OpenPreload(); return; }
        if (!PreparePreload()) { UpdatePreloadButtons(); PreloadOverlay.IsVisible = true; return; }
        await StartOrStopPreloadAsync();
        if (PreloadErrorBox.IsVisible && !_preloadRunning) { UpdatePreloadButtons(); PreloadOverlay.IsVisible = true; } // não começou: mostra por quê
    }

    /// <summary>Zera a tela de PRÉ-COMPILAR para uma rodada nova. false = falta o port instalado (o aviso fica na tela).</summary>
    private bool PreparePreload()
    {
        if (_preloadRows.Count == 0) BuildPreloadSteps();
        if (!_preloadRunning)
        {
            _preloadLast = null;
            PreloadErrorBox.IsVisible = false;
            PreloadElapsed.Text = "";
            var rec = PreloadRec;
            PreloadNote.Foreground = Green;
            PreloadNote.Text = rec is not null
                ? F("Última vez: {0} ({1}).", rec.When.ToLocalTime().ToString("g", Tr.Culture), rec.Tag)
                : "";
            ShowPreloadState(null);
            if (!HasGame || ResolveLaunchExe() is null)
            {
                PreloadErrorBox.IsVisible = true;
                PreloadErrorText.Text = F("Primeiro o {0} precisa estar instalado na pasta do jogo (a com o game_scarlett_master.exe).", EngineName);
                ShowPreloadFix(null);
                return false;
            }
        }
        return true;
    }

    private void UpdatePreloadButtons()
    {
        PreloadStartBtn.Content = _preloadRunning ? T("PARAR") : T("COMEÇAR");
        PreloadStartBtn.IsEnabled = _preloadRunning || (HasGame && ResolveLaunchExe() is not null);
        PreloadCloseBtn.Content = _preloadRunning ? T("ESCONDER") : T("FECHAR");
        ToolTip.SetTip(PreloadCloseBtn, _preloadRunning ? T("Esconde esta janela; a pré-compilação continua") : null);
    }

    private async Task StartOrStopPreloadAsync()
    {
        if (_preloadRunning) { _preload.Stop(); PreloadNote.Text = T("Parando..."); return; }
        if (IsLarpAny || IsWhipNv && IsWhiplashV2) return; // montagem ao jogar, sem comando separado
        var exe = ResolveLaunchExe();
        if (exe is null || !HasGame) return;
        System.Diagnostics.ProcessStartInfo psi;
        System.Diagnostics.ProcessStartInfo[]? steps = null; // ports que preparam em programas (vale o código de saída)
        try
        {
            if (IsVamdLike || IsMandy || IsJaxeNv || IsScarlett || IsReVictory || IsOldWolf || IsBelobug || IsLarpAny || IsSandBar || IsMiniVi || IsTuring || IsLeila || IsXmem || IsWhiplash || IsDarner)
            {
                if (SaveBackups.GameRunning()) throw new InvalidOperationException(T("Feche o jogo antes: a pré-compilação não roda junto com ele."));
                if (IsDarner)
                {
                    var dexe = DarnerExe ?? throw new InvalidOperationException(F("Instale o {0} primeiro (o botão principal).", EngineName));
                    steps = Darner.PreloadSteps(dexe, _settings.GamePath);
                }
                else if (IsVamdLike)
                {
                    var dir = VamdDir;
                    if (!File.Exists(VictoryAmd.ScriptPath(dir)))
                        throw new InvalidOperationException(F("Não achei o {0} do {1}. Clique em tentar de novo para baixar outra vez.", System.IO.Path.GetFileName(VictoryAmd.ScriptPath(dir)), EngineName));
                    VictoryAmd.SetGameDir(dir, _settings.GamePath);
                    steps = [VictoryAmd.WarmEmbedded(dir)];
                }
                else if (IsMandy)
                {
                    var dir = MandyDir;
                    if (!File.Exists(System.IO.Path.Combine(dir, Mandy.Script)))
                        throw new InvalidOperationException(T("Não achei o script do mandy. Clique em tentar de novo para baixar outra vez."));
                    steps = [Mandy.StartInfo(dir, _settings.GamePath, Mandy.Current(_settings), prepareOnly: true)];
                }
                else if (IsJaxeNv)
                {
                    var dir = JaxeNvDir;
                    if (!File.Exists(System.IO.Path.Combine(dir, JaxeNvidia.Script)))
                        throw new InvalidOperationException(T("Não achei o script do jaxe NVIDIA. Clique em tentar de novo para baixar outra vez."));
                    await EnsureJaxeNvFilesAsync(forPlay: false); // Windows 10: sem o Direct3D 12 novo o script para antes de preparar
                    steps = [JaxeNvidia.StartInfo(dir, _settings.GamePath, JaxeNvidia.Current(_settings), GpuName(), prepareOnly: true,
                        extra: ParseExtraEnv(JaxeNvidia.Key, ExtraEnvText(JaxeNvidia.Key)).Ok)];
                }
                else if (IsXmem)
                {
                    if (!Xmem.Built) throw new InvalidOperationException(T("O VIctory xmem ainda não foi preparado. Clique em tentar de novo para rodar o setup.sh."));
                    steps = Xmem.PreloadSteps(_settings.GamePath, Xmem.Current(_settings));
                }
                else if (IsWhiplash)
                {
                    var wexe = WhiplashExe ?? throw new InvalidOperationException(F("Instale o {0} primeiro (o botão principal).", EngineName));
                    steps = Whiplash.PreloadSteps(PortKey, wexe, _settings.GamePath, _settings);
                }
                else if (IsLeila)
                {
                    var lexe = LeilaExe ?? throw new InvalidOperationException(T("Instale o Leila primeiro (o botão principal)."));
                    steps = Leila.PreloadSteps(lexe, _settings.GamePath, Leila.Current(_settings));
                }
                else if (IsReVictory)
                {
                    var rexe = ReVictoryExe ?? throw new InvalidOperationException(T("Instale o ReVIctory primeiro (o botão principal)."));
                    steps = ReVictory.PreloadSteps(rexe, _settings.GamePath, ReVictory.Current(_settings));
                }
                else if (IsOldWolf)
                {
                    var wexe = OldWolfExe ?? throw new InvalidOperationException(T("Instale o Old Wolf primeiro (o botão principal)."));
                    steps = OldWolf.PreloadSteps(wexe, _settings.GamePath, OldWolf.Current(_settings));
                }
                else if (IsBelobug)
                {
                    var bexe = BelobugExe ?? throw new InvalidOperationException(T("Instale o Belobug primeiro (o botão principal)."));
                    steps = Belobug.PreloadSteps(bexe, _settings.GamePath, Belobug.Current(_settings));
                }
                else if (IsSandBar)
                {
                    var sbexe = SandBarExe ?? throw new InvalidOperationException(T("Instale o SandBar primeiro (o botão principal)."));
                    steps = SandBar.PreloadSteps(sbexe, _settings.GamePath);
                }
                else if (IsMiniVi)
                {
                    var mvexe = MiniViExe ?? throw new InvalidOperationException(T("Instale o MiniVI primeiro (o botão principal)."));
                    steps = MiniVi.PreloadSteps(mvexe, _settings.GamePath);
                }
                else if (IsTuring)
                {
                    var tuexe = TuringExe ?? throw new InvalidOperationException(T("Instale o Turing primeiro (o botão principal)."));
                    steps = Turing.PreloadSteps(tuexe, _settings.GamePath);
                }
                else
                {
                    var sexe = ScarlettExe ?? throw new InvalidOperationException(T("Instale o ScarlettPort primeiro (o botão principal)."));
                    steps = Scarlett.PreloadSteps(sexe, _settings.GamePath, Installed?.Tag);
                }
                psi = steps[0];
            }
            else if (IsAmd)
            {
                // o warm_shaders.bat do XEN lê a pasta do jogo do config.bat; e não roda junto com o jogo
                if (Xen.RuntimeRunning()) throw new InvalidOperationException(T("Feche o jogo antes: a pré-compilação não roda junto com ele."));
                var dir = XenDir!;
                var game = Xen.GameExe(_cfg, _settings.GamePath) ?? throw new InvalidOperationException(T("Não achei o executável do jogo nesta pasta."));
                Xen.WriteConfig(dir, _settings.GamePath, game);
                psi = Xen.WarmStartInfo(dir);
                PortEnv.Clean(psi, "amd"); // nada do Victory NVIDIA nem do sixmoon
            }
            else if (IsCoolFox)
            {
                // com as mesmas opções do perfil da partida (algumas fazem parte da chave do cache de shaders)
                if (SaveBackups.GameRunning()) throw new InvalidOperationException(T("Feche o jogo antes: a pré-compilação não roda junto com ele."));
                var dir = System.IO.Path.Combine(_settings.GamePath, CoolFox.Folder);
                psi = CoolFox.PreloadStartInfo(dir, exe, _settings.GamePath, CoolFox.ScriptIn(dir, CoolFoxProfileNow), CoolFoxSettings.Current(_settings));
            }
            else if (IsSixmoon)
            {
                if (SaveBackups.GameRunning()) throw new InvalidOperationException(T("Feche o jogo antes: a pré-compilação não roda junto com ele."));
                var game = _cfg.GameExeNames.Select(n => System.IO.Path.Combine(_settings.GamePath, n)).FirstOrDefault(File.Exists)
                           ?? throw new InvalidOperationException(T("Não achei o executável do jogo nesta pasta."));
                psi = ShaderPreload.SixmoonStartInfo(exe, game);
            }
            else if (IsDonnie)
            {
                if (SaveBackups.GameRunning()) throw new InvalidOperationException(T("Feche o jogo antes: a pré-compilação não roda junto com ele."));
                var game = _cfg.GameExeNames.Select(n => System.IO.Path.Combine(_settings.GamePath, n)).FirstOrDefault(File.Exists)
                           ?? throw new InvalidOperationException(T("Não achei o executável do jogo nesta pasta."));
                psi = ShaderPreload.DonnieStartInfo(exe, game);
            }
            else psi = ShaderPreload.VictoryStartInfo(exe);
        }
        catch (Exception ex)
        {
            PreloadErrorBox.IsVisible = true;
            PreloadErrorText.Text = ex.Message;
            ShowPreloadFix(ex.Message);
            return;
        }

        // as variáveis extras do port (AVANÇADO) também na pré-compilação: algumas mudam a tradução dos shaders
        foreach (var p in steps ?? [psi]) ApplyExtraEnv(p, PortKey);
        var preloadLog = PreloadLogFile(PortKey);
        StartConsole(PortKey, T("PRÉ-COMPILAR"), [preloadLog]);
        _preloadRunning = true;
        _preloadStarted = DateTime.Now;
        _preloadLast = null;
        PreloadErrorBox.IsVisible = false;
        PreloadNote.Foreground = Yellow;
        PreloadNote.Text = T("Pode demorar. Dá para esconder esta janela; só não dá para jogar até terminar.");
        _preloadTimer ??= new Avalonia.Threading.DispatcherTimer(TimeSpan.FromSeconds(1), Avalonia.Threading.DispatcherPriority.Normal, (_, _) => TickPreload());
        _preloadTimer.Start();
        UpdatePreloadButtons();
        ShowPreloadState(new PreloadState());
        RefreshPreloadStatus();

        PreloadState st;
        try
        {
            void OnState(PreloadState s) => Avalonia.Threading.Dispatcher.UIThread.Post(() => ShowPreloadState(s));
            st = steps is not null
                ? await _preload.RunStepsAsync(steps, OnState, preloadLog)
                : await _preload.RunAsync(psi, OnState, preloadLog);
        }
        catch (Exception ex)
        {
            st = new PreloadState { Error = ex.Message };
        }
        _preloadRunning = false;
        StopConsoleSoon(PortKey);
        AfterLongTask();
        _preloadTimer.Stop();
        TickPreload();
        ShowPreloadState(st);
        if (_playAfterPreload is { } mods)
        {
            _playAfterPreload = null;
            if (st.Finished || st.NothingYet)
            {
                // pronto (ou nada para montar ainda): fecha a tela e abre o jogo
                PreloadOverlay.IsVisible = false;
                _preloadDoneForPlay = true;
                Avalonia.Threading.Dispatcher.UIThread.Post(async () => await LaunchAsync(mods));
            }
        }

        if (st.NothingYet && st.Error is null && !st.Stopped)
        {
            // os shaders ficaram prontos, só não tinha pipelines para montar ainda: guarda (pendente), para o "preparar
            // antes de jogar" não pedir de novo a cada JOGAR até a pessoa conseguir jogar
            _settings.Preloads[PreloadRecKey] = new PreloadRecord
            {
                Tag = Installed?.Tag ?? "", When = DateTimeOffset.Now, Shaders = st.ShadersTotal > 0 ? st.ShadersTotal : PreloadRec?.Shaders ?? 0,
                Gpu = GpuInfo.Current, PipelinesPending = true,
            };
            _settings.Save();
        }
        if (st.Finished && !st.NothingYet) // sem nada montado não conta como feito
        {
            _settings.Preloads[PreloadRecKey] = new PreloadRecord
            {
                Tag = Installed?.Tag ?? "", When = DateTimeOffset.Now, Shaders = st.ShadersTotal > 0 ? st.ShadersTotal : PreloadRec?.Shaders ?? 0,
                Gpu = GpuInfo.Current,
            };
            _settings.Save();
            PreloadNote.Foreground = Green;
            PreloadNote.Text = IsAmd && st.Done.GetValueOrDefault(PreloadStage.Pipelines) == "0"
                ? T("✓ Nada novo para montar. Jogue um pouco (o jogo aprende quais são), feche e pré-compile de novo.")
                : F("✓ Pronto em {0} min. Agora é só jogar.", (st.Minutes ?? (DateTime.Now - _preloadStarted).TotalMinutes).ToString("0.0", Tr.Culture));
        }
        else if (st.NothingYet && st.ShadersTotal > 0)
        {
            // a 1ª etapa (traduzir os shaders do jogo) foi feita; a 2ª (montar os pipelines) só tem o que montar depois
            // de uma partida, que anota quais o jogo usa. Não é erro: é o caminho normal numa versão nova.
            PreloadNote.Foreground = Green;
            PreloadNote.Text = F("✓ {0} shaders prontos. Os pipelines vêm depois da primeira partida: o {1} anota o que o jogo usa, e o próximo PRÉ-COMPILAR monta. Pode jogar.",
                st.ShadersTotal.ToString("N0", Tr.Culture), EngineName);
        }
        else if (st.NothingYet)
        {
            PreloadNote.Foreground = Yellow;
            PreloadNote.Text = F("Ainda não tem o que pré-compilar: jogue um pouco pelo launcher (o {0} anota os shaders que o jogo usa), feche o jogo e pré-compile.", EngineName);
        }
        else if (st.Stopped)
        {
            PreloadNote.Foreground = Yellow;
            PreloadNote.Text = T("Parado. O que já foi feito fica guardado: da próxima vez continua dali.");
        }
        else
        {
            PreloadNote.Text = "";
            PreloadErrorBox.IsVisible = true;
            PreloadErrorText.Text = F("O {0} parou com este aviso:", EngineName) + "\n" + st.Error;
            ShowPreloadFix(PreloadErrorText.Text);
        }
        UpdatePreloadButtons();
        RefreshPreloadStatus();
        ShowPreloadResultInMain(st);
    }

    /// <summary>O fim do PRÉ-COMPILAR na barra de baixo do JOGAR: o resultado no status (o erro com VER DETALHES).</summary>
    private void ShowPreloadResultInMain(PreloadState st)
    {
        if (_preloadBarShown) { Progress.IsVisible = false; _preloadBarShown = false; }
        if (_launching || _gameWatch is not null || Progress.IsVisible) return; // o JOGAR que esperava já seguiu: ele manda no status
        if (st.Finished && !st.NothingYet || st.NothingYet && st.ShadersTotal > 0) SetStatus(PreloadNote.Text ?? "", Green);
        else if (st.NothingYet || st.Stopped) SetStatus(PreloadNote.Text ?? "", Yellow);
        else
        {
            SetStatus(F("O PRÉ-COMPILAR parou: {0}", st.Error ?? "?"), Red);
            ShowStatusAction(FixAction.ShowPreload, T("VER DETALHES"));
        }
    }

    /// <summary>A barra de baixo do JOGAR está mostrando o PRÉ-COMPILAR (para sumir no fim).</summary>
    private bool _preloadBarShown;

    /// <summary>
    /// As etapas na barra de baixo do JOGAR, uma por uma: "Pré-compilando · etapa 2 de 3: montar os pipelines · 40%".
    /// VER DETALHES abre a tela com as três barras.
    /// </summary>
    private void ShowPreloadInMain(PreloadState st)
    {
        if (_launching || _gameWatch is not null) return;
        var steps = PreloadSteps;
        var i = Math.Max(0, Array.FindIndex(steps, x => x.Stage == st.Stage));
        var name = System.Text.RegularExpressions.Regex.Replace(T(steps[i].Name), @"^\d+\.\s*", "");
        var known = PreloadRec?.Shaders ?? 0;
        double? pct = st.Stage == PreloadStage.Shaders && st.ShaderPct is { } sp ? sp
            : st.Total > 0 ? st.Count * 100.0 / st.Total
            : st.Stage == PreloadStage.Shaders && known > 0 ? Math.Min(99, st.Count * 100.0 / known) : null;
        var text = F("Pré-compilando · etapa {0} de {1}: {2}", i + 1, steps.Length, name) + (pct is { } p ? $" · {p:0}%" : "");
        if (!_preloadBarShown)
        {
            SetStatus(text, Pink);
            ShowStatusAction(FixAction.ShowPreload, T("VER DETALHES"));
            _preloadBarShown = true;
        }
        else StatusText.Text = text;
        Progress.IsVisible = true;
        Progress.IsIndeterminate = pct is null;
        if (pct is { } v) Progress.Value = v;
    }

    private void TickPreload()
    {
        UpdateTrayText();
        var t = DateTime.Now - _preloadStarted;
        PreloadElapsed.Text = _preloadStarted == default ? "" : Duration(t);
        if (_preloadRunning) RefreshPreloadStatus();
    }

    /// <summary>As três etapas: feita, rodando (com contagem e barra) ou aguardando.</summary>
    private void ShowPreloadState(PreloadState? st)
    {
        if (_preloadRows.Count == 0) BuildPreloadSteps();
        if (st is not null && _preloadRunning) ShowPreloadInMain(st);
        if (st is not null) _preloadLast = st;
        var known = PreloadRec?.Shaders ?? 0; // total da última vez: dá para estimar a etapa 1
        for (var i = 0; i < PreloadSteps.Length; i++)
        {
            var (stage, _) = PreloadSteps[i];
            var (_, info, bar) = _preloadRows[i];
            if (st is null)
            {
                bar.IsIndeterminate = false; bar.Value = 0; info.Text = "";
            }
            else if (st.NothingYet && !st.Finished && !_preloadRunning && !st.Done.ContainsKey(stage))
            {
                // o port não tinha nada anotado: esta etapa fica para depois da primeira partida (a dos shaders, se
                // feita, aparece como feita abaixo)
                bar.IsIndeterminate = false; bar.Value = 0;
                info.Text = st.ShadersTotal > 0 ? T("depois da 1ª partida") : T("nada anotado ainda");
                info.Foreground = st.ShadersTotal > 0 ? new SolidColorBrush(Color.Parse("#99FFFFFF")) : Yellow;
            }
            else if (st.Done.TryGetValue(stage, out var summary))
            {
                bar.IsIndeterminate = false; bar.Value = 100;
                info.Text = stage == PreloadStage.Shaders && summary.Length > 0 ? F("✓ {0} shaders", summary) : T("✓ feito");
                info.Foreground = Green;
            }
            else if (st.Stage == stage && _preloadRunning)
            {
                info.Foreground = Brushes.White;
                if (stage == PreloadStage.Shaders && st.ShaderPct is { } pct)
                {
                    // ScarlettPort: a porcentagem de verdade (pelos bytes dos arquivos de shaders já lidos)
                    bar.IsIndeterminate = false; bar.Value = pct;
                    info.Text = F("{0} shaders · {1}%", st.Count.ToString("N0", Tr.Culture), pct);
                }
                else if (st.Total > 0)
                {
                    bar.IsIndeterminate = false; bar.Value = st.Count * 100.0 / st.Total;
                    info.Text = F("{0} de {1}", st.Count.ToString("N0", Tr.Culture), st.Total.ToString("N0", Tr.Culture));
                }
                else if (stage == PreloadStage.Shaders && known > 0)
                {
                    bar.IsIndeterminate = false; bar.Value = Math.Min(99, st.Count * 100.0 / known);
                    info.Text = F("{0} shaders (uns {1} no total)", st.Count.ToString("N0", Tr.Culture), known.ToString("N0", Tr.Culture));
                }
                else
                {
                    bar.IsIndeterminate = true;
                    // o cool_fox lê a pasta do jogo inteira antes do primeiro número (só avisa a cada 1000 shaders)
                    info.Text = st.Count > 0 ? F("{0} shaders", st.Count.ToString("N0", Tr.Culture))
                        : IsCoolFox && stage == PreloadStage.Shaders ? T("lendo os arquivos do jogo (pode levar uns minutos)...") : T("começando...");
                }
            }
            else
            {
                bar.IsIndeterminate = false; bar.Value = 0;
                info.Text = _preloadRunning ? T("aguardando") : "";
                info.Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF"));
            }
        }
    }

    // ------------------------------------------------------------------ backup dos saves

    private string? _restoreArmed;
    private bool _savesBusy;

    /// <summary>A pasta do save: a que a pessoa escolheu ou a que o launcher acha (NVIDIA: pasta do Victory\data; AMD: XEN\data).</summary>
    private string? SaveSource =>
        _settings.CustomSaveDir(SavePortKey) is { Length: > 0 } custom // cada port com a sua (a do Victory não vale para o sixmoon)
            ? custom
            : GameSaveFolder is { } g && Directory.Exists(System.IO.Path.Combine(g, "saves")) ? g
            : SaveBackups.FindIn(PortDataRoot);

    /// <summary>A pasta "data" do port escolhido (Victory/sixmoon: na pasta deles; XEN: dentro da pasta dele).</summary>
    private string? PortDataRoot => DataRootFor(PortKey);

    /// <summary>A pasta "data" de um port qualquer (para achar o save dele mesmo com outro port escolhido).</summary>
    private string? DataRootFor(string port) => port switch
    {
        "amd" => HasFolder ? System.IO.Path.Combine(Xen.Dir(_settings.GamePath), "data") : null,
        "sixmoon" => Sixmoon.DataDir,
        Donnie.Key => Donnie.DataDir,
        Darner.Key => Darner.DataDir,
        "coolfox" => CoolFox.DataDir,
        "foxhound" => Foxhound.DataDir,
        "vamd" => HasFolder ? VictoryAmd.DataDir(VictoryAmd.Dir(_settings.GamePath, _settings.InstalledFor(_settings.GamePath, "vamd")?.Exe)) : null,
        Donnie.AmdKey => HasFolder ? VictoryAmd.DataDir(VamdDirFor(Donnie.AmdKey)) : null,
        "mandy" => Mandy.DataDir,
        JaxeNvidia.Key => HasFolder ? JaxeNvidia.DataDir(JaxeNvidia.Dir(_settings.GamePath)) : null,
        "scarlett" => Scarlett.DataDir,
        "revictory" => ReVictory.DataDir,
        OldWolf.Key => OldWolf.DataDir,
        Belobug.Key => Belobug.DataDir,
        Larp.Key or Larp.AmdKey => Larp.Of(port).DataDir,
        SandBar.Key => SandBar.DataDir,
        MiniVi.Key => MiniVi.DataDir,
        Turing.Key => Turing.DataDir,
        Leila.Key => Leila.DataDir,
        Whiplash.AmdKey or Whiplash.NvidiaKey => System.IO.Path.Combine(WhiplashHome(port), "data"),
        "xmem" => Xmem.DataDir,
        _ => System.IO.Path.Combine(VictorySettings.Home, "data"),
    };

    /// <summary>A pasta do save de um port (a escolhida à mão, a deste dump ou a mexida por último), se tiver save.</summary>
    private string? SaveFolderOf(string port)
    {
        if (CustomSaveFor(port) is { Length: > 0 } custom) return custom;
        var root = DataRootFor(port);
        if (root is not null && HasFolder && System.IO.Path.Combine(root, SaveBackups.TitleFolderFor(_settings.GamePath)) is var exact
            && Directory.Exists(System.IO.Path.Combine(exact, "saves"))) return exact;
        return SaveBackups.FindIn(root);
    }

    /// <summary>Um save que a pessoa tem em outro port: de qual port, a pasta e quando ela salvou por último.</summary>
    private sealed record PortSave(string Port, string Folder, DateTime When);

    /// <summary>
    /// Os saves da pessoa nos outros ports, do mais novo para o mais velho. Todos os ports guardam no mesmo formato
    /// (saves\ e storage\ dentro de data\&lt;id do jogo&gt;, a base do Victory), então dá para levar de um para o outro.
    /// </summary>
    private List<PortSave> OtherPortSaves()
    {
        var mine = SaveSource is { } m ? System.IO.Path.GetFullPath(m).TrimEnd('\\', '/') : "";
        var list = new List<PortSave>();
        foreach (var port in AllPorts.Where(p => p != PortKey))
        {
            try
            {
                if (SaveFolderOf(port) is not { } folder || SaveBackups.LastSaved(folder) is not { } when) continue;
                if (string.Equals(System.IO.Path.GetFullPath(folder).TrimEnd('\\', '/'), mine, StringComparison.OrdinalIgnoreCase)) continue; // a mesma pasta
                list.Add(new PortSave(port, folder, when));
            }
            catch { /* uma pasta que não dá para ler: pula */ }
        }
        return list.OrderByDescending(x => x.When).ToList();
    }

    private string PortName(string port) => port switch
    {
        "amd" => "RAZDA4A XEN", "sixmoon" => "sixmoon", Donnie.Key => "Donnie", Donnie.AmdKey => "Donnie AMD", Darner.Key => "Darner", "coolfox" => "cool_fox", "foxhound" => "foxhound", "vamd" => "VIctory AMD", "mandy" => "mandy", JaxeNvidia.Key => "jaxe NVIDIA", "scarlett" => "ScarlettPort", "revictory" => "ReVIctory", OldWolf.Key => "Old Wolf", Belobug.Key => "Belobug", Larp.Key => "larp", Larp.AmdKey => "larp AMD", SandBar.Key => "SandBar", MiniVi.Key => "MiniVI", Turing.Key => "Turing", Leila.Key => "Leila", Whiplash.AmdKey => "Whiplash AMD", Whiplash.NvidiaKey => "Whiplash NVIDIA", "xmem" => "VIctory xmem", _ => "Victory NVIDIA",
    };

    /// <summary>
    /// Traz o save de outro port para o escolhido. Primeiro clique arma (CONFIRMAR), o segundo: guarda o save do outro
    /// port num backup ("do ..."), guarda o deste port ("antes de restaurar") e põe o do outro no lugar. As
    /// configurações do jogo deste port ficam (cada port tem as suas).
    /// </summary>
    private async Task BringSaveAsync(PortSave ps)
    {
        var key = "port:" + ps.Port;
        if (_restoreArmed != key) { await RestoreZipAsync("", key, null); return; } // só arma e explica
        string zip;
        try { zip = await Task.Run(() => SaveBackups.Create(ps.Folder, SaveDest, auto: false, label: $"do {PortName(ps.Port)} ")); }
        catch (Exception ex) { SavesNote.Foreground = Red; SavesNote.Text = F("Não foi possível copiar o save do {0}: {1}", PortName(ps.Port), ex.Message); return; }
        await RestoreZipAsync(zip, key, null, F("✓ O save do {0} agora está no {1}. No jogo, carregue o último save.", PortName(ps.Port), PortName(PortKey)));
        RefreshPortSaveTip();
    }

    /// <summary>
    /// O aviso perto do JOGAR: o save mais novo da pessoa está em outro port (ou este port ainda não tem save). Só com
    /// 2 minutos ou mais de diferença, e não volta para o mesmo save depois do ×.
    /// </summary>
    private void RefreshPortSaveTip()
    {
        PortSaveTip.IsVisible = false;
        if (!HasGame || PreviewMode) return;
        var newest = OtherPortSaves().FirstOrDefault();
        if (newest is null) return;
        var mine = SaveSource is { } src ? SaveBackups.LastSaved(src) : null;
        if (mine is { } m && newest.When - m < TimeSpan.FromMinutes(2)) return;
        if (_settings.AdviceDismissed.Contains(PortSaveKey(newest))) return;
        ShowPortSaveTip(newest, mine is null);
    }

    /// <summary>
    /// foxhound numa placa NVIDIA, instalado, sem o Streamline: o aviso "DLSS e Frame Generation (opcional)" com BAIXAR.
    /// Depois do ×, não aparece mais.
    /// </summary>
    private void RefreshStreamlineTip()
    {
        var gpu = GpuName();
        StreamlineTip.IsVisible = (IsFoxhound || IsMandy || IsScarlett || IsWhipNv || IsSandBar || IsMiniVi || IsTuring || IsLeila) && HasGame && !PreviewMode && !_settings.AdviceDismissed.Contains("streamline")
            && (gpu.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || gpu.Contains("GeForce", StringComparison.OrdinalIgnoreCase))
            && (IsWhipNv ? Installed is not null && !Streamline.InstalledIn(WhiplashStreamlineDir)
                : IsSandBar ? Installed is not null && !Streamline.InstalledIn(SandBar.StreamlineDir)
                : IsMiniVi ? Installed is not null && !Streamline.InstalledIn(MiniVi.StreamlineDir)
                : IsTuring ? Installed is not null && !Streamline.InstalledIn(Turing.StreamlineDir)
                : IsLeila ? Installed is not null && !Streamline.InstalledIn(Leila.StreamlineDir)
                : IsScarlett ? ScarlettExe is { } se && !Streamline.InstalledIn(Scarlett.StreamlineDir(System.IO.Path.GetDirectoryName(se)!))
                : IsMandy ? Installed is not null && !Streamline.InstalledIn(Mandy.StreamlineDir(MandyDir))
                : Streamline.FoxhoundExeDir(_settings.GamePath) is not null && !Streamline.Installed(_settings.GamePath));
        StreamlineTipTitle.Text = IsMandy ? T("Frame Generation (opcional)") : T("DLSS e Frame Generation (opcional)");
    }

    /// <summary>BAIXAR: o Streamline da NVIDIA (só os arquivos que o foxhound usa) para a pasta dele.</summary>
    private async Task InstallStreamlineAsync()
    {
        if (!HasGame || UpdateBusy) return;
        if (SaveBackups.GameRunning()) { SetStatus(T("Feche o jogo antes."), Yellow); return; }
        StreamlineTip.IsVisible = false;
        var mandy = IsMandy;
        SetBusy(mandy ? T("Baixando o Streamline da NVIDIA (para o Frame Generation do mandy)...") : T("Baixando o Streamline da NVIDIA (para o DLSS do foxhound)..."), indeterminate: false);
        try
        {
            var progress = new Progress<(long done, long total)>(p =>
            {
                if (p.total <= 0) return;
                Progress.IsIndeterminate = false;
                Progress.Value = 100.0 * p.done / p.total;
                StatusText.Text = F("Baixando o Streamline da NVIDIA  ·  {0} de {1} MB", Mb(p.done), Mb(p.total));
            });
            if (IsLeila)
            {
                await Streamline.InstallToAsync(Leila.StreamlineDir, progress, _cts.Token);
                SetReady(T("✓ Streamline instalado: o DLSS e a geração de quadros do Leila ficam liberados no CONFIGURAR."));
            }
            else if (IsWhipNv)
            {
                await Streamline.InstallToAsync(WhiplashStreamlineDir, progress, _cts.Token);
                SetReady(IsWhiplashV2 ? T("DLSS instalado. No Whiplash v2, abra o F10 para configurar a imagem.") : T("✓ Streamline instalado: o DLSS e a geração de quadros do Whiplash NVIDIA ficam liberados (no CONFIGURAR ou no F1 dele)."));
            }
            else if (IsSandBar)
            {
                await Streamline.InstallToAsync(SandBar.StreamlineDir, progress, _cts.Token);
                SetReady(T("✓ Streamline instalado: o DLSS e a geração de quadros do SandBar ficam liberados (no CONFIGURAR ou no F1 dele)."));
            }
            else if (IsMiniVi)
            {
                await Streamline.InstallToAsync(MiniVi.StreamlineDir, progress, _cts.Token);
                SetReady(T("✓ Streamline instalado: o DLSS e a geração de quadros do MiniVI ficam liberados (no CONFIGURAR ou no F1 dele)."));
            }
            else if (IsTuring)
            {
                await Streamline.InstallToAsync(Turing.StreamlineDir, progress, _cts.Token);
                SetReady(T("✓ Streamline instalado: o DLSS e a geração de quadros do Turing ficam liberados (no CONFIGURAR ou no F1 dele)."));
            }
            else if (IsScarlett && ScarlettExe is { } scarlettExe)
            {
                await Streamline.InstallToAsync(Scarlett.StreamlineDir(System.IO.Path.GetDirectoryName(scarlettExe)!), progress, _cts.Token);
                SetReady(T("✓ Streamline instalado: o DLSS e a geração de quadros do ScarlettPort ficam liberados no CONFIGURAR."));
            }
            else if (mandy)
            {
                await Streamline.InstallToAsync(Mandy.StreamlineDir(MandyDir), progress, _cts.Token);
                SetReady(T("✓ Streamline instalado: o Frame Generation do mandy liga sozinho nas RTX 40 e 50."));
            }
            else
            {
                await Streamline.InstallAsync(_settings.GamePath, progress, _cts.Token);
                Foxhound.EnsureStreamlineDir(_settings.GamePath); // a pasta marcada no launcher.ini dele: sem isso o foxhound não usa
                SetReady(T("✓ Streamline instalado: o DLSS e o Frame Generation (RTX 40 ou mais nova) ficam liberados no CONFIGURAR do foxhound."));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            SetError(F("Não deu para baixar o Streamline da NVIDIA: {0}", ex.Message), InstallStreamlineAsync);
            RefreshStreamlineTip();
        }
    }

    private static string PortSaveKey(PortSave ps) => $"save|{ps.Port}|{ps.When.Ticks}";
    private PortSave? _portSaveTip;

    private void ShowPortSaveTip(PortSave ps, bool noSaveHere)
    {
        _portSaveTip = ps;
        PortSaveTipTitle.Text = noSaveHere ? F("Seu save do {0} pode vir para cá", PortName(ps.Port)) : F("Save mais novo: {0}", PortName(ps.Port));
        PortSaveTipText.Text = F("Salvo {0} · trazer para cá?", ps.When.ToString(Tr.Lang == "en" ? "MM/dd HH:mm" : "dd/MM HH:mm", Tr.Culture));
        ToolTip.SetTip(PortSaveTip, F("O save do {0} (salvo em {1}) pode vir para o {2}. O save do {2} é guardado antes.",
            PortName(ps.Port), ps.When.ToString("g", Tr.Culture), PortName(PortKey)));
        PortSaveTip.IsVisible = true;
        ReadySaveTip.IsVisible = false; // um aviso de save por vez
    }

    private void SetupPortSaveTip()
    {
        PortSaveTipUseBtn.Click += async (_, _) =>
        {
            if (_portSaveTip is not { } ps) return;
            OpenSaves();
            await BringSaveAsync(ps); // primeiro clique: arma o CONFIRMAR e explica
        };
        PortSaveTipHideBtn.Click += (_, _) =>
        {
            if (_portSaveTip is { } ps) { _settings.AdviceDismissed.Add(PortSaveKey(ps)); _settings.Save(); }
            PortSaveTip.IsVisible = false;
            SetStatus(T("Ok! Os saves dos outros ports continuam no 💾 Backup dos saves (lá em cima)."), Green);
        };
    }

    /// <summary>
    /// A pasta exata que o jogo vai usar com este dump: data\&lt;TitleId do MicrosoftGame.config&gt; (sem o arquivo,
    /// data\00000000). É para lá que o save pronto e o restaurar vão.
    /// </summary>
    private string? GameSaveFolder =>
        PortDataRoot is { } root && HasFolder ? System.IO.Path.Combine(root, SaveBackups.TitleFolderFor(_settings.GamePath)) : null;

    /// <summary>
    /// Ao abrir: uma pasta de saves escolhida que é a do jogo (ou de um port, ou com gigas) volta para a automática. O
    /// backup antes de atualizar tentava zipar a pasta do jogo inteira (relato: 209 GB, .part de 13 GB no disco).
    /// </summary>
    private async Task FixBadSaveDirsAsync()
    {
        var dirs = new Dictionary<string, string>(_settings.SaveSourceDirs);
        if (dirs.Count == 0) return;
        List<string> bad;
        try { bad = await Task.Run(() => SaveBackups.BadCustomDirs(dirs)); } catch { return; }
        if (bad.Count == 0) return;
        foreach (var port in bad) _settings.SetCustomSaveDir(port, "");
        _settings.Save();
        if (SavesOverlay.IsVisible) RefreshSaves();
    }

    private string SaveDest => _settings.SaveBackupDir is { Length: > 0 } d ? d : SaveBackups.DefaultBackupDir;

    private void OpenSaves()
    {
        _restoreArmed = null;
        _readyForOthers = null;
        SavesAllPortsBtn.IsVisible = false;
        SavesNote.Text = "";
        SavesAutoCheck.IsChecked = _settings.AutoSaveBackup;
        RefreshSaves();
        SavesOverlay.IsVisible = true;
    }

    private void RefreshSaves()
    {
        var src = SaveSource;
        var custom = _settings.CustomSaveDir(SavePortKey).Length > 0;
        SavesSourceText.Text = src is not null ? src
            : custom ? "⚠ " + _settings.CustomSaveDir(SavePortKey)
            : T("Ainda não tem save: jogue e salve uma vez");
        SavesSourceText.Foreground = src is not null && (Directory.Exists(src)) ? Brushes.White : Yellow;
        ToolTip.SetTip(SavesSourceText, src);
        SavesAutoBtn.IsVisible = custom;
        SavesDestText.Text = SaveDest;
        ToolTip.SetTip(SavesDestText, SaveDest);
        SavesNowBtn.IsEnabled = !_savesBusy && SaveBackups.HasSomething(src);

        // os saves da pessoa nos outros ports
        OtherSavesList.Children.Clear();
        var others = HasFolder ? OtherPortSaves() : [];
        OtherSavesTitle.IsVisible = others.Count > 0;
        var mineWhen = src is not null ? SaveBackups.LastSaved(src) : null;
        foreach (var ps in others)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
            text.Children.Add(new TextBlock { Text = PortName(ps.Port), FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White });
            var newer = mineWhen is null || ps.When - mineWhen.Value > TimeSpan.FromMinutes(2);
            text.Children.Add(new TextBlock
            {
                Text = F("Salvo em {0}", ps.When.ToString("g", Tr.Culture)) + (newer ? "  ·  " + T("mais novo que o deste port") : "")
                       + "  ·  " + T("O save deste port é guardado antes."),
                FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse(newer ? "#B33DDC97" : "#8CFFFFFF")), TextWrapping = TextWrapping.Wrap,
            });
            row.Children.Add(text);
            var armed = _restoreArmed == "port:" + ps.Port;
            var use = new Button { Content = armed ? T("CONFIRMAR") : T("TRAZER PARA CÁ"), Padding = new Thickness(12, 6), FontSize = 10.5,
                                   VerticalAlignment = VerticalAlignment.Center, IsEnabled = !_savesBusy, Margin = new Thickness(10, 0, 0, 0) };
            use.Classes.Add("ghost");
            if (armed) { use.Background = new SolidColorBrush(Color.Parse("#55FF2A6D")); use.BorderBrush = Pink; }
            use.Click += async (_, _) => await BringSaveAsync(ps);
            Grid.SetColumn(use, 1);
            row.Children.Add(use);
            OtherSavesList.Children.Add(new Border
            {
                Child = row, Background = new SolidColorBrush(Color.Parse("#143DB5FF")), BorderBrush = new SolidColorBrush(Color.Parse("#333DB5FF")),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8)
            });
        }

        ReadySavesList.Children.Clear();
        foreach (var r in ReadySave.All.Where(r => r.Available))
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
            text.Children.Add(new TextBlock { Text = T(r.Title), FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White });
            text.Children.Add(new TextBlock { Text = T(r.Detail) + " " + T("O seu save atual é guardado antes (aparece em BACKUPS)."),
                                              FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#8CFFFFFF")), TextWrapping = TextWrapping.Wrap });
            row.Children.Add(text);
            var armed = _restoreArmed == r.Resource;
            var use = new Button { Content = armed ? T("CONFIRMAR") : T("USAR ESTE SAVE"), Padding = new Thickness(12, 6), FontSize = 10.5,
                                   VerticalAlignment = VerticalAlignment.Center, IsEnabled = !_savesBusy, Margin = new Thickness(10, 0, 0, 0) };
            use.Classes.Add("ghost");
            if (armed) { use.Background = new SolidColorBrush(Color.Parse("#55FF2A6D")); use.BorderBrush = Pink; }
            use.Click += async (_, _) => await UseReadySaveAsync(r);
            Grid.SetColumn(use, 1);
            row.Children.Add(use);
            ReadySavesList.Children.Add(new Border
            {
                Child = row, Background = new SolidColorBrush(Color.Parse("#14FF2A6D")), BorderBrush = new SolidColorBrush(Color.Parse("#33FF2A6D")),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8)
            });
        }

        SavesList.Children.Clear();
        var list = SaveBackups.List(SaveDest);
        if (list.Count == 0)
        {
            SavesList.Children.Add(new TextBlock { Text = T("Nenhum backup ainda."), FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF")) });
            return;
        }
        foreach (var b in list.Take(20))
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock
            {
                Text = b.When.ToString("g", Tr.Culture) + (b.Auto ? "  ·  " + T("automático") : ""),
                FontSize = 12.5, Foreground = Brushes.White
            });
            text.Children.Add(new TextBlock { Text = $"{b.Name}.zip  ·  {Size(b.Size)}", FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#8CFFFFFF")), TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(text);
            var armed = _restoreArmed == b.Path;
            var restore = new Button { Content = armed ? T("CONFIRMAR") : T("RESTAURAR"), Padding = new Thickness(12, 6), FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, IsEnabled = !_savesBusy };
            restore.Classes.Add("ghost");
            if (armed) { restore.Background = new SolidColorBrush(Color.Parse("#55FF2A6D")); restore.BorderBrush = Pink; }
            restore.Click += async (_, _) => await RestoreSaveAsync(b);
            Grid.SetColumn(restore, 1);
            row.Children.Add(restore);
            SavesList.Children.Add(new Border
            {
                Child = row, Background = new SolidColorBrush(Color.Parse("#0FFFFFFF")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8)
            });
        }
    }

    private async Task BackupNowAsync()
    {
        if (_savesBusy || SaveSource is not { } src) return;
        _savesBusy = true;
        RefreshSaves();
        try
        {
            var dest = SaveDest;
            var zip = await Task.Run(() => SaveBackups.Create(src, dest, auto: false));
            SavesNote.Foreground = Green;
            SavesNote.Text = F("✓ Backup feito: {0}", System.IO.Path.GetFileName(zip));
        }
        catch (Exception ex)
        {
            SavesNote.Foreground = Red;
            SavesNote.Text = F("Não deu para fazer o backup: {0}", ex.Message);
        }
        finally { _savesBusy = false; RefreshSaves(); }
    }

    /// <summary>Primeiro clique arma (CONFIRMAR), o segundo restaura. Com o jogo aberto, não deixa.</summary>
    private Task RestoreSaveAsync(SaveBackup b) => RestoreZipAsync(b.Path, b.Path, null);

    /// <summary>O atalho perto do JOGAR: com o jogo na pasta, um save pronto no launcher e a pessoa sem ter fechado ele.</summary>
    private void RefreshReadySaveTip()
    {
        var r = ReadySave.All.FirstOrDefault(x => x.Available);
        ReadySaveTip.IsVisible = r is not null && !_settings.ReadySaveTipHidden && HasGame;
        if (r is not null) ReadySaveTipTitle.Text = F("Começar com {0}?", T(r.Title));
    }

    /// <summary>USAR: abre o Backup dos saves (onde isso fica) já com o save pronto esperando o CONFIRMAR.</summary>
    private async Task UseReadySaveFromTipAsync()
    {
        if (ReadySave.All.FirstOrDefault(x => x.Available) is not { } r) return;
        OpenSaves();
        await UseReadySaveAsync(r); // primeiro clique: arma o CONFIRMAR e explica
    }

    /// <summary>×: não mostra mais, e diz onde o save continua.</summary>
    private void HideReadySaveTip()
    {
        _settings.ReadySaveTipHidden = true;
        _settings.Save();
        ReadySaveTip.IsVisible = false;
        SetStatus(T("Ok! O save pronto continua no 💾 Backup dos saves (lá em cima), em SAVES PRONTOS."), Green);
    }

    // ---- easter egg: raramente o personagem aparece curtindo (Assets/easter-egg.png)

    private Avalonia.Media.Imaging.Bitmap? _eggBitmap;
    private Avalonia.Threading.DispatcherTimer? _eggTimer, _eggChance;
    private DateTime _eggStart;
    private readonly List<DateTime> _logoClicks = [];
    private const double EggLength = 7.5;

    private void SetupEasterEgg()
    {
        var uri = new Uri("avares://LauncherDoRafa/Assets/easter-egg.png");
        try { if (Avalonia.Platform.AssetLoader.Exists(uri)) _eggBitmap = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(uri)); }
        catch { _eggBitmap = null; }
        if (_eggBitmap is null) return; // sem a imagem, nunca aparece
        EasterEggImage.Source = _eggBitmap;
        EasterEggBox.PointerPressed += (_, e) => { e.Handled = true; EndEasterEgg(); };
        // 5 cliques rápidos no logo lá em cima: aparece na hora (o segredo para mostrar para os outros)
        TopLogo.PointerPressed += (_, _) =>
        {
            var now = DateTime.Now;
            _logoClicks.Add(now);
            _logoClicks.RemoveAll(t => now - t > TimeSpan.FromSeconds(2));
            if (_logoClicks.Count >= 5) { _logoClicks.Clear(); ShowEasterEgg(); }
        };
        // raro: 1 em 25 ao abrir (depois da introdução) e 1 em 15 a cada 10 min com o launcher aberto
        if (Random.Shared.Next(25) == 0)
            Avalonia.Threading.DispatcherTimer.RunOnce(ShowEasterEgg, TimeSpan.FromSeconds(_settings.IntroEnabled ? 4 : 2));
        _eggChance = new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMinutes(10), Avalonia.Threading.DispatcherPriority.Background,
            (_, _) => { if (IsVisible && Random.Shared.Next(15) == 0) ShowEasterEgg(); });
        _eggChance.Start();
    }

    private void ShowEasterEgg()
    {
        if (_eggBitmap is null || _eggTimer is not null) return;
        // não atrapalha: nem com uma tela aberta por cima, nem durante a introdução
        if (IntroOverlay.IsVisible || SettingsOverlay.IsVisible || ModsOverlay.IsVisible || SavesOverlay.IsVisible || FoldersOverlay.IsVisible || ReportsOverlay.IsVisible || StarsNagOverlay.IsVisible || DonateOverlay.IsVisible
            || InstallOverlay.IsVisible || NoticeOverlay.IsVisible || WhatsNewOverlay.IsVisible || PreloadOverlay.IsVisible || VersionsOverlay.IsVisible || PcCheckOverlay.IsVisible) return;
        EasterEggBox.IsVisible = true;
        _eggStart = DateTime.Now;
        SetEasterEggAt(0);
        _eggTimer = new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(16), Avalonia.Threading.DispatcherPriority.Render, (_, _) =>
        {
            var t = (DateTime.Now - _eggStart).TotalSeconds;
            if (t >= EggLength) { EndEasterEgg(); return; }
            SetEasterEggAt(t);
        });
        _eggTimer.Start();
    }

    private void EndEasterEgg()
    {
        _eggTimer?.Stop();
        _eggTimer = null;
        EasterEggBox.IsVisible = false;
    }

    /// <summary>
    /// Sobe de baixo, fica curtindo no ritmo (quica, balança de um lado para o outro e "respira") e desce no fim.
    /// Separado do relógio para a prévia poder congelar um instante.
    /// </summary>
    private void SetEasterEggAt(double t)
    {
        var g = (TransformGroup)EasterEggImage.RenderTransform!;
        var scale = (ScaleTransform)g.Children[0];
        var rotate = (RotateTransform)g.Children[1];
        var move = (TranslateTransform)g.Children[2];
        var enter = EaseOut(t / 0.7);
        var leave = EaseOut((t - (EggLength - 0.7)) / 0.7);
        const double beat = 2.0; // batidas por segundo
        var bounce = Math.Abs(Math.Sin(Math.PI * beat * t));            // quica a cada batida
        move.Y = 280 * (1 - enter) + 280 * leave - 10 * bounce;
        rotate.Angle = 5 * Math.Sin(Math.PI * beat * t / 2);            // balança de um lado para o outro a cada duas batidas
        scale.ScaleX = 1 + 0.025 * bounce;                               // "respira" no ritmo
        scale.ScaleY = 1 - 0.02 * bounce;
        EasterEggBox.Opacity = Clamp01(t / 0.3) * (1 - Clamp01((t - (EggLength - 0.4)) / 0.4));
    }

    // ---- o que mudou (NOVIDADES.md dentro do .exe)

    /// <summary>Primeira abertura numa versão nova: mostra o que mudou desde a última aberta (uma vez).</summary>
    private void ShowWhatsNewIfUpdated()
    {
        var current = Changelog.Current;
        var hadVersion = Version.TryParse(_settings.LastVersionSeen, out var last);
        _settings.LastVersionSeen = current.ToString(3);
        _settings.Save();
        if (!hadVersion || Changelog.Normalize(last!) >= current) return; // instalação nova: a primeira tela é o aviso
        var since = Changelog.Since(last!);
        if (since.Count > 0) OpenWhatsNew(since, updated: true);
    }

    private void OpenWhatsNew(List<ChangelogSection> sections, bool updated)
    {
        if (sections.Count == 0) return;
        WhatsNewTitle.Text = updated ? F("O QUE MUDOU NA v{0}", Changelog.Current.ToString(3)) : T("NOVIDADES DO LAUNCHER");
        WhatsNewSub.Text = updated ? T("O launcher se atualizou sozinho. Veja o que tem de novo:") : T("O que mudou nas últimas versões:");
        WhatsNewList.Children.Clear();
        foreach (var sec in sections)
        {
            var box = new StackPanel { Spacing = 5 };
            if (sections.Count > 1 || !updated)
                box.Children.Add(new TextBlock { Text = sec.Title.ToUpperInvariant(), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2,
                                                 Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")) });
            foreach (var item in sec.Items)
                box.Children.Add(new TextBlock { Text = item, FontSize = 12.5, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, LineHeight = 19 });
            WhatsNewList.Children.Add(box);
        }
        WhatsNewOverlay.IsVisible = true;
    }

    /// <summary>Usa um save pronto (de dentro do launcher): igual a restaurar um backup, guardando antes o atual.</summary>
    private Task UseReadySaveAsync(ReadySave r) => RestoreZipAsync(null, r.Resource, r);

    /// <summary>
    /// Restaura um zip (backup ou save pronto) com o jogo fechado. Primeiro clique arma (CONFIRMAR), o segundo
    /// restaura; o save atual vira um backup "antes de restaurar" antes de qualquer troca.
    /// </summary>
    private async Task RestoreZipAsync(string? zipPath, string armKey, ReadySave? ready, string? doneText = null)
    {
        if (_savesBusy) return;
        // Sempre na pasta que o jogo vai procurar com ESTE dump (a do TitleId do MicrosoftGame.config, ou 00000000 sem
        // ele), mesmo que outra pasta de save tenha sido mexida por último. A escolhida à mão continua valendo.
        var src = _settings.CustomSaveDir(SavePortKey) is { Length: > 0 } custom ? custom
            : GameSaveFolder ?? SaveSource
              ?? (PortDataRoot is { } root ? System.IO.Path.Combine(root, SaveBackups.TitleId) : null);
        if (src is null)
        {
            SavesNote.Foreground = Yellow;
            SavesNote.Text = T("Não achei a pasta dos saves. Jogue e salve uma vez, ou escolha a pasta em ALTERAR.");
            return;
        }
        if (SaveBackups.GameRunning())
        {
            SavesNote.Foreground = Yellow;
            SavesNote.Text = T("Feche o jogo antes de restaurar: aberto, ele grava o save de novo por cima.");
            return;
        }
        if (_restoreArmed != armKey)
        {
            _restoreArmed = armKey;
            SavesNote.Foreground = Yellow;
            SavesNote.Text = T("Clique em CONFIRMAR para trocar o save atual por este. O atual é guardado antes.");
            RefreshSaves();
            return;
        }
        _restoreArmed = null;
        _savesBusy = true;
        RefreshSaves();
        string? tmp = null;
        try
        {
            var dest = SaveDest;
            var path = zipPath ?? (tmp = await Task.Run(() => ready!.ExtractToTemp()));
            var safety = await Task.Run(() => SaveBackups.Restore(path, src, dest, keepGameSettings: ready is not null || doneText is not null));
            // confere: o save tem que estar na pasta que o port lê (senão o jogo não vê nada e parece que "não foi")
            if (ready is not null && !await Task.Run(() => SaveBackups.LastSaved(src) is not null))
                throw new InvalidOperationException(F("os arquivos não ficaram em {0}", src));
            SavesNote.Foreground = Green;
            var done = doneText is not null ? doneText
                : ready is not null
                ? F("✓ Pronto: \"{0}\" no {1} ({2}). Suas configurações do jogo ficaram. Cada port tem os saves dele: jogue pelo {1}, e no jogo carregue o último save (Carregar jogo). Na primeira vez num lugar novo a tela pode ficar preta alguns minutos montando shaders: pré-compilar antes ajuda.", T(ready.Title), EngineName, src)
                : T("✓ Save restaurado.");
            SavesNote.Text = safety is null ? done : done + " " + F("O anterior ficou em {0}", System.IO.Path.GetFileName(safety));
            if (ready is not null) OfferReadySaveToOtherPorts(ready);
        }
        catch (Exception ex)
        {
            SavesNote.Foreground = Red;
            SavesNote.Text = F("Não deu para restaurar: {0}", ex.Message);
        }
        finally
        {
            if (tmp is not null) try { File.Delete(tmp); } catch { /* temporário */ }
            _savesBusy = false;
            RefreshSaves();
        }
    }

    /// <summary>O save pronto que acabou de entrar no port escolhido, esperando o "colocar também nos outros".</summary>
    private ReadySave? _readyForOthers;

    /// <summary>A pasta que o jogo lê com este port (a escolhida à mão, ou a do id deste dump na pasta de dados dele).</summary>
    private string? SaveTargetOf(string port) =>
        _settings.CustomSaveDir(port) is { Length: > 0 } custom ? custom
        : DataRootFor(port) is { } root && HasFolder ? System.IO.Path.Combine(root, SaveBackups.TitleFolderFor(_settings.GamePath)) : null;

    /// <summary>Os outros ports instalados nesta pasta do jogo (cada um com a sua pasta de saves).</summary>
    private List<string> OtherInstalledPorts() =>
        HasFolder ? AllPorts.Where(p => p != PortKey && _settings.InstalledFor(_settings.GamePath, p) is not null && SaveTargetOf(p) is not null).ToList() : [];

    private void OfferReadySaveToOtherPorts(ReadySave ready)
    {
        var others = OtherInstalledPorts();
        _readyForOthers = others.Count > 0 ? ready : null;
        SavesAllPortsBtn.IsVisible = others.Count > 0;
        if (others.Count > 0) SavesAllPortsBtn.Content = F("COLOCAR TAMBÉM NO {0}", string.Join(", ", others.Select(PortName)).ToUpper(Tr.Culture));
    }

    /// <summary>O mesmo save pronto nos outros ports instalados (o save de cada um vira backup antes).</summary>
    private async Task ReadySaveToOtherPortsAsync()
    {
        if (_readyForOthers is not { } ready || _savesBusy) return;
        if (SaveBackups.GameRunning()) { SavesNote.Foreground = Yellow; SavesNote.Text = T("Feche o jogo antes de restaurar: aberto, ele grava o save de novo por cima."); return; }
        _savesBusy = true;
        SavesAllPortsBtn.IsVisible = false;
        string? tmp = null;
        var ok = new List<string>();
        var failed = new List<string>();
        try
        {
            tmp = await Task.Run(() => ready.ExtractToTemp());
            var dest = SaveDest;
            foreach (var port in OtherInstalledPorts())
            {
                var target = SaveTargetOf(port)!;
                try
                {
                    await Task.Run(() => SaveBackups.Restore(tmp, target, dest, keepGameSettings: true));
                    (SaveBackups.LastSaved(target) is not null ? ok : failed).Add(PortName(port));
                }
                catch { failed.Add(PortName(port)); }
            }
            SavesNote.Foreground = failed.Count == 0 ? Green : Yellow;
            SavesNote.Text = (ok.Count > 0 ? F("✓ \"{0}\" também no {1}.", T(ready.Title), string.Join(", ", ok)) : "")
                             + (failed.Count > 0 ? " " + F("Não deu no {0} (pasta sem permissão?).", string.Join(", ", failed)) : "");
        }
        catch (Exception ex) { SavesNote.Foreground = Red; SavesNote.Text = F("Não deu para restaurar: {0}", ex.Message); }
        finally
        {
            if (tmp is not null) try { File.Delete(tmp); } catch { /* temporário */ }
            _savesBusy = false;
            _readyForOthers = null;
            RefreshSaves();
        }
    }

    /// <summary>
    /// IMPORTAR SAVE: um .zip ou uma pasta de fora (outro PC, outro launcher, um save que mandaram). O launcher acha o
    /// save lá dentro e põe na pasta que o port escolhido lê, guardando antes o save atual (como o restaurar). Escolher o
    /// arquivo já é a confirmação.
    /// </summary>
    private async Task ImportSaveAsync(bool fromZip)
    {
        if (_savesBusy) return;
        string? path;
        if (fromZip)
        {
            IReadOnlyList<IStorageFile> files;
            try
            {
                files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = T("Escolha o save (.zip)"), AllowMultiple = false,
                    FileTypeFilter = [new FilePickerFileType(T("Arquivo .zip")) { Patterns = ["*.zip"] }],
                });
            }
            catch { files = []; }
            path = files.FirstOrDefault()?.TryGetLocalPath();
        }
        else
        {
            var dirs = await PickFoldersAsync(new FolderPickerOpenOptions { Title = T("Escolha a pasta do save"), AllowMultiple = false });
            path = dirs.FirstOrDefault()?.TryGetLocalPath();
        }
        if (string.IsNullOrWhiteSpace(path)) return;
        SavesImportChoice.IsVisible = false;
        string tmp;
        try { tmp = await Task.Run(() => SaveBackups.PrepareImport(path)); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            SavesNote.Foreground = Red;
            SavesNote.Text = ex.Message;
            return;
        }
        catch
        {
            SavesNote.Foreground = Red;
            SavesNote.Text = T("Não deu para ler esse save (o .zip está quebrado ou a pasta sem permissão).");
            return;
        }
        try
        {
            _restoreArmed = "import"; // escolher o arquivo já confirmou
            await RestoreZipAsync(tmp, "import", null, F("✓ Save importado no {0}. No jogo, carregue o último save (Carregar jogo). O que estava antes ficou guardado nos backups.", PortName(PortKey)));
        }
        finally { try { File.Delete(tmp); } catch { /* temporário */ } }
    }

    private async Task PickSaveFolderAsync(bool source)
    {
        var start = source ? SaveSource : SaveDest;
        IStorageFolder? at = start is not null && Directory.Exists(start) ? await StorageProvider.TryGetFolderFromPathAsync(start) : null;
        var result = await PickFoldersAsync(new FolderPickerOpenOptions
        {
            Title = source ? T("Escolha a pasta dos saves") : T("Escolha onde guardar os backups"),
            AllowMultiple = false,
            SuggestedStartLocation = at
        });
        var path = result.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        if (source)
        {
            // escolheu a pasta "data" (ou a do Victory)? Usa a subpasta do jogo que tem "saves", se houver.
            var chosen = SaveBackups.FindIn(path) ?? SaveBackups.FindIn(System.IO.Path.Combine(path, "data")) ?? path;
            if (await Task.Run(() => SaveBackups.NotASaveFolder(chosen)))
            {
                SavesNote.Foreground = Red;
                SavesNote.Text = T("Essa pasta não é a dos saves (é a pasta do jogo ou de um port, ou tem gigas de outras coisas). O save fica numa pasta \"saves\", dentro da pasta de dados do port: deixe em AUTOMÁTICA se não souber.");
                return;
            }
            _settings.SetCustomSaveDir(SavePortKey, chosen);
        }
        else _settings.SaveBackupDir = path;
        _settings.Save();
        _restoreArmed = null;
        RefreshSaves();
    }

    /// <summary>No JOGAR: backup automático (se ligado e se já tem save). Nunca impede de jogar.</summary>
    private async Task AutoBackupSavesAsync()
    {
        if (!_settings.AutoSaveBackup || SaveSource is not { } src || !SaveBackups.HasSomething(src)) return;
        try
        {
            var dest = SaveDest;
            await Task.Run(() => SaveBackups.Create(src, dest, auto: true));
        }
        catch { /* sem espaço, sem permissão: joga assim mesmo */ }
    }

    // ------------------------------------------------------------------ estrelas no GitHub (6 estrelas de "procurado")

    private const string StarGeometry = "M8,0 L10.4,5.2 L16,5.8 L11.8,9.6 L13,15.2 L8,12.3 L3,15.2 L4.2,9.6 L0,5.8 L5.6,5.2 Z";
    private readonly List<Avalonia.Controls.Shapes.Path> _stars = new();
    private Avalonia.Threading.DispatcherTimer? _starTimer;
    private DateTime _starCycleStart = DateTime.Now;
    private bool _starHover;
    private static readonly Color StarOn = Color.Parse("#FFD166");
    private static readonly Color StarFlash = Color.Parse("#FFFFFF");

    private string RepoUrl => $"https://github.com/{_cfg.LauncherOwner}/{_cfg.LauncherRepo}";

    /// <summary>
    /// Seis estrelas que acendem uma por uma e piscam, como um nível de procurado no máximo. Clicar abre o
    /// repositório no navegador para a pessoa dar a estrela lá (só o próprio GitHub pode dar estrela).
    /// </summary>
    private void BuildStars()
    {
        StarsPanel.Children.Clear();
        _stars.Clear();
        for (var i = 0; i < 6; i++)
        {
            var star = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(StarGeometry), Width = 11, Height = 11, Stretch = Stretch.Uniform,
                Stroke = new SolidColorBrush(Color.Parse("#99FFFFFF")), StrokeThickness = 1,
                Fill = new SolidColorBrush(Colors.Transparent),
                RenderTransformOrigin = RelativePoint.Center, RenderTransform = new ScaleTransform(1, 1),
            };
            _stars.Add(star);
            StarsPanel.Children.Add(star);
        }
        StarsBtn.PointerEntered += (_, _) => { _starHover = true; _starCycleStart = DateTime.Now; };
        StarsBtn.PointerExited += (_, _) => _starHover = false;
        StarsBtn.Click += (_, _) => OpenUrl(RepoUrl);
        ToolTip.SetTip(StarsBtn, T("Curtiu? Dê uma estrela no GitHub"));
        _starTimer = new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(40), Avalonia.Threading.DispatcherPriority.Background, (_, _) => AnimateStars());
        _starTimer.Start();
        _ = LoadStarCountAsync();
    }

    /// <summary>
    /// Parado: a cada 7 s as estrelas acendem uma a uma, piscam duas vezes e apagam devagar.
    /// Com o mouse em cima: acendem rápido e ficam piscando, chamando o clique.
    /// </summary>
    private void AnimateStars() => SetStarsAt((DateTime.Now - _starCycleStart).TotalSeconds, _starHover);

    private void SetStarsAt(double t, bool hover)
    {
        if (_stars.Count == 0) return;
        double cycle = hover ? 1.6 : 7.0, step = hover ? 0.06 : 0.12;
        var c = t % cycle;
        for (var i = 0; i < _stars.Count; i++)
        {
            var on = c - i * step;                         // quando esta estrela acende
            double lit, scale = 1;
            if (on < 0) lit = 0;
            else if (on < 0.18) { lit = on / 0.18; scale = 1 + 0.45 * Math.Sin(Math.PI * on / 0.18); } // acende com um "pulo"
            else if (hover || c < 6 * step + 1.4) lit = 1;
            else lit = Math.Max(0, 1 - (c - (6 * step + 1.4)) / 0.8); // apaga devagar
            // piscadas: duas no ciclo parado, contínuas com o mouse em cima
            var blinkPhase = c - 6 * step - 0.2;
            var flash = blinkPhase > 0 && (hover || blinkPhase < 1.0) && ((int)(blinkPhase / 0.25) % 2 == 0);
            var color = flash && lit > 0.9 ? StarFlash : StarOn;
            _stars[i].Fill = new SolidColorBrush(color, lit);
            _stars[i].Stroke = new SolidColorBrush(lit > 0.1 ? color : Color.Parse("#99FFFFFF"));
            ((ScaleTransform)_stars[i].RenderTransform!).ScaleX = scale;
            ((ScaleTransform)_stars[i].RenderTransform!).ScaleY = scale;
        }
    }

    private async Task LoadStarCountAsync()
    {
        try
        {
            using var doc = await GitHub.GetJsonAsync($"https://api.github.com/repos/{_cfg.LauncherOwner}/{_cfg.LauncherRepo}", _cts.Token,
                maxAge: TimeSpan.FromHours(6)); // só o número de estrelas: não gasta consulta a cada abertura
            if (doc.RootElement.TryGetProperty("stargazers_count", out var n))
            {
                StarsCount.Text = n.GetInt32().ToString("N0", Tr.Culture);
                _nagStars = n.GetInt32();
                StarsCount.IsVisible = true;
            }
        }
        catch { /* sem internet: fica só com as estrelas */ }
    }

    private const string JuvitandoUrl = "https://www.youtube.com/@juvitando";

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { /* sem navegador padrão */ }
    }

    // ------------------------------------------------------------------ introdução ao abrir

    private bool _introRunning;
    private DateTime _introStart;
    private const double IntroLength = 2.6;
    /// <summary>Quando a cena começa a aparecer por trás da abertura (ela some de 2,05 s a 2,6 s).</summary>
    private const double IntroRevealAt = 2.0;

    /// <summary>
    /// A abertura: brilho, a logo LR surgindo, um brilho passando por dentro da logo e do nome, e some enquanto a cena
    /// e os botões entram. Clique ou tecla pula. Um quadro por atualização da tela (RequestAnimationFrame): fluido, e
    /// o tempo é o do relógio, então um quadro atrasado não faz a animação correr atrás.
    /// </summary>
    private void PlayIntro()
    {
        if (!_settings.IntroEnabled) { StartReveal(); return; }
        IntroOverlay.IsVisible = true;
        SetIntroAt(0);
        _introStart = DateTime.Now;
        _introRunning = true;
        IntroSoundBtn.Content = _settings.IntroSound ? T("SEM SOM") : T("COM SOM");
        if (_settings.IntroSound) SirenSound.Play(IntroLength);
        void Frame(TimeSpan _)
        {
            if (!_introRunning) return;
            var t = (DateTime.Now - _introStart).TotalSeconds;
            if (t >= IntroRevealAt) StartReveal();
            if (t >= IntroLength) { EndIntro(); return; }
            SetIntroAt(t);
            RequestAnimationFrame(Frame);
        }
        RequestAnimationFrame(Frame);
    }

    private void EndIntro()
    {
        _introRunning = false;
        IntroOverlay.IsVisible = false;
        IntroOverlay.Opacity = 1;
        SirenSound.Stop();
        StartReveal(); // pulou a abertura: a cena entra do mesmo jeito
    }

    // ------------------------------------------------------------------ entrada da tela (depois da abertura)

    private bool _revealStarted;
    private DateTime _revealStart;
    private (Control C, TranslateTransform? Move, double Delay)[] _revealParts = [];

    /// <summary>
    /// Antes da primeira tela: os botões e os cartões escondidos (entram com StartReveal) e a cena um pouco mais perto
    /// (o zoom assenta). Uma parte que já tem RenderTransform próprio só aparece (sem deslizar).
    /// </summary>
    private void PrepareReveal()
    {
        var parts = new List<Control> { Sidebar, TopBar, HeroContent, JuvitandoBanner, LibraryView };
        parts.AddRange(InfoCards.Children.OfType<Control>());
        _revealParts = parts.Select((c, i) =>
        {
            TranslateTransform? move = null;
            if (c.RenderTransform is null) { move = new TranslateTransform(0, 14); c.RenderTransform = move; }
            c.Opacity = 0;
            // primeiro a cena (aparecendo atrás da abertura, que some), depois a barra de cima, a coluna da esquerda de
            // cima para baixo, as novidades e a faixa
            // primeiro a arte do banner (aparecendo atrás da abertura, que some), depois a barra lateral, a de cima, o
            // título e os botões, os cartões um depois do outro e a faixa
            return (c, move, c == Sidebar ? 0.3 : c == TopBar ? 0.38 : c == HeroContent ? 0.46 : c == JuvitandoBanner ? 1.0 : 0.62 + 0.08 * (i - 4));
        }).ToArray();
        SceneZoom.ScaleX = SceneZoom.ScaleY = 1.08;
    }

    /// <summary>A cena assenta com um zoom leve e os botões e cartões entram um depois do outro, subindo de leve.</summary>
    private void StartReveal()
    {
        if (_revealStarted) return;
        _revealStarted = true;
        _revealStart = DateTime.Now;
        void Frame(TimeSpan _)
        {
            var done = SetRevealAt((DateTime.Now - _revealStart).TotalSeconds);
            if (!done) RequestAnimationFrame(Frame);
            else { var nag = MaybeShowStarsNagAsync(); var nudge = MaybeShowDonateNudgeAsync(); } // a campanha das estrelas e o aviso da caixinha, depois da entrada
        }
        RequestAnimationFrame(Frame);
    }

    /// <summary>Monta a entrada no tempo t (segundos). true = terminou.</summary>
    private bool SetRevealAt(double t)
    {
        const double ZoomTime = 2.6, PartTime = 0.7;
        var z = EaseOutQuint(t / ZoomTime);
        SceneZoom.ScaleX = SceneZoom.ScaleY = 1.08 - 0.08 * z;
        PlaceJuvitando(); // a faixa acompanha o zoom
        var last = 0.0;
        foreach (var (c, move, delay) in _revealParts)
        {
            var k = EaseOut((t - delay) / PartTime);
            c.Opacity = k;
            if (move is not null) move.Y = 14 * (1 - k);
            last = Math.Max(last, delay + PartTime);
        }
        return t >= Math.Max(ZoomTime, last);
    }

    /// <summary>O zoom da cena (o banner).</summary>
    private ScaleTransform SceneZoom => (ScaleTransform)SceneArt.RenderTransform!;
    /// <summary>A arte do banner de todos os ports (Assets/banner.jpg), para voltar a ela depois do Donnie.</summary>
    private Avalonia.Media.IImage? _sceneDefault;

    private static double EaseOutQuint(double v) => 1 - Math.Pow(1 - Clamp01(v), 5);

    /// <summary>O clique foi dentro de um controle desse tipo (ex.: no texto de um botão)?</summary>
    private static bool IsInside<TControl>(object? source) where TControl : class
    {
        for (var v = source as Avalonia.Visual; v is not null; v = Avalonia.VisualTree.VisualExtensions.GetVisualParent(v))
            if (v is TControl) return true;
        return false;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    private static double EaseOut(double v) => 1 - Math.Pow(1 - Clamp01(v), 3);
    /// <summary>Passa um pouco do fim e volta (o "pulo" da logo).</summary>
    private static double EaseBack(double v)
    {
        v = Clamp01(v);
        const double s = 1.70158;
        return 1 + (s + 1) * Math.Pow(v - 1, 3) + s * Math.Pow(v - 1, 2);
    }

    private static double EaseInOut(double v) { v = Clamp01(v); return v < 0.5 ? 4 * v * v * v : 1 - Math.Pow(-2 * v + 2, 3) / 2; }

    /// <summary>A faixa clara do brilho na posição p (0 = antes do canto de cima à esquerda, 1 = depois do de baixo à direita).</summary>
    private static void Shine(Avalonia.Controls.Shapes.Rectangle r, double p)
    {
        if (r.Fill is not LinearGradientBrush b) return;
        var o = -1 + 2 * p; // o gradiente (de -100% a 0%) anda de -100% a +100% na diagonal
        b.StartPoint = new RelativePoint(o, o, RelativeUnit.Relative);
        b.EndPoint = new RelativePoint(o + 1, o + 1, RelativeUnit.Relative);
        r.IsVisible = p > 0 && p < 1;
    }

    /// <summary>Monta o quadro da abertura no tempo t (segundos). Separado do relógio para a prévia poder congelar um instante.</summary>
    private void SetIntroAt(double t)
    {
        // fundo e brilho
        IntroGlow.Opacity = 0.9 * EaseOut(t / 0.6) * (1 - Clamp01((t - 1.9) / 0.6));
        // logo LR: aparece grande e assenta com um pulo
        var logo = EaseBack((t - 0.25) / 0.6);
        IntroMark.Opacity = Clamp01((t - 0.25) / 0.3);
        var sc = 0.55 + 0.45 * logo;
        var markScale = (ScaleTransform)IntroMark.RenderTransform!;
        markScale.ScaleX = markScale.ScaleY = sc;
        // brilho passando por dentro da logo (em diagonal), acompanhando o tamanho dela
        var shineScale = (ScaleTransform)IntroMarkShine.RenderTransform!;
        shineScale.ScaleX = shineScale.ScaleY = sc;
        IntroMarkShine.Opacity = IntroMark.Opacity;
        Shine(IntroMarkShine, EaseInOut((t - 0.8) / 0.7));
        // e logo depois pelo nome
        Shine(IntroWordShine, EaseInOut((t - 1.15) / 0.75));
        // nome entrando de baixo
        var word = EaseOut((t - 0.85) / 0.5);
        IntroWord.Opacity = word;
        ((TranslateTransform)IntroWord.RenderTransform!).Y = 18 * (1 - word);
        // barra embaixo do nome
        IntroBar.Width = 260 * EaseOut((t - 1.05) / 0.5);
        // giroflex: vermelho e azul alternando a cada 0,25 s, cada um com duas piscadas rápidas
        var siren = EaseOut(t / 0.2);
        var slot = t % 0.5;
        double Flash(double x) => x < 0.09 ? 1 : x < 0.13 ? 0.15 : x < 0.22 ? 1 : 0.1;
        IntroSirenRed.Opacity = siren * (slot < 0.25 ? Flash(slot) : 0.08);
        IntroSirenBlue.Opacity = siren * (slot >= 0.25 ? Flash(slot - 0.25) : 0.08);
        // tudo some no fim
        IntroOverlay.Opacity = 1 - Clamp01((t - 2.05) / 0.55);
    }

    // ------------------------------------------------------------------ segundo plano (fechar durante uma tarefa longa)

    private int _installs;
    private bool _inBackground;
    private TrayIcon? _tray;

    /// <summary>Tarefas que vale a pena terminar com a janela fechada: instalar/baixar o port, pré-compilar e o torrent do presente.</summary>
    private bool LongTaskRunning => _installs > 0 || _preloadRunning || ModsRunning || GameOpenWaiting;

    /// <summary>O jogo está aberto e o launcher espera ele fechar para voltar (ReturnAfterGame).</summary>
    private bool GameOpenWaiting => _gameWatch is not null && _settings.ReturnAfterGame;

    /// <summary>O X da barra (e Alt+F4): com tarefa longa rodando, esconde e continua perto do relógio; senão fecha.</summary>
    private void RequestClose()
    {
        if (LongTaskRunning) GoToBackground();
        else Close();
    }

    private void GoToBackground()
    {
        _inBackground = true;
        if (_gameWatch is not null) EnterQuietMode(); // escondeu para o jogo: modo jogo já
        // fecha as telas de cima: ao voltar, aparece a tela principal com o andamento
        PreloadOverlay.IsVisible = PreloadOverlay.IsVisible && _preloadRunning;
        ShowTray();
        Hide();
    }

    /// <summary>Volta da bandeja (clique no ícone ou abrir o launcher de novo): a mesma janela, no mesmo ponto.</summary>
    public void BringBack()
    {
        // abriram o launcher de novo enquanto esta janela já fechava (ou era trocada pela do idioma novo): não há o que
        // mostrar aqui ("Cannot re-show a closed window")
        if (_closed) return;
        _inBackground = false;
        LeaveQuietMode(); // a janela voltou: animações e buscas de volta
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        HideTray();
    }

    private void ShowTray()
    {
        if (_tray is null)
        {
            var open = new NativeMenuItem(T("Abrir o launcher"));
            open.Click += (_, _) => BringBack();
            var quit = new NativeMenuItem(T("Parar e sair"));
            quit.Click += (_, _) => QuitFromBackground();
            var back = new NativeMenuItem(T("Voltar ao launcher quando o jogo fechar"))
            {
                ToggleType = NativeMenuItemToggleType.CheckBox,
                IsChecked = _settings.ReturnAfterGame,
            };
            back.Click += (_, _) =>
            {
                _settings.ReturnAfterGame = !_settings.ReturnAfterGame;
                _settings.Save();
                back.IsChecked = _settings.ReturnAfterGame;
                UpdateTrayText();
            };
            _tray = new TrayIcon
            {
                Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://LauncherDoRafa/Assets/icon.ico"))),
                Menu = new NativeMenu { Items = { open, back, new NativeMenuItemSeparator(), quit } },
            };
            _tray.Clicked += (_, _) => BringBack();
            if (Application.Current is { } app) TrayIcon.SetIcons(app, new TrayIcons { _tray });
        }
        UpdateTrayText();
        _tray.IsVisible = true;
    }

    private void HideTray()
    {
        if (_tray is not null) _tray.IsVisible = false;
    }

    /// <summary>O texto ao passar o mouse no ícone: o que está fazendo agora.</summary>
    private void UpdateTrayText()
    {
        if (_tray is null || !_inBackground) return;
        var what = _preloadRunning ? PreloadStatus.Text
            : _installs == 0 && ModsRunning ? ModsTrayText()
            : _gameWatch is not null && _installs == 0
                ? (_settings.ReturnAfterGame ? T("jogo aberto · volto quando ele fechar") : T("jogo aberto"))
            : StatusText.Text;
        _tray.ToolTipText = "Launcher do Rafa · " + what;
    }

    /// <summary>Andamento do torrent do presente para o texto do ícone perto do relógio.</summary>
    private string ModsTrayText()
    {
        var pct = ModsDlPercent.Text is { Length: > 0 } p && p != "—" ? " " + p : "";
        var rate = ModsStatDown.Text is { Length: > 0 } r && r != "—" ? " · " + r : "";
        var eta = ModsStatEta.Text is { Length: > 0 } t && t != "—" ? " · faltam " + t : "";
        return "Presente de Natal" + pct + rate + eta;
    }

    private void QuitFromBackground()
    {
        if (_preloadRunning) _preload.Stop(); // o que já foi feito fica guardado
        _cts.Cancel();                        // download do port: o .part fica e continua na próxima vez
        HideTray();
        _inBackground = false;
        Close();
    }

    /// <summary>Terminou a tarefa com a janela fechada: não tem mais nada a fazer, então sai.</summary>
    private void AfterLongTask()
    {
        if (_inBackground && !LongTaskRunning) QuitFromBackground();
        else UpdateTrayText();
    }

    private async Task InstallAsync()
    {
        _installs++;
        try { await InstallCoreAsync(); }
        finally
        {
            _installs--;
            AfterLongTask();
        }
    }

    // ------------------------------------------------------------------ idioma

    /// <summary>Menu do globo: automático (idioma do Windows) ou um idioma fixo. Trocar reabre a janela no idioma novo.</summary>
    private void BuildLanguageMenu()
    {
        LanguageText.Text = Tr.Lang.ToUpperInvariant();
        var list = new StackPanel { Spacing = 2 };
        list.Children.Add(new TextBlock
        {
            Text = T("IDIOMA"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2,
            Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")), Margin = new Thickness(10, 4, 10, 6)
        });
        var pcName = Tr.Languages.First(l => l.Code == Tr.Detect()).Name;
        list.Children.Add(LanguageRow("", T("Automático (idioma do PC)"), pcName, null));
        list.Children.Add(new Rectangle { Height = 1, Fill = new SolidColorBrush(Color.Parse("#1FFFFFFF")), Margin = new Thickness(8, 4) });
        foreach (var (code, name) in Tr.Languages) list.Children.Add(LanguageRow(code, name, null, code.ToUpperInvariant()));

        LanguageBtn.Flyout = new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedRight,
            Content = LanguagePanel(list),
            FlyoutPresenterClasses = { "bare" },
        };
    }

    private static Border LanguagePanel(Control list) => new()
    {
        Background = new SolidColorBrush(Color.Parse("#F70E0620")),
        BorderBrush = new SolidColorBrush(Color.Parse("#66FF6B9D")), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12), Padding = new Thickness(6, 8), MinWidth = 250,
        BoxShadow = BoxShadows.Parse("0 12 30 0 #99000000"),
        Child = list,
    };

    /// <summary>Uma linha do menu de idioma: marca (✓ no escolhido), nome, e à direita a sigla ou o idioma do PC.</summary>
    private Button LanguageRow(string code, string name, string? sub, string? tag)
    {
        var chosen = _settings.Language == code;
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*,Auto") };
        row.Children.Add(new TextBlock
        {
            Text = chosen ? "✓" : "", Foreground = Pink, FontWeight = FontWeight.Bold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center
        });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = name, FontSize = 13, Foreground = Brushes.White, FontWeight = chosen ? FontWeight.SemiBold : FontWeight.Normal });
        if (sub is not null)
            text.Children.Add(new TextBlock { Text = F("agora: {0}", sub), FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#8CFFFFFF")) });
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        if (tag is not null)
        {
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.Parse(code == Tr.Lang ? "#40FF2A6D" : "#14FFFFFF")), CornerRadius = new CornerRadius(5), // o idioma em uso
                Padding = new Thickness(6, 2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0),
                Child = new TextBlock { Text = tag, FontSize = 10, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#CCFFFFFF")) },
            };
            Grid.SetColumn(badge, 2);
            row.Children.Add(badge);
        }
        var b = new Button
        {
            Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(10, 7), CornerRadius = new CornerRadius(8), Cursor = new Cursor(StandardCursorType.Hand),
        };
        b.Classes.Add("langRow");
        if (chosen) b.Classes.Add("chosen");
        b.Click += (_, _) => { LanguageBtn.Flyout?.Hide(); ChangeLanguage(code); };
        return b;
    }

    private void ChangeLanguage(string code)
    {
        if (_settings.Language == code) return;
        _settings.Language = code;
        _settings.Save();
        // Reabre a janela já no idioma novo (sem procurar atualização de novo).
        var w = new MainWindow(autoStart: false);
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime d)
            d.MainWindow = w;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Position = Position;
        w.Width = Width;
        w.Height = Height;
        w.Show();
        w.WindowState = WindowState; // maximizada ou em tela cheia continua assim
        _ = w.ResumeAfterLanguageChangeAsync();
        Close();
    }

    /// <summary>Janela aberta pela troca de idioma: confere de novo a pasta e a versão, sem a auto-atualização.</summary>
    private async Task ResumeAfterLanguageChangeAsync()
    {
        RefreshPath();
        RefreshModsButton(); // o presente lá em cima, como na abertura
        // os dados do servidor, como na abertura: sem eles sumiam as bolinhas de saúde, o "% sem cair" e os números da placa
        _ = LoadCompatAsync();
        _ = LoadRecommendAsync();
        _ = LoadPortHealthAsync();
        _ = LoadPortOriginsAsync();
        _ = SyncServerExtrasAsync();
        await CheckAndUpdateAsync();
        StartUpdateWatch();
    }

    // ------------------------------------------------------------------ teclas e mouse (bindings.ini)

    private Bindings.State _binds = new();
    /// <summary>Esperando uma tecla: a ação e o índice da tecla trocada (-1 = adicionar mais uma).</summary>
    private (string Action, int Index)? _capture;
    private bool _bindsLoading;

    private void OpenBindings()
    {
        var amd = IsAmd;
        // XEN, cool_fox, VIctory AMD, mandy, foxhound e sixmoon: as teclas deles, só para ver (o Victory troca aqui)
        // o ScarlettPort, o Leila e o Darner usam o mesmo bindings.ini do Victory, na pasta deles
        // o Donnie também: o mesmo bindings.ini do Victory, na pasta dele, com as teclas padrão dele (antes as teclas só
        // se trocavam no F1 dentro do jogo; jogadores pediram no launcher, 03/12)
        var fixedKeys = !IsVictory && !IsScarlett && !IsLeila && !IsDarner && !IsDonnie;
        Bindings.DirOverride = IsScarlett ? Scarlett.Home : IsLeila ? Leila.Home : IsDarner ? Darner.Home : IsDonnie ? Donnie.Home : null;
        Bindings.DefaultsOverride = IsDonnie ? Bindings.DonnieDefaults : null;
        Bindings.DefaultOther = IsDonnie ? Bindings.DonnieOther : [];
        Bindings.AllowWheel = IsDonnie;
        BindingsResetBtn.Content = IsScarlett || IsLeila || IsDarner || IsDonnie ? T("PADRÃO") : T("PADRÃO DO VICTORY");
        BindingsPortBtn.IsVisible = IsFoxhound;
        // a sensibilidade do mouse do Donnie é a do CONFIGURAR / F1 (o mouse nativo), não a linha do bindings.ini
        SensitivityRow.IsVisible = !fixedKeys && !IsDonnie;
        BindingsResetBtn.IsVisible = !fixedKeys;
        BindingsIntro.Text = amd
            ? T("No RAZDA4A XEN as teclas são fixas (ele não tem arquivo de teclas). A sensibilidade do mouse e o eixo Y ficam em CONFIGURAR. O controle funciona junto com o teclado.")
            : IsCoolFox ? T("No cool_fox as teclas são fixas e o teclado vira um controle de Xbox. Ele não lê o mouse: a câmera fica nas teclas I, J, K e L (ou no controle). O controle funciona junto com o teclado.")
            : IsVamdLike ? T("No VIctory AMD e no Donnie AMD as teclas são fixas (as do RAZDA4A XEN). O mouse e teclado liga e desliga em CONFIGURAR. O controle funciona junto com o teclado.")
            : IsMandy ? T("No mandy o mouse e teclado segue o GTA V de PC. Para trocar uma tecla, use o F1 dentro do jogo. O controle funciona junto com o teclado.")
            : IsJaxeNv ? T("No jaxe NVIDIA as teclas são as do próprio port: o launcher não troca. No jogo, F1 abre o menu dele e F3 o painel. O controle funciona junto com o teclado.")
            : IsWhiplashV2 ? T("No Whiplash v2, o controle funciona junto com teclado e mouse. No NVIDIA, F10 abre as opções do port e F9 mostra o desempenho; as opções de teclado da versão anterior não se aplicam aqui.")
            : IsWhipNv ? T("No Whiplash NVIDIA as teclas seguem o GTA V de PC com o \"Mouse e teclado\" ligado em CONFIGURAR (F2 ou ~ liga o mouse na câmera). Desligado, o teclado faz o papel de um controle.")
            : IsWhiplash ? T("No Whiplash AMD o teclado faz o papel de um controle; com \"Mouse e teclado\" ligado em CONFIGURAR, o mouse vira a câmera. As teclas mudam no input.ini, ao lado dos saves.")
            : IsOldWolf ? T("No Old Wolf, teclado, mouse e controle funcionam juntos: WASD anda, o botão esquerdo atira e o direito mira, Shift ou Enter é o A, Espaço o X, F o Y, Esc o menu. As teclas ficam no bindings.ini dele, em %LOCALAPPDATA%\\victory-rx580\\data (troque com o jogo fechado).")
            : IsLarpAny ? T("No larp, teclado e mouse funcionam direto, junto com o controle. No jogo: F10 abre o menu dele (DLSS, FSR, geração de quadros, idioma), F9 o painel de desempenho e F7 a primeira pessoa. Para trocar teclas, copie o controls.example.ini para controls.ini, na pasta Larp do port, e edite.")
            : IsBelobug ? T("No Belobug o teclado faz o papel de um controle. Com \"Teclado e mouse estilo GTA V\" ligado em CONFIGURAR, F2 ou ' prende o mouse na câmera, os botões do mouse são os gatilhos, Shift é o A e Espaço o X; Esc ou P solta o mouse.")
            : IsTuring ? T("No Turing o mouse e teclado liga em CONFIGURAR (ou no F1 > MOUSE AND KEYBOARD) e as teclas se trocam no F1, dentro do jogo (ficam no bindings.ini da pasta dele). Ligado, o controle não é lido; desligado, o controle funciona normal.")
            : IsMiniVi ? T("No MiniVI o mouse e teclado liga em CONFIGURAR (ou no F1 > MOUSE AND KEYBOARD) e as teclas se trocam no F1, dentro do jogo (ficam no bindings.ini da pasta dele). Ligado, o controle não é lido; desligado, o controle funciona normal.")
            : IsSandBar ? T("No SandBar o mouse e teclado liga em CONFIGURAR (ou no F1 > CONTROLES) e as teclas se trocam no F1 > KEY BINDINGS, dentro do jogo. Ligado, o controle não é lido; desligado, o controle funciona normal.")
            : IsReVictory ? T("No ReVIctory as teclas são fixas e seguem o GTA V de PC, com o \"Mouse e teclado\" ligado em CONFIGURAR (desligado, só o controle mexe no jogo).")
            : IsFoxhound ? T("As teclas do foxhound agora (o teclado vira um controle de Xbox). Para trocar, use o botão TROCAR NA JANELA DO FOXHOUND: a mudança vale até com o jogo aberto.")
            : IsSixmoon ? T("No sixmoon as teclas se trocam no F1 dentro do jogo (CONTROLES). O controle funciona junto com o teclado.")
            : IsDonnie ? T("Clique numa tecla e aperte a nova (ou clique com o mouse). Valem com \"Teclado e mouse\" ligado (CONFIGURAR ou F1 > CONTROLES); a sensibilidade do mouse fica no CONFIGURAR. Dirigindo, W acelera e S freia. O controle funciona junto com o teclado.")
            : T("Clique numa tecla e aperte a nova (ou clique com o mouse). + adiciona mais uma tecla para o mesmo botão. Cada mudança já fica salva e vale ao clicar em JOGAR.");
        if (fixedKeys)
        {
            _capture = null;
            BindingsNote.Text = "";
            BindingsMnkOff.IsVisible = false;
            BuildXenKeysList(IsWhiplashV2 ? [] : IsCoolFox ? CoolFox.Keys : IsMandy ? PortKeys.Mandy : IsReVictory || IsWhipNv ? PortKeys.ReVictory : IsWhiplash ? PortKeys.WhipAmd : IsFoxhound ? PortKeys.Foxhound() : IsSixmoon || IsDonnie || IsJaxeNv || IsOldWolf || IsBelobug || IsLarpAny || IsSandBar || IsMiniVi || IsTuring ? [] : IsVamdLike ? PortKeys.Vamd : Xen.Keys);
            BindingsOverlay.IsVisible = true;
            return;
        }
        _binds = Bindings.Load();
        _capture = null;
        _bindsLoading = true;
        SensitivitySlider.Value = _binds.Sensitivity;
        _bindsLoading = false;
        SensitivityText.Text = _binds.Sensitivity.ToString("0.000", CultureInfo.InvariantCulture);
        BindingsNote.Text = "";
        BindingsMnkOff.IsVisible = IsScarlett ? _settings.ScarlettOptions.GetValueOrDefault("SCARLETT_MNK") == "0"
            : IsLeila ? _settings.LeilaOptions.GetValueOrDefault("LEILA_MNK") == "0"
            : IsDarner ? DarnerSettings.Current().GetValueOrDefault("DARNER_MNK") != "1"
            : IsDonnie ? DonnieSettings.Current().GetValueOrDefault("DONNIE_MNK") != "1" : !MnkWanted;
        BuildBindingsList();
        BindingsOverlay.IsVisible = true;
    }

    /// <summary>As teclas fixas do XEN, só para ver (sem trocar).</summary>
    private void BuildXenKeysList((string Group, string Label, string Hint, string[] Keys)[] list)
    {
        BindingsList.Children.Clear();
        string? group = null;
        var hintBrush = new SolidColorBrush(Color.Parse("#8CFFFFFF"));
        foreach (var (g, label, hint, keys) in list)
        {
            if (g != group)
            {
                group = g;
                BindingsList.Children.Add(new TextBlock
                {
                    Text = T(group).ToUpper(Tr.Culture), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2,
                    Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")), Margin = new Thickness(0, 8, 0, 2)
                });
            }
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = T(label), FontSize = 13, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
            if (hint.Length > 0) text.Children.Add(new TextBlock { Text = T(hint), FontSize = 10.5, Foreground = hintBrush, TextWrapping = TextWrapping.Wrap });
            var chips = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            foreach (var k in keys)
                chips.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.Parse("#14FFFFFF")), BorderBrush = new SolidColorBrush(Color.Parse("#33FFFFFF")),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5),
                    Margin = new Thickness(4, 0, 0, 0), MinWidth = 40,
                    Child = new TextBlock
                    {
                        Text = k == "Mouse" ? T("Mouse") : Bindings.Display(k), FontSize = 12, FontWeight = FontWeight.Bold,
                        Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center
                    },
                });
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(text);
            Grid.SetColumn(chips, 1);
            row.Children.Add(chips);
            BindingsList.Children.Add(row);
        }
    }

    private void CloseBindings()
    {
        _capture = null;
        BindingsOverlay.IsVisible = false;
    }

    private void BuildBindingsList()
    {
        BindingsList.Children.Clear();
        string? group = null;
        foreach (var action in Bindings.Actions)
        {
            if (action.Group != group)
            {
                group = action.Group;
                BindingsList.Children.Add(new TextBlock
                {
                    Text = T(group).ToUpper(Tr.Culture), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2,
                    Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")), Margin = new Thickness(0, 8, 0, 2)
                });
            }
            var keys = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var list = _binds.Keys[action.Name];
            for (var i = 0; i < list.Count; i++) keys.Children.Add(KeyChip(action.Name, i, list[i]));
            if (_capture is { Index: -1 } c && c.Action == action.Name) keys.Children.Add(KeyChip(action.Name, -1, null));
            else keys.Children.Add(SmallButton("+", T("Adicionar mais uma tecla"), () => StartCapture(action.Name, -1)));
            if (list.Count > 0) keys.Children.Add(SmallButton("✕", T("Tirar as teclas deste botão"), () => ClearKeys(action.Name)));

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(new TextBlock
            {
                Text = T(action.Label), FontSize = 13, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(keys, 1);
            row.Children.Add(keys);
            BindingsList.Children.Add(row);
        }
    }

    /// <summary>Uma tecla (clique para trocar). key null = esperando a tecla nova.</summary>
    private Button KeyChip(string action, int index, string? key)
    {
        var waiting = _capture is { } c && c.Action == action && c.Index == index;
        var b = new Button
        {
            Content = waiting ? T("aperte uma tecla…") : Bindings.Display(key!),
            MinWidth = 64, FontSize = 12, Padding = new Thickness(12, 6), Margin = new Thickness(4, 0, 0, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        b.Classes.Add("ghost");
        if (waiting) { b.Background = new SolidColorBrush(Color.Parse("#55FF2A6D")); b.BorderBrush = Pink; }
        ToolTip.SetTip(b, waiting ? T("Aperte uma tecla ou clique com o mouse") : F("{0} · clique para trocar", key));
        b.Click += (_, _) => StartCapture(action, index);
        return b;
    }

    private Button SmallButton(string text, string tip, Action click)
    {
        var b = new Button { Content = text, FontSize = 12, Padding = new Thickness(9, 6), Margin = new Thickness(4, 0, 0, 0) };
        b.Classes.Add("ghost");
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    private void StartCapture(string action, int index)
    {
        _capture = (action, index);
        BindingsNote.Foreground = Yellow;
        BindingsNote.Text = T("Aperte a tecla (ou clique com o mouse) para esse botão.");
        BuildBindingsList();
    }

    private void OnCaptureKey(object? sender, KeyEventArgs e)
    {
        if (_capture is null || !BindingsOverlay.IsVisible) return;
        e.Handled = true;
        var name = Bindings.FromAvaloniaKey(e.Key);
        if (name is null)
        {
            BindingsNote.Foreground = Red;
            BindingsNote.Text = T("Essa tecla o Victory não usa. Tente outra.");
            return;
        }
        SetCaptured(name);
    }

    private void OnCapturePointer(object? sender, PointerPressedEventArgs e)
    {
        if (_capture is null || !BindingsOverlay.IsVisible) return;
        var name = e.GetCurrentPoint(this).Properties.PointerUpdateKind switch
        {
            PointerUpdateKind.LeftButtonPressed => "Mouse1",
            PointerUpdateKind.RightButtonPressed => "Mouse2",
            PointerUpdateKind.MiddleButtonPressed => "Mouse3",
            PointerUpdateKind.XButton1Pressed => "Mouse4",
            PointerUpdateKind.XButton2Pressed => "Mouse5",
            _ => null,
        };
        if (name is null) return;
        e.Handled = true;
        SetCaptured(name);
    }

    private void SetCaptured(string key)
    {
        var (action, index) = _capture!.Value;
        _capture = null;
        var list = _binds.Keys[action];
        if (index >= 0 && index < list.Count) list[index] = key;
        else if (!list.Contains(key, StringComparer.OrdinalIgnoreCase)) list.Add(key);
        // a mesma tecla em outro botão: avisa (o Victory aceita, os dois botões apertam juntos)
        var others = Bindings.Actions.Where(a => a.Name != action
            && _binds.Keys[a.Name].Contains(key, StringComparer.OrdinalIgnoreCase)).Select(a => T(a.Label)).ToList();
        SaveBindings(others.Count > 0 ? F("Salvo. Atenção: {0} também está em {1}.", Bindings.Display(key), string.Join(", ", others)) : null);
        BuildBindingsList();
    }

    private void ClearKeys(string action)
    {
        _capture = null;
        _binds.Keys[action].Clear();
        SaveBindings(null);
        BuildBindingsList();
    }

    private void OnSensitivityChanged()
    {
        var v = Math.Round(SensitivitySlider.Value, 3);
        SensitivityText.Text = v.ToString("0.000", CultureInfo.InvariantCulture);
        if (_bindsLoading || !BindingsOverlay.IsVisible) return;
        _binds.Sensitivity = v;
        SaveBindings(null);
    }

    private void SaveBindings(string? warning)
    {
        try
        {
            Bindings.Save(_binds);
            BindingsNote.Foreground = warning is null ? Green : Yellow;
            BindingsNote.Text = warning ?? T("✓ Salvo. Vale quando você clicar em JOGAR.");
        }
        catch (Exception ex)
        {
            BindingsNote.Foreground = Red;
            BindingsNote.Text = F("Não deu para salvar: {0}", ex.Message);
        }
    }

    private void ResetBindings()
    {
        try
        {
            Bindings.Reset();
            OpenBindings();
            BindingsNote.Foreground = Green;
            BindingsNote.Text = IsDonnie ? T("Teclas de volta ao padrão do Donnie.") : T("Teclas de volta ao padrão do Victory.");
        }
        catch (Exception ex)
        {
            BindingsNote.Foreground = Red;
            BindingsNote.Text = F("Não deu para restaurar: {0}", ex.Message);
        }
    }

    /// <summary>Liga o "Mouse e teclado" (VICTORY_MNK) direto daqui, como a opção da tela de configurações.</summary>
    private void TurnOnMnk()
    {
        try
        {
            if (IsScarlett) { _settings.ScarlettOptions.Remove("SCARLETT_MNK"); _settings.Save(); } // volta ao Automático
            else if (IsDarner) DarnerSettings.Save(new Dictionary<string, string> { ["DARNER_MNK"] = "1" });
            else if (IsDonnie) DonnieSettings.Save(new Dictionary<string, string> { ["DONNIE_MNK"] = "1" });
            else VictorySettings.Save(new Dictionary<string, string> { ["VICTORY_MNK"] = "1" });
            BindingsMnkOff.IsVisible = false;
            if (!File.Exists(Bindings.FilePath)) Bindings.Save(_binds); // já deixa o arquivo com as teclas da tela
            BindingsNote.Foreground = Green;
            BindingsNote.Text = T("✓ Mouse e teclado ligado.");
            if (SettingsOverlay.IsVisible) OpenSettings(); // a lista de configurações por trás mostra o novo valor
        }
        catch (Exception ex)
        {
            BindingsNote.Foreground = Red;
            BindingsNote.Text = F("Não deu para ligar: {0}", ex.Message);
        }
    }

    // ------------------------------------------------------------------ atalhos

    /// <summary>Na primeira vez as duas opções já vêm marcadas; depois mostram o que existe de fato.</summary>
    private void OpenShortcuts(bool firstTime)
    {
        ShortcutDesktopCheck.IsChecked = firstTime || Shortcuts.Exists(ShortcutPlace.Desktop);
        ShortcutStartCheck.IsChecked = firstTime || Shortcuts.Exists(ShortcutPlace.StartMenu);
        ShortcutsCancelBtn.Content = firstTime ? T("AGORA NÃO") : T("FECHAR");
        ShortcutsNote.Text = "";
        ShortcutsOverlay.IsVisible = true;
    }

    /// <summary>Fechar sem salvar também conta como respondido: não pergunta de novo.</summary>
    private void CloseShortcuts()
    {
        ShortcutsOverlay.IsVisible = false;
        if (_modsOfferWaiting) { _modsOfferWaiting = false; OfferModsIfNew(); }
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
            ShortcutsNote.Text = F("Não deu para criar o atalho: {0}", ex.Message);
        }
    }

    private void SetError(string text, Func<Task> retry)
    {
        SetStatus(text, Red);
        Progress.IsVisible = false;
        ChangeFolderBtn.IsEnabled = true;
        RefreshPath();
        SetPrimary(T("TENTAR NOVAMENTE"), RetryIcon, retry);
    }

    private static string Mb(long bytes) => (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture);

    private static string CleanMarkdown(string md)
    {
        if (string.IsNullOrWhiteSpace(md)) return "";
        var sb = new StringBuilder();
        foreach (var raw in md.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            line = Regex.Replace(line, @"^>\s?", ""); // citação (as notas das versões guardadas ou compiladas pelo launcher)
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

    /// <summary>
    /// Prévia da abertura inteira, quadro a quadro (o Preview faz um vídeo com isso): a abertura no tempo t e, a partir
    /// de IntroRevealAt, a cena e os botões entrando por trás dela, como no launcher de verdade.
    /// </summary>
    public void DemoOpening(double t)
    {
        if (!_revealStarted && _revealParts.Length == 0) { DemoState("ready"); PrepareReveal(); }
        IntroOverlay.IsVisible = t < IntroLength;
        if (t < IntroLength) SetIntroAt(t);
        if (t >= IntroRevealAt) SetRevealAt(t - IntroRevealAt);
    }

    public void DemoState(string state)
    {
        _demoWhiplashV2 = state.StartsWith("whipamdv2", StringComparison.Ordinal) || state.StartsWith("whipnvv2", StringComparison.Ordinal);
        if (_demoWhiplashV2) state = state.Replace("whipamdv2", "whipamd", StringComparison.Ordinal).Replace("whipnvv2", "whipnv", StringComparison.Ordinal);
        ShowPortView();
        _settings.GamePath = "";
        // "amd", "amdsettings", "amdpreload"...: as mesmas telas com o RAZDA4A XEN escolhido
        var amd = state.StartsWith("amd", StringComparison.Ordinal);
        var six = state.StartsWith("sixmoon", StringComparison.Ordinal); // "sixmoon": a tela com o sixmoon escolhido
        var donAmd = state.StartsWith("donnieamd", StringComparison.Ordinal); // "donnieamd": o Donnie AMD (a troca em AMD)
        if (donAmd) state = "donnie" + state[9..];
        var don = state.StartsWith("donnie", StringComparison.Ordinal); // "donnie": a tela com o Donnie escolhido
        var dar = state.StartsWith("darner", StringComparison.Ordinal); // "darner": a tela com o Darner escolhido
        var fox = state.StartsWith("coolfox", StringComparison.Ordinal); // "coolfox": a tela com o cool_fox escolhido
        _settings.Gpu = state.StartsWith("whipamd", StringComparison.Ordinal) ? Whiplash.AmdKey : state.StartsWith("whipnv", StringComparison.Ordinal) ? Whiplash.NvidiaKey : amd ? "amd" : six ? "sixmoon" : don ? (donAmd ? Donnie.AmdKey : Donnie.Key) : dar ? Darner.Key : fox ? "coolfox" : state.StartsWith("foxhound", StringComparison.Ordinal) || state == "streamline" ? "foxhound" : state.StartsWith("vamd", StringComparison.Ordinal) ? "vamd" : state.StartsWith("mandy", StringComparison.Ordinal) ? "mandy" : state.StartsWith("jaxenv", StringComparison.Ordinal) ? JaxeNvidia.Key : state.StartsWith("scarlett", StringComparison.Ordinal) ? "scarlett" : state.StartsWith("revictory", StringComparison.Ordinal) ? "revictory" : state.StartsWith("oldwolf", StringComparison.Ordinal) ? OldWolf.Key : state.StartsWith("belobug", StringComparison.Ordinal) ? Belobug.Key : state.StartsWith("larpamd", StringComparison.Ordinal) ? Larp.AmdKey : state.StartsWith("larp", StringComparison.Ordinal) ? Larp.Key : state.StartsWith("sandbar", StringComparison.Ordinal) ? SandBar.Key : state.StartsWith("minivi", StringComparison.Ordinal) ? MiniVi.Key : state.StartsWith("turing", StringComparison.Ordinal) ? Turing.Key : state.StartsWith("leila", StringComparison.Ordinal) ? Leila.Key : state.StartsWith("xmem", StringComparison.Ordinal) ? "xmem" : "nvidia";
        if (state.StartsWith("scarlett", StringComparison.Ordinal)) state = state.Length > 8 ? state[8..] : "scarlett";
        if (state.StartsWith("revictory", StringComparison.Ordinal)) state = state.Length > 9 ? state[9..] : "revictory";
        if (state.StartsWith("oldwolf", StringComparison.Ordinal)) state = state.Length > 7 ? state[7..] : "ready";
        if (state.StartsWith("belobug", StringComparison.Ordinal)) state = state.Length > 7 ? state[7..] : "ready";
        if (state.StartsWith("larpamd", StringComparison.Ordinal)) state = state.Length > 7 ? state[7..] : "ready";
        else if (state.StartsWith("larp", StringComparison.Ordinal)) state = state.Length > 4 ? state[4..] : "ready";
        if (state.StartsWith("sandbar", StringComparison.Ordinal)) state = state.Length > 7 ? state[7..] : "ready";
        if (state.StartsWith("minivi", StringComparison.Ordinal)) state = state.Length > 6 ? state[6..] : "ready";
        if (state.StartsWith("turing", StringComparison.Ordinal)) state = state.Length > 6 ? state[6..] : "ready";
        if (state.StartsWith("leila", StringComparison.Ordinal)) state = state.Length > 5 ? state[5..] : "ready";
        if (state.StartsWith("whipamd", StringComparison.Ordinal)) state = state.Length > 7 ? state[7..] : "ready";
        if (state.StartsWith("whipnv", StringComparison.Ordinal)) state = state.Length > 6 ? state[6..] : "ready";
        if (state.StartsWith("xmem", StringComparison.Ordinal)) state = state.Length > 4 ? state[4..] : "xmem";
        if (state.StartsWith("mandy", StringComparison.Ordinal)) state = state.Length > 5 ? state[5..] : "mandy";
        if (state.StartsWith("jaxenv", StringComparison.Ordinal)) state = state.Length > 6 ? state[6..] : "ready"; // "jaxenv", "jaxenvsettings"
        if (state is "foxhoundsettings" or "vamdsettings") state = "settings"; // o CONFIGURAR com o foxhound / VIctory AMD
        if (state == "vamdpreload") state = "preload";
        if (state is "foxhoundkeys" or "vamdkeys") state = "keys";
        if (state == "foxhoundprep") state = "prep"; // a tela TECLAS desses ports
        if (fox) state = state.Length > 7 ? state[7..] : "ready";
        if (amd) state = state.Length > 3 ? state[3..] : "ready";
        if (six) state = state.Length > 7 ? state[7..] : "ready";
        if (don) state = state.Length > 6 ? state[6..] : "ready";
        if (dar) state = state.Length > 6 ? state[6..] : "ready";
        // a página do port com números de exemplo (a prévia não fala com o servidor)
        _portHealth["nvidia"] = (0.062, 3104, "v2026.11.30.02"); _portHealth["amd"] = (0.131, 2292, "Wave 15 · 02110f1");
        _portHealth["sixmoon"] = (0.04, 1456, "v1.0.0"); _portHealth["coolfox"] = (0.51, 1350, null);
        _portHealth["foxhound"] = (0.11, 142, null); _portHealth["vamd"] = (0.022, 184, null); _portHealth["mandy"] = (0.09, 61, null); _portHealth[JaxeNvidia.Key] = (0.08, 9, null); _portHealth["scarlett"] = (0.07, 96, null); _portHealth["revictory"] = (0.15, 12, null); _portHealth[Leila.Key] = (0.05, 20, null); _portHealth[Donnie.Key] = (0.03, 24, null); _portHealth[Darner.Key] = (0.05, 38, null);
        _portPlayers["nvidia"] = 812; _portPlayers["amd"] = 540; _portPlayers["sixmoon"] = 395; _portPlayers["coolfox"] = 300; _portPlayers["foxhound"] = 61; _portPlayers["vamd"] = 70; _portPlayers["mandy"] = 22; _portPlayers[JaxeNvidia.Key] = 4; _portPlayers["scarlett"] = 31; _portPlayers["revictory"] = 6; _portPlayers[Leila.Key] = 9; _portPlayers[Donnie.Key] = 15; _portPlayers[Darner.Key] = 19;
        // como está em 01/12/2026: os repositórios do Victory NVIDIA e do ScarlettPort bloqueados, o do XEN apagado
        _origins["nvidia"] = (GitHub.RepoState.Blocked, null); _origins["scarlett"] = (GitHub.RepoState.Blocked, null); _origins["amd"] = (GitHub.RepoState.Gone, null);
        _myCompat = (_settings.Gpu, 41, 48);
        SortSidebarPorts();
        BuildSettingsPanel();
        _preloadRows.Clear();
        ApplyVendorUi();
        if (IsMandy || IsJaxeNv || IsLarpAny || IsWhipNv && IsWhiplashV2) RefreshPreloadStatus();
        GpuHint.IsVisible = true;
        GpuHint.Text = amd ? F("Sua placa: {0}", "AMD Radeon RX 7600") : F("Sua placa: {0}", "NVIDIA GeForce RTX 4070");
        var rel = IsWhiplash
            ? new ReleaseInfo(IsWhiplashV2 ? "v2.0.0" : "v2026.11.29-b1", (IsWhipNv ? "Whiplash NVIDIA" : "Whiplash AMD") + (IsWhiplashV2 ? " v2.0.0" : " 2026.11.29-b1"),
                "## Whiplash 2026.11.29-b1\n> Compilado pelo Launcher do Rafa a partir do código-fonte do Whiplash (torrent oficial, conferido peça por peça).",
                DateTimeOffset.Now, new ReleaseAsset(IsWhipNv ? "whiplash-nvidia-win64.zip" : "whiplash-amd-win64.zip", "", 0))
            : IsLeila
            ? new ReleaseInfo("v1.0.0", "Leila v1.0.0",
                "## O que mudou no Leila\n- A primeira versão: o launcher, o mod menu F4, os saves em JSON e os patches do motor",
                DateTimeOffset.Now, new ReleaseAsset("leila-win64.zip", "", 0))
            : IsOldWolf
            ? new ReleaseInfo("v0.2.9.1", "Old Wolf v0.2.9.1",
                "## O que mudou no Old Wolf\n- Objetos e veículos sem sumir (o espaço dos mesh shaders emulados maior)\n- Mod menu com mouse",
                DateTimeOffset.Now, new ReleaseAsset("oldwolf-win64.zip", "", 0))
            : IsBelobug
            ? new ReleaseInfo("v2026.11.26-4eb6cfd", "Belobug v2026.11.26-4eb6cfd",
                "## O que tem no Belobug\n- Teclado e mouse estilo GTA V de PC (opcional)\n- FSR 4.1.2 no PC, saindo em 4K",
                DateTimeOffset.Now, new ReleaseAsset("belobug-win64.zip", "", 0))
            : IsLarpAny
            ? new ReleaseInfo("v1.1.0", "larp v1.1.0",
                "## O que mudou no larp v1.1.0\n- Geração de quadros sem pegar a interface (DLSS-G e FSR)\n- Câmera no mouse 1:1 (opcional), mouse no mapa e primeira pessoa (F7)",
                DateTimeOffset.Now, new ReleaseAsset(IsLarpAmd ? "larp-v1.1.0-windows-amd-FULL.zip" : "larp-v1.1.0-windows-nvidia-FULL.zip", "", 0))
            : IsTuring
            ? new ReleaseInfo("v2026.12.02-a077160", "Turing v2026.12.02-a077160",
                "## O que mudou no Turing\n- test: query ops count as work, oracle switches gone with the oracle tests\n- Ajustes de 6 GB medidos na RTX 2060",
                DateTimeOffset.Now, new ReleaseAsset("turing-win64.zip", "", 0))
            : IsMiniVi
            ? new ReleaseInfo("v2026.12.04.10", "MiniVI v2026.12.04.10",
                "## O que mudou no MiniVI\n- Ray tracing por hardware sem limitar a memória nas placas grandes\n- Opções do play mantidas no reinício do F1",
                DateTimeOffset.Now, new ReleaseAsset("minivi-win64.zip", "", 0))
            : IsSandBar
            ? new ReleaseInfo("v0.3.1", "SandBar v0.3.1",
                "## O que mudou no SandBar\n- Series X com DLSS sem travar na abertura\n- Rostos que ficavam parados voltam a se mexer",
                DateTimeOffset.Now, new ReleaseAsset("sandbar-win64.zip", "", 0))
            : IsReVictory
            ? new ReleaseInfo("v2026.11.29-925ac0a", "ReVIctory v2026.11.29-925ac0a",
                "## O que mudou no ReVIctory\n- Ray tracing mais rápido (BVH numa área só, DXIL v11)\n- Menos trabalho do processador no renderizador\n- Controles novos no launcher dele",
                DateTimeOffset.Now, new ReleaseAsset("revictory-win64.zip", "", 0))
            : IsScarlett
            ? new ReleaseInfo("v0.6.0", "ScarlettPort v0.6.0",
                "## New in 0.6.0\n- Picture settings in the launcher\n- Engine rebased onto VIctory-NVIDIA: 16 to 17 fps standing\n- PlayStation 5 save import\n- Keyboard keys in prompts",
                DateTimeOffset.Now, new ReleaseAsset("ScarlettPort-v0.6.0-win64.zip", "", 0))
            : IsJaxeNv
            ? new ReleaseInfo("v2026.12.03.1", "jaxe v2026.12.03.1",
                "## jaxe v2026.12.03.1\n- Two packages now: jaxe-amd and jaxe-nvidia (DLSS, DLSS frame generation and Reflex on NVIDIA RTX, by toto)\n- F1 settings menu in the game",
                DateTimeOffset.Now, new ReleaseAsset("jaxe-nvidia-v2026.12.03.1.zip", "", 0))
            : IsMandy
            ? new ReleaseInfo("v2026.11.30-eec86d0", "mandy v2026.11.30-eec86d0",
                "## O que mudou no mandy\n- Launcher: a driver shader cache emptied since the last precompile is told by size too\n- Crossings: copies in the PC's memory are mended too\n- make_game: keep recovery copies until an install succeeds\n\n> Compilado pelo Launcher do Rafa a partir do commit `eec86d0` do mandy (Leonida Continued).",
                DateTimeOffset.Now, new ReleaseAsset("mandy-win64.zip", "", 0))
            : fox
            ? new ReleaseInfo("v2026.11.29.02", "cool_fox",
                "- Correções dos forks do VIctory\n- Texturas sem o maior nível em placas de 8 GB\n- Sem PowerShell nos scripts (falso positivo do Defender)",
                DateTimeOffset.Now, new ReleaseAsset("cool_fox-windows-x64.zip", "", 0))
            : dar
            ? new ReleaseInfo("v2026.12.01.02", "Darner v2026.12.01.02",
                "## Darner v2026.12.01.02\n- O projeto tem um nome novo: Darner (o programa agora é darner.exe)\n- PRELOAD SHADERS com janela própria e todos os pipelines das partidas anteriores\n- Nitidez NIS depois do DLSS (F1, desligada por padrão)",
                DateTimeOffset.Now, new ReleaseAsset("darner.exe", "", 0))
            : don
            ? new ReleaseInfo("v0.1.0", "Donnie v0.1.0",
                "## O que mudou no Donnie\n- A primeira versão: o sixmoon 1.1.7 com o nome novo, pelo Launcher do Rafa",
                DateTimeOffset.Now, new ReleaseAsset("donnie-0.1.0-windows.zip", "", 0))
            : six
            ? new ReleaseInfo("v0.1.7", "sixmoon",
                "- Geração de quadros dinâmica nas RTX 50\n- DLSS Ultra desempenho\n- Explicação dos modelos de DLSS no F1",
                DateTimeOffset.Now, new ReleaseAsset("sixmoon-0.1.7-windows.zip", "", 0))
            : amd
            ? new ReleaseInfo("Wave 13 · 30db75c", "RAZDA4A XEN",
                "- **Instant Launch (Skip Intro)**: opt-in checkbox skips startup boot videos cleanly without touching game files or in-game cutscenes.\n- **Live Shader Compilation Banner**: shows `COMPILING SHADERS: N LEFT` while pipelines compile.\n- **Honest Dual `NATIVE / FG` HUD**: native FPS and Frame Generation FPS side-by-side.",
                DateTimeOffset.Now, new ReleaseAsset("RAZDA4A-XEN.zip", "", 0))
            : new ReleaseInfo("v2026.11.28.01", "Victory NVIDIA",
                "## Novidades (exemplo)\n- Menu **F1** com mais opções\n- Correções na água\n- Ajustes de geração de quadros",
                DateTimeOffset.Now, new ReleaseAsset("victory.exe", "", 0));
        _latest = rel;
        ShowRelease(rel);
        PathHint.IsVisible = false;
        PathText.Foreground = Brushes.White;
        PathText.Text = @"D:\Jogos\MeuBuild";
        ShowOnline(new OnlineCounts(248, 97, new() { ["nvidia"] = (120, 50), ["amd"] = (80, 31), ["coolfox"] = (30, 10), ["sixmoon"] = (18, 6) }));
        CompatHint.Text = amd ? F("✓ {0} PCs com essa placa já jogaram · ~{1} FPS", 23, 34)
                              : F("✓ {0} PCs com essa placa já jogaram · ~{1} FPS", 41, 48) + F(" · {0} não abriram", 2);
        CompatHint.Foreground = new SolidColorBrush(Color.Parse("#993DDC97"));
        CompatHint.IsVisible = true;
        switch (state)
        {
            case "download":
                VersionInstalled.Text = "v2026.11.27.6";
                SetBusy("", false);
                Progress.Value = 62;
                StatusText.Text = "Baixando v2026.11.28.01  ·  6.9 de 11.1 MB  ·  8.4 MB/s";
                break;
            case "erro": // o botão com texto longo (TENTAR NOVAMENTE)
                SetError(T("Não foi possível conectar ao GitHub"), () => Task.CompletedTask);
                break;
            case "nogame":
                VersionInstalled.Text = _latest!.Tag;
                PathText.Text = "⚠ " + PathText.Text; PathText.Foreground = Yellow;
                SetStatus(T("Victory pronto. Falta só apontar a pasta com o seu dump do jogo."), Yellow);
                Progress.IsVisible = false;
                SetPrimary(T("ESCOLHER PASTA"), FolderIcon, null);
                break;
            case "settings":
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenSettings();
                break;
            case "pccheck" or "antesdejogar" or "aviso" or "recomendado":
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _pcItems = DemoPcItems();
                ShowPcCheckButton();
                if (state == "pccheck") OpenPcCheck(beforePlay: false);
                if (state == "antesdejogar") OpenPcCheck(beforePlay: true);
                if (state == "aviso")
                {
                    _versionAdvice = new VersionAdvice("v2026.11.29.05", 0.44, "v2026.11.29.04", 0.04);
                    ShowUpdateBanner();
                }
                if (state == "recomendado")
                {
                    _recommended = new RecommendedConfig(PortKey, "console=series-s · resolução (S)=540 · DLSS=performance · FG=2", 65, 7,
                        new() { ["VICTORY_MENU_CONSOLE"] = "series-s", ["VICTORY_MENU_S_RES"] = "540", ["VICTORY_MENU_DLSS"] = "performance", ["VICTORY_MENU_FRAMEGEN"] = "2" });
                    BuildSettingsPanel();
                    OpenSettings();
                }
                break;
            case "preload":
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _preloadRunning = true;
                _preloadStarted = DateTime.Now.AddMinutes(-4).AddSeconds(-12);
                OpenPreload();
                var demo = IsScarlett // "scarlettpreload": a etapa 1 com a porcentagem de verdade da engine dele
                    ? new PreloadState { Stage = PreloadStage.Shaders, Count = 18000, ShaderPct = 41 }
                    : new PreloadState { Stage = PreloadStage.Pipelines, Count = 1000, Total = 2500 };
                if (!IsScarlett) demo.Done[PreloadStage.Shaders] = "5321";
                ShowPreloadState(demo);
                UpdatePreloadButtons();
                TickPreload();
                PreloadNote.Foreground = Yellow;
                PreloadNote.Text = T("Pode demorar. Dá para esconder esta janela; só não dá para jogar até terminar.");
                break;
            case "update":
            case "updatevictory":
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                if (state == "update")
                    _launcherNew = new LauncherRelease(new Version(3, 1, 0), "launcher-v3.1.0", new ReleaseAsset("LauncherDoRafa.exe", "", 0));
                else
                {
                    _victoryNew = rel with { Tag = "v2026.11.29.01" };
                    _settings.SetInstalled(@"D:\Jogos\MeuBuild", new InstallRecord { Tag = "v2026.11.28.01" }, "nvidia");
                }
                ShowUpdateBanner();
                if (state == "updatevictory") UpdateBannerText.Text = F("Você está na {0}. Veja as novidades ao lado.", "v2026.11.28.01");
                if (state == "updatevictory")
                {
                    // a linha VICTORY com uma versão nova (a nova embaixo da instalada, sem passar por cima do botão)
                    VersionInstalled.Text = "v2026.11.29.05";
                    VersionLatest.Text = F("→ {0} disponível", "v2026.11.30.01");
                    VersionLatest.IsVisible = true;
                }
                break;
            case "language":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                if (LanguageBtn.Flyout is Flyout { Content: Border open })
                {
                    open.HorizontalAlignment = HorizontalAlignment.Right;
                    open.VerticalAlignment = VerticalAlignment.Top;
                    open.Margin = new Thickness(0, 40, 92, 0);
                    ((Grid)((Border)Content!).Child!).Children.Add(open);
                }
                break;
            case "shadersstale":
                VersionInstalled.Text = "v2026.11.29.01";
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                PreloadStatus.Text = T("Victory novo: refazer");
                PreloadStatus.Foreground = Yellow;
                UpdateBannerTitle.Text = T("Vale pré-compilar os shaders de novo");
                UpdateBannerText.Text = F("O Victory foi para a {0}. Refaz só o que mudou.", "v2026.11.29.01");
                UpdateBannerBtn.Content = T("PRÉ-COMPILAR");
                UpdateBanner.IsVisible = true;
                break;
            case "notice":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                ShowNotice();
                break;
            case "persa": // as boas-vindas em persa (com LAUNCHERDORAFA_LANG=fa)
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _demoPersianWelcome = true;
                ShowPersianWelcomeOnce();
                break;
            case "easteregg":
                VersionInstalled.Text = F("{0} · a mais recente ✓", _latest!.Tag);
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                if (_eggBitmap is not null) { EasterEggBox.IsVisible = true; SetEasterEggAt(2.25); }
                break;
            case "versions":
                VersionInstalled.Text = F("{0} · fixada 📌", "v2026.11.29.01");
                SetStatus(F("Tudo certo! Fixado na {0} (para voltar à mais recente: VERSÕES).", "v2026.11.29.01"), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _settings.PinnedVersion[_settings.Gpu] = "v2026.11.29.01";
                if (HasFolder) _settings.SetInstalled(_settings.GamePath, new InstallRecord { Tag = "v2026.11.29.01" }, _settings.Gpu);
                VersionsTitle.Text = F("VERSÕES DO {0}", EngineName.ToUpperInvariant());
                VersionsSub.Text = T("Uma versão nova não abriu o jogo? Escolha uma anterior: o launcher instala essa e não troca sozinho até você voltar para a mais recente.");
                VersionsLatestBtn.IsVisible = true;
                VersionsNote.Text = F("Fixada na {0}.", "v2026.11.29.01");
                if (IsAmd)
                {
                    var pin = "Wave 14 · f4d804c";
                    _settings.PinnedVersion["amd"] = pin;
                    if (HasFolder) _settings.SetInstalled(_settings.GamePath, new InstallRecord { Tag = pin }, "amd");
                    VersionInstalled.Text = F("{0} · fixada 📌", pin);
                    VersionsSub.Text = T("Uma wave nova não abriu o jogo? Escolha uma anterior: o launcher instala essa e não troca sozinho até você voltar para a mais recente.");
                    VersionsNote.Text = F("Fixada na {0}.", pin);
                    ShowVersionList([
                        new("Wave 15 · 02110f1", DateTimeOffset.Now.AddHours(-2), true, true),
                        new(pin, DateTimeOffset.Now.AddHours(-14), false, true),
                        new("Wave 13 · 30db75c", DateTimeOffset.Now.AddHours(-30), false, true),
                        new("Wave 11 · 0741bed", DateTimeOffset.Now.AddHours(-36), false, true),
                        new("Wave 7 · a882361", DateTimeOffset.Now.AddHours(-40), false, true),
                    ]);
                    VersionsOverlay.IsVisible = true;
                    break;
                }
                ShowVersionList([
                    new("v2026.11.29.04", DateTimeOffset.Now.AddHours(-1), true, false),
                    new("v2026.11.29.03", DateTimeOffset.Now.AddHours(-3), true, true),
                    new("v2026.11.29.02", DateTimeOffset.Now.AddHours(-5), true, true),
                    new("v2026.11.29.01", DateTimeOffset.Now.AddHours(-9), true, true),
                    new("v2026.11.28.03", DateTimeOffset.Now.AddHours(-30), false, true),
                    new("v2026.11.28.01", DateTimeOffset.Now.AddHours(-40), true, true),
                ]);
                VersionsOverlay.IsVisible = true;
                break;
            case "whatsnew":
                VersionInstalled.Text = F("{0} · a mais recente ✓", _latest!.Tag);
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenWhatsNew(Changelog.All().Take(1).ToList(), updated: true);
                break;
            case "modversion":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _modVersion = new ModVersionAdvice(PortKey, "v2026.11.30.02", 0.047, 516, 0.101, 544);
                if (!ShowModVersionAdvice())
                {   // a prévia não tem versão instalada: os mesmos textos
                    ModVersionText.Text = F("Pelos dados de quem joga pelo launcher, o mod menu está mais estável na {0}: o jogo caiu ou não abriu em {1} das partidas ({2} partidas nos últimos 14 dias).", "v2026.11.30.02", "4.7%", "516");
                    ModVersionMine.Text = F("Na sua ({0}): {1} das partidas.", "v2026.11.30.01", "10%");
                    ModVersionUseBtn.Content = F("USAR A {0} E JOGAR", "v2026.11.30.02");
                    ModVersionOverlay.IsVisible = true;
                }
                break;
            case "streamline":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                StreamlineTip.IsVisible = true;
                break;
            case "prep": // "foxhoundprep": o PRÉ-COMPILAR do foxhound com o progresso lido do log dele (um log de exemplo)
                Directory.CreateDirectory(Foxhound.LogDir);
                File.WriteAllText(Foxhound.PrepareLog, "> victory.exe shaders \"D:\\Jogos\"\n25758 shaders in the cache, 0 do not translate, 212 s\n> victory.exe warm\n3412 pipelines known, 0 made before; 3412 to make, 8 processes\n1286 of 3412, 95 s\n");
                VersionInstalled.Text = _latest!.Tag;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                WatchExternalPrep(Process.Start(new ProcessStartInfo("sleep", "20") { UseShellExecute = false }));
                break;
            case "terminal" or "precompilando" or "terminalexpandido": // o banner no modo terminal: abrindo o jogo, ou o PRÉ-COMPILAR na barra de baixo
            {
                var expanded = state == "terminalexpandido";
                if (expanded) state = "terminal";
                var demoLog = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rafa-demo-{state}.log");
                File.WriteAllText(demoLog, state == "terminal"
                    ? "victory 2026.11.28.01 (diag)\ncard           NVIDIA GeForce RTX 4070, 12 GB, driver 571.96\ntitle          7952987A, storage 512 MB\nshaders        25758 in the cache\npipelines      3412 known, 3412 made before\nconsole        series-x, 2560x1440, DLSS quality, frame generation 2x\nwindow         2560x1440 fullscreen\nPress F1 for settings, F3 for the panel.\nloading        streaming 214 files\nframe 120      16.4 ms  61 fps\n"
                    : "> victory.exe shaders \"D:\\Jogos\\MeuBuild\"\n4000 shaders in the cache, 37 s\n8000 shaders in the cache, 71 s\n12000 shaders in the cache, 108 s\n16000 shaders in the cache, 142 s\n");
                VersionInstalled.Text = _latest!.Tag;
                SetPrimary(T("CARREGANDO..."), PlayIcon, null, enabled: false);
                if (state == "terminal") { SetBusy(T("Abrindo o jogo..."), true); }
                else
                {
                    _preloadRunning = true;
                    _preloadStarted = DateTime.Now.AddMinutes(-2);
                    ShowPreloadInMain(new PreloadState { Stage = PreloadStage.Shaders, Count = 16000 });
                }
                StartConsole(PortKey, state == "terminal" ? T("JOGAR") : T("PRÉ-COMPILAR"), [demoLog]);
                // a prévia mostra o quadro final (sem a transição)
                _cardsAnim++;
                _terminalExpanded = expanded;
                InfoCards.IsVisible = !expanded; InfoCards.Height = CardsHeight; InfoCards.Opacity = 1; InfoCards.Margin = new Thickness(0, 12, 0, 0);
                ConsoleExpandBtn.Content = expanded ? T("⤡ RECOLHER") : T("⤢ EXPANDIR");
                Avalonia.Threading.Dispatcher.UIThread.Post(FitConsoleHeight, Avalonia.Threading.DispatcherPriority.Loaded);
                break;
            }
            case "lastsession" or "aftercrash" or "rollback" or "trust" or "saveguard":
                DemoAfterGame(state);
                break;
            case "portsave":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                ShowPortSaveTip(new PortSave("sixmoon", "", DateTime.Now.AddHours(-3)), noSaveHere: false);
                break;
            case "readytip":
                VersionInstalled.Text = F("{0} · a mais recente ✓", _latest!.Tag);
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                ReadySaveTip.IsVisible = true;
                break;
            case "install":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenInstall(firstTime: true);
                break;
            case "folders":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenFolders();
                break;
            case "reports":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoReports(Environment.GetEnvironmentVariable("LAUNCHERDORAFA_REPORTS") is { } f && File.Exists(f) ? File.ReadAllText(f)
                    : """{"totals":{"sessions":0,"failed":0,"pcs":0},"issues":[]}""");
                break;
            case "reportar" or "meusreports":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoReportProblem(state == "meusreports");
                break;
            case "saves":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenSaves();
                break;
            case "keys": // "amdkeys": as teclas fixas do XEN
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenBindings();
                break;
            case "intro":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                IntroOverlay.IsVisible = true;
                SetIntroAt(Environment.GetEnvironmentVariable("LAUNCHERDORAFA_INTRO_T") is { } it && double.TryParse(it, System.Globalization.CultureInfo.InvariantCulture, out var itv) ? itv : 1.55); // um instante do meio (com o vermelho do giroflex aceso): logo assentada, nome entrando, barra crescendo
                break;
            case "donnielibrary": // a biblioteca com o Donnie no "continuar jogando" (o banner dele de fundo)
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoLibrary(false);
                break;
            case "librarypasta": // a biblioteca com o botão de texto longo (ESCOLHER PASTA)
                SetStatus(T("Selecione a pasta do jogo: o Victory fica numa pasta dentro dela."), Yellow);
                Progress.IsVisible = false;
                SetPrimary(T("ESCOLHER PASTA"), FolderIcon, null);
                DemoLibrary(false);
                break;
            case "library" or "librarymin":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoLibrary(state == "librarymin");
                break;
            case "donate" or "donatepaypal":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoDonate(state == "donatepaypal"); // donatepaypal: a caixinha com Pix e PayPal (em inglês, abre no PayPal)
                break;
            case "donatenudge":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _donateMethodsKnown = _donatePayPal = true;
                ShowDonateNudge(3357, 5000);
                break;
            case "starsnag":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _settings.StarsNagDone = false;
                DemoStarsNag();
                break;
            case "starsamigo": // quem já deu estrela: o pedido para indicar um amigo
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _settings.StarsNagDone = true;
                DemoStarsNag();
                break;
            case "muralmenu" or "muralmenumin":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoMuralBadge(state == "muralmenumin");
                break;
            case "videos" or "videosenviar" or "videosvazio":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoVideos(state == "videosenviar", state == "videosvazio");
                break;
            case "videoplayer" or "videoplayermeio":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoVideos();
                // depois de a página rolar até os vídeos
                Avalonia.Threading.Dispatcher.UIThread.Post(() => DemoVideoPlayer(state == "videoplayer" ? 1 : 0.3), Avalonia.Threading.DispatcherPriority.Background);
                break;
            case "mural":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                DemoMural();
                break;
            case "stars":
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                _starTimer?.Stop();
                SetStarsAt(1.4, hover: false); // as 6 acesas
                StarsCount.Text = "73"; StarsCount.IsVisible = true;
                break;
            case "bindings":
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenSettings();
                OpenBindings();
                break;
            case "shortcuts":
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                OpenShortcuts(firstTime: true);
                break;
            case "mods":
            case "modsdl":
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                ModsBtn.IsVisible = true;
                if (state == "mods")
                {
                    ModsList.Children.Clear();
                    foreach (var (n, i) in new[] { ("Presente de Natal 2026", "8.42 GB  ·  214 arquivos") })
                        ModsList.Children.Add(new Border
                        {
                            Background = new SolidColorBrush(Color.Parse("#14FFFFFF")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8),
                            Child = new StackPanel { Spacing = 2, Children = {
                                new TextBlock { Text = n, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
                                new TextBlock { Text = i, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#A6FFFFFF")) } } }
                        });
                    _modsPath = @"D:\Jogos\MeuBuild";
                    RefreshModsPath();
                    ModsPathNote.Text = "Pasta do jogo. Os arquivos vão direto para dentro dela.";
                    ShowModsPanel(progress: false);
                }
                else
                {
                    ModsBadge.IsVisible = false;
                    ModsBtnText.IsVisible = true;
                    ModsBtnText.Text = "37%";
                    ModsDlName.Text = "Presente de Natal 2026"; ModsDlTitle.Text = "BAIXANDO O PRESENTE";
                    ModsDlState.Text = "Baixando";
                    ModsDlBar.IsIndeterminate = false; ModsDlBar.Value = 37.4; ModsDlPercent.Text = "37.4%";
                    ModsStatDone.Text = "3.15 GB de 8.42 GB"; ModsStatDown.Text = "12.6 MB/s"; ModsStatEta.Text = "7min 08s";
                    ModsStatElapsed.Text = "4min 31s"; ModsStatPeers.Text = "23 seeds · 9 peers"; ModsStatUp.Text = "640 KB/s";
                    ModsStatSession.Text = "3.15 GB"; ModsStatItem.Text = "1 de 2";
                    ModsDlPath.Text = @"D:\Jogos\MeuBuild";
                    var fs = new[] { ("textures/vehicles.rpf", 3221225472L, 100.0), ("textures/peds.rpf", 2147483648L, 41.0), ("textures/world.rpf", 2684354560L, 0.0), ("readme.txt", 2048L, 100.0) };
                    var st = new TorrentStatus { HasMetadata = true, Percent = 37, Name = "Presente de Natal 2026", State = "Baixando",
                        Files = fs.Select(f => new TorrentFileProgress(f.Item1, f.Item2, f.Item3)).ToList() };
                    _modsTask = new TaskCompletionSource().Task; ShowModsStatus(st);
                    ModsDlState.Text = "Baixando"; ModsStatDone.Text = "3.15 GB de 8.42 GB"; ModsStatDown.Text = "12.6 MB/s"; ModsStatUp.Text = "640 KB/s";
                    ModsStatEta.Text = "7min 08s"; ModsStatElapsed.Text = "4min 31s"; ModsStatPeers.Text = "23 seeds · 9 peers";
                    ModsStatSession.Text = "3.15 GB"; ModsStatItem.Text = "1 de 1"; ModsDlPercent.Text = "37.4%"; ModsBtnText.Text = "37%";
                    _modsTask = null;
                    ShowModsPanel(progress: true);
                }
                ModsOverlay.IsVisible = true;
                break;
            case "folder":
                PathText.Text = "Nenhuma pasta selecionada";
                PathText.Foreground = new SolidColorBrush(Color.Parse("#80FFFFFF"));
                VersionInstalled.Text = "—";
                SetNeedFolder();
                break;
            default:
                VersionInstalled.Text = _latest!.Tag;
                SetStatus(T("Tudo certo! Você já está na versão mais recente."), Green);
                Progress.IsVisible = false;
                SetPrimary(T("JOGAR"), PlayIcon, null);
                break;
        }
    }
}
