using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LauncherDoRafa;

/// <summary>O que dá para fazer sobre um aviso (um botão no aviso e no status).</summary>
public enum FixAction { None, VirtualMemory, Antivirus, Driver, Versions, RemoveSourceMarker, ChangeFolder, ChangePort, SmartAppControl, Hags, SkipSaveBackup, Rollback, PresetPerformance, ShowPreload, SceneSize }

/// <summary>Um item da checagem: verde (ok), amarelo (atenção) ou vermelho (o jogo provavelmente não roda assim).</summary>
public sealed record PcItem(string Code, int Level, string Title, string Detail, FixAction Fix = FixAction.None, string FixLabel = "")
{
    public const int Ok = 0, Warn = 1, Bad = 2;
}

/// <summary>
/// "Seu PC está pronto?": o que mais derruba os ports, conferido antes do JOGAR (com o que fazer para cada um).
///   placa sem mesh shaders   o jogo desenha o mundo com eles (D3D12 CheckFeatureSupport, OPTIONS7): GTX 10 e mais
///                            antigas, Radeon RX 5000 e mais antigas não têm, e o mundo não aparece
///   memória (RAM + virtual)  a queda mais comum ("memory allocation failed", 0x8007000E): a memória virtual
///                            desligada, pequena, ou sem espaço para crescer
///   espaço em disco          o cache de shaders passa de 10 GB
///   marcador .victory-root   um código-fonte de port extraído na pasta do jogo: os ports se recusam a gravar ali
///   pasta do jogo            dentro do OneDrive (sincroniza e trava arquivos) ou de Arquivos de Programas (permissão)
///   port x placa             XEN é para AMD; Victory NVIDIA, sixmoon, Donnie e Darner, para NVIDIA (cool_fox, mandy,
///                            ScarlettPort, Leila e MiniVI servem para as duas; SandBar e Turing, só NVIDIA)
///   agendamento de GPU       com o Frame Generation ligado: ele precisa do "Agendamento de GPU acelerado por
///                            hardware" do Windows (HwSchMode = 2), senão a geração de quadros não liga
/// </summary>
public static class PcCheck
{
    private const ulong GB = 1UL << 30;

    /// <summary>
    /// O que o Belobug pede (o README dele, 26/11/2026): processador com AVX2, placa com mesh shaders e shader model 6.6,
    /// e 64 GB de RAM por enquanto (uns 30 GB só do jogo). Feito numa RX 7900 XTX; numa RTX 3090 ficou em uns 2 fps.
    /// </summary>
    private static IEnumerable<PcItem> BelobugNeeds(string gpuName, bool amdCard)
    {
        if (!System.Runtime.Intrinsics.X86.Avx2.IsSupported)
            yield return new PcItem("bb-avx2", PcItem.Bad, Tr.T("Processador sem AVX2"),
                Tr.F("O {0} precisa de um processador com AVX2 (Intel de 4ª geração ou AMD Ryzen em diante). Neste PC ele não abre.", "Belobug"));
        if (RamGb() is { } ram)
            yield return ram < 31
                ? new PcItem("bb-ram", PcItem.Bad, Tr.T("Pouca RAM para o Belobug"), Tr.F("{0} GB de RAM: o Belobug usa uns 30 GB e o autor recomenda 64 por enquanto. Com menos de 32 ele fecha por falta de memória; deixe a memória virtual bem grande num SSD ou escolha outro port.", ram), FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"))
                : ram < 63
                    ? new PcItem("bb-ram", PcItem.Warn, Tr.T("RAM abaixo do que o Belobug recomenda"), Tr.F("{0} GB de RAM: o Belobug usa uns 30 GB e o autor recomenda 64 por enquanto. Feche o que pesa antes de jogar e deixe a memória virtual ligada num SSD.", ram), FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"))
                    : new PcItem("bb-ram", PcItem.Ok, Tr.T("RAM para o Belobug"), Tr.F("{0} GB de RAM (ele recomenda 64).", ram));
        if (!amdCard && gpuName.Length > 0)
            yield return new PcItem("bb-gpu", PcItem.Warn, Tr.T("O Belobug é feito para AMD"),
                Tr.F("O Belobug foi feito e medido numa Radeon RX 7900 XTX. Numa GeForce RTX 3090 ele abriu, mas a uns 2 fps. Na {0}, um port feito para a sua placa deve rodar bem melhor.", gpuName));
    }

    public static List<PcItem> Run(string port, string? gameDir, string? dataDir, string gpuName, bool? meshShaders, bool frameGen = false)
    {
        var items = new List<PcItem>();
        var amdCard = gpuName.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || gpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase);
        var nvCard = gpuName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || gpuName.Contains("GeForce", StringComparison.OrdinalIgnoreCase);

        // placa: mesh shaders (o Old Wolf é feito para as placas sem: ele emula)
        items.Add(meshShaders is false && port == OldWolf.Key
            ? new PcItem("mesh", PcItem.Ok, Tr.T("Placa sem mesh shaders: o Old Wolf emula"),
                Tr.F("A {0} não tem mesh shaders, e o Old Wolf foi feito para isso: ele faz o trabalho deles de outro jeito (mais lento). É o port para essa placa.", gpuName.Length > 0 ? gpuName : Tr.T("sua placa")))
            : meshShaders switch
        {
            false => new PcItem("mesh", PcItem.Bad, Tr.T("Placa sem mesh shaders"),
                Tr.F("A {0} não tem mesh shaders, que o jogo usa para desenhar o mundo (GeForce GTX 10 ou mais antiga, Radeon RX 5000 ou mais antiga). Neste port o jogo abre, mas a cidade não aparece ou ele cai. O Old Wolf foi feito para essas placas.", gpuName.Length > 0 ? gpuName : Tr.T("sua placa")),
                FixAction.ChangePort, Tr.T("TROCAR PARA O OLD WOLF")),
            true => new PcItem("mesh", PcItem.Ok, Tr.T("Placa compatível"), Tr.F("A {0} tem mesh shaders.", gpuName)),
            _ => new PcItem("mesh", PcItem.Ok, Tr.T("Placa"), gpuName.Length > 0 ? gpuName : Tr.T("Não deu para conferir a placa.")),
        });

        // port certo para a placa
        if (port == Donnie.AmdKey && nvCard && !amdCard)
            items.Add(new PcItem("port", PcItem.Warn, Tr.T("Port para outra placa"), Tr.T("Este é o Donnie para placas AMD. Com NVIDIA, use o Donnie NVIDIA (a troca NVIDIA / AMD na página do Donnie)."), FixAction.ChangePort, Tr.T("TROCAR PARA NVIDIA")));
        else if (port == Donnie.Key && amdCard && !nvCard)
            items.Add(new PcItem("port", PcItem.Warn, Tr.T("Port para outra placa"), Tr.T("Este é o Donnie para placas NVIDIA. Com AMD, use o Donnie AMD (a troca NVIDIA / AMD na página do Donnie)."), FixAction.ChangePort, Tr.T("TROCAR PARA AMD")));
        else if (port == Larp.AmdKey && nvCard && !amdCard)
            items.Add(new PcItem("port", PcItem.Warn, Tr.T("Port para outra placa"), Tr.T("Este é o larp para placas AMD. Com NVIDIA, use o larp NVIDIA (com DLSS)."), FixAction.ChangePort, Tr.T("TROCAR PARA NVIDIA")));
        else if (port == Larp.AmdKey && Larp.Rdna2(gpuName))
            items.Add(new PcItem("port", PcItem.Warn, Tr.T("O larp AMD ainda não roda nas RX 6000"),
                Tr.F("Na {0} (RDNA 2), o larp AMD ainda fecha ao entrar no mundo: é um problema conhecido do larp, aberto pelos autores. Até eles corrigirem, nessa placa use o VIctory AMD ou o Donnie AMD.", gpuName)));
        else if (port == Larp.Key && amdCard && !nvCard)
            items.Add(new PcItem("port", PcItem.Warn, Tr.T("Port para outra placa"), Tr.T("Este é o larp para placas NVIDIA. Com AMD, use o larp AMD (com FSR)."), FixAction.ChangePort, Tr.T("TROCAR PARA AMD")));
        else if (port is "amd" or "vamd" && nvCard && !amdCard)
            items.Add(new PcItem("port", PcItem.Warn, Tr.T("Port para outra placa"), Tr.T("O RAZDA4A XEN é para placas AMD. Com NVIDIA, escolha NVIDIA (Victory), SIXMOON ou COOL FOX."), FixAction.ChangePort, Tr.T("TROCAR PARA NVIDIA")));
        else if (port == "coolfox" && OperatingSystem.IsWindows() && Environment.OSVersion.Version.Build < 22000)
            // o README do cool_fox: "On Windows 10 the prebuilt release does not run" (0x80070057 nas root signatures)
            items.Add(new PcItem("win10", PcItem.Bad, Tr.T("O cool_fox não roda no Windows 10"),
                Tr.T("O próprio autor avisa: a versão pronta do cool_fox só roda no Windows 11 (no 10, o Direct3D 12 recusa o jogo e ele fecha). No Windows 10, use outro port."),
                FixAction.ChangePort, amdCard && !nvCard ? Tr.T("TROCAR PARA AMD") : Tr.T("TROCAR PARA NVIDIA")));
        else if (port is "nvidia" or "sixmoon" or Donnie.Key or Darner.Key or "foxhound" or JaxeNvidia.Key or SandBar.Key or Turing.Key && amdCard && !nvCard)
            items.Add(new PcItem("port", PcItem.Warn, Tr.T("Port para outra placa"), Tr.T("Este port é feito para NVIDIA: numa placa AMD o driver dela costuma cair ao montar os shaders. Com AMD, o recomendado é o VIctory AMD (o port AMD que menos cai pelos dados do launcher)."), FixAction.ChangePort, Tr.T("TROCAR PARA AMD")));

        // o Controle Inteligente de Aplicativos barra a cópia do jogo que todo port prepara (sem assinatura digital)
        if (SmartAppControl() is { } sac) items.Add(sac);

        // memória: RAM + memória virtual
        items.Add(Memory());

        // foxhound: a geração de quadros do DLSS só roda em RTX 40 ou mais nova (3x e 4x, RTX 50); fora disso ela fica
        // marcada e não roda, sem aviso no jogo ("liguei e não mudou nada")
        if (port == "foxhound" && FoxhoundSettings.DlssFrameGen(FoxhoundSettings.Current()["framegen"]) is var dlssFg && dlssFg)
        {
            var fg = FoxhoundSettings.Current()["framegen"];
            var rtx = System.Text.RegularExpressions.Regex.Match(gpuName, @"RTX\s*(\d{2})\d{2}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var series = rtx.Success ? int.Parse(rtx.Groups[1].Value) : 0;
            if (gpuName.Length > 0 && (series < 40 || fg is "3" or "4" && series < 50))
                items.Add(new PcItem("fg-placa", PcItem.Warn, Tr.T("Geração de quadros que a sua placa não faz"),
                    fg is "3" or "4" && series >= 40
                        ? Tr.F("A geração de quadros 3x e 4x do DLSS só roda nas RTX 50. Na {0} use a 2x (Ligada) em CONFIGURAR.", gpuName)
                        : Tr.F("A geração de quadros do DLSS só roda em placas NVIDIA RTX 40 ou mais novas: na {0} ela fica desligada, mesmo marcada. Em CONFIGURAR, escolha AMD FSR 3, que roda em qualquer placa.", gpuName)));
        }

        // jaxe NVIDIA: 3x e 4x da geração de quadros só nas RTX 50; 2x nas RTX 40. A automática já liga só onde a placa faz.
        if (port == JaxeNvidia.Key && nvCard && Settings.Load().JaxeNvOptions.GetValueOrDefault("JNV_FRAMEGEN", "") is var jfg && jfg is "2" or "3" or "4")
        {
            var rtx = System.Text.RegularExpressions.Regex.Match(gpuName, @"RTX\s*(\d{2})\d{2}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var series = rtx.Success ? int.Parse(rtx.Groups[1].Value) : 0;
            if (series < 40 || jfg != "2" && series < 50)
                items.Add(new PcItem("fg-placa", PcItem.Warn, Tr.T("Geração de quadros que a sua placa não faz"),
                    jfg != "2" && series >= 40
                        ? Tr.F("A geração de quadros 3x e 4x do DLSS só roda nas RTX 50. Na {0} use a 2x (Ligada) em CONFIGURAR.", gpuName)
                        : Tr.F("A geração de quadros do DLSS só roda nas NVIDIA RTX 40 e 50: na {0} ela não liga. Em CONFIGURAR, deixe a geração de quadros em Automática ou Desligada.", gpuName)));
        }

        // o que o ReVIctory pede além dos outros (o README dele: 32 GB de RAM no mínimo, processador com AVX2, feito na RX 9070 XT)
        if (port == "revictory") items.AddRange(ReVictoryNeeds(gpuName, amdCard, nvCard));
        if (port == OldWolf.Key && RamGb() is { } owRam)
            // o README dele: 32 GB (o jogo usa 20 a 23); com 16 a 24 GB, memória virtual fixa de 24 GB ou mais num SSD
            items.Add(owRam < 15
                ? new PcItem("ow-ram", PcItem.Bad, Tr.T("Pouca RAM para o Old Wolf"), Tr.F("{0} GB de RAM: o Old Wolf usa de 20 a 23 GB e pede 32. Com tão pouca RAM ele fecha por falta de memória.", owRam), FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"))
                : owRam < 31
                    ? new PcItem("ow-ram", PcItem.Warn, Tr.T("RAM abaixo do que o Old Wolf pede"), Tr.F("{0} GB de RAM: o Old Wolf pede 32. Deixe a memória virtual ligada num SSD, com 24 GB ou mais (RAM + memória virtual: 40 GB ou mais), e feche o que pesa antes de jogar.", owRam), FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"))
                    : new PcItem("ow-ram", PcItem.Ok, Tr.T("RAM para o Old Wolf"), Tr.F("{0} GB de RAM (ele pede 32).", owRam)));
        if (port == Belobug.Key) items.AddRange(BelobugNeeds(gpuName, amdCard));
        if (Whiplash.IsWhiplash(port)) items.AddRange(WhiplashNeeds(port, gameDir, dataDir, gpuName, amdCard, nvCard));
        if (port == SandBar.Key) items.AddRange(SandBarNeeds(gpuName, nvCard));
        if (port == MiniVi.Key) items.AddRange(MiniViNeeds(gpuName, nvCard));
        if (port == Turing.Key) items.AddRange(TuringNeeds(gpuName, nvCard));
        // o Darner confere sozinho e não abre num processador sem AVX2 (README dele; as placas sem mesh shaders já estão acima)
        if (port == Darner.Key && !System.Runtime.Intrinsics.X86.Avx2.IsSupported)
            items.Add(new PcItem("darner-avx2", PcItem.Bad, Tr.T("Processador sem AVX2"),
                Tr.F("O {0} precisa de um processador com AVX2 (Intel de 4ª geração ou AMD Ryzen em diante). Neste PC ele não abre.", "Darner")));

        // Frame Generation ligado: precisa do agendamento de GPU acelerado por hardware
        if (frameGen && HardwareScheduling() is false)
            items.Add(new PcItem("hags", PcItem.Warn, Tr.T("Frame Generation sem o agendamento de GPU"),
                Tr.T("O Frame Generation precisa do \"Agendamento de GPU acelerado por hardware\" ligado no Windows (Configurações > Sistema > Tela > Gráficos). Sem ele, a geração de quadros não liga. Depois de ligar, reinicie o PC."),
                FixAction.Hags, Tr.T("ABRIR NO WINDOWS")));

        // espaço em disco para o cache de shaders
        if (DriveOf(dataDir ?? gameDir) is { } drive)
        {
            try
            {
                var free = (ulong)new DriveInfo(drive).AvailableFreeSpace;
                items.Add(free < 10 * GB
                    ? new PcItem("disk", PcItem.Bad, Tr.T("Pouco espaço em disco"), Tr.F("Só {0} GB livres em {1}: o cache de shaders passa de 10 GB e o jogo pode travar ou cair. Libere espaço ou mude a pasta de dados em PASTAS.", free / GB, drive), FixAction.ChangeFolder, Tr.T("ABRIR PASTAS"))
                    : free < 25 * GB
                        ? new PcItem("disk", PcItem.Warn, Tr.T("Espaço em disco apertado"), Tr.F("{0} GB livres em {1}. O cache de shaders cresce com o tempo: o ideal é ter 25 GB ou mais.", free / GB, drive), FixAction.ChangeFolder, Tr.T("ABRIR PASTAS"))
                        : new PcItem("disk", PcItem.Ok, Tr.T("Espaço em disco"), Tr.F("{0} GB livres em {1}.", free / GB, drive)));
            }
            catch { /* disco que não responde: sem esse item */ }
        }

        // marcador de código-fonte na pasta do jogo (ou acima dela)
        if (gameDir is not null && SourceMarkers(gameDir) is { Count: > 0 } markers)
            items.Add(new PcItem("marker", PcItem.Bad, Tr.T("Código-fonte de um port na pasta do jogo"),
                Tr.F("Tem um arquivo .victory-root em {0} (vem do código-fonte de um port extraído ali). Os ports se recusam a gravar shaders e saves nessa pasta. Apagar esse arquivo é seguro: ele é vazio.", Path.GetDirectoryName(markers[0])!),
                FixAction.RemoveSourceMarker, Tr.T("APAGAR O ARQUIVO")));

        // arquivos do jogo (.rpf) cortados, zerados ou duplicados: o jogo para ao conferir os dados na abertura
        if (gameDir is not null && GameFiles(gameDir) is { } files) items.Add(files);
        // o SHA-256 do jogo e das DLLs contra a versão 1.0.2.1 (a lista do Whiplash Launcher): outra versão ou dump corrompido
        if (gameDir is not null && GameHashCheck.Item(gameDir) is { } hashes) items.Add(hashes);

        // onde está a pasta do jogo
        if (gameDir is not null)
        {
            var full = Path.GetFullPath(gameDir);
            var pf = new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }
                .Where(p => p.Length > 0);
            if (full.Contains(Path.DirectorySeparatorChar + "OneDrive", StringComparison.OrdinalIgnoreCase))
                items.Add(new PcItem("folder", PcItem.Warn, Tr.T("Jogo dentro do OneDrive"), Tr.T("O OneDrive sincroniza e trava arquivos enquanto o jogo usa. Mova a pasta do jogo para fora dele (ex.: C:\\Jogos)."), FixAction.ChangeFolder, Tr.T("ESCOLHER OUTRA PASTA")));
            else if (pf.Any(p => full.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                items.Add(new PcItem("folder", PcItem.Warn, Tr.T("Jogo em Arquivos de Programas"), Tr.T("Lá o Windows pede administrador para gravar, e os ports gravam na pasta do jogo. Mova para uma pasta comum (ex.: C:\\Jogos)."), FixAction.ChangeFolder, Tr.T("ESCOLHER OUTRA PASTA")));
        }
        return items;
    }

    /// <summary>
    /// O "Agendamento de GPU acelerado por hardware" do Windows (HKLM\...\GraphicsDrivers, HwSchMode: 2 ligado, 1
    /// desligado). null = não deu para saber (fora do Windows, sem a chave numa placa que não suporta).
    /// </summary>
    public static bool? HardwareScheduling()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            return key?.GetValue("HwSchMode") is int v ? v == 2 : null;
        }
        catch { return null; }
    }

    // ------------------------------------------------------------------ arquivos do jogo

    /// <summary>
    /// Os arquivos de dados do jogo (.rpf, ao lado do .exe e em pack\): todo .rpf começa com os bytes "9FPR". Um que
    /// não começa (download cortado ou pausado e retomado, que deixa blocos zerados), vazio, ou uma segunda cópia que o
    /// navegador salvou como "appdata0 (1).rpf" faz o jogo parar na abertura com 0x80000003 (+0x1ce6e13, a conferência
    /// dos dados; +0x29defb1, blocos zerados): docs/crash-addresses.md do Victory. Só o começo de cada arquivo é lido.
    /// null = nada de errado (ou não deu para conferir).
    /// </summary>
    public static PcItem? GameFiles(string gameDir)
    {
        try
        {
            var rpfs = Directory.EnumerateFiles(gameDir, "*.rpf", SearchOption.TopDirectoryOnly).ToList();
            var pack = Path.Combine(gameDir, "pack");
            if (Directory.Exists(pack)) rpfs.AddRange(Directory.EnumerateFiles(pack, "*.rpf", SearchOption.AllDirectories).Take(2000));
            if (rpfs.Count == 0) return null;
            var bad = new List<string>();
            var good = 0;
            var head = new byte[4];
            foreach (var f in rpfs)
            {
                try
                {
                    using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 16);
                    if (fs.Read(head, 0, 4) == 4 && head[0] == (byte)'9' && head[1] == (byte)'F' && head[2] == (byte)'P' && head[3] == (byte)'R') good++;
                    else bad.Add(f);
                }
                catch { /* aberto por outro programa: não conta */ }
            }
            var copies = rpfs.Where(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), @"\(\d+\)\.rpf$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
            // nenhum com o começo certo: outro formato de cópia, não dá para julgar por aqui
            if (good == 0) bad.Clear();
            if (bad.Count == 0 && copies.Count == 0) return null;
            string Rel(string f) => Path.GetRelativePath(gameDir, f);
            var list = string.Join(", ", bad.Concat(copies).Distinct().Take(4).Select(Rel)) + (bad.Count + copies.Count > 4 ? "…" : "");
            return new PcItem("gamefiles", PcItem.Bad, Tr.T("Arquivos do jogo com defeito"),
                Tr.F("{0} arquivo(s) de dados do jogo estão cortados, zerados ou duplicados ({1}). O jogo para logo ao abrir (\"code -2147483645\"). Baixe esses arquivos de novo, todos da mesma cópia do jogo, e apague as cópias com \"(1)\" no nome.", bad.Count + copies.Count, list),
                FixAction.ChangeFolder, Tr.T("ESCOLHER OUTRA PASTA"));
        }
        catch { return null; }
    }

    // ------------------------------------------------------------------ Controle Inteligente de Aplicativos

    /// <summary>
    /// O Controle Inteligente de Aplicativos do Windows 11 (HKLM\...\CI\Policy, VerifiedAndReputablePolicyState: 0
    /// desligado, 1 ligado, 2 avaliando). Ligado, ele barra a cópia do jogo que o port prepara (victory-image-....dll, sem
    /// assinatura): "Imagem Incorreta ... 0xc0e90002" e o jogo não abre ou fecha. null = desligado ou sem como saber.
    /// </summary>
    private static PcItem? SmartAppControl()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy");
            var state = key?.GetValue("VerifiedAndReputablePolicyState") is int v ? v : 0;
            var fix = (FixAction.SmartAppControl, Tr.T("ABRIR A SEGURANÇA DO WINDOWS"));
            return state switch
            {
                1 => new PcItem("smartapp", PcItem.Bad, Tr.T("Controle Inteligente de Aplicativos ligado"),
                    Tr.T("Ele bloqueia os arquivos que os ports preparam para abrir o jogo, porque não têm assinatura digital: aparece \"Imagem Incorreta ... 0xc0e90002\" e o jogo não abre ou fecha. Para jogar, desligue em Controle de aplicativos e do navegador. Atenção: desligado, ele só volta reinstalando o Windows."),
                    fix.Item1, fix.Item2),
                2 => new PcItem("smartapp", PcItem.Warn, Tr.T("Controle Inteligente de Aplicativos em avaliação"),
                    Tr.T("O Windows está decidindo se liga o Controle Inteligente de Aplicativos. Se ele ligar, passa a bloquear os arquivos que os ports preparam (\"Imagem Incorreta ... 0xc0e90002\"). Se esse erro aparecer, desligue em Controle de aplicativos e do navegador."),
                    fix.Item1, fix.Item2),
                _ => null,
            };
        }
        catch { return null; }
    }

    // ------------------------------------------------------------------ ReVIctory

    /// <summary>A RAM livre agora, em GB. null = não deu para saber.</summary>
    public static double? FreeRamGb()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var st = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref st) ? st.AvailPhys / (double)GB : null;
    }

    /// <summary>A RAM do PC em GB (arredondada). null = não deu para saber.</summary>
    public static ulong? RamGb()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var st = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref st) ? (st.TotalPhys + GB / 2) / GB : null;
    }

    /// <summary>
    /// Os requisitos do ReVIctory (README dele): 32 GB de RAM no mínimo e 64 recomendados (cada partida reserva uns
    /// 30 GB), processador com AVX2, placa D3D12 com mesh shaders; feito e medido numa RX 9070 XT (FSR 4 só nas RX 9000).
    /// </summary>
    private static IEnumerable<PcItem> ReVictoryNeeds(string gpuName, bool amdCard, bool nvCard)
    {
        if (RamGb() is { } ram)
            yield return ram < 31
                ? new PcItem("rev-ram", PcItem.Bad, Tr.T("Pouca RAM para o ReVIctory"),
                    Tr.F("{0} GB de RAM: o ReVIctory pede 32 GB no mínimo (64 recomendados). Cada partida reserva uns 30 GB, e com menos o jogo cai por falta de memória. Use outro port da AMD (VIctory AMD ou RAZDA4A XEN).", ram),
                    FixAction.ChangePort, Tr.T("TROCAR PARA AMD"))
                : ram < 62
                    ? new PcItem("rev-ram", PcItem.Warn, Tr.T("RAM no mínimo do ReVIctory"),
                        Tr.F("{0} GB de RAM: é o mínimo do ReVIctory (o autor recomenda 64 GB). Feche o navegador, o Discord e gravadores de tela antes de jogar: eles tiram memória da placa e do jogo.", ram))
                    : new PcItem("rev-ram", PcItem.Ok, Tr.T("RAM para o ReVIctory"), Tr.F("{0} GB de RAM (ele pede 32 GB, recomenda 64).", ram));
        if (!System.Runtime.Intrinsics.X86.Avx2.IsSupported)
            yield return new PcItem("rev-avx2", PcItem.Bad, Tr.T("Processador sem AVX2"),
                Tr.T("O ReVIctory precisa de um processador com AVX2 (Intel de 4ª geração ou AMD Ryzen em diante). Neste PC ele não abre."),
                FixAction.ChangePort, Tr.T("TROCAR PARA AMD"));
        if (nvCard && !amdCard)
            yield return new PcItem("port", PcItem.Warn, Tr.T("Port feito para AMD"),
                Tr.T("O ReVIctory é feito e testado em placas AMD RX 9000. Em outras placas pode funcionar, mas ninguém testou: para NVIDIA, o recomendado é o Victory NVIDIA ou o sixmoon."),
                FixAction.ChangePort, Tr.T("TROCAR PARA NVIDIA"));
        else if (amdCard && !System.Text.RegularExpressions.Regex.IsMatch(gpuName, @"RX\s*9\d{3}", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            yield return new PcItem("rev-gpu", PcItem.Warn, Tr.T("Placa fora da que o ReVIctory mira"),
                Tr.F("O ReVIctory é feito na RX 9070 XT. A {0} pode rodar, mas sem o FSR 4: em CONFIGURAR, use o FSR 3.1 (versão do FSR e geração de quadros). Para RX 6000 e 7000, o VIctory AMD costuma ir melhor.", gpuName));
    }

    // ------------------------------------------------------------------ SandBar

    /// <summary>
    /// O que o SandBar pede (README dele): para a memória do jogo ficar na placa (os "card pools"), Windows 11 24H2
    /// (build 26100) ou mais novo, uma GeForce RTX 30 ou mais nova e a Resizable BAR ligada; as RTX 20 e GTX 16 não têm
    /// Resizable BAR da NVIDIA. Sem isso ele roda igual, um pouco mais lento, e avisa numa janela a cada abertura (o
    /// CONFIGURAR desliga). Também AVX2 e 32 GB de RAM (ele confere RAM + memória virtual: uns 52 GB no total).
    /// </summary>
    private static IEnumerable<PcItem> SandBarNeeds(string gpuName, bool nvCard)
    {
        if (!System.Runtime.Intrinsics.X86.Avx2.IsSupported)
            yield return new PcItem("sb-avx2", PcItem.Bad, Tr.T("Processador sem AVX2"),
                Tr.T("O SandBar precisa de um processador com AVX2 (Intel de 4ª geração ou AMD Ryzen em diante). Neste PC ele não abre."));
        if (RamGb() is { } ram)
            yield return ram < 31
                ? new PcItem("sb-ram", PcItem.Warn, Tr.T("Pouca RAM para o SandBar"),
                    Tr.F("{0} GB de RAM: o SandBar pede 32 GB, e RAM mais memória virtual de uns 52 GB. Deixe a memória virtual ligada num SSD (tamanho gerenciado pelo sistema) e feche o navegador e o Discord antes de jogar.", ram),
                    FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"))
                : new PcItem("sb-ram", PcItem.Ok, Tr.T("RAM para o SandBar"), Tr.F("{0} GB de RAM (ele pede 32).", ram));
        var rtx = System.Text.RegularExpressions.Regex.Match(gpuName, @"RTX\s*(\d{2})\d{2}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var series = rtx.Success ? int.Parse(rtx.Groups[1].Value) : 0;
        var oldWindows = OperatingSystem.IsWindows() && Environment.OSVersion.Version.Build < 26100;
        if (nvCard && System.Text.RegularExpressions.Regex.IsMatch(gpuName, @"GTX\s*16\d{2}", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            yield return new PcItem("sb-gtx16", PcItem.Bad, Tr.T("Placa que o SandBar não roda"),
                Tr.F("O próprio autor avisa: o SandBar não roda nas GTX 16 (precisa de uma RTX). Na {0}, use o Victory NVIDIA, que roda nas GTX 16.", gpuName),
                FixAction.ChangePort, Tr.T("TROCAR PARA NVIDIA"));
        else if (nvCard && series is > 0 and < 30)
            yield return new PcItem("sb-rebar", PcItem.Warn, Tr.T("Placa sem a Resizable BAR que o SandBar usa"),
                Tr.F("A {0} não tem Resizable BAR da NVIDIA (só as RTX 30 e mais novas têm): o SandBar roda, mas sem pôr a memória do jogo na placa, que é o que ele tem de diferente. Ele avisa numa janela a cada abertura; em CONFIGURAR, desligue \"Memória do jogo na placa\" para não ver mais. Nessa placa outro port NVIDIA pode render mais.", gpuName));
        else if (nvCard && series >= 30 && oldWindows)
            yield return new PcItem("sb-rebar", PcItem.Warn, Tr.T("Windows antigo para o SandBar"),
                Tr.T("O SandBar só põe a memória do jogo na placa no Windows 11 24H2 ou mais novo (o Windows 10 e o 11 23H2 não têm o que ele usa). Ele roda igual, um pouco mais lento, e avisa numa janela a cada abertura: atualize o Windows, ou desligue \"Memória do jogo na placa\" em CONFIGURAR."));
        else if (nvCard && series >= 30)
            yield return new PcItem("sb-rebar", PcItem.Ok, Tr.T("Resizable BAR"),
                Tr.T("Placa e Windows servem. Confira se a Resizable BAR está ligada (Painel de Controle da NVIDIA > Ajuda > Informações do sistema: \"Resizable BAR: Sim\"). Se estiver \"Não\": na BIOS, CSM desligado, \"Above 4G Decoding\" e \"Re-Size BAR\" ligados; algumas RTX 3060 Ti, 3070, 3080 e 3090 antigas precisam de uma atualização da BIOS da placa."));
    }

    // ------------------------------------------------------------------ MiniVI

    /// <summary>
    /// O que o MiniVI pede (README dele e o hardware.rs do launcher deles): placa de 8 GB ou mais (ele é feito para 8 GB,
    /// e liga sozinho os limites de memória até 9 GB), 16 a 32 GB de RAM, AVX2 (o run.rs dele recusa o processador sem) e
    /// mesh shaders (conferido acima, para todos). Serve para NVIDIA e AMD; o DLSS e a geração de quadros só nas RTX (o
    /// "play" dele só liga a geração de quadros, até a do FSR 3, com o DLSS ligado).
    /// </summary>
    private static IEnumerable<PcItem> MiniViNeeds(string gpuName, bool nvCard)
    {
        if (!System.Runtime.Intrinsics.X86.Avx2.IsSupported)
            yield return new PcItem("mv-avx2", PcItem.Bad, Tr.T("Processador sem AVX2"),
                Tr.F("O {0} precisa de um processador com AVX2 (Intel de 4ª geração ou AMD Ryzen em diante). Neste PC ele não abre.", "MiniVI"));
        if (RamGb() is { } ram)
            yield return ram < 15
                ? new PcItem("mv-ram", PcItem.Warn, Tr.T("Pouca RAM para o MiniVI"),
                    Tr.F("{0} GB de RAM: o MiniVI é feito para PCs de 16 a 32 GB. Deixe a memória virtual ligada num SSD (tamanho gerenciado pelo sistema) e feche o navegador e o Discord antes de jogar.", ram),
                    FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"))
                : new PcItem("mv-ram", PcItem.Ok, Tr.T("RAM para o MiniVI"), Tr.F("{0} GB de RAM (ele é feito para 16 a 32).", ram));
        var vram = (int)Math.Round(GpuInfo.VideoMemory / (double)GB);
        if (vram > 0)
        {
            var cur = MiniVi.Current();
            var seriesX = cur.GetValueOrDefault("VICTORY_MENU_CONSOLE") != "series-s";
            if (vram < 8)
                yield return new PcItem("mv-vram", PcItem.Warn, Tr.T("Placa com pouca memória para o MiniVI"),
                    Tr.F("A placa tem {0} GB: o MiniVI é feito para 8 GB ou mais. Use o preset Desempenho (Series S) e deixe o ray tracing desligado.", vram),
                    seriesX ? FixAction.PresetPerformance : FixAction.None, seriesX ? Tr.F("USAR O PRESET {0}", Tr.T("Desempenho").ToUpper(Tr.Culture)) : "");
            else if (vram <= 9 && seriesX && cur.GetValueOrDefault("VICTORY_MENU_RES") == "4k")
                yield return new PcItem("mv-vram", PcItem.Warn, Tr.T("4K numa placa de 8 GB"),
                    Tr.F("A placa tem {0} GB e o MiniVI está em 4K, que usa muito mais memória de vídeo. Nas placas de 8 GB o recomendado é o Series S (preset Desempenho) ou o Series X de 1080p para 1440p (Equilíbrio).", vram),
                    FixAction.PresetPerformance, Tr.F("USAR O PRESET {0}", Tr.T("Desempenho").ToUpper(Tr.Culture)));
            else
                yield return new PcItem("mv-vram", PcItem.Ok, Tr.T("Memória da placa"),
                    vram <= 9 ? Tr.F("{0} GB: é a placa para a qual o MiniVI foi feito (ele liga sozinho os limites de memória). O preset Desempenho (Series S) é o mais firme; o Equilíbrio, o de mais detalhe.", vram)
                    : vram <= 13 ? Tr.F("{0} GB: o preset Qualidade (Series X 1440p, o padrão) cabe.", vram)
                    : Tr.F("{0} GB: o preset Qualidade (Series X 1440p) cabe com sobra; dá para tentar 4K, geração de quadros ou ray tracing.", vram));
        }
        if (gpuName.Length > 0 && !(nvCard && FrameGenCard.RtxSeries(gpuName) > 0))
            yield return new PcItem("mv-dlss", PcItem.Ok, Tr.T("Sem DLSS nesta placa"),
                Tr.F("O DLSS é só das NVIDIA RTX: na {0} o MiniVI usa o upscaler do próprio jogo, e a geração de quadros fica desligada (no MiniVI ela precisa do DLSS ligado).", gpuName));
    }

    // ------------------------------------------------------------------ Turing

    /// <summary>
    /// O que o Turing pede (README e TURING.md deles): feito numa RTX 2060 de 6 GB com 16 GB de RAM. Com 16 GB, a memória
    /// virtual no SSD mais rápido, fixa em 32 GB ou mais (num HD o mesmo build rodou a 0,05 fps; num NVMe, joga). O "play"
    /// dele avisa quando RAM + memória virtual não chegam a 52 GB (memória gerenciada pelo sistema conta como suficiente).
    /// AVX2 (o run.rs recusa o processador sem) e mesh shaders (conferido acima, para todos). Os ajustes de 6 GB o launcher
    /// liga sozinho (Turing.LowSpecPc), como o script deles.
    /// </summary>
    private static IEnumerable<PcItem> TuringNeeds(string gpuName, bool nvCard)
    {
        if (!System.Runtime.Intrinsics.X86.Avx2.IsSupported)
            yield return new PcItem("tu-avx2", PcItem.Bad, Tr.T("Processador sem AVX2"),
                Tr.F("O {0} precisa de um processador com AVX2 (Intel de 4ª geração ou AMD Ryzen em diante). Neste PC ele não abre.", "Turing"));
        var fix = (FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"));
        if (RamGb() is { } ram)
        {
            var (managed, maxCustomGb, none) = PagingFiles();
            if (ram < 15)
                yield return new PcItem("tu-ram", PcItem.Warn, Tr.T("Pouca RAM para o Turing"),
                    Tr.F("{0} GB de RAM: o Turing é feito para 16 GB. Ponha a memória virtual no SSD mais rápido, fixa em 32 GB ou mais, e feche o navegador e o Discord antes de jogar.", ram), fix.Item1, fix.Item2);
            else if (ram <= 24 && !none && !managed && maxCustomGb < 32)
                yield return new PcItem("tu-pagefile", PcItem.Warn, Tr.T("Memória virtual pequena para o Turing"),
                    Tr.F("{0} GB de RAM e memória virtual de até {1} GB: com 16 GB o Turing pede a memória virtual no SSD mais rápido, fixa em 32 GB ou mais (32768 MB). Num HD ele fica quase parado.", ram, maxCustomGb), fix.Item1, fix.Item2);
            else if (ram <= 24 && managed)
                yield return new PcItem("tu-pagefile", PcItem.Ok, Tr.T("Memória virtual para o Turing"),
                    Tr.F("{0} GB de RAM, memória virtual gerenciada pelo sistema. O autor recomenda deixar fixa em 32 GB ou mais (32768 MB) no SSD mais rápido, nunca num HD.", ram));
            else if (ram <= 24 && !none)
                yield return new PcItem("tu-pagefile", PcItem.Ok, Tr.T("Memória virtual para o Turing"),
                    Tr.F("{0} GB de RAM e memória virtual de até {1} GB: o que o Turing pede. Deixe ela no SSD mais rápido, nunca num HD.", ram, maxCustomGb));
            else if (ram > 24)
                yield return new PcItem("tu-ram", PcItem.Ok, Tr.T("RAM para o Turing"), Tr.F("{0} GB de RAM: mais do que os 16 GB para os quais ele é feito.", ram));
        }
        var vram = (int)Math.Round(GpuInfo.VideoMemory / (double)GB);
        if (vram > 0)
            yield return Turing.LowSpecPc
                ? new PcItem("tu-vram", PcItem.Ok, Tr.T("Memória da placa"), Tr.F("{0} GB: é a placa para a qual o Turing foi feito. O launcher liga os ajustes de 6 GB sozinho (em CONFIGURAR, Automático).", vram))
                : vram <= 6
                    ? new PcItem("tu-vram", PcItem.Ok, Tr.T("Memória da placa"), Tr.F("{0} GB: é a placa para a qual o Turing foi feito. Com mais de 24 GB de RAM os ajustes de 6 GB ficam desligados no Automático (dá para ligar em CONFIGURAR).", vram))
                    : new PcItem("tu-vram", PcItem.Ok, Tr.T("Memória da placa"), Tr.F("{0} GB: mais do que os 6 GB para os quais o Turing é feito. Ele roda, sem os ajustes de 6 GB (dá para ligar em CONFIGURAR); outros ports podem aproveitar melhor a placa.", vram));
        if (gpuName.Length > 0 && nvCard && FrameGenCard.RtxSeries(gpuName) == 0)
            yield return new PcItem("tu-dlss", PcItem.Warn, Tr.T("Sem DLSS nesta placa"),
                Tr.F("O Turing é feito para as RTX 20 com o DLSS ligado: na {0} ele usa o upscaler do próprio jogo, e a geração de quadros fica desligada (ela precisa do DLSS).", gpuName));
    }

    // ------------------------------------------------------------------ Whiplash

    /// <summary>
    /// Os requisitos do Whiplash (README dos dois). AMD: RDNA 3 ou mais nova (a RX 6000 perde a placa), AVX2, 64 GB de
    /// RAM recomendados (cada partida reserva uns 30 a 45 GB). NVIDIA: AVX2, 32 GB com a memória virtual ligada, e no
    /// Windows 10 o D3D12 Agility (D3D12\D3D12Core.dll ao lado do programa: o pacote do launcher já traz).
    /// </summary>
    private static IEnumerable<PcItem> WhiplashNeeds(string port, string? game, string? dataDir, string gpuName, bool amdCard, bool nvCard)
    {
        var nv = port == Whiplash.NvidiaKey;
        // The v2 package is compiled for portable x86-64, with runtime SIMD detection.
        var v2 = dataDir is not null && Path.GetFullPath(dataDir).TrimEnd('\\', '/').Equals(Path.Combine(WhiplashV2.Home(port), "data"), StringComparison.OrdinalIgnoreCase);
        var name = nv ? "Whiplash NVIDIA" : "Whiplash AMD";
        if (!v2 && !System.Runtime.Intrinsics.X86.Avx2.IsSupported)
            yield return new PcItem("whip-avx2", PcItem.Bad, Tr.T("Processador sem AVX2"),
                Tr.F("O {0} precisa de um processador com AVX2 (Intel de 4ª geração ou AMD Ryzen em diante). Neste PC ele não abre.", name));
        if (!v2 && RamGb() is { } ram)
            yield return nv
                ? ram < 31
                    ? new PcItem("whip-ram", PcItem.Warn, Tr.T("Pouca RAM para o Whiplash NVIDIA"),
                        Tr.F("{0} GB de RAM: o Whiplash NVIDIA é feito para 32 GB, com a memória virtual do Windows ligada. Com menos, ligue a memória virtual (tamanho gerenciado pelo sistema) e feche o navegador e o Discord antes de jogar.", ram))
                    : new PcItem("whip-ram", PcItem.Ok, Tr.T("RAM para o Whiplash NVIDIA"), Tr.F("{0} GB de RAM (ele é feito para 32 GB, com a memória virtual ligada).", ram))
                : ram < 31
                    ? new PcItem("whip-ram", PcItem.Bad, Tr.T("Pouca RAM para o Whiplash AMD"),
                        Tr.F("{0} GB de RAM: cada partida do Whiplash AMD reserva uns 30 a 45 GB (o time recomenda 64 GB). Com menos, o jogo cai por falta de memória. Use outro port da AMD (VIctory AMD ou RAZDA4A XEN).", ram),
                        FixAction.ChangePort, Tr.T("TROCAR PARA AMD"))
                    : ram < 62
                        ? new PcItem("whip-ram", PcItem.Warn, Tr.T("RAM abaixo da recomendada pelo Whiplash"),
                            Tr.F("{0} GB de RAM: o time do Whiplash recomenda 64 GB (cada partida reserva uns 30 a 45 GB). Feche o navegador, o Discord e gravadores de tela antes de jogar, e deixe a memória virtual ligada.", ram))
                        : new PcItem("whip-ram", PcItem.Ok, Tr.T("RAM para o Whiplash AMD"), Tr.F("{0} GB de RAM (o time recomenda 64).", ram));
        if (nv && amdCard && !nvCard)
            yield return new PcItem("port", PcItem.Warn, Tr.T("Port feito para NVIDIA"),
                Tr.T("O Whiplash NVIDIA usa o DLSS e é feito para placas GeForce RTX. Para placas AMD, use o Whiplash AMD."),
                FixAction.ChangePort, Tr.T("TROCAR PARA AMD"));
        if (!nv && nvCard && !amdCard)
            // vermelho: numa NVIDIA ele cai logo ao abrir (report #12: GTX 1660 Ti, +0x2237320 em 4 s)
            yield return new PcItem("port", PcItem.Bad, Tr.T("Port feito para AMD"),
                Tr.T("O Whiplash AMD é feito e medido em placas Radeon. Para NVIDIA, use o Whiplash NVIDIA."),
                FixAction.ChangePort, Tr.T("TROCAR PARA NVIDIA"));
        if (!v2 && !nv && amdCard && System.Text.RegularExpressions.Regex.IsMatch(gpuName, @"RX\s*6\d{3}", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            yield return new PcItem("whip-gpu", PcItem.Warn, Tr.T("Placa que o Whiplash AMD ainda não segura"),
                Tr.F("O README do Whiplash AMD avisa que nas RX 6000 a placa ainda cai no meio do jogo. Na {0}, o VIctory AMD ou o RAZDA4A XEN costumam ir melhor.", gpuName));
        // Windows 10 com o Whiplash AMD: ao contrário do NVIDIA, ele não exporta o D3D12SDKVersion (não pede o Direct3D 12
        // novo da Microsoft) e não traz o D3D12Core.dll. No Windows 10 o jogo cai logo no começo em +0xb5a5f8 (read 0x68),
        // a mesma queda do cool_fox quando tirou isso (painel de 02/12: 6 PCs na primeira versão compilada).
        // Desde a 2026.11.29-b1.2 o launcher compila o Whiplash AMD com os exports e o D3D12\D3D12Core.dll junto: o aviso
        // fica só para quem ainda tem a versão sem o arquivo na pasta.
        if (!nv && OperatingSystem.IsWindows() && Environment.OSVersion.Version.Build < 22000 && game is { Length: > 0 })
        {
            var amdRoot = v2 ? Path.Combine(game, Whiplash.AmdFolder, "v2") : Path.Combine(game, Whiplash.AmdFolder);
            var amdAgility = Directory.Exists(amdRoot) && Directory.EnumerateFiles(amdRoot, "D3D12Core.dll", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 }).Any();
            if (Directory.Exists(amdRoot) && !amdAgility)
                yield return new PcItem("whip-win10", PcItem.Bad, Tr.T("O Whiplash AMD não roda no Windows 10"),
                    Tr.T("Esta versão do Whiplash AMD não traz o Direct3D 12 novo da Microsoft que o Windows 10 precisa, e o jogo fecha logo no começo. Atualize para a versão mais nova em VERSÕES (ela já traz), ou use o VIctory AMD."),
                    FixAction.Versions, Tr.T("ABRIR VERSÕES"));
        }
        // Windows 10: o Direct3D 12 dele não tem o shader model 6.6; o Whiplash NVIDIA traz o Agility SDK ao lado
        if (nv && OperatingSystem.IsWindows() && Environment.OSVersion.Version.Build < 22000 && game is { Length: > 0 })
        {
            var root = v2 ? Path.Combine(game, Whiplash.NvidiaFolder, "v2") : Path.Combine(game, Whiplash.NvidiaFolder);
            var hasAgility = Directory.Exists(root) && Directory.EnumerateFiles(root, "D3D12Core.dll", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 }).Any();
            if (Directory.Exists(root) && !hasAgility)
                yield return new PcItem("whip-agility", PcItem.Bad, Tr.T("Falta o D3D12 Agility no Windows 10"),
                    Tr.T("No Windows 10 o Whiplash NVIDIA precisa da pasta D3D12 (com o D3D12Core.dll) ao lado do programa, senão fecha ao abrir. Clique em VERSÕES e reinstale a versão: o pacote do launcher traz."));
        }
    }

    // ------------------------------------------------------------------ memória

    private static PcItem Memory()
    {
        if (!OperatingSystem.IsWindows()) return new PcItem("memory", PcItem.Ok, Tr.T("Memória"), "");
        var st = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref st)) return new PcItem("memory", PcItem.Ok, Tr.T("Memória"), "");
        var ram = (st.TotalPhys + GB / 2) / GB;
        var commit = st.TotalPageFile / GB; // o limite agora: RAM + o tamanho atual da memória virtual
        var (managed, maxCustomGb, none) = PagingFiles();
        var fix = (FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"));
        if (none)
            return new PcItem("memory", PcItem.Bad, Tr.T("Memória virtual desligada"),
                Tr.F("Com {0} GB de RAM e sem memória virtual, o jogo fica sem memória e cai (\"memory allocation failed\"). Ligue em \"Gerenciado pelo sistema\".", ram), fix.Item1, fix.Item2);
        if (!managed && (long)ram + maxCustomGb < 32)
            return new PcItem("memory", PcItem.Bad, Tr.T("Memória virtual pequena"),
                Tr.F("{0} GB de RAM + {1} GB de memória virtual: pouco para o jogo, que cai por falta de memória. Deixe em \"Gerenciado pelo sistema\" (ou pelo menos {2} GB).", ram, maxCustomGb, Math.Max(16, 40 - (long)ram)), fix.Item1, fix.Item2);
        if (managed && DriveOf(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) is { } sys)
        {
            try
            {
                var free = (ulong)new DriveInfo(sys).AvailableFreeSpace / GB;
                if (ram <= 16 && free < 20)
                    return new PcItem("memory", PcItem.Warn, Tr.T("Memória virtual sem espaço para crescer"),
                        Tr.F("Com {0} GB de RAM o jogo usa bastante memória virtual, e o {1} só tem {2} GB livres para ela crescer. Libere espaço no {1}.", ram, sys, free));
            }
            catch { /* sem o disco: segue */ }
        }
        return ram < 16
            ? new PcItem("memory", PcItem.Warn, Tr.T("Pouca RAM"), Tr.F("{0} GB de RAM: o jogo pede 16 GB. Feche o navegador e outros programas antes de jogar.", ram))
            : new PcItem("memory", PcItem.Ok, Tr.T("Memória"), Tr.F("{0} GB de RAM, memória virtual {1}.", ram, managed ? Tr.T("gerenciada pelo sistema") : Tr.F("de até {0} GB", maxCustomGb)));
    }

    /// <summary>
    /// Como está a memória virtual (registro PagingFiles): gerenciada pelo sistema ("?:\pagefile.sys" ou tamanho 0 0),
    /// tamanho fixo (soma dos máximos, em GB) ou desligada.
    /// </summary>
    private static (bool Managed, long MaxCustomGb, bool None) PagingFiles()
    {
        try
        {
            if (!OperatingSystem.IsWindows()) return (true, 0, false);
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management");
            if (k?.GetValue("PagingFiles") is not string[] entries) return (true, 0, false);
            var list = entries.Select(e => e.Trim()).Where(e => e.Length > 0).ToList();
            if (list.Count == 0) return (false, 0, true);
            var managed = false;
            long maxMb = 0;
            foreach (var e in list)
            {
                var parts = e.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts[0].StartsWith("?:", StringComparison.Ordinal) || parts.Length < 3 || (parts[1] == "0" && parts[2] == "0")) managed = true;
                else if (long.TryParse(parts[2], out var mb)) maxMb += mb;
            }
            return (managed, maxMb / 1024, false);
        }
        catch { return (true, 0, false); }
    }

    // ------------------------------------------------------------------ marcador de código-fonte

    /// <summary>Os .victory-root na pasta do jogo e nas de cima (é o que os ports procuram: ensure_outside_repo).</summary>
    public static List<string> SourceMarkers(string dir)
    {
        var found = new List<string>();
        try
        {
            for (var d = new DirectoryInfo(Path.GetFullPath(dir)); d is not null; d = d.Parent)
            {
                var f = Path.Combine(d.FullName, ".victory-root");
                if (File.Exists(f)) found.Add(f);
            }
        }
        catch { /* sem acesso a alguma pasta de cima: para ali */ }
        return found;
    }

    /// <summary>Apaga os marcadores (só arquivos pequenos: o marcador é vazio ou quase). Devolve quantos apagou.</summary>
    public static int RemoveSourceMarkers(string dir)
    {
        var n = 0;
        foreach (var f in SourceMarkers(dir))
        {
            try
            {
                if (new FileInfo(f).Length > 4096) continue; // não é o marcador: não mexe
                File.SetAttributes(f, FileAttributes.Normal);
                File.Delete(f);
                n++;
            }
            catch { /* sem permissão: fica, e o aviso continua */ }
        }
        return n;
    }

    private static string? DriveOf(string? path)
    {
        try { return string.IsNullOrEmpty(path) ? null : Path.GetPathRoot(Path.GetFullPath(path)); }
        catch { return null; }
    }

    // ------------------------------------------------------------------ mesh shaders (D3D12)

    /// <summary>
    /// A placa de mais memória de vídeo tem mesh shaders? (D3D12CreateDevice nela e CheckFeatureSupport OPTIONS7.)
    /// null = não deu para saber (sem D3D12, driver muito antigo). Leva uns 100 ms: o launcher guarda por placa.
    /// </summary>
    public static bool? MeshShaders()
    {
        if (!OperatingSystem.IsWindows()) return null;
        IntPtr factory = IntPtr.Zero, best = IntPtr.Zero, device = IntPtr.Zero;
        try
        {
            var iidFactory = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
            if (CreateDXGIFactory1(ref iidFactory, out factory) < 0) return null;
            var enumAdapters1 = Method<EnumAdapters1Fn>(factory, 12);
            ulong bestVram = 0;
            for (uint i = 0; i < 16; i++)
            {
                if (enumAdapters1(factory, i, out var adapter) < 0 || adapter == IntPtr.Zero) break;
                if (Method<GetDesc1Fn>(adapter, 10)(adapter, out var desc) >= 0 && (desc.Flags & 2) == 0 && desc.DedicatedVideoMemory.ToUInt64() > bestVram)
                {
                    if (best != IntPtr.Zero) Release(best);
                    best = adapter;
                    bestVram = desc.DedicatedVideoMemory.ToUInt64();
                }
                else Release(adapter);
            }
            var iidDevice = new Guid("189819f1-1db6-4b57-be54-1821339b85f7"); // ID3D12Device
            if (D3D12CreateDevice(best, 0xb000 /* D3D_FEATURE_LEVEL_11_0 */, ref iidDevice, out device) < 0 || device == IntPtr.Zero) return null;
            var opts = new Options7();
            var check = Method<CheckFeatureSupportFn>(device, 13); // ID3D12Device::CheckFeatureSupport
            if (check(device, 32 /* D3D12_FEATURE_D3D12_OPTIONS7 */, ref opts, (uint)Marshal.SizeOf<Options7>()) < 0)
                return false; // runtime que nem conhece OPTIONS7 (Windows antigo): também não tem mesh shaders
            return opts.MeshShaderTier > 0;
        }
        catch { return null; }
        finally
        {
            if (device != IntPtr.Zero) Release(device);
            if (best != IntPtr.Zero) Release(best);
            if (factory != IntPtr.Zero) Release(factory);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Options7 { public int MeshShaderTier, SamplerFeedbackTier; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDesc1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumAdapters1Fn(IntPtr self, uint index, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetDesc1Fn(IntPtr self, out AdapterDesc1 desc);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CheckFeatureSupportFn(IntPtr self, int feature, ref Options7 data, uint size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate uint ReleaseFn(IntPtr self);

    private static T Method<T>(IntPtr com, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(com), slot * IntPtr.Size));

    private static void Release(IntPtr com)
    {
        try { Method<ReleaseFn>(com, 2)(com); } catch { /* ignora */ }
    }

    [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);
    [DllImport("d3d12.dll")] private static extern int D3D12CreateDevice(IntPtr adapter, int minFeatureLevel, ref Guid riid, out IntPtr device);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
