using System.Diagnostics;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>
/// VIctory xmem (github.com/lobomfz/VIctory-xmem): o VIctory no Linux com placa AMD. Um RADV (o driver Vulkan aberto da
/// AMD, no Mesa) modificado mapeia a memória do jogo direto na placa, como o console faz, e o jogo roda pelo Wine (ou
/// Proton) com vkd3d-proton. Só existe no Linux: no Windows o driver da AMD é fechado. Código aberto (GPL-3.0-or-later).
///
/// Não publica nada pronto: o setup.sh dele baixa e compila o Mesa, o vkd3d-proton, um wineserver, o SDK do Windows e o
/// próprio VIctory no PC (dezenas de minutos na primeira vez; ele diz o que falta instalar). O Launcher do Rafa:
///   instalar/atualizar  git clone (ou fetch) do commit em ~/.local/share/LauncherDoRafa/xmem e o setup.sh
///   JOGAR               run.sh play  com GAME=&lt;pasta do jogo&gt; e as opções do CONFIGURAR (VAR=valor)
///   PRÉ-COMPILAR        run.sh shaders e run.sh warm
/// Saves, cache e logs ficam em &lt;pasta dele&gt;\local (o "state" do env.sh).
/// </summary>
public static class Xmem
{
    public const string Repo = "lobomfz/VIctory-xmem";

    /// <summary>Só aparece no Linux (no Windows não roda).</summary>
    public static bool Available => OperatingSystem.IsLinux();

    /// <summary>A pasta do código dele: ~/.local/share/LauncherDoRafa/xmem.</summary>
    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LauncherDoRafa", "xmem");
    public static string StateDir => Path.Combine(Root, "local");
    public static string DataDir => Path.Combine(StateDir, "data");
    public static string CacheDir => Path.Combine(StateDir, "cache");
    public static string LogDir => Path.Combine(StateDir, "run");
    public static string RunScript => Path.Combine(Root, "run.sh");
    public static string SetupScript => Path.Combine(Root, "setup.sh");
    /// <summary>O que o git e o setup.sh escreveram na instalação (ao lado da pasta dele, não dentro).</summary>
    public static string SetupLog => Path.Combine(Path.GetDirectoryName(Root)!, "xmem-setup.log");

    /// <summary>O VIctory dele já compilado (o setup.sh terminou pelo menos uma vez).</summary>
    public static bool Built =>
        File.Exists(Path.Combine(Root, "target", "x86_64-pc-windows-msvc", "release", "victory.exe"))
        || File.Exists(Path.Combine(Root, "target", "x86_64-pc-windows-msvc", "diag", "victory.exe"));

    /// <summary>O commit que está na pasta (null = ainda não baixado).</summary>
    public static string? CurrentCommit()
    {
        try
        {
            var head = Path.Combine(Root, ".git", "HEAD");
            if (!File.Exists(head)) return null;
            var text = File.ReadAllText(head).Trim();
            if (text.StartsWith("ref: ", StringComparison.Ordinal))
            {
                var refFile = Path.Combine(Root, ".git", text[5..].Replace('/', Path.DirectorySeparatorChar));
                text = File.Exists(refFile) ? File.ReadAllText(refFile).Trim() : "";
            }
            return text.Length >= 7 ? text : null;
        }
        catch { return null; }
    }

    // ---- as opções do CONFIGURAR (as do README dele; viram VAR=valor no run.sh)

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static readonly VictoryOption[] Options =
    [
        new("CONSOLE", "Perfil do console", "Series X (o padrão) tem mais detalhe; Series S é mais leve.",
            [("", "Series X (padrão)"), ("series-s", "Series S (mais leve)")], Section: "IMAGEM"),
        new("VICTORY_OUTPUT", "Resolução de saída", "O tamanho da imagem. 1440p é o padrão dele; com o FSR 4, 4K se não escolher outra.",
            [("", "1440p (padrão)"), ("1280x720", "720p"), ("1664x936", "936p"), ("1920x1080", "1080p"), ("3840x2160", "4K")]),
        new("VICTORY_FULLSCREEN", "Tela cheia sem borda", "A imagem na tela inteira, sem a moldura da janela.", OffOn),
        new("VICTORY_FSR_4K", "FSR 4", "O FSR 4 da AMD até a resolução de saída. Na primeira vez o launcher baixa o que ele precisa (o \"setup.sh fsr4\" dele).",
            [("", "Desligado"), ("quality", "Qualidade"), ("balanced", "Equilibrado"), ("performance", "Desempenho")]),
        new("VICTORY_FIDELITYFX_FRAMEGEN", "Geração de quadros", "A geração de quadros da AMD (FSR 3.1) por cima do FSR 4. Liga só com o FSR 4 ligado.", OffOn),
        new("VICTORY_BVH_BUILDER", "Ray tracing", "Ligado é o padrão dele. Desligado: mais rápido, sem a luz do ray tracing.",
            [("", "Ligado (padrão)"), ("0", "Desligado")]),
        new("VICTORY_SKIP_BINK", "Pular os vídeos de abertura", "Pula os vídeos que passam uma vez (logos, abertura). \"Todos\" também tira os fundos animados do menu (ficam escuros).",
            [("", "Não"), ("1", "Logos e abertura"), ("all", "Todos")], Section: "OUTROS"),
        new("VICTORY_WARM", "Preparar os pipelines antes de abrir", "Ligado (o padrão dele): o primeiro JOGAR prepara todos os pipelines antes do jogo abrir (minutos, uns 6 GB de cache) e continua de onde parou. Desligado: abre na hora, com travadas no começo.",
            [("", "Ligado (padrão)"), ("0", "Desligado")], Section: "DESEMPENHO"),
        new("KEEP_FREE", "RAM livre para o resto do PC", "O jogo fica com a RAM disponível menos isso. Abaixo de 12 GB para o jogo ele trava.",
            [("", "8 GB (padrão)"), ("4096", "4 GB"), ("2048", "2 GB")]),
        new("MUTE", "Sem som", "Joga sem som.", OffOn),
    ];

    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.XmemOptions.GetValueOrDefault(o.Var, ""));

    /// <summary>O FSR 4 escolhido e o que ele precisa ainda não foi baixado (o "setup.sh fsr4").</summary>
    public static bool NeedsFsr4(IReadOnlyDictionary<string, string> o) =>
        o.GetValueOrDefault("VICTORY_FSR_4K", "") is { Length: > 0 } && !File.Exists(Path.Combine(Root, "deps", "fsr4", "amd_fidelityfx_upscaler_dx12.dll"));

    /// <summary>As opções escolhidas como VAR=valor (os argumentos que o run.sh aplica por cima do run.conf).</summary>
    public static List<string> Assignments(IReadOnlyDictionary<string, string> o)
    {
        var list = new List<string>();
        foreach (var (k, v) in o)
        {
            if (v.Length == 0) continue;
            if (k == "VICTORY_FIDELITYFX_FRAMEGEN" && o.GetValueOrDefault("VICTORY_FSR_4K", "").Length == 0) continue; // precisa do FSR 4
            list.Add($"{k}={v}");
        }
        return list;
    }

    private static ProcessStartInfo Bash(string script, string game, params string[] args)
    {
        var psi = new ProcessStartInfo("bash") { WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add(script);
        foreach (var a in args) psi.ArgumentList.Add(a);
        if (game.Length > 0) psi.Environment["GAME"] = game.TrimEnd('/');
        PortEnv.Clean(psi, "xmem"); // o run.sh também tira as VICTORY_* que herda
        return psi;
    }

    /// <summary>JOGAR: run.sh play com a pasta do jogo e as opções.</summary>
    public static ProcessStartInfo PlayInfo(string game, IReadOnlyDictionary<string, string> o) =>
        Bash(RunScript, game, ["play", .. Assignments(o)]);

    /// <summary>PRÉ-COMPILAR: run.sh shaders (traduz) e run.sh warm (monta os pipelines das partidas anteriores).</summary>
    public static ProcessStartInfo[] PreloadSteps(string game, IReadOnlyDictionary<string, string> o) =>
        [Bash(RunScript, game, ["shaders", .. Assignments(o)]), Bash(RunScript, game, ["warm", .. Assignments(o)])];

    /// <summary>O setup.sh dele (com etapas, ex.: "fsr4"; sem nada, tudo).</summary>
    public static ProcessStartInfo SetupInfo(params string[] steps) => Bash(SetupScript, "", steps);

    /// <summary>"install first: git clang-cl ...": o que o setup.sh disse que falta instalar no sistema.</summary>
    public static string[]? MissingTools(string output) =>
        Regex.Match(output, @"install first:\s*(.+)") is { Success: true } m ? m.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries) : null;

    public static Dictionary<string, string> MainSettings(Settings s) =>
        Current(s).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}

/// <summary>A versão do xmem é o commit do main (ele não publica releases): baixa pelo git e prepara pelo setup.sh.</summary>
public sealed class XmemUpdater
{
    /// <summary>Valor de "total" no progresso: baixou, agora o setup.sh está compilando (o texto vem em <see cref="Step"/>).</summary>
    public const long Building = -2;

    /// <summary>A última linha que o setup.sh escreveu (o launcher mostra embaixo do botão).</summary>
    public string Step { get; private set; } = "";

    /// <summary>O commit mais novo do main (pelo commits/main.atom, sem gastar a cota da API).</summary>
    public async Task<ReleaseInfo> GetLatestAsync(CancellationToken ct)
    {
        var last = await GitHub.LatestCommitAsync(Xmem.Repo, "main", ct);
        if (last is null)
            try
            {
                // a página do GitHub não respondeu: pela API (conta nas 60 por hora)
                using var doc = await GitHub.GetJsonAsync($"https://api.github.com/repos/{Xmem.Repo}/commits/main", ct, maxAge: TimeSpan.FromMinutes(10));
                var sha = GitHub.Str(doc.RootElement, "sha");
                if (sha.Length >= 7) last = (sha, null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* sem a API também */ }
        if (last is not { } c)
        {
            // sem internet: fica com o que já está baixado
            if (Xmem.CurrentCommit() is { } have) return Info(have, null);
            throw new HttpRequestException("GitHub sem resposta");
        }
        return Info(c.Sha, c.Date);
    }

    public Task<ReleaseInfo> GetVersionAsync(string tag, CancellationToken ct) => Task.FromResult(Info(tag, null));

    public Task<List<VersionChoice>> ListVersionsAsync(CancellationToken ct) =>
        GetLatestAsync(ct).ContinueWith(t => new List<VersionChoice> { new(t.Result.Tag, t.Result.Published, true, false) }, ct);

    private static ReleaseInfo Info(string sha, DateTimeOffset? date) =>
        new(sha[..7], "VIctory xmem", "", date, new ReleaseAsset("xmem", $"https://github.com/{Xmem.Repo}/commit/{sha}", 0));

    /// <summary>
    /// Baixa o commit (git) e roda o setup.sh, que compila o que falta (na primeira vez demora; depois só o que mudou).
    /// Retorna o run.sh. Falta de ferramenta no sistema vira um erro que diz quais instalar.
    /// </summary>
    public async Task<string> InstallAsync(ReleaseInfo rel, IProgress<(long done, long total)> progress, CancellationToken ct)
    {
        if (!Xmem.Available) throw new PlatformNotSupportedException("O VIctory xmem só roda no Linux.");
        Directory.CreateDirectory(Path.GetDirectoryName(Xmem.Root)!);
        progress.Report((0, Building));
        if (!Directory.Exists(Path.Combine(Xmem.Root, ".git")))
            await RunAsync(new ProcessStartInfo("git") { ArgumentList = { "clone", "--depth", "1", $"https://github.com/{Xmem.Repo}", Xmem.Root } }, "git", progress, ct);
        else
        {
            // run.conf, local\ e deps\ ficam: o fetch só troca o código
            await RunAsync(Git("fetch", "--depth", "1", "origin", "main"), "git", progress, ct);
            await RunAsync(Git("checkout", "-q", "--detach", "FETCH_HEAD"), "git", progress, ct);
        }
        await RunAsync(Xmem.SetupInfo(), "setup.sh", progress, ct);
        return Xmem.RunScript;
    }

    /// <summary>O "setup.sh fsr4" (o FSR 4 e a geração de quadros), quando escolhido no CONFIGURAR.</summary>
    public Task SetupFsr4Async(IProgress<(long done, long total)> progress, CancellationToken ct) =>
        RunAsync(Xmem.SetupInfo("fsr4"), "setup.sh fsr4", progress, ct);

    private static ProcessStartInfo Git(params string[] args)
    {
        var psi = new ProcessStartInfo("git") { WorkingDirectory = Xmem.Root };
        foreach (var a in args) psi.ArgumentList.Add(a);
        return psi;
    }

    private async Task RunAsync(ProcessStartInfo psi, string what, IProgress<(long done, long total)> progress, CancellationToken ct)
    {
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        var output = new System.Text.StringBuilder();
        // fora da pasta do xmem: o git clone só aceita uma pasta vazia
        var log = Xmem.SetupLog;
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        await using var file = new StreamWriter(log, append: true) { AutoFlush = true };
        await file.WriteLineAsync($"> {psi.FileName} {string.Join(' ', psi.ArgumentList)}");
        using var p = new Process { StartInfo = psi };
        void Line(string? l)
        {
            if (string.IsNullOrWhiteSpace(l)) return;
            lock (output) { output.AppendLine(l); try { file.WriteLine(l); } catch { /* log cheio: segue */ } }
            Step = $"{what}: {l.Trim()}";
            progress.Report((0, Building));
        }
        p.OutputDataReceived += (_, e) => Line(e.Data);
        p.ErrorDataReceived += (_, e) => Line(e.Data);
        try { p.Start(); }
        catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException(Tr.F("Instale o {0} primeiro (o VIctory xmem precisa dele).", psi.FileName)); }
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        using (ct.Register(() => { try { p.Kill(entireProcessTree: true); } catch { /* já saiu */ } }))
            await p.WaitForExitAsync(ct);
        if (p.ExitCode == 0) return;
        string text;
        lock (output) text = output.ToString();
        if (Xmem.MissingTools(text) is { Length: > 0 } missing)
            throw new InvalidOperationException(Tr.F("Para o VIctory xmem, instale no sistema: {0}. Depois clique em tentar de novo.", string.Join(", ", missing)));
        var lastLine = text.TrimEnd().Split('\n').LastOrDefault()?.Trim() ?? "";
        throw new InvalidOperationException(Tr.F("O {0} parou ({1}). O log completo fica em {2}.", what, lastLine.Length > 0 ? lastLine : p.ExitCode.ToString(), log));
    }
}
