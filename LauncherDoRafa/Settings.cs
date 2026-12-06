using System.Text.Json;

namespace LauncherDoRafa;

public sealed class InstallRecord
{
    public string Tag { get; set; } = "";
    /// <summary>Executável instalado, relativo à pasta do jogo.</summary>
    public string Exe { get; set; } = "";
    /// <summary>Tamanho do arquivo baixado (para detectar se foi trocado/corrompido).</summary>
    public long Size { get; set; }
    /// <summary>A versão que estava antes desta (para o VOLTAR PARA A ANTERIOR). Vazio = primeira instalação.</summary>
    public string Previous { get; set; } = "";
    /// <summary>Quando esta versão foi instalada (a queda logo depois de trocar oferece voltar).</summary>
    public DateTime? When { get; set; }
}

/// <summary>Uma partida, guardada só no PC (SUA ÚLTIMA PARTIDA e a comparação entre versões).</summary>
public sealed class SessionLog
{
    public string Port { get; set; } = "";
    public string Version { get; set; } = "";
    public DateTime When { get; set; }
    public double Minutes { get; set; }
    /// <summary>FPS médio e o mínimo típico (os 10% piores) em jogo; null = não deu para medir.</summary>
    public double? Avg { get; set; }
    public double? Low { get; set; }
    /// <summary>"ok", "caiu" ou "nao_abriu".</summary>
    public string Result { get; set; } = "ok";
    public string? Known { get; set; }
}

public sealed class TorrentFileRecord
{
    /// <summary>Relativo à pasta do jogo.</summary>
    public string Path { get; set; } = "";
    public long Size { get; set; }
}

/// <summary>Um torrent da pasta Extras que começou (ou terminou) de baixar.</summary>
public sealed class TorrentRecord
{
    public string Name { get; set; } = "";
    /// <summary>Pasta escolhida para salvar.</summary>
    public string SavePath { get; set; } = "";
    public bool Complete { get; set; }
    /// <summary>Relativos à SavePath (preenchido quando termina).</summary>
    public List<TorrentFileRecord> Files { get; set; } = [];
}

public sealed class PreloadRecord
{
    /// <summary>Versão do Victory (tag) com que os shaders foram pré-compilados.</summary>
    public string Tag { get; set; } = "";
    public DateTimeOffset When { get; set; }
    public long Shaders { get; set; }
    /// <summary>Placa e driver de vídeo da pré-compilação (GpuInfo.Current). Vazio nas feitas antes deste campo.</summary>
    public string Gpu { get; set; } = "";
    /// <summary>
    /// Os shaders foram feitos, mas ainda não tinha pipelines anotados para montar (nunca jogou por este port, ou por esta
    /// versão): os pipelines vêm depois de jogar. Não força o preparar antes de cada JOGAR por isso.
    /// </summary>
    public bool PipelinesPending { get; set; }
}

/// <summary>Preferências de cada usuário, salvas em %APPDATA%\LauncherDoRafa\settings.json (migra do VictoryLauncher antigo).</summary>
public sealed class Settings
{
    /// <summary>Headless previews use disposable preferences and never read/write the user's settings.</summary>
    public static bool PreviewMode { get; set; }
    public string GamePath { get; set; } = "";
    public Dictionary<string, InstallRecord> Installed { get; set; } = new();
    /// <summary>"nvidia" (Victory NVIDIA), "amd" (RAZDA4A XEN) ou "sixmoon". Vazio = ainda não escolheu (o launcher sugere pela placa).</summary>
    public string Gpu { get; set; } = "";
    /// <summary>RAZDA4A XEN instalado em cada pasta do jogo (separado do Victory: os dois podem estar na mesma pasta).</summary>
    public Dictionary<string, InstallRecord> InstalledAmd { get; set; } = new();
    /// <summary>sixmoon instalado em cada pasta do jogo (fica em &lt;pasta do jogo&gt;\sixmoon).</summary>
    public Dictionary<string, InstallRecord> InstalledSixmoon { get; set; } = new();
    /// <summary>Donnie instalado em cada pasta do jogo (fica em &lt;pasta do jogo&gt;\donnie).</summary>
    public Dictionary<string, InstallRecord> InstalledDonnie { get; set; } = new();
    /// <summary>O Donnie AMD (Donnie.AmdKey) instalado em cada pasta do jogo.</summary>
    public Dictionary<string, InstallRecord> InstalledDonnieAmd { get; set; } = new();
    /// <summary>Darner instalado em cada pasta do jogo (fica em &lt;pasta do jogo&gt;\darner).</summary>
    public Dictionary<string, InstallRecord> InstalledDarner { get; set; } = new();
    /// <summary>cool_fox instalado em cada pasta do jogo (fica em &lt;pasta do jogo&gt;\cool_fox).</summary>
    public Dictionary<string, InstallRecord> InstalledCoolFox { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledFoxhound { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledVamd { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledMandy { get; set; } = new();
    /// <summary>jaxe NVIDIA (JaxeNvidia.Key) instalado em cada pasta do jogo (fica em &lt;pasta do jogo&gt;\jaxe-nvidia).</summary>
    public Dictionary<string, InstallRecord> InstalledJaxeNv { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledScarlett { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledReVictory { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledOldWolf { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledBelobug { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledLarp { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledLarpAmd { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledSandBar { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledMiniVi { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledTuring { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledLeila { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledXmem { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledWhipAmd { get; set; } = new();
    public Dictionary<string, InstallRecord> InstalledWhipNv { get; set; } = new();
    /// <summary>Opções do Whiplash AMD escolhidas na ⚙ (WA_*, viram as VICTORY_* e o --console da partida; vazio = o padrão da equipe).</summary>
    public Dictionary<string, string> WhipAmdOptions { get; set; } = new();
    public Dictionary<string, string> WhipAmdV2Options { get; set; } = new();
    public Dictionary<string, string> WhipNvV2Options { get; set; } = new();
    /// <summary>Os extras do painel que o launcher pôs na pasta do jogo (caminho completo em minúsculas → SHA-256): só esses ele troca.</summary>
    public Dictionary<string, string> ServerExtrasInstalled { get; set; } = new();
    /// <summary>Opções do VIctory xmem escolhidas na ⚙ (viram VAR=valor no run.sh dele; vazio = o padrão dele).</summary>
    public Dictionary<string, string> XmemOptions { get; set; } = new();
    /// <summary>Opções do ReVIctory escolhidas na ⚙ (REV_*, viram as VICTORY_* da partida; vazio = o padrão dele).</summary>
    public Dictionary<string, string> ReVictoryOptions { get; set; } = new();

    /// <summary>Opções do Old Wolf escolhidas na ⚙ (OW_*, viram as VICTORY_* da partida; vazio = o padrão dele).</summary>
    public Dictionary<string, string> OldWolfOptions { get; set; } = new();
    public Dictionary<string, string> BelobugOptions { get; set; } = new();
    public Dictionary<string, string> LarpOptions { get; set; } = new();
    public Dictionary<string, string> LarpAmdOptions { get; set; } = new();
    /// <summary>O shader heap (MB) que o larp já gravou no driver da NVIDIA com a permissão do usuário. 0 = nenhum.</summary>
    public int LarpHeapApplied { get; set; }
    /// <summary>O shader heap que o usuário recusou no pedido do Windows: não pergunta de novo até a opção mudar.</summary>
    public int LarpHeapDeclined { get; set; }
    /// <summary>Uma partida do larp NVIDIA caiu sem memória: o automático passa a abrir sem o shader de sombra pesado.</summary>
    public bool LarpShadowOom { get; set; }
    /// <summary>As duas opções do Turing que são só do launcher (TURING_*: os ajustes de 6 GB e os gráficos do jogo; vazio = automático).</summary>
    public Dictionary<string, string> TuringOptions { get; set; } = new();
    /// <summary>Opções do Leila escolhidas na ⚙ (LEILA_*, viram as VICTORY_* e o settings.xml da partida; vazio = o padrão dele).</summary>
    public Dictionary<string, string> LeilaOptions { get; set; } = new();
    /// <summary>Opções do ScarlettPort escolhidas na ⚙ (SCARLETT_*, viram parâmetros do "play" da engine; vazio = o padrão).</summary>
    public Dictionary<string, string> ScarlettOptions { get; set; } = new();
    /// <summary>Opções do mandy escolhidas na ⚙ (MANDY_*, viram parâmetros do script dele; vazio = o padrão).</summary>
    public Dictionary<string, string> MandyOptions { get; set; } = new();
    /// <summary>Opções do jaxe NVIDIA escolhidas na ⚙ (JNV_*, viram parâmetros e variáveis do play-nvidia.ps1; vazio = o padrão).</summary>
    public Dictionary<string, string> JaxeNvOptions { get; set; } = new();
    /// <summary>Perfil do cool_fox: "auto" (pela placa), "default", "amd", "4gb" ou "16gb" (o "rtx5070ti" antigo vale como "16gb").</summary>
    public string CoolFoxProfile { get; set; } = "auto";
    /// <summary>Opções do cool_fox escolhidas na ⚙ (VICTORY_*; vazio = a do perfil).</summary>
    public Dictionary<string, string> CoolFoxOptions { get; set; } = new();
    /// <summary>
    /// Versão fixada na tela VERSÕES, por port ("nvidia", "sixmoon", "coolfox"): o launcher instala essa e não troca
    /// sozinho pela mais nova. Sem entrada = sempre a mais recente.
    /// </summary>
    public Dictionary<string, string> PinnedVersion { get; set; } = new();
    /// <summary>Escolhas do CONFIGURAR do AMD (XEN_* e VICTORY_*). Ficam aqui e são escritas na pasta do XEN.</summary>
    public Dictionary<string, string> XenOptions { get; set; } = new();
    /// <summary>Já perguntamos sobre os atalhos (área de trabalho / Menu Iniciar)? Pergunta uma vez só.</summary>
    public bool ShortcutsAsked { get; set; }
    /// <summary>VIctory AMD: a v3.1.10/v3.1.11 já pôs uma vez Qualidade e detalhe Alto (a "imagem de antes", desfeita).</summary>
    public bool VamdLookRestored { get; set; }
    /// <summary>VIctory AMD: já desfez uma vez o Qualidade/Alto da v3.1.10 (VamdSettings.UndoRestoredLook).</summary>
    public bool VamdLookUndone { get; set; }
    /// <summary>
    /// Vídeos dos ports: o id do último Pix de R$ 1 gerado em cada port, até o vídeo chegar no servidor. Se a pessoa paga
    /// e o envio falha (ou o launcher fecha antes), o próximo envio confere esse Pix e usa ele, sem cobrar outro.
    /// </summary>
    public Dictionary<string, string> VideoPix { get; set; } = new();
    /// <summary>Mostra a introdução animada ao abrir.</summary>
    public bool IntroEnabled { get; set; } = true;
    /// <summary>Última versão do launcher aberta (para mostrar "O QUE MUDOU" uma vez a cada versão nova).</summary>
    public string LastVersionSeen { get; set; } = "";
    /// <summary>A sirene na introdução ao abrir.</summary>
    public bool IntroSound { get; set; } = true;
    /// <summary>Já viu o aviso da primeira abertura (versão de teste, sem garantia, jogo próprio)?</summary>
    public bool NoticeSeen { get; set; }
    /// <summary>Já viu as boas-vindas em persa (aparecem uma vez, para quem usa o launcher em فارسی).</summary>
    public bool PersianWelcomeSeen { get; set; }
    /// <summary>
    /// Antigo: a pasta dos saves escolhida à mão valia para todos os ports (trocar de port continuava usando a do
    /// outro). Ao abrir, vai para SaveSourceDirs, no port a que a pasta pertence, e fica vazio.
    /// </summary>
    public string SaveSourceDir { get; set; } = "";
    /// <summary>Pasta dos saves escolhida à mão, por port ("nvidia", "amd", "sixmoon"). Sem valor = a que o launcher acha.</summary>
    public Dictionary<string, string> SaveSourceDirs { get; set; } = new();

    public string CustomSaveDir(string port) => SaveSourceDirs.GetValueOrDefault(port, "");

    public void SetCustomSaveDir(string port, string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) SaveSourceDirs.Remove(port);
        else SaveSourceDirs[port] = dir;
    }

    /// <summary>Passa a escolha antiga (de todos os ports) para o port dono da pasta.</summary>
    public void MigrateSaveSourceDir(string sixmoonHome)
    {
        if (SaveSourceDir.Length == 0) return;
        var dir = SaveSourceDir;
        var port = dir.Contains("RAZDA4A-XEN", StringComparison.OrdinalIgnoreCase) ? "amd"
            : sixmoonHome.Length > 0 && dir.StartsWith(sixmoonHome, StringComparison.OrdinalIgnoreCase) ? "sixmoon"
            : "nvidia";
        SaveSourceDirs.TryAdd(port, dir);
        SaveSourceDir = "";
        Save();
    }
    /// <summary>Onde guardar os backups dos saves ("" = Documentos\Launcher do Rafa\Backups de saves).</summary>
    public string SaveBackupDir { get; set; } = "";
    /// <summary>Backup automático dos saves ao clicar em JOGAR (guarda os 10 últimos).</summary>
    public bool AutoSaveBackup { get; set; } = true;
    /// <summary>Idioma do launcher: "" = automático (o do Windows), ou pt, en, es, ru.</summary>
    public string Language { get; set; } = "";
    /// <summary>O launcher desligou o mouse e teclado (VICTORY_MNK) porque tinha controle de Xbox: liga de volta sem controle.</summary>
    public bool MnkSuspended { get; set; }
    /// <summary>
    /// O mesmo para o sixmoon (SIXMOON_MNK no sixmoon-settings.txt): no 1.x, com o mouse e teclado ligado, o controle de
    /// Xbox só mexe no F1 e o jogo não recebe nada dele. Liga de volta quando não tiver controle.
    /// </summary>
    public bool SixmoonMnkSuspended { get; set; }
    /// <summary>O mesmo para o Donnie (DONNIE_MNK no donnie-settings.txt), separado do sixmoon.</summary>
    public bool DonnieMnkSuspended { get; set; }

    /// <summary>
    /// O Donnie escolhido na troca NVIDIA / AMD da página dele: "nvidia", "amd", ou "" (pela placa do PC). O botão do
    /// Donnie na lista abre este.
    /// </summary>
    public string DonnieFlavor { get; set; } = "";
    /// <summary>Pré-compilação de shaders: pasta do jogo -> com qual versão do Victory foi feita.</summary>
    public Dictionary<string, PreloadRecord> Preloads { get; set; } = new();
    /// <summary>A lista de ports da esquerda: "" todos, "nvidia" ou "amd" (só os dessa placa e os que valem para as duas).</summary>
    public string SidebarVendor { get; set; } = "";

    /// <summary>ARQUIVADOS aberto na lista lateral e na biblioteca (começa recolhido).</summary>
    public bool SidebarMoreOpen { get; set; }

    /// <summary>
    /// Ports que a pessoa arquivou (botão direito > Arquivar): ficam em ARQUIVADOS; todos os outros, em PRINCIPAIS. O
    /// nome é o de antes (os mandados para MAIS PORTS), para quem já tinha mandado algum continuar com ele arquivado.
    /// </summary>
    public List<string> SidebarUnpinned { get; set; } = new();

    /// <summary>
    /// O launcher já fixou o foxhound na v0.8.2 por falta do perfil do título (uma vez só: se a pessoa voltar a atualizar
    /// sozinho em VERSÕES ou escolher outra versão, fica a escolha dela).
    /// </summary>
    public bool FoxhoundNoProfilePinned { get; set; }

    /// <summary>O BLAKE3 do executável do jogo (o perfil do foxhound nomeia o executável por ele) e o tamanho|data do
    /// arquivo quando foi calculado: só recalcula se o arquivo mudar.</summary>
    public string? FoxhoundExeBlake3 { get; set; }
    public string? FoxhoundExeStamp { get; set; }
    /// <summary>
    /// O "preparar antes de jogar" já foi pedido para esta pasta e port ("versão|placas e drivers"): uma vez só por
    /// versão e driver, mesmo que tenha dado erro ou sido parado (sem isso, voltava a cada JOGAR).
    /// </summary>
    public Dictionary<string, string> PreloadAsked { get; set; } = new();
    /// <summary>Torrents da pasta Extras: infohash -> onde salvou e o que baixou.</summary>
    public Dictionary<string, TorrentRecord> Torrents { get; set; } = new();
    /// <summary>Torrents que a pessoa marcou "não perguntar de novo" (continua dando para baixar pelo botão lá em cima).</summary>
    public HashSet<string> TorrentsDismissed { get; set; } = new();
    /// <summary>Onde o Launcher do Rafa foi instalado (o .exe, os dados dos ports e os backups). "" = não instalado.</summary>
    public string InstallDir { get; set; } = "";
    /// <summary>Já mostramos a tela "onde instalar"? Mostra uma vez só (depois, pelo PASTAS).</summary>
    public bool InstallAsked { get; set; }
    /// <summary>Pasta de dados escolhida para o Victory ("nvidia") e o sixmoon ("sixmoon"); sem valor = %LOCALAPPDATA%.</summary>
    public Dictionary<string, string> PortHomes { get; set; } = new();
    /// <summary>Depois do JOGAR: o launcher fica perto do relógio e volta quando o jogo fecha (false = fecha de vez).</summary>
    public bool ReturnAfterGame { get; set; } = true;
    /// <summary>A pessoa fechou o atalho do save pronto perto do JOGAR (o save continua no Backup dos saves).</summary>
    public bool ReadySaveTipHidden { get; set; }
    /// <summary>Mandar os erros e quedas (com o fim do log) para o canal de erros no Discord (ErrorReports). Desliga em PASTAS.</summary>
    public bool SendErrorReports { get; set; } = true;
    /// <summary>"beta": o visual novo (a versão beta do launcher); vazio: o clássico (a estável). Escolhido em PASTAS.</summary>
    public string LauncherChannel { get; set; } = "";
    /// <summary>Código anônimo desta instalação para o contador de online (sorteado; não diz nada sobre a pessoa ou o PC).</summary>
    public string InstallId { get; set; } = "";
    /// <summary>O que fazer sobre o problema da última partida (um erro conhecido), para mostrar ao abrir. Vazio = nada.</summary>
    public string PendingTip { get; set; } = "";
    /// <summary>A release do mod menu instalada (ModMenu): uma mais nova é baixada no próximo JOGAR COM MOD MENU.</summary>
    public string ModMenuTag { get; set; } = "";
    /// <summary>A chavinha do MOD MENU (visual novo): ligada, o JOGAR abre com o mod menu.</summary>
    public bool ModMenuOn { get; set; }
    /// <summary>Qual mod menu o JOGAR COM MOD MENU liga: "lrafa" (o LDR Menu), "shvi" (o Menu do Rafa, pelo ScriptHook VI)
    /// ou "zrox" (o Z-ROX). Só vale com ModMenuEngineChosen: sem a pessoa ter escolhido, é o LDR Menu.</summary>
    public string ModMenuEngine { get; set; } = ModMenu.EngineLrafa;
    /// <summary>A pessoa escolheu o mod menu no seletor. Antes do LDR Menu o padrão gravado era o Menu do Rafa: quem nunca
    /// escolheu passa para o LDR Menu, quem escolheu fica com o que escolheu.</summary>
    public bool ModMenuEngineChosen { get; set; }
    /// <summary>O botão que acompanha o PendingTip (FixAction) e o texto dele.</summary>
    public FixAction PendingTipFix { get; set; }
    public string PendingTipFixLabel { get; set; } = "";
    /// <summary>Se a placa tem mesh shaders (D3D12), por placa e driver (GpuInfo.Current): conferido uma vez.</summary>
    public Dictionary<string, bool> MeshShaderChecks { get; set; } = new();
    /// <summary>Avisos vermelhos da checagem que a pessoa mandou ignorar ("JOGAR MESMO ASSIM"): "placa|port|código".</summary>
    public HashSet<string> PcCheckIgnored { get; set; } = new();
    /// <summary>Avisos de "versão caindo muito" que a pessoa dispensou: "port|versão".</summary>
    public HashSet<string> AdviceDismissed { get; set; } = new();
    /// <summary>CONFIGURAR → AVANÇADO: as variáveis extras de cada port (NOME=valor por linha). O foxhound fica no launcher.ini dele.</summary>
    public Dictionary<string, string> ExtraEnv { get; set; } = new();
    /// <summary>Abrir os ports sem janela preta (a saída vai para o TERMINAL do banner). Desligado: do jeito antigo.</summary>
    public bool HideConsoleWindows { get; set; } = true;
    /// <summary>O terminal do banner expandido (sem os cartões de baixo).</summary>
    public bool TerminalExpanded { get; set; } = true; // por padrão o terminal ganha a tela toda (RECOLHER volta os cartões)
    /// <summary>
    /// PRÉ-COMPILAR antes do JOGAR, sozinho, quando a versão do port ou o driver de vídeo mudar (ou nunca foi feito).
    /// Ligado por padrão (01/12/2026): metade das partidas fechava em menos de 3 minutos, muito provavelmente na tela
    /// preta de montar shaders. O nome novo faz quem já tinha a opção desligada (o padrão antigo) começar ligado.
    /// </summary>
    public bool PreloadBeforePlayOn { get; set; } = true;
    /// <summary>PRESET PARA TODOS OS PORTS: 0 Qualidade, 1 Equilíbrio, 2 Desempenho (o mais leve); -1 = cada port com o seu.</summary>
    public int DefaultPreset { get; set; } = -1;
    /// <summary>Que preset padrão cada port já recebeu (recebe uma vez; depois a pessoa muda à vontade).</summary>
    public Dictionary<string, int> PresetApplied { get; set; } = new();
    /// <summary>As últimas partidas (de todos os ports), só neste PC.</summary>
    public List<SessionLog> Sessions { get; set; } = new();
    /// <summary>Campanha das estrelas: a pessoa disse que já deu estrela (não mostra mais) e quando a tela apareceu por último.</summary>
    public bool StarsNagDone { get; set; }
    /// <summary>A barra lateral recolhida (só os ícones).</summary>
    public bool SidebarCollapsed { get; set; }
    public DateTime? StarsNagLast { get; set; }

    /// <summary>O aviso da caixinha (MainWindow.DonateNudge): quando apareceu por último e quantas vezes o launcher abriu.</summary>
    public DateTime? DonateNudgeLast { get; set; }
    public int DonateNudgeOpens { get; set; }
    /// <summary>Quantas vezes o alerta já apareceu depois do "JÁ DEI ESTRELA" (os lembretes de agradecimento).</summary>
    public int StarsNagAfterDone { get; set; }
    /// <summary>Depois do "JÁ DEI ESTRELA": quantas vezes o launcher abriu desde o último alerta (volta a cada 5).</summary>
    public int StarsNagStarts { get; set; }
    /// <summary>MURAL: o horário (unix) do recado mais novo que a pessoa já viu; os mais novos que ele contam como novos.</summary>
    public double MuralSeenTs { get; set; }
    /// <summary>Como a janela estava ao fechar: "normal", "maximized" ou "fullscreen" (abre do mesmo jeito).</summary>
    public string WindowMode { get; set; } = "normal";
    /// <summary>Tamanho da janela normal (0 = o padrão, 980x580).</summary>
    public double WindowWidth { get; set; }
    public double WindowHeight { get; set; }
    /// <summary>Erros já mandados nas últimas 24 h (assinatura → quando): o mesmo erro vai uma vez por dia.</summary>
    public Dictionary<string, DateTimeOffset> ErrorReportsSent { get; set; } = new();
    /// <summary>Até quando o log de cada port já foi conferido atrás de queda (para não mandar a mesma queda de novo).</summary>
    public Dictionary<string, DateTime> LogCheckedUntil { get; set; } = new();
    /// <summary>Quando cada port foi usado por último (escolhido ou jogado): a biblioteca põe o mais recente primeiro.</summary>
    public Dictionary<string, DateTime> PortUsedAt { get; set; } = new();
    /// <summary>A resposta mais nova dos MEUS REPORTS que a pessoa já viu (unix): as mais novas que isso acendem o aviso.</summary>
    public double ReportsSeenAt { get; set; }
    /// <summary>Mostrar "LRafa" por alguns segundos no canto do jogo quando ele abre.</summary>
    public bool GameSplash { get; set; } = true;
    /// <summary>Última pasta escolhida para os downloads.</summary>
    public string TorrentSavePath { get; set; } = "";

    public TorrentRecord? TorrentFor(string key) => Torrents.GetValueOrDefault(key);
    public void SetTorrent(string key, TorrentRecord rec) => Torrents[key] = rec;

    private static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    /// <summary>Pasta das preferências do launcher: %APPDATA%\LauncherDoRafa.</summary>
    public static string Dir => Path.Combine(AppData, "LauncherDoRafa");
    private static string OldFilePath => Path.Combine(AppData, "VictoryLauncher", "settings.json");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    private static string Key(string path) =>
        Path.GetFullPath(path).TrimEnd('\\', '/').ToLowerInvariant();

    /// <summary>Os instalados de cada port: "amd", "sixmoon" ou o Victory (qualquer outro).</summary>
    private Dictionary<string, InstallRecord> InstalledOf(string port) =>
        port switch { "amd" => InstalledAmd, "sixmoon" => InstalledSixmoon, Donnie.Key => InstalledDonnie, Donnie.AmdKey => InstalledDonnieAmd, Darner.Key => InstalledDarner, "coolfox" => InstalledCoolFox, "foxhound" => InstalledFoxhound, "vamd" => InstalledVamd, "mandy" => InstalledMandy, JaxeNvidia.Key => InstalledJaxeNv, "scarlett" => InstalledScarlett, "revictory" => InstalledReVictory, OldWolf.Key => InstalledOldWolf, Belobug.Key => InstalledBelobug, Larp.Key => InstalledLarp, Larp.AmdKey => InstalledLarpAmd, SandBar.Key => InstalledSandBar, MiniVi.Key => InstalledMiniVi, Turing.Key => InstalledTuring, Leila.Key => InstalledLeila, "xmem" => InstalledXmem, Whiplash.AmdKey => InstalledWhipAmd, Whiplash.NvidiaKey => InstalledWhipNv, _ => Installed };

    public InstallRecord? InstalledFor(string path, string port) =>
        string.IsNullOrWhiteSpace(path) ? null : InstalledOf(port).GetValueOrDefault(Key(path));

    public void SetInstalled(string path, InstallRecord rec, string port) => InstalledOf(port)[Key(path)] = rec;

    /// <summary>Esquece a instalação do port nessa pasta (depois de desinstalar).</summary>
    public void RemoveInstalled(string path, string port) => InstalledOf(port).Remove(Key(path));

    public static Settings Load()
    {
        if (PreviewMode) return new Settings();
        try
        {
            var path = File.Exists(FilePath) ? FilePath : OldFilePath;
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new Settings();
        }
        catch { /* arquivo corrompido: começa do zero */ }
        return new Settings();
    }

    private static readonly object SaveLock = new();

    /// <summary>Grava (um por vez: os relatórios de erro também salvam, de outra thread) por um arquivo temporário.</summary>
    public void Save()
    {
        if (PreviewMode) return;
        lock (SaveLock)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(FilePath + ".tmp", FilePath, overwrite: true);
            }
            catch { /* não é fatal */ }
        }
    }
}
