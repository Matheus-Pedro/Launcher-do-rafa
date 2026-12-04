using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>Um relatório de erro: o que aconteceu, com qual port e, se tiver, o log dele.</summary>
/// <param name="Kind">Título curto ("O jogo caiu", "Erro ao instalar o Victory"...).</param>
/// <param name="Message">O que aconteceu, em uma ou poucas linhas.</param>
/// <param name="Port">Port e versão para ler ("Victory NVIDIA v2026.11.29.01"). Vazio = não se aplica.</param>
/// <param name="LogFile">O log para anexar (só o fim dele vai). null = sem log.</param>
/// <param name="Signature">O que identifica "o mesmo erro" (agrupa no servidor e não manda o mesmo várias vezes no dia).</param>
public sealed record ErrorReport(string Kind, string Message, string Port = "", string? LogFile = null, string? Signature = null)
{
    /// <summary>"nvidia", "amd", "sixmoon", "donnie", "darner", "coolfox"... (a chave do port).</summary>
    public string PortKey { get; init; } = "";
    /// <summary>A versão do port (tag ou wave).</summary>
    public string Version { get; init; } = "";
    /// <summary>Um erro conhecido (KnownProblem.Code): vai sem log, só para a conta.</summary>
    public string? Known { get; init; }
    /// <summary>
    /// Da partida, para o autor do port achar a causa: as opções do port, se o mod menu estava ligado e com quantos
    /// minutos caiu. Lido depois que o jogo fechou (não pesa no jogo). null = não é de uma partida.
    /// </summary>
    public IReadOnlyDictionary<string, string>? GameSettings { get; init; }
    public bool? ModMenuOn { get; init; }
    public double? Minutes { get; init; }
}

/// <summary>Um problema que já se sabe o que é, com o que a pessoa pode fazer (e o botão que faz).</summary>
public sealed record KnownProblem(string Code, string Advice, FixAction Fix = FixAction.None, string FixLabel = "");

/// <summary>Uma partida, para a conta de compatibilidade: funcionou ou não, em que PC e a que FPS.</summary>
/// <param name="Result">"ok" (jogou e fechou), "caiu" (caiu no meio) ou "nao_abriu".</param>
/// <param name="Settings">As configurações do port que valeram na partida (para o painel ligar FPS e configuração).</param>
public sealed record SessionReport(string Result, string PortKey, string Version, double Minutes, double? FpsAvg, double? FpsLow, string? Known = null,
    IReadOnlyDictionary<string, string>? Settings = null)
{
    /// <summary>Quantas leituras de FPS "em jogo" valeram (uma a cada 4 s com a pessoa jogando de verdade).</summary>
    public int Samples { get; init; }
    /// <summary>Minutos jogando de verdade (janela na frente e mexendo), que foram medidos.</summary>
    public double ActiveMinutes { get; init; }
    /// <summary>O FPS na tela com a geração de quadros ligada (o FpsAvg é sempre o do jogo, sem os quadros gerados).</summary>
    public double? FpsFrameGen { get; init; }
    /// <summary>O que o jogo usou do PC na partida (RAM, memória de vídeo, o que sobrou): GameUsage. null = não medido.</summary>
    public GameUsage.Result? Usage { get; init; }
    /// <summary>Partida aberta pelo botão MOD MENU: o resumo do que o menu fez (ModMenu.Report). null = sem mod menu.</summary>
    public IReadOnlyDictionary<string, object?>? ModMenu { get; init; }
}

/// <summary>
/// Manda os erros (o launcher que deu erro ou caiu, o jogo que não abriu ou caiu) e o resultado de cada partida para
/// o servidor do launcher (servidor-online, o mesmo do contador de online). Lá os erros iguais viram uma linha só, com
/// a conta, e as partidas viram a tabela de compatibilidade por placa (quantos PCs rodaram, FPS médio). O alerta no
/// Discord sai do servidor, só para erro de um tipo novo: o webhook não fica mais aqui, no código público.
///
/// Privacidade: o código do PC é sorteado na instalação (Settings.InstallId); o nome do usuário do Windows e o do PC
/// saem dos caminhos e do log antes de enviar; vai só o fim do log (o que mostra o erro), a placa, o processador, a
/// memória e a versão do Windows. Dá para desligar em PASTAS.
/// Sem spam: o mesmo erro vai uma vez por dia, e no máximo 12 relatórios de erro por dia em cada PC.
/// </summary>
public static class ErrorReports
{
    private const int MaxPerDay = 12;
    /// <summary>Quanto do fim do log vai (o servidor aceita até uns 600 KB).</summary>
    private const int LogTailBytes = 500_000;

    /// <summary>Onde o launcher guarda um erro que o derrubou, para mandar quando abrir de novo.</summary>
    public static string PendingCrashFile => Path.Combine(Settings.Dir, "erro-pendente.txt");

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>
    /// Manda o relatório (em segundo plano; nunca joga erro). true = foi. Não manda se a pessoa desligou, se não tem
    /// servidor configurado, se o mesmo erro já foi hoje ou se já foram muitos hoje.
    /// </summary>
    public static async Task<bool> SendAsync(Settings settings, Config cfg, ErrorReport report)
    {
        try
        {
            if (!settings.SendErrorReports || !Online.Enabled(cfg)) return false;

            var now = DateTimeOffset.UtcNow;
            var sig = Hash(report.Signature ?? report.Kind + "|" + report.Message + "|" + report.Port);
            lock (settings.ErrorReportsSent)
            {
                foreach (var old in settings.ErrorReportsSent.Where(p => now - p.Value > TimeSpan.FromDays(1)).Select(p => p.Key).ToList())
                    settings.ErrorReportsSent.Remove(old);
                if (settings.ErrorReportsSent.ContainsKey(sig) || settings.ErrorReportsSent.Count >= MaxPerDay) return false;
                settings.ErrorReportsSent[sig] = now; // marca antes: dois erros iguais ao mesmo tempo não vão os dois
            }
            settings.Save();

            var log = report.Known is null && report.LogFile is { } f && File.Exists(f) ? Redact(Tail(f)) : "";
            var body = Pc(settings, new Dictionary<string, object?>
            {
                ["sig"] = sig,
                ["kind"] = report.Kind,
                ["message"] = Clip(Redact(report.Message), 2000),
                ["known"] = report.Known,
                ["port"] = report.PortKey,
                ["version"] = report.Version.Length > 0 ? report.Version : report.Port,
                ["log"] = log,
                // para o autor do port: o driver (vem junto do nome da placa), o agendamento de GPU, a memória total
                ["gpu_full"] = Clip(GpuInfo.Current, 300),
                ["hags"] = PcCheck.HardwareScheduling(),
                ["commit_gb"] = CommitLimitGb(),
                ["context"] = report.Minutes is null && report.GameSettings is null ? null : new Dictionary<string, object?>
                {
                    ["settings"] = CleanSettings(report.GameSettings)?.Take(40).ToDictionary(p => p.Key, p => p.Value),
                    ["mod_menu"] = report.ModMenuOn,
                    ["minutes"] = report.Minutes is { } m ? Math.Round(m, 1) : null,
                },
            });
            return await PostAsync(cfg, "/report", body);
        }
        catch { return false; } // sem internet, servidor fora: não atrapalha nada
    }

    /// <summary>Manda o resultado de uma partida (para a tabela de compatibilidade). Nunca joga erro.</summary>
    public static async Task<bool> SendSessionAsync(Settings settings, Config cfg, SessionReport s)
    {
        try
        {
            if (!settings.SendErrorReports || !Online.Enabled(cfg)) return false;
            var body = Pc(settings, new Dictionary<string, object?>
            {
                ["result"] = s.Result,
                ["port"] = s.PortKey,
                ["version"] = s.Version,
                ["minutes"] = Math.Round(s.Minutes, 1),
                ["fps_avg"] = s.FpsAvg is { } a ? Math.Round(a, 1) : null,
                ["fps_low"] = s.FpsLow is { } l ? Math.Round(l, 1) : null,
                ["fps_fg"] = s.FpsFrameGen is { } g ? Math.Round(g, 1) : null,
                ["mod_menu"] = s.ModMenu,
                // o pico de RAM, de memória reservada e de memória de vídeo do jogo, e o mínimo livre no Windows (GB)
                ["ram_game"] = s.Usage?.RamGb,
                ["commit_game"] = s.Usage?.CommitGb,
                ["vram_game"] = s.Usage?.VramGb,
                ["ram_free_min"] = s.Usage?.RamFreeMinGb,
                ["commit_free_min"] = s.Usage?.CommitFreeMinGb,
                ["known"] = s.Known,
                ["samples"] = s.Samples,
                ["active_minutes"] = Math.Round(s.ActiveMinutes, 1),
                // só as opções com valor (vazio = o padrão do port), sem caminhos de pasta
                ["settings"] = CleanSettings(s.Settings)?.Take(60).ToDictionary(p => p.Key, p => p.Value),
            });
            return await PostAsync(cfg, "/session", body);
        }
        catch { return false; }
    }

    /// <summary>Só as opções com valor (vazio = o padrão do port), sem caminhos de pasta.</summary>
    private static IEnumerable<KeyValuePair<string, string>>? CleanSettings(IReadOnlyDictionary<string, string>? s) =>
        s?.Where(p => p.Value.Length is > 0 and <= 60 && !p.Value.Contains('\\') && !p.Value.Contains(':'));

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct PerfInfo
    {
        public uint Cb; public UIntPtr CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache,
            KernelTotal, KernelPaged, KernelNonpaged, PageSize; public uint HandleCount, ProcessCount, ThreadCount;
    }
    [System.Runtime.InteropServices.DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetPerformanceInfo(out PerfInfo info, uint cb);

    /// <summary>A memória total que o Windows deixa usar (RAM + memória virtual), em GB: pouca derruba os ports. null = não deu para ler.</summary>
    private static double? CommitLimitGb()
    {
        try
        {
            if (!OperatingSystem.IsWindows()) return null;
            var size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<PerfInfo>();
            if (!GetPerformanceInfo(out var p, size)) return null;
            return Math.Round((double)p.CommitLimit * (double)p.PageSize / (1L << 30));
        }
        catch { return null; }
    }

    /// <summary>O PC para o REPORTAR UM PROBLEMA: placa (com o driver), memória, processador, Windows, sem nada da pessoa.</summary>
    public static Dictionary<string, object?> PcSummary()
    {
        var ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        return new Dictionary<string, object?>
        {
            ["gpu"] = MainGpu(),
            ["gpu_full"] = Clip(GpuInfo.Current, 300),
            ["vram"] = GpuInfo.VideoMemory > 0 ? Math.Round(GpuInfo.VideoMemory / (double)(1UL << 30)) : null,
            ["ram"] = ram > 0 ? Math.Round(ram / (double)(1L << 30)) : null,
            ["commit_gb"] = CommitLimitGb(),
            ["cpu"] = CpuName(),
            ["os"] = Environment.OSVersion.VersionString,
            ["hags"] = PcCheck.HardwareScheduling(),
        };
    }

    /// <summary>O que vai em todo relatório: o código do PC (sorteado) e o PC sem nada da pessoa.</summary>
    private static Dictionary<string, object?> Pc(Settings settings, Dictionary<string, object?> d)
    {
        d["pc"] = settings.InstallId;
        d["launcher"] = AppInfo.Version.ToString(3);
        d["gpu"] = MainGpu();
        d["vram"] = GpuInfo.VideoMemory > 0 ? Math.Round(GpuInfo.VideoMemory / (double)(1UL << 30)) : null;
        var ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        d["ram"] = ram > 0 ? Math.Round(ram / (double)(1L << 30)) : null;
        d["cpu"] = CpuName();
        d["os"] = Environment.OSVersion.VersionString;
        return d;
    }

    private static async Task<bool> PostAsync(Config cfg, string path, Dictionary<string, object?> body)
    {
        using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var resp = await Http.PostAsync(cfg.OnlineUrl.TrimEnd('/') + path, content);
        return resp.IsSuccessStatusCode;
    }

    /// <summary>A placa principal, sem a versão do driver (a de mais memória de vídeo, que é a que roda o jogo).</summary>
    public static string MainGpu()
    {
        var cards = GpuInfo.Current.Split(" | ", StringSplitOptions.RemoveEmptyEntries)
                                   .Select(c => Regex.Replace(c, @"\s+[\d.]+$", "").Trim()).ToList();
        return cards.FirstOrDefault(c => !c.Contains("Intel", StringComparison.OrdinalIgnoreCase)
                                         && !Regex.IsMatch(c, @"Radeon\(TM\) Graphics|Radeon Graphics", RegexOptions.IgnoreCase))
               ?? cards.FirstOrDefault() ?? "";
    }

    private static string? _cpu;

    /// <summary>O nome do processador (do registro do Windows), ex.: "AMD Ryzen 5 5600 6-Core Processor".</summary>
    public static string CpuName()
    {
        if (_cpu is not null) return _cpu;
        _cpu = "";
        try
        {
            if (OperatingSystem.IsWindows())
                _cpu = (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                    "ProcessorNameString", "") as string)?.Trim() ?? "";
        }
        catch { /* sem o nome */ }
        return _cpu;
    }

    // ------------------------------------------------------------------ problemas conhecidos

    /// <summary>
    /// Erros que já se sabe o que são: a pessoa recebe o que fazer (em vez de achar que é bug), e o relatório vai sem
    /// log, só para a conta. Lê o texto do erro (a linha da queda ou a mensagem).
    /// </summary>
    /// <summary>
    /// Por que o port não abriu, do que ele escreveu na janela (o arquivo do JOGAR). A última linha costuma ser o "pause"
    /// do script ("Pressione qualquer tecla para continuar"): o motivo de verdade vem antes, no "Error: ..." e no "Caused by:"
    /// (o RAZDA4A XEN, o Victory e a família escrevem assim). Visto no painel em 02/12: DLL do FSR faltando, DLL do jogo
    /// corrompida, DLLs do jogo faltando e placa sem Direct3D 12, todos chegando só como "Pressione qualquer tecla".
    /// </summary>
    public static string? StartFailureReason(string tail)
    {
        static bool Pause(string l) =>
            Regex.IsMatch(l, @"^(pressione qualquer tecla|press any key|presione cualquier tecla|appuyez sur une touche|нажмите любую клавишу)", RegexOptions.IgnoreCase);
        var lines = tail.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !Pause(l)).ToList();
        if (lines.Count == 0) return null;
        // o último "Error: ..." e o que vem no "Caused by:" logo depois (a causa de verdade)
        var e = lines.FindLastIndex(l => l.StartsWith("Error:", StringComparison.Ordinal));
        if (e >= 0)
        {
            var error = lines[e]["Error:".Length..].Trim();
            var c = lines.FindIndex(e + 1, l => l.StartsWith("Caused by:", StringComparison.Ordinal));
            var cause = c >= 0 && c + 1 < lines.Count ? lines[c + 1].Trim() : null;
            return cause is { Length: > 0 } ? $"{error}: {cause}" : error;
        }
        return lines[^1];
    }

    /// <summary>
    /// O launcher conferiu a placa de mais memória de vídeo do PC (PcCheck.MeshShaders, guardado por placa e driver):
    /// true = ela tem mesh shaders. null = não conferiu ainda. Um "sem mesh shaders" com ela tendo vira outro aviso.
    /// </summary>
    public static volatile string? GpuMeshChecked;

    /// <summary>
    /// A queda com o que veio antes dela no log. "unhandled exception 0xc0000005/0x80000003 at ...-image-....dll+0x..."
    /// é só onde o jogo parou, e não diz por quê; o motivo costuma estar nas linhas de antes. Painel, 03 e 04/12: no
    /// Donnie AMD, 30 quedas em 27 PCs (em +0x23cf683, "write 0x0", e +0x5149aec) chegavam como erro desconhecido, e
    /// os logs mostravam a memória da placa acima do que cabe nela (vram_mb maior que vram_budget_mb), o Windows
    /// recusando memória (0x8007000E) ou a placa parando (0x887A0005) logo antes. Sem esse contexto, o mesmo de Classify.
    /// </summary>
    public static KnownProblem? Classify(string? crash, string? logPath)
    {
        if (Classify(crash) is { } known) return known;
        if (crash is null || logPath is null || !crash.Contains("unhandled exception", StringComparison.OrdinalIgnoreCase)) return null;
        var lines = Tail(logPath).Replace("\r", "").Split('\n');
        var end = Array.FindLastIndex(lines, l => l.Contains(crash.Length > 60 ? crash[^60..] : crash, StringComparison.Ordinal));
        if (end < 0) end = lines.Length;
        var before = lines[Math.Max(0, end - 200)..end];

        // o jogo pediu um pedaço de um arquivo .rpf e ele não descompactou (DirectStorage, "request failed: zlib ...
        // hr=0x8007000d", dados inválidos): o arquivo está corrompido, e todo port cai no mesmo carregamento (report #41,
        // 04/12: levels.rpf, RTX 5080, "todos os ports fecham na tela de carregamento")
        var bad = before.LastOrDefault(l => l.Contains("request failed", StringComparison.OrdinalIgnoreCase)
                                            && l.Contains("0x8007000d", StringComparison.OrdinalIgnoreCase));
        if (bad is not null)
        {
            var name = Regex.Match(bad, @"([\w.-]+\.rpf)", RegexOptions.IgnoreCase) is { Success: true } m ? m.Groups[1].Value : ".rpf";
            return new KnownProblem("arquivos_jogo", Tr.F("O jogo não conseguiu ler o arquivo {0}: ele está corrompido na pasta do jogo, e qualquer port cai no mesmo carregamento. Copie esse arquivo de novo (de uma cópia boa e completa) ou baixe a pasta do jogo outra vez.", name));
        }

        // a última medida da memória da placa antes de cair ("gpu memory heartbeat ... vram_mb=7787 vram_budget_mb=7069"):
        // sai de tempos em tempos, então procura no fim do log inteiro, não só nas linhas de perto da queda
        var beat = lines[..end].LastOrDefault(l => l.Contains("vram_budget_mb=", StringComparison.Ordinal));
        if (beat is not null
            && Regex.Match(beat, @"\bvram_mb=(\d+)") is { Success: true } used
            && Regex.Match(beat, @"\bvram_budget_mb=(\d+)") is { Success: true } budget
            && long.Parse(used.Groups[1].Value) > long.Parse(budget.Groups[1].Value))
            return new KnownProblem("vram_cheia", Tr.T("A memória da placa de vídeo encheu (o jogo passou do que cabe nela) e o port caiu. Use o preset mais leve ou baixe a resolução e as texturas em CONFIGURAR, e feche o que usa a placa enquanto joga (navegador, gravação de tela, overlays)."),
                FixAction.PresetPerformance, Tr.T("USAR O PRESET MAIS LEVE"));

        var context = string.Join('\n', before).ToLowerInvariant();
        if (context.Contains("0x8007000e") || context.Contains("recursos de memória insuficientes") || context.Contains("e_outofmemory")
            || context.Contains("not enough memory resources"))
            return Classify("0x8007000e");
        if (context.Contains("0x887a0005") || context.Contains("0x887a0006") || context.Contains("0x887a0007")
            || context.Contains("device removed") || context.Contains("dxgi_error_device"))
            return Classify("device removed");
        return null;
    }

    public static KnownProblem? Classify(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var t = text.ToLowerInvariant();
        // placa sem Direct3D 12 no nível que o jogo pede (GT 730, placas de vídeo antigas): antes do "device removed",
        // porque o 0x887A0004 (DXGI_ERROR_UNSUPPORTED) também aparece aqui e virava "a placa parou de responder"
        if (t.Contains("there is no host gpu") || t.Contains("no host d3d12 device"))
            return new KnownProblem("sem_d3d12", Tr.T("Sua placa de vídeo não roda o Direct3D 12 do jogo (placas antigas, como a GT 730, ou sem driver de vídeo instalado). Atualize o driver da placa; se continuar, o jogo precisa de uma placa mais nova."),
                FixAction.Driver, Tr.T("ATUALIZAR O DRIVER"));
        // uma DLL do jogo vazia ou cortada (cópia incompleta, ou zerada pelo disco ou pelo antivírus)
        if (t.Contains("malformed image") || t.Contains("could not read file magic"))
            return new KnownProblem("arquivos_jogo", Tr.T("Um arquivo do jogo está vazio ou corrompido (veja o nome no erro: libHttpClient.GDK.dll, XboxBvhBuilder.dll...). Copie a pasta do jogo de novo, inteira, de uma cópia só. Em SEU PC ESTÁ PRONTO? o launcher confere os arquivos do jogo."),
                FixAction.None, "");
        // os arquivos .rpf do jogo faltando ou estragados (o Donnie confere antes de rodar: os 22 da versão do jogo
        // começam com "RPF9"; um download interrompido ou retomado deixa o começo zerado). Report #42, 04/12
        if (t.Contains("do not start as rpf9") || t.Contains("is not an rpf9 archive") || t.Contains("cannot read the startup archive"))
            return new KnownProblem("arquivos_jogo", Tr.T("Os arquivos .rpf do jogo estão estragados (o nome deles está no erro): o começo deles não é o de um arquivo do jogo, o que acontece com download interrompido ou retomado, cópia pela metade ou disco com problema. Copie a pasta do jogo de novo, inteira, de uma cópia só."),
                FixAction.ChangeFolder, Tr.T("ESCOLHER OUTRA PASTA"));
        if (t.Contains("of the game's archives are not beside"))
            return new KnownProblem("arquivos_jogo", Tr.T("Faltam arquivos .rpf do jogo na pasta escolhida (o nome deles está no erro). Escolha a pasta que tem o game_scarlett_master.exe e todos os arquivos do jogo; se um deles estiver com outro nome, como \"appdata0 (1).rpf\", tire o \" (1)\"."),
                FixAction.ChangeFolder, Tr.T("ESCOLHER OUTRA PASTA"));
        // as DLLs do próprio jogo não estão na pasta (a pasta escolhida não é a do jogo, ou a cópia veio pela metade)
        if (t.Contains("own dlls are missing") || t.Contains("the package is incomplete"))
            return new KnownProblem("arquivos_jogo", Tr.T("Faltam arquivos do jogo na pasta escolhida (libHttpClient.GDK.dll, XboxBvhBuilder.dll, Bink2Scarlett.dll...): ela não é a pasta do jogo inteira, ou a cópia veio pela metade. Escolha a pasta que tem o game_scarlett_master.exe e todas as DLLs do jogo."),
                FixAction.ChangeFolder, Tr.T("ESCOLHER OUTRA PASTA"));
        // a DLL do FSR da pasta do port não carregou: faltando (o antivírus apaga) ou de outra versão
        if (t.Contains("fidelityfx") && (t.Contains("did not load") || t.Contains("os error 126")))
            return new KnownProblem("port_incompleto", Tr.T("Falta um arquivo do port (as DLLs do FSR, na pasta fidelityfx): o antivírus costuma apagar. Adicione a pasta do jogo nas exclusões do antivírus e reinstale o port em VERSÕES (a mesma versão serve)."),
                FixAction.Versions, Tr.T("REINSTALAR EM VERSÕES"));
        if (t.Contains("memory allocation of") || t.Contains("0x8007000e") || t.Contains("recursos de memória insuficientes")
            || t.Contains("out of memory") || t.Contains("e_outofmemory") || t.Contains("not enough memory"))
            return new KnownProblem("sem_memoria", Tr.T("O Windows ficou sem memória (RAM + memória virtual). Deixe a memória virtual em \"Gerenciado pelo sistema\" num SSD com uns 30 GB livres e feche o que pesa (navegador, gravação de tela) antes de jogar."),
                FixAction.VirtualMemory, Tr.T("AJUSTAR A MEMÓRIA VIRTUAL"));
        if (t.Contains("inside the victory source tree") || t.Contains("outside the repository") || t.Contains(".victory-root"))
            return new KnownProblem("codigo_fonte", Tr.T("Tem um arquivo .victory-root na pasta do jogo (veio do código-fonte de um port extraído ali), e os ports se recusam a gravar nessa pasta. Apagar esse arquivo resolve: ele é vazio."),
                FixAction.RemoveSourceMarker, Tr.T("APAGAR O ARQUIVO"));
        // Só o que diz que falta mesh shaders (ou o shader model 6.6) na placa. Antes era qualquer linha com "mesh shader":
        // o Darner escreve linhas normais assim no pré-compilar ("a wave reduction in a mesh shader", que é um shader
        // que ele não traduz, e até "host mesh shader support mesh=true"), e quem tinha uma RTX 5050 lia "Sua placa não
        // tem mesh shaders" (Discord, 04/12).
        if (t.Contains("no d3d12 mesh shaders") || t.Contains("no mesh shaders") || t.Contains("no device with mesh shaders")
            || t.Contains("mesh shaders are not supported") || t.Contains("mesh shaders not supported") || t.Contains("mesh shader tier: not supported")
            || t.Contains("no shader model 6.6") || t.Contains("no sm 6.6") || t.Contains("shader model 6.6 is not supported")
            || t.Contains("shader model 6.6 not supported") || t.Contains("requires shader model 6.6"))
        {
            // o launcher já conferiu que a placa principal tem: o port deve ter ido para outra placa do PC
            if (GpuMeshChecked == "1")
                return new KnownProblem("mesh_outra_placa", Tr.T("O port disse que a placa de vídeo não tem mesh shaders, mas o launcher conferiu que a sua tem. Ele pode ter usado outra placa do PC (a integrada do processador, comum em notebooks). Mande um report pelo launcher com o log, para a gente ver qual placa ele escolheu."));
            return new KnownProblem("sem_mesh_shaders", Tr.T("Sua placa não tem mesh shaders (GeForce GTX 10 ou mais antiga, Radeon RX 5000 ou mais antiga): este port não desenha o mundo nela. O Old Wolf foi feito para essas placas, como a RX 580."),
                FixAction.ChangePort, Tr.T("TROCAR PARA O OLD WOLF"));
        }
        if (t.Contains("contém um vírus") || t.Contains("contains a virus") || t.Contains("software possivelmente indesejado")
            || t.Contains("potentially unwanted software") || t.Contains("0x800700e1")
            // Win32 225 (ERROR_VIRUS_INFECTED) ao abrir o programa do port: "An error occurred trying to start process ... (225)"
            || t.Contains("win32exception (225)") || t.Contains("(225):"))
            return new KnownProblem("antivirus", Tr.T("O antivírus (Windows Defender) bloqueou um arquivo do port: é um falso positivo comum em programas novos. Adicione a pasta do jogo e a pasta Temp\\LauncherDoRafa nas exclusões do antivírus e clique em TENTAR NOVAMENTE."),
                FixAction.Antivirus, Tr.T("ABRIR O ANTIVÍRUS"));
        // o port gravou um comando que a placa recusou e para o jogo ("a host command list did not close ... 0x80070057",
        // depois "host GPU failure"): visto no Donnie 0.1.9 e no sixmoon 1.2.5 (reports #33 a #37, 04/12). Sai sem código
        // de queda, e a partida entrava como "ok".
        if (t.Contains("command list did not close") || t.Contains("host gpu failure"))
            return new KnownProblem("comando_invalido", Tr.T("O port mandou para a placa de vídeo um comando que ela recusou e fechou o jogo (\"a host command list did not close\"). É uma falha do port, não do seu PC. Tente outra versão em VERSÕES ou outro port; mande um report com o log se acontecer sempre no mesmo lugar."),
                FixAction.Versions, Tr.T("TENTAR OUTRA VERSÃO"));
        if (t.Contains("dxgi_error_device_removed") || t.Contains("device removed") || t.Contains("0x887a0004") || t.Contains("0x887a0005")
            || t.Contains("0x887a0006") || t.Contains("device_hung") || t.Contains("0x887a0007"))
            return new KnownProblem("driver_caiu", Tr.T("A placa de vídeo parou de responder ao jogo (device removed). Pode ser esta versão do port: tente uma anterior em VERSÕES. Se continuar, atualize o driver de vídeo e tire overclock ou undervolt."),
                FixAction.Versions, Tr.T("TENTAR OUTRA VERSÃO"));
        // 0x80000003 nesses pontos: a conferência dos dados do jogo na abertura (arquivos .rpf cortados, de outra cópia ou
        // com blocos zerados): docs/crash-addresses.md do Victory. Visto no foxhound, no cool_fox e no Victory.
        if (t.Contains("+0x1ce6e13") || t.Contains("+0x29defb1"))
            return new KnownProblem("arquivos_jogo", Tr.T("O jogo parou ao conferir os próprios arquivos: algum arquivo .rpf da pasta do jogo está incompleto, zerado ou é de outra cópia. Baixe a pasta do jogo de novo (de uma cópia só, completa) ou troque os arquivos com defeito. Em SEU PC ESTÁ PRONTO? o launcher aponta quais."),
                FixAction.None, "");
        // 0x80000003 em +0x2219650 na abertura, a toda partida desde uma mudança de configuração: o perfil de console não
        // aguenta o tamanho de imagem escolhido (no Series S, a imagem de 1920x1080 do DLAA; docs/crash-addresses.md do
        // Victory e do Donnie). Report #14 do painel (Leila, 03/12): não abria mais desde o Alt+F4.
        // Com o jogo preparado com orçamentos maiores ("-p<hash>" no nome da imagem: o Donnie no Series X em 4K ou DLAA,
        // heap_budget.rs) a mesma parada é falta de memória do próprio jogo para essa imagem, não o Series S: 21 quedas
        // em 8 PCs no Donnie 0.1.6 (painel, 03/12), todas com a imagem "-p...". O conserto é o mesmo (voltar ao padrão).
        if (t.Contains("+0x2219650") && System.Text.RegularExpressions.Regex.IsMatch(t, @"-image-[0-9a-f]+-p[0-9a-f]+\.dll"))
            return new KnownProblem("tamanho_imagem", Tr.T("O jogo parou porque ficou sem memória para o tamanho de imagem escolhido (Series X em 4K ou DLAA). O launcher volta as configurações do port para o padrão e é só jogar de novo; depois, prefira 1440p ou o DLSS em Qualidade."),
                FixAction.SceneSize, Tr.T("CORRIGIR A IMAGEM"));
        if (t.Contains("+0x2219650"))
            return new KnownProblem("tamanho_imagem", Tr.T("O jogo parou na abertura porque o perfil de console não aguenta o tamanho de imagem escolhido (no Series S, a imagem 1920x1080 do DLAA). O launcher volta essa opção para 720p (ou as configurações do port para o padrão) e é só jogar de novo."),
                FixAction.SceneSize, Tr.T("CORRIGIR A IMAGEM"));
        // cool_fox: cai 2 a 3 s depois de abrir, logo depois de a placa recusar pipelines do jogo ("host pipeline refused ...
        // 0x80070057"), lendo um ponteiro nulo em +0xb5a5f8. Painel, 25/11 a 02/12: 73 quedas em 34 PCs, quase todas em
        // placas mais antigas ou mais fracas (GTX 1650/1660/1080 Ti, RX 580/5600 XT/6600M). É do port: o que resolve é outro port.
        if (t.Contains("+0xb5a5f8"))
            return new KnownProblem("port_placa", Tr.T("Este port caiu logo na abertura com a sua placa de vídeo (a placa recusou partes do jogo). Isso acontece no cool_fox com várias placas. Experimente outro port: o VIctory AMD ou o sixmoon nas AMD, o Victory NVIDIA ou o sixmoon nas NVIDIA."),
                FixAction.ChangePort, Tr.T("TROCAR DE PORT"));
        // 0xc0e90002 (STATUS_SYSTEM_INTEGRITY_POLICY_VIOLATION) ou o Win32 4551: o Controle Inteligente de Aplicativos (ou
        // uma política de controle de aplicativos) barrou a cópia do jogo que o port prepara (victory-image-....dll, sem
        // assinatura). Aparece como "Imagem Incorreta ... não foi projetado para ser executado no Windows".
        if (t.Contains("0xc0e90002") || t.Contains("c0e90002") || t.Contains("(4551)") || t.Contains("integrity policy"))
            return new KnownProblem("smart_app_control", Tr.T("O Windows bloqueou os arquivos que o port prepara para abrir o jogo (Controle Inteligente de Aplicativos): ele não deixa rodar arquivos novos sem assinatura digital, e os ports não têm. Para jogar, desligue em Segurança do Windows → Controle de aplicativos e do navegador → Controle Inteligente de Aplicativos. Atenção: desligado, ele só volta reinstalando o Windows."),
                FixAction.SmartAppControl, Tr.T("ABRIR A SEGURANÇA DO WINDOWS"));
        if (t.Contains("0xc0000135") || t.Contains("dll was not found") || t.Contains("não foi encontrad") || t.Contains("missing dll"))
            return new KnownProblem("arquivo_faltando", Tr.T("Falta um arquivo do port ou do jogo. Confira se a pasta do jogo está completa e clique em TENTAR NOVAMENTE para o launcher baixar o port de novo."));
        return null;
    }

    // ------------------------------------------------------------------ texto

    /// <summary>Tira o nome do usuário e do PC (aparecem nos caminhos: C:\Users\&lt;nome&gt;\...).</summary>
    public static string Redact(string text)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        // a pasta do usuário escrita de três jeitos: C:\Users\nome, C:/Users/nome e C:\\Users\\nome (em JSON)
        // (as regras do Bundle.ps1 do Whiplash Launcher)
        if (profile.Length > 3)
            foreach (var form in new[] { profile.Replace("\\", "\\\\"), profile, profile.Replace('\\', '/') })
                text = text.Replace(form, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        // os nomes mais compridos primeiro: um nome que contém o outro não sobra pela metade
        foreach (var name in new[] { Environment.UserName, Environment.MachineName }.OrderByDescending(n => n.Length))
            if (name.Length >= 3)
                text = Regex.Replace(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}])", "<oculto>", RegexOptions.IgnoreCase);
        return text;
    }

    /// <summary>O fim do log (o erro fica no fim), começando numa linha inteira. O jogo pode estar escrevendo nele.</summary>
    internal static string Tail(string path)
    {
        try
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var start = Math.Max(0, s.Length - LogTailBytes);
            s.Seek(start, SeekOrigin.Begin);
            using var r = new StreamReader(s, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var text = r.ReadToEnd();
            if (start > 0 && text.IndexOf('\n') is var nl and >= 0) text = $"[... começo do log cortado ...]\n{text[(nl + 1)..]}";
            return text;
        }
        catch { return ""; }
    }

    // ------------------------------------------------------------------ logs dos ports

    /// <summary>O log mais novo de uma pasta de logs (*.log ou *.txt). null = não tem.</summary>
    public static string? NewestLog(string? dir)
    {
        try
        {
            if (dir is null || !Directory.Exists(dir)) return null;
            return new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.TopDirectoryOnly)
                .Where(f => f.Extension.Equals(".log", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;
        }
        catch { return null; }
    }

    /// <summary>
    /// O jeito como os ports da família do Victory (Rust) caem: "panicked at", "memory allocation of N bytes failed",
    /// exceção do Windows (0xC0000005...), breakpoint (0x80000003), driver que caiu. Devolve a linha do erro, ou null.
    /// </summary>
    public static string? CrashLine(string path)
    {
        var tail = Tail(path);
        if (tail.Length == 0) return null;
        string[] marks = ["panicked at", "memory allocation of", "stack overflow", "exception_access_violation", "0xc0000005",
                          "0x80000003", "0xc0000409", "fatal error", "unhandled exception", "device removed", "dxgi_error_device",
                          "host gpu failure", "command list did not close"];
        var lines = tail.Replace("\r", "").Split('\n');
        for (var i = lines.Length - 1; i >= 0 && i >= lines.Length - 400; i--)
        {
            var low = lines[i].ToLowerInvariant();
            // "first-chance exception": o programa trata e segue (o foxhound escreve; o ScriptHook VI do mod menu gera
            // de propósito ao ler memória protegida). Não é queda: contado assim, o foxhound aparecia com 15% de quedas.
            if (low.Contains("first-chance") || low.Contains("first chance")) continue;
            if (marks.Any(low.Contains)) return lines[i].Trim();
        }
        return null;
    }

    /// <summary>Código de saída de queda: exceção do Windows (0xC00000xx/0xC0000xxx), breakpoint, placa removida, abort.</summary>
    public static bool CrashExitCode(int code)
    {
        var u = unchecked((uint)code);
        return (u & 0xF0000000) == 0xC0000000 || u is 0x80000003 or 0x887A0005 or 0x887A0006 or 0x887A0007 or 3;
    }

    public static string ExitCodeText(int code)
    {
        var u = unchecked((uint)code);
        var what = u switch
        {
            0xC0000005 => "acesso inválido à memória",
            0xC0000094 => "divisão por zero",
            0xC0000409 => "estouro de pilha (stack buffer)",
            0xC00000FD => "estouro de pilha",
            0xC0000135 => "DLL faltando (Visual C++?)",
            0xC0000017 => "sem memória",
            0x80000003 => "breakpoint (assert do jogo)",
            0x887A0005 or 0x887A0006 or 0x887A0007 => "a placa de vídeo parou de responder (device removed)",
            3 => "abort",
            _ => "queda",
        };
        return $"O jogo saiu com o código 0x{u:X8} ({what}).";
    }

    /// <summary>
    /// Linha que é queda mesmo com o jogo saindo com 0: a placa caiu ou a memória acabou (o jogo pode fechar "limpo" depois
    /// disso). Um "panicked at" ou uma exceção perto do fechamento, com saída 0, foi tratada: o jogo seguiu ou fechou normal.
    /// </summary>
    public static bool HardCrash(string line)
    {
        var low = line.ToLowerInvariant();
        return low.Contains("device removed") || low.Contains("dxgi_error_device") || low.Contains("memory allocation of")
            || low.Contains("host gpu failure") || low.Contains("command list did not close"); // o port para ali (0x80070057)
    }

    private static string Clip(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
}
