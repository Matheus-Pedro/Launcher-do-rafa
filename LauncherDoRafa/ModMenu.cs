using System.IO.Compression;
using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// JOGAR COM MOD MENU (modo história): o ScriptHook VI com o menu, ligado pelo Carregador do Rafa (mods/rafa-loader).
///
/// Onde fica cada coisa (a pasta do jogo é a que tem o game_scarlett_master.exe):
///   &lt;jogo&gt;\shvi\                       o ScriptHook VI e o menu, um só para todos os ports
///   &lt;jogo&gt;\d3dcompiler_47.dll            o carregador do Victory NVIDIA (ao lado do victory.exe)
///   &lt;jogo&gt;\RAZDA4A-XEN\d3dcompiler_47.dll o carregador do RAZDA4A XEN (ao lado do RAZDA4A_XEN.exe)
///   &lt;jogo&gt;\sixmoon, donnie, darner, cool_fox, foxhound, victory-amd: o carregador ao lado do .exe de cada um (veja PortDir)
/// O carregador só age no port da pasta em que está, e só quando o port abre com LAUNCHERDORAFA_MODS=1 (o botão MOD
/// MENU) ou, sem a variável, com um shvi\mods.on (teste à mão; o launcher apaga ao instalar). O JOGAR normal abre sem
/// a variável e sem o mods.on: sem mods.
///
/// O pacote vem da release "modmenu-..." deste repositório (workflow "Mod menu"): LauncherDoRafa-ModMenu.zip.
///
/// Três mod menus no mesmo pacote, escolhidos no launcher (LAUNCHERDORAFA_MODMENU para o carregador):
///   lrafa o LDR Menu, o nosso (&lt;jogo&gt;\zrox\lrafa_menu.dll, mods/zrox/lrafa-menu): feito no SDK do Z-ROX, com
///         tudo do trainer dele e mais (Modo Deus, teleporte com lugares salvos, procurado...), no idioma do launcher
///         (o launcher grava `idioma` no zrox.toml do port a cada jogo: WriteLanguage).
///   shvi  o Menu do Rafa, pelo ScriptHook VI (&lt;jogo&gt;\shvi\)
///   zrox  o Z-ROX (&lt;jogo&gt;\zrox\zrox_rafa.dll, compilada do código dele em mods/zrox): liga de dentro do port,
///         sem o Z-ROX.exe que o Windows acusa como cavalo de troia. O menu é desenhado pelo próprio jogo (Scaleform).
/// </summary>
public static class ModMenu
{
    public const string ReleasePrefix = "modmenu-";
    /// <summary>
    /// A release de tag fixa "modmenu" (o workflow atualiza a cada publicação): o pacote mais novo e o modmenu-atual.txt
    /// (tag datada e SHA-256). Endereço fixo do github.com, fora da API: nunca some, por mais releases de backup que
    /// saiam depois (a lista curta de releases mais novas já escondeu o mod menu e o botão sumiu do launcher).
    /// </summary>
    public const string FixedTag = "modmenu";
    private const string CurrentFile = "modmenu-atual.txt";
    public const string AssetName = "LauncherDoRafa-ModMenu.zip";
    public const string LoaderFile = "d3dcompiler_47.dll";
    public const string EnvVar = "LAUNCHERDORAFA_MODS";
    public const string EngineVar = "LAUNCHERDORAFA_MODMENU";
    public const string EngineShvi = "shvi", EngineZrox = "zrox", EngineLrafa = "lrafa";
    public static string ZroxDir(string game) => Path.Combine(game, "zrox");
    public static string NormalizeEngine(string? e) => e switch { EngineZrox => EngineZrox, EngineLrafa => EngineLrafa, _ => EngineShvi };
    /// <summary>Um mod menu do SDK do Z-ROX (o Z-ROX ou o LDR Menu): fica em &lt;jogo&gt;\zrox e loga igual.</summary>
    public static bool ZroxFamily(string? engine) => NormalizeEngine(engine) is EngineZrox or EngineLrafa;
    /// <summary>A DLL de cada mod menu do SDK do Z-ROX, em &lt;jogo&gt;\zrox.</summary>
    public static string ZroxDll(string engine) => NormalizeEngine(engine) == EngineLrafa ? "lrafa_menu.dll" : "zrox_rafa.dll";
    /// <summary>Um d3dcompiler_47.dll que já estava lá e não é o carregador: guardado com este nome (volta ao tirar).</summary>
    private const string OriginalBackup = "d3dcompiler_47.dll.antes-do-mod-menu";
    /// <summary>Texto que só o carregador tem (para não confundir com um d3dcompiler_47.dll de verdade).</summary>
    private static readonly byte[] LoaderMarker = Encoding.ASCII.GetBytes("Carregador do Rafa");

    /// <summary>
    /// Os ports com mod menu: todos. Conferido nos .exe de cada um (30/11/2026; mandy e ScarlettPort em 01/12/2026):
    /// todos importam o d3dcompiler_47.dll (o carregador entra no lugar dele, ao lado do .exe) e carregam o jogo
    /// preparado ("victory-image-...", "sixmoon-image-...", "leonida-image-...", "scarlett-image-...") pelo
    /// LoadLibraryExW, que o carregador troca. O cool_fox, o foxhound, o VIctory AMD e o mandy abrem pelo launcher ou
    /// script deles, que passa a variável LAUNCHERDORAFA_MODS para o jogo.
    /// </summary>
    /// Leila (02/12/2026): o mesmo VIctory NVIDIA por baixo (carrega o jogo como "victory-image-..." pelo LoadLibraryExW e
    /// importa o d3dcompiler_47.dll). Com o MOD MENU do launcher, o mod menu F4 do próprio Leila fica de fora.
    /// Donnie (02/12/2026): o sixmoon com outro nome (o mesmo .exe por dentro: importa o d3dcompiler_47.dll e carrega o
    /// jogo preparado pelo LoadLibraryExW). O carregador, o LDR Menu e o Z-ROX ficam ao lado do donnie.exe.
    /// Darner (02/12/2026): o VIctory NVIDIA com o nome novo. O darner.exe da v2026.12.01.02 importa o d3dcompiler_47.dll
    /// (conferido no .exe publicado) e carrega o jogo como "darner-image-..." pelo LoadLibraryExW (darner-loader). O
    /// carregador, o LDR Menu e o Z-ROX ficam ao lado do darner.exe, em &lt;jogo&gt;\darner.
    /// Whiplash AMD e NVIDIA (02/12/2026): os dois .exe compilados pelo launcher importam o d3dcompiler_47.dll e carregam
    /// o jogo como "victory-image-..." pelo LoadLibraryExW (conferido nos pacotes publicados).
    /// jaxe NVIDIA (03/12/2026): o target\diag\jaxe.exe do jaxe-nvidia-v2026.12.03.1.zip importa o d3dcompiler_47.dll (tabela
    /// de importação do .exe) e o LoadLibraryExW, e carrega o jogo como "jaxe-image-...". O carregador fica ao lado dele, em
    /// &lt;jogo&gt;\jaxe-nvidia\target\diag; o play-nvidia.ps1 só apaga as JAXE_* do ambiente, então a LAUNCHERDORAFA_MODS chega.
    /// ReVIctory e Old Wolf (04/12/2026): os victory.exe dos dois (o da nossa release do ReVIctory e o do zip do Old Wolf, do
    /// mesmo código que o build-oldwolf.yml compila) importam o d3dcompiler_47.dll e carregam o jogo como "victory-image-...".
    /// SandBar (04/12/2026): o victory.exe que o build-sandbar.yml compila vem do mesmo VIctory (o código dele importa o
    /// D3DCompile do d3dcompiler_47.dll e carrega o jogo como "victory-image-..."; conferido no código da v0.3.1). O "play"
    /// dele só apaga as VICTORY_* do ambiente, então a LAUNCHERDORAFA_MODS chega.
    /// MiniVI (04/12/2026): o MiniVI.exe que o build-minivi.yml compila é o mesmo VIctory com outro nome (o código da
    /// v2026.12.04.10 importa o D3DCompile do d3dcompiler_47.dll, que a lista de importações do workflow deles permite, e
    /// carrega o jogo como "victory-image-..." pelo LoadLibraryExW). O "play" dele só apaga as VICTORY_*.
    /// Turing (04/12/2026): o victory.exe que o build-turing.yml compila é o VIctory NVIDIA mantido em dia com o de cima (o
    /// código do commit a077160 importa o D3DCompile do d3dcompiler_47.dll e carrega o jogo como "victory-image-..."). O
    /// "play" dele só apaga as VICTORY_*.
    /// larp e larp AMD (05/12/2026): os dois Larp\bin\larp.exe da v1.1.0 importam o D3DCompile do d3dcompiler_47.dll e o
    /// LoadLibraryExW do kernel32 (tabela de importação dos .exe publicados), e o larp-loader carrega o jogo preparado como
    /// "larp-image-&lt;hash&gt;.dll" pelo LoadLibraryExW. O carregador fica ao lado do larp.exe, em Larp\bin; o launcher só
    /// apaga as LARP_* do ambiente, então a LAUNCHERDORAFA_MODS chega.
    public static readonly string[] Ports = ["nvidia", "amd", "sixmoon", Donnie.Key, Donnie.AmdKey, Darner.Key, "coolfox", "foxhound", "vamd", "mandy", JaxeNvidia.Key, "scarlett", Whiplash.AmdKey, Whiplash.NvidiaKey, Leila.Key, "revictory", OldWolf.Key, Belobug.Key, SandBar.Key, MiniVi.Key, Turing.Key, Larp.Key, Larp.AmdKey];

    public static bool Supported(string port) => Ports.Contains(port);

    public static string ShviDir(string game) => Path.Combine(game, "shvi");

    /// <summary>Onde vai o carregador: ao lado do .exe do port.</summary>
    public static string? PortDir(string port, string game) => port switch
    {
        "nvidia" => game,
        "amd" => Xen.Dir(game),
        "sixmoon" => ExeDir(Path.Combine(game, "sixmoon"), "sixmoon.exe"),
        Donnie.Key => ExeDir(Path.Combine(game, Donnie.Folder), Donnie.ExeName),
        Darner.Key => ExeDir(Path.Combine(game, Darner.Folder), Darner.ExeName),
        "coolfox" => ExeDir(Path.Combine(game, CoolFox.Folder), "victory.exe"),
        "foxhound" => ExeDir(Path.Combine(game, Foxhound.Folder), "victory.exe"),
        "vamd" => VictoryAmd.Dir(game, null),
        Donnie.AmdKey => VictoryAmd.Dir(game, null, Donnie.AmdFolder),                                // o donnie.exe do Donnie AMD                                                          // jaxe.exe (ou o victory.exe das versões antigas)
        "mandy" => ExeDir(Path.Combine(Mandy.Dir(game), "d3d12", "target", "diag"), Mandy.ExeName), // o leonida.exe compilado
        JaxeNvidia.Key => ExeDir(JaxeNvidia.ExeDir(JaxeNvidia.Dir(game)), JaxeNvidia.ExeName),        // target\diag\jaxe.exe (-Build diag)
        "scarlett" => ExeDir(Path.Combine(game, Scarlett.Folder), Scarlett.RuntimeExe),              // runtime\ScarlettPort-Runtime.exe
        Whiplash.AmdKey or Whiplash.NvidiaKey => ExeDir(Path.Combine(game, Whiplash.Folder(port)), Whiplash.ExeName(port)), // o .exe do Whiplash
        Leila.Key => Leila.Exe(game, null) is { } leilaExe ? Path.GetDirectoryName(leilaExe) : Path.Combine(game, Leila.Folder), // o leila.exe (v2) ou o victory.exe (v1)
        "revictory" => ExeDir(Path.Combine(game, ReVictory.Folder), ReVictory.ExeName),                  // o victory.exe compilado pelo launcher
        OldWolf.Key => ExeDir(Path.Combine(game, OldWolf.Folder), OldWolf.ExeName),                      // o victory.exe compilado pelo launcher
        Belobug.Key => ExeDir(Path.Combine(game, Belobug.Folder), Belobug.ExeName),                      // o victory.exe compilado pelo launcher
        Larp.Key or Larp.AmdKey => ExeDir(Path.Combine(game, Larp.Of(port).Folder), Larp.ExeName),       // Larp\bin\larp.exe do pacote
        SandBar.Key => ExeDir(Path.Combine(game, SandBar.Folder), SandBar.ExeName),                      // o victory.exe compilado pelo launcher
        MiniVi.Key => ExeDir(Path.Combine(game, MiniVi.Folder), MiniVi.ExeName),                         // o MiniVI.exe compilado pelo launcher
        Turing.Key => ExeDir(Path.Combine(game, Turing.Folder), Turing.ExeName),                         // o victory.exe compilado pelo launcher
        _ => null,
    };

    /// <summary>A pasta do .exe do port dentro da pasta dele (o zip de alguns ports traz subpastas). Sem achar: a própria pasta.</summary>
    private static string ExeDir(string root, string exe)
    {
        try
        {
            if (File.Exists(Path.Combine(root, exe)) || !Directory.Exists(root)) return root;
            var found = Directory.EnumerateFiles(root, exe, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .OrderBy(f => f.Length).FirstOrDefault();
            return found is null ? root : Path.GetDirectoryName(found)!;
        }
        catch { return root; }
    }

    public static bool IsLoader(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024) return false;
            return File.ReadAllBytes(path).AsSpan().IndexOf(LoaderMarker) >= 0;
        }
        catch { return false; }
    }

    /// <summary>Tudo no lugar para esse port?</summary>
    public static bool Installed(string port, string game, string engine = EngineShvi)
    {
        var dir = PortDir(port, game);
        if (dir is null || !IsLoader(Path.Combine(dir, LoaderFile))) return false;
        if (ZroxFamily(engine)) return File.Exists(Path.Combine(ZroxDir(game), ZroxDll(engine)));
        var shvi = ShviDir(game);
        return File.Exists(Path.Combine(shvi, "shvi_core.dll"))
            && Directory.Exists(Path.Combine(shvi, "plugins")) && Directory.EnumerateFiles(Path.Combine(shvi, "plugins"), "*.asi").Any();
    }

    /// <summary>
    /// O pacote mais novo: pelo endereço fixo (sem cota da API) e, se ainda não houver, pela lista de releases
    /// (as 100 mais novas, pela API, guardada em cache). null = não publicado (ou sem internet).
    /// </summary>
    public static async Task<(string Tag, ReleaseAsset Asset)?> LatestAsync(Config cfg, CancellationToken ct)
    {
        var baseUrl = $"https://github.com/{cfg.LauncherOwner}/{cfg.LauncherRepo}/releases/download/{FixedTag}/";
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, baseUrl + CurrentFile);
            req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(20));
            using var resp = await GitHub.Http.SendAsync(req, cts.Token);
            if (resp.IsSuccessStatusCode)
            {
                var lines = (await resp.Content.ReadAsStringAsync(cts.Token)).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var sha = lines.Length > 1 ? lines[1].ToLowerInvariant() : null;
                if (lines.Length > 0 && lines[0].StartsWith(ReleasePrefix, StringComparison.Ordinal) && lines[0].Length < 60)
                    return (lines[0], new ReleaseAsset(AssetName, baseUrl + AssetName, 0, sha is { Length: 64 } && sha.All(Uri.IsHexDigit) ? sha : null));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* tenta pela lista */ }
        var release = await GitHub.LatestWithPrefixAsync(cfg.LauncherOwner, cfg.LauncherRepo, ReleasePrefix, ct);
        if (release is not { } rel) return null;
        var asset = GitHub.Assets(rel).FirstOrDefault(a => a.Name.Equals(AssetName, StringComparison.OrdinalIgnoreCase));
        return asset is null ? null : (GitHub.Str(rel, "tag_name"), asset);
    }

    /// <summary>
    /// Baixa a release mais nova do mod menu e põe cada arquivo no lugar (o shvi na pasta do jogo, o carregador ao lado
    /// do .exe do port). Devolve a tag instalada.
    /// </summary>
    public static async Task<string> InstallAsync(Config cfg, string port, string game, IProgress<(long done, long total)>? progress, CancellationToken ct,
                                                  string engine = EngineShvi)
    {
        var dir = PortDir(port, game) ?? throw new InvalidOperationException("Este port não tem mod menu.");
        if (!Directory.Exists(dir)) throw new InvalidOperationException("Instale o port antes de ligar o mod menu.");
        var (tag, asset) = await LatestAsync(cfg, ct) ?? throw new InvalidOperationException("O mod menu ainda não foi publicado.");

        Directory.CreateDirectory(GitHub.PartialDir);
        var zip = Path.Combine(GitHub.PartialDir, AssetName);
        await GitHub.DownloadAsync(asset, zip, progress, ct);
        try
        {
            using var archive = ZipFile.OpenRead(zip);
            var shvi = ShviDir(game);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue; // pasta
                var rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                string? dest = null;
                if (rel.StartsWith("shvi" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    if (entry.Name.Equals("mods.on", StringComparison.OrdinalIgnoreCase)) continue; // o launcher liga pela variável
                    dest = Path.GetFullPath(Path.Combine(game, rel));
                    if (!dest.StartsWith(Path.GetFullPath(shvi) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                }
                else if (rel.StartsWith("zrox" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    // o Z-ROX e o LDR Menu: a zrox_rafa.dll, a lrafa_menu.dll, a licença e o leia-me, em <jogo>\zrox
                    dest = Path.GetFullPath(Path.Combine(game, rel));
                    if (!dest.StartsWith(Path.GetFullPath(ZroxDir(game)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                }
                else if (entry.Name.Equals(LoaderFile, StringComparison.OrdinalIgnoreCase))
                {
                    dest = Path.Combine(dir, LoaderFile);
                    // um d3dcompiler_47.dll de verdade que já estava lá: guarda (o carregador repassa para o do Windows)
                    if (File.Exists(dest) && !IsLoader(dest) && !File.Exists(Path.Combine(dir, OriginalBackup)))
                        File.Move(dest, Path.Combine(dir, OriginalBackup));
                }
                if (dest is null) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest, overwrite: true);
            }
            // um mods.on de um teste manual ligaria o carregador mesmo no JOGAR normal: quem decide é o launcher
            try { File.Delete(Path.Combine(shvi, "mods.on")); } catch { /* sem ele, tudo bem */ }
        }
        finally { try { File.Delete(zip); } catch { /* fica para a limpeza */ } }
        if (!Installed(port, game, engine))
            throw new InvalidOperationException(NormalizeEngine(engine) switch
            {
                EngineZrox => "Este pacote do mod menu ainda não tem o Z-ROX. Escolha o Menu do Rafa por enquanto.",
                EngineLrafa => "Este pacote do mod menu ainda não tem o LDR Menu. Escolha o Menu do Rafa por enquanto.",
                _ => "O pacote do mod menu veio incompleto.",
            });
        return tag;
    }

    /// <summary>Tira o carregador do port (o shvi pode ficar: sem o carregador, nada dele é usado).</summary>
    public static void Uninstall(string port, string game)
    {
        var dir = PortDir(port, game);
        if (dir is null) return;
        var loader = Path.Combine(dir, LoaderFile);
        if (IsLoader(loader)) File.Delete(loader);
        var backup = Path.Combine(dir, OriginalBackup);
        if (File.Exists(backup) && !File.Exists(loader)) File.Move(backup, loader);
    }

    /// <summary>
    /// O que aconteceu com o mod menu na partida, lido do shvi\shvi.log (o ScriptHook VI escreve um novo a cada jogo):
    /// se ligou, se abriram o menu, quantas opções usaram, o Diagnóstico e as opções que deram erro no jogo
    /// ("opção|função"). Vai junto com a partida para o painel (aba MOD MENU). Sem nome, pasta nem nada da pessoa.
    /// </summary>
    public static Dictionary<string, object?> Report(string game, string tag, DateTime gameStarted)
    {
        var report = new Dictionary<string, object?> { ["tag"] = tag, ["engine"] = EngineShvi, ["started"] = false, ["opened"] = false, ["used"] = 0 };
        // até onde chegou, para o painel saber por que o menu não ligou: o carregador e o ScriptHook VI
        report["loader"] = LoaderStage(game, gameStarted);
        report["shvi"] = "nao_rodou"; // sem shvi.log novo: o ScriptHook VI não começou nesta partida
        try
        {
            var log = Path.Combine(ShviDir(game), "shvi.log");
            var info = new FileInfo(log);
            if (!info.Exists || info.LastWriteTime < gameStarted.AddSeconds(-5) || info.Length > 8 * 1024 * 1024) return report;
            string[] lines;
            using (var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs, Encoding.UTF8))
                lines = reader.ReadToEnd().Split('\n');

            var faults = new List<string>();
            var waiting = new List<(string Native, TimeSpan At)>(); // falhas à espera da linha que diz qual opção foi
            string last = "";
            int used = 0, diagRan = 0, diagRefused = 0;
            void Add(string option, string native)
            {
                var entry = $"{(option.Length > 60 ? option[..60] : option)}|{native}";
                if (!faults.Contains(entry) && faults.Count < 12) faults.Add(entry);
            }
            string shvi = "comecou", note = "";
            // o desenho do menu na tela (o overlay D3D12 do ScriptHook VI), à parte das teclas: com ele falhando, o F5 a
            // F9 funcionam e o F4 "não abre" (o menu abre, mas não aparece). desenhando / falhou / outra_tela / nao_ligou
            string overlay = "nao_ligou", overlayNote = "";
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd('\r');
                // preso a uma tela que parou (a do carregamento) enquanto o jogo mostra outra: até ela "tomar o lugar", não aparece
                if (line.Contains("overlay: attached") || line.Contains("takes over")) { overlay = "desenhando"; overlayNote = ""; }
                else if (line.Contains("overlay: ") && (line.Contains("overlay off") || line.Contains("not drawing") || line.Contains("no D3D12 queue found")
                                                        || line.Contains("faulted")))
                { overlay = "falhou"; overlayNote = Note(line); }
                else if (line.Contains("overlay: another swap chain") && overlay == "desenhando") overlay = "outra_tela";
                // o ScriptHook VI: parado (versão do jogo, assinaturas), recusado, pronto, ou ligado no modo história
                if (line.Contains("staying inert")) { shvi = "inerte"; note = Note(line); }
                else if (line.Contains("preflight refused")) { shvi = "recusado"; note = Note(line); }
                else if (line.Contains("ready: ") && line.Contains("plugin") && shvi == "comecou") shvi = "pronto";
                else if (line.Contains("game-ready gate open")) shvi = "ligado";
                if (line.Contains("trainer: hint shown")) report["hint"] = true;
                if (line.Contains("game-ready gate open") || line.Contains("trainer: started")) report["started"] = true;
                if (line.Contains("-> menu open")) report["opened"] = true;
                var at = TimeOf(line);
                var fault = FaultLine.Match(line);
                if (fault.Success) { waiting.Add((fault.Groups[1].Value, at)); continue; }
                // a opção usada: o trainer escreve a linha dela DEPOIS de rodar (a falha vem antes, no mesmo instante)
                string? option = null;
                var select = SelectLine.Match(line);
                if (select.Success) { option = select.Groups[1].Value; used++; }
                var step = StepLine.Match(line);
                if (step.Success)
                {
                    option = step.Groups[2].Value;
                    if (step.Groups[1].Value == "diag") { diagRan++; if (line.Contains("-> refused")) diagRefused++; }
                }
                if (option is null) continue;
                foreach (var w in waiting)
                    Add((at - w.At).Duration() <= TimeSpan.FromSeconds(1.5) ? option : last.Length > 0 ? last : option, w.Native);
                waiting.Clear();
                last = option;
            }
            foreach (var w in waiting) Add(last.Length > 0 ? last + " (ligada)" : "?", w.Native); // opção ligada que falhou depois
            report["shvi"] = shvi;
            if (note.Length > 0) report["note"] = note;
            report["overlay"] = overlay;
            if (overlayNote.Length > 0) report["overlay_note"] = overlayNote;
            report["used"] = used;
            report["faults"] = faults;
            report["diag"] = new Dictionary<string, object?> { ["ran"] = diagRan, ["refused"] = diagRefused };
        }
        catch { /* sem log, vai só o básico */ }
        return report;
    }

    /// <summary>
    /// O mod menu ligou no jogo, mas não conseguiu desenhar na tela (o overlay)? É o "F4 não abre, mas o F5 e o F7
    /// funcionam": o menu abre, só não aparece. Lido do relatório da partida (Report).
    /// </summary>
    public static bool MenuInvisible(Dictionary<string, object?>? report) =>
        report is not null && report.GetValueOrDefault("engine") is not (EngineZrox or EngineLrafa)
        && report.GetValueOrDefault("started") is true && report.GetValueOrDefault("overlay") is string o && o != "desenhando";

    /// <summary>
    /// A partida com o Z-ROX ou o LDR Menu: o que a DLL disse (zrox\zrox_rafa.log ou zrox\lrafa_menu.log: ligou, ou o
    /// motivo de não ligar) e o que o mod fez no jogo (zrox.log, ao lado do .exe do port: começou, o menu apareceu, as
    /// opções usadas, erros do menu). Mesmo formato do Report do Menu do Rafa, com "engine": "zrox" ou "lrafa", para o
    /// painel comparar os três.
    /// </summary>
    public static Dictionary<string, object?> ReportZrox(string port, string game, string tag, DateTime gameStarted, string engine = EngineZrox)
    {
        engine = ZroxFamily(engine) ? NormalizeEngine(engine) : EngineZrox;
        var lrafa = engine == EngineLrafa;
        var name = lrafa ? "LRafa Menu" : "Z-ROX";
        var report = new Dictionary<string, object?> { ["tag"] = tag, ["engine"] = engine, ["started"] = false, ["opened"] = false, ["used"] = 0 };
        report["loader"] = LoaderStage(game, gameStarted, engine);
        report["shvi"] = "nao_rodou"; // (o mesmo campo do Menu do Rafa: até onde o mod chegou)
        try
        {
            if (ReadFresh(Path.Combine(ZroxDir(game), lrafa ? "lrafa_menu.log" : "zrox_rafa.log"), gameStarted) is { } link)
            {
                var block = link.Split("---- " + name).LastOrDefault() ?? "";
                if (block.Contains(name + " ligado")) report["shvi"] = "ligado";
                else if (System.Text.RegularExpressions.Regex.Match(block, System.Text.RegularExpressions.Regex.Escape(name) + @" NÃO ligou: (.+)") is { Success: true } m)
                {
                    report["shvi"] = block.Contains("versão do jogo diferente") ? "inerte" : "recusado";
                    report["note"] = Note(m.Groups[1].Value);
                }
                else report["shvi"] = "comecou";
            }
            var dir = PortDir(port, game);
            var zpath = new[] { dir, game }.Where(d => d is not null).Select(d => Path.Combine(d!, "zrox.log"))
                                          .FirstOrDefault(p => ReadFresh(p, gameStarted) is not null);
            var zlog = zpath is null ? null : ReadFresh(zpath, gameStarted);
            // Quando o jogo chegou no mundo. O mod entra pelo tratador de códigos do jogo, que só roda com o personagem
            // no mundo (não no carregamento, nos shaders ou nos menus); é aí que o runtime cria o zrox.log, e cada linha
            // traz o tempo desde então ("[    12.345] ..."). A hora da última gravação menos o tempo da última linha dá a
            // criação. Com isso o painel separa "fechou antes de chegar no mundo" de "chegou e o menu não começou".
            if (zpath is not null && zlog is not null
                && System.Text.RegularExpressions.Regex.Matches(zlog, @"^\[\s*(\d+)\.(\d{3})\]", System.Text.RegularExpressions.RegexOptions.Multiline) is { Count: > 0 } stamps)
            {
                var last = stamps[^1];
                var since = TimeSpan.FromSeconds(int.Parse(last.Groups[1].Value)) + TimeSpan.FromMilliseconds(int.Parse(last.Groups[2].Value));
                var world = File.GetLastWriteTime(zpath) - since - gameStarted;
                if (world > TimeSpan.Zero && world < TimeSpan.FromHours(12)) report["world_min"] = Math.Round(world.TotalMinutes, 1);
            }
            if (zlog is null && report["shvi"] is "ligado")
            {
                // a DLL ligou o mod, mas o zrox.log desta partida não está ao lado do .exe do port: o mod nem começou a rodar
                // (o jogo não chegou a chamar o ponto onde ele entra) ou escreveu em outra pasta. Vai como nota no painel.
                report["note"] = Note($"{name} ligado, mas sem zrox.log desta partida em {Path.GetFileName(dir ?? game)}");
            }
            if (zlog is not null)
            {
                var faults = new List<string>();
                var used = 0;
                var tries = 0;
                var padTries = 0;
                foreach (var raw in zlog.Split('\n'))
                {
                    var line = raw.TrimEnd('\r');
                    if (line.Contains("Z-ROX ") && line.Contains(" running ")) report["started"] = true;
                    if (line.Contains("menu: on screen")) report["opened"] = true;
                    // as vezes que a pessoa abriu o menu (F4 ou RB + seta esquerda): com "opened" diz se ele aparece
                    // (o runtime novo escreve "menu: opening" em toda abertura; o antigo, só a do controle)
                    if (line.Contains("menu: opening")) tries++;
                    else if (line.Contains("RB + left: opening")) padTries++;
                    if ((line.Contains("menu: can't") || line.Contains("menu: not opened")) && faults.Count < 12)
                    {
                        var f = "menu|" + Note(line[(line.IndexOf("menu:", StringComparison.Ordinal) + 5)..].Trim());
                        if (!faults.Contains(f)) faults.Add(f);
                    }
                    if (lrafa)
                    {
                        // o LDR Menu escreve "lrafa: ..." (rodando, cada opção usada, erros já traduzidos na tela)
                        if (line.Contains("lrafa: LRafa Menu") && line.Contains(" rodando")) report["started"] = true;
                        if (line.Contains("lrafa: opcao ")) used++;
                        if (line.Contains("lrafa: dica mostrada")) report["hint"] = true; // o aviso "aperte F4" apareceu
                        if (System.Text.RegularExpressions.Regex.Match(line, @"lrafa: idioma (\w+)") is { Success: true } lang) report["idioma"] = lang.Groups[1].Value;
                        else if (System.Text.RegularExpressions.Regex.Match(line, @"rodando \(idioma (\w+)") is { Success: true } lang0) report["idioma"] = lang0.Groups[1].Value;
                        if (System.Text.RegularExpressions.Regex.Match(line, @"lrafa: erro (\d+)\.(\d+): (.+)$") is { Success: true } err && faults.Count < 12)
                        {
                            // "opção|erro", como o Menu do Rafa: a página e a linha do menu, e o que o jogo respondeu
                            var page = int.Parse(err.Groups[1].Value);
                            var f = (page < LrafaPages.Length ? LrafaPages[page] : "página " + page) + " " + err.Groups[2].Value + "|" + Note(err.Groups[3].Value);
                            if (!faults.Contains(f)) faults.Add(f);
                        }
                        continue;
                    }
                    // as opções usadas: as linhas que o trainer escreve ao rodar uma (invincible, clothes, character...)
                    if (System.Text.RegularExpressions.Regex.IsMatch(line, @"\] (invincible|never wanted|clothes|character|person \d|outfit|look|vehicle|weapon|teleport|time|weather|noclip|spawn)")) used++;
                    if ((line.Contains(" failed") || line.Contains("error")) && !line.Contains("menu:") && faults.Count < 12)
                    {
                        var f = "trainer|" + Note(line.Length > 30 ? line[(line.IndexOf(']') + 1)..].Trim() : line);
                        if (!faults.Contains(f)) faults.Add(f);
                    }
                }
                report["used"] = used;
                report["tries"] = Math.Max(tries, padTries);
                report["faults"] = faults;
            }
        }
        catch { /* sem log, vai só o básico */ }
        return report;
    }

    /// <summary>As páginas do LDR Menu, pelo número que ele escreve no zrox.log ("lrafa: erro 2.1: ...").</summary>
    private static readonly string[] LrafaPages =
        ["Principal", "Criar veículo", "Jogador", "Veículo", "Armas", "Mundo", "Clima", "Personagem", "Relacionamento",
         "Perfil criminoso", "Roupas", "Parte", "Teleporte", "Apagar lugar", "Procurado", "Configurações", "Idioma",
         "Lugares prontos"]; // TELEPORT_KNOWN = 17 (mods/zrox/lrafa-menu/src/lib.rs): a lista acompanha os números de lá

    /// <summary>O texto de um log desta partida (escrito depois do JOGAR). null = não tem.</summary>
    private static string? ReadFresh(string path, DateTime gameStarted)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.LastWriteTime < gameStarted.AddSeconds(-5)) return null;
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (fs.Length > 2 * 1024 * 1024) fs.Seek(-2 * 1024 * 1024, SeekOrigin.End);
        using var reader = new StreamReader(fs, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// O que o Carregador do Rafa fez nesta partida (o rafa_loader.log ganha um bloco a cada jogo aberto com ele):
    /// "nao_rodou" (sem bloco novo: o port não carregou o d3dcompiler_47.dll dele, ou abriu sem a variável),
    /// "sem_import" (esta versão do port não serve), "esperando" (o jogo não chegou a ser mapeado: fechou antes ou
    /// mudou o jeito de carregar), "core_falhou", "ligou" (o ScriptHook VI aceitou) ou "recusou_N".
    /// </summary>
    private static string LoaderStage(string game, DateTime gameStarted, string engine = EngineShvi)
    {
        try
        {
            var log = new FileInfo(Path.Combine(ZroxFamily(engine) ? ZroxDir(game) : ShviDir(game), "rafa_loader.log"));
            if (!log.Exists || log.LastWriteTime < gameStarted.AddSeconds(-5)) return "nao_rodou";
            string text;
            using (var fs = new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length > 256 * 1024) fs.Seek(-256 * 1024, SeekOrigin.End); // só o fim (o log só cresce)
                using var reader = new StreamReader(fs, Encoding.UTF8);
                text = reader.ReadToEnd();
            }
            // Cada processo do port que carrega o carregador escreve um bloco ("---- Carregador do Rafa"): além do jogo, os
            // auxiliares (a pré-compilação do sixmoon, o warm do VIctory AMD e do mandy) também, e esses nunca mapeiam o
            // jogo, ficam "esperando". Antes valia só o último bloco, que muitas vezes era de um auxiliar. Agora vale o
            // melhor resultado entre os blocos desta partida (o horário do bloco a partir do JOGAR).
            var blocks = text.Split("---- Carregador do Rafa").Skip(1).ToList();
            if (blocks.Count == 0) return "nao_rodou";
            var since = gameStarted.AddSeconds(-5).TimeOfDay;
            var now = DateTime.Now.TimeOfDay;
            bool InSession(string b)
            {
                // o horário vem na linha de antes do marcador (o fim do bloco anterior): pega o da primeira linha deste
                var m = System.Text.RegularExpressions.Regex.Match(b, @"(?m)^(\d{2}):(\d{2}):(\d{2})\.\d{3} ");
                if (!m.Success) return true;
                var t = new TimeSpan(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
                return since <= now ? t >= since && t <= now.Add(TimeSpan.FromMinutes(1)) : t >= since || t <= now; // virou a meia-noite
            }
            var mine = blocks.Where(InSession).ToList();
            if (mine.Count == 0) mine = [blocks[^1]];
            string Stage(string block)
            {
                var rc = System.Text.RegularExpressions.Regex.Match(block, @"victory_on_title_mapped devolveu (-?\d+)");
                if (rc.Success) return rc.Groups[1].Value == "0" ? "ligou" : "recusou_" + rc.Groups[1].Value;
                if (block.Contains("não carregou") || block.Contains("sem victory_on_title_mapped")) return "core_falhou";
                if (block.Contains("importa LoadLibraryExW")) return "sem_import";
                return "esperando";
            }
            static int Rank(string st) => st == "ligou" ? 0 : st.StartsWith("recusou_") ? 1 : st == "core_falhou" ? 2 : st == "sem_import" ? 3 : 4;
            return mine.Select(Stage).OrderBy(Rank).First();
        }
        catch { return "?"; }
    }

    /// <summary>O motivo, curto e sem caminhos de pasta (pode ter o nome da pessoa).</summary>
    private static string Note(string line)
    {
        var i = line.IndexOf("] ", StringComparison.Ordinal);
        var s = i >= 0 && i < 20 ? line[(i + 2)..] : line;
        s = System.Text.RegularExpressions.Regex.Replace(s, @"[A-Za-z]:\\[^ ;,)]*", "<pasta>");
        return s.Length > 100 ? s[..100] : s;
    }

    private static readonly System.Text.RegularExpressions.Regex FaultLine = new(@"invoker: native (0x[0-9A-Fa-f]+) faulted");
    private static readonly System.Text.RegularExpressions.Regex SelectLine = new(@"trainer: key select -> .*item \d+ of \d+ '(.*)'\s*$");
    private static readonly System.Text.RegularExpressions.Regex StepLine = new(@"trainer: (diag|atalho)\S*(?: \d+/\d+)? ([a-z]+\.[a-z0-9]+)");
    private static readonly System.Text.RegularExpressions.Regex TimeLine = new(@"^\[(\d\d):(\d\d):(\d\d)\.(\d\d\d)\]");

    private static TimeSpan TimeOf(string line)
    {
        var m = TimeLine.Match(line);
        return m.Success ? new TimeSpan(0, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value)) : TimeSpan.Zero;
    }

    /// <summary>
    /// O idioma do LDR Menu: a linha `idioma = "pt"` em [mod] do zrox.toml ao lado do .exe do port (o Z-ROX lê esse
    /// arquivo por cima das configurações que vão dentro da DLL). Muda só essa linha: o resto do arquivo (atalhos que a
    /// pessoa trocou, por exemplo) fica como está. Falhar aqui não impede o jogo: o menu fica no idioma de antes.
    /// </summary>
    public static void WriteLanguage(string port, string game, string lang)
    {
        try
        {
            var dir = PortDir(port, game);
            if (dir is null || !Directory.Exists(dir)) return;
            lang = lang is "pt" or "en" or "es" or "ru" ? lang : "pt";
            var path = Path.Combine(dir, "zrox.toml");
            var text = File.Exists(path) ? File.ReadAllText(path) : "";
            var updated = WithLanguage(text, lang);
            if (updated != text) File.WriteAllText(path, updated, new UTF8Encoding(false));
        }
        catch { /* sem o arquivo, o menu fica no idioma de antes */ }
    }

    /// <summary>O texto de um zrox.toml com `idioma` em [mod] trocado (ou posto) para `lang`.</summary>
    public static string WithLanguage(string text, string lang)
    {
        var line = $"idioma = \"{lang}\"";
        if (string.IsNullOrWhiteSpace(text))
            return "# Launcher do Rafa: o idioma do LDR Menu (o launcher atualiza esta linha a cada jogo).\n[mod]\n" + line + "\n";
        var nl = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        int mod = -1, end = lines.Count;
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i].Trim();
            if (l.StartsWith('[') && l.EndsWith(']'))
            {
                if (mod >= 0) { end = i; break; }
                if (l.Equals("[mod]", StringComparison.OrdinalIgnoreCase)) mod = i;
            }
        }
        if (mod < 0)
        {
            while (lines.Count > 0 && lines[^1].Trim() == "") lines.RemoveAt(lines.Count - 1);
            lines.AddRange(["", "[mod]", line, ""]);
            return string.Join(nl, lines);
        }
        for (var i = mod + 1; i < end; i++)
        {
            var key = lines[i].Split('=')[0].Trim();
            if (lines[i].Contains('=') && key.Equals("idioma", StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = line;
                return string.Join(nl, lines);
            }
        }
        lines.Insert(mod + 1, line);
        return string.Join(nl, lines);
    }

    /// <summary>Liga o carregador para o próximo jogo aberto (o port herda as variáveis do launcher), ou tira a variável.</summary>
    public static void SetForNextLaunch(bool on, string engine = EngineShvi)
    {
        Environment.SetEnvironmentVariable(EnvVar, on ? "1" : null);
        Environment.SetEnvironmentVariable(EngineVar, on ? NormalizeEngine(engine) : null);
    }
}
