using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>Uma das três etapas da pré-compilação do Victory.</summary>
public enum PreloadStage { Shaders = 1, Pipelines = 2, Library = 3 }

/// <summary>Como está a pré-compilação, a partir do que o Victory escreve.</summary>
public sealed class PreloadState
{
    public PreloadStage Stage = PreloadStage.Shaders;
    /// <summary>Quanto já foi feito e de quanto (Total 0 = o Victory não diz o total nessa etapa).</summary>
    public long Count, Total;
    /// <summary>Etapas terminadas e o resumo de cada uma.</summary>
    public readonly Dictionary<PreloadStage, string> Done = new();
    public bool Finished, Stopped;
    public string? Error;
    public double? Minutes;
    public long ShadersTotal;
    /// <summary>Etapa 1 com porcentagem de verdade (ScarlettPort: "file F of N (P %, B % of bytes)"). null = só a contagem.</summary>
    public int? ShaderPct;
    /// <summary>O port ainda não anotou nenhum pipeline (o jogo não rodou por ele): não tem o que montar.</summary>
    public bool NothingYet;
    public readonly List<string> LastLines = new();
}

/// <summary>
/// Pré-compilação de shaders do Victory, a mesma do "PRELOAD SHADERS" do F1: roda o victory.exe como o
/// JOGAR faz, com VICTORY_PRELOAD=1 (apps/victory/src/main.rs), para usar as configurações do jogo
/// (as traduções dependem delas). O Victory faz `victory preload` (traduz os shaders, monta os pipelines
/// das partidas anteriores, guarda na biblioteca) e depois abriria o jogo: o launcher encerra o processo
/// assim que ele diz que terminou. O que foi feito fica guardado; parado, continua de onde estava.
/// </summary>
public sealed class ShaderPreload
{
    private Process? _proc;
    private bool _stopping;

    public bool Running => _proc is { HasExited: false };

    /// <summary>Victory NVIDIA: o victory.exe como o JOGAR abre, com VICTORY_PRELOAD=1.</summary>
    public static ProcessStartInfo VictoryStartInfo(string victoryExe)
    {
        var psi = new ProcessStartInfo(victoryExe)
        {
            WorkingDirectory = Path.GetDirectoryName(victoryExe)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            // entrada redirecionada: o Victory não para para perguntar nada (baixar DLSS etc.)
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // o Victory escreve em UTF-8 (Rust); sem isso os acentos das mensagens do Windows vêm quebrados
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        psi.ArgumentList.Add("play");
        PortEnv.Clean(psi, "nvidia"); // nada das SIXMOON_* do sixmoon
        psi.Environment["VICTORY_PRELOAD"] = "1";
        PreloadGuard.LimitPlayPreload(psi, "VICTORY_"); // quantos processos de uma vez, pela RAM do PC
        return psi;
    }

    /// <summary>
    /// sixmoon: "sixmoon.exe play &lt;jogo&gt; --preload", com as configurações do jogo (as traduções dependem delas).
    /// SIXMOON_PRELOAD_CONSOLE=1 faz ele escrever o progresso aqui, no mesmo formato do Victory, em vez da janela
    /// dele; depois abriria o jogo: o launcher encerra o processo assim que ele diz que terminou.
    /// </summary>
    public static ProcessStartInfo SixmoonStartInfo(string sixmoonExe, string gameExe)
    {
        var psi = VictoryStartInfo(sixmoonExe);
        psi.ArgumentList.Clear();
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(gameExe);
        psi.ArgumentList.Add("--preload");
        PreloadGuard.LimitPlayPreload(psi, "SIXMOON_");
        PortEnv.Clean(psi, "sixmoon"); // nada das VICTORY_* dos outros ports (inclui o VICTORY_PRELOAD de cima)
        psi.Environment["SIXMOON_PRELOAD_CONSOLE"] = "1";
        return psi;
    }

    /// <summary>
    /// Donnie (o sixmoon com outro nome): "donnie.exe play &lt;jogo&gt; --preload", igual ao sixmoon, com DONNIE_ no lugar
    /// de SIXMOON_. Ele só abre com LAUNCHERDORAFA_DONNIE=1 (Donnie.Allow).
    /// </summary>
    public static ProcessStartInfo DonnieStartInfo(string donnieExe, string gameExe)
    {
        var psi = VictoryStartInfo(donnieExe);
        psi.ArgumentList.Clear();
        psi.ArgumentList.Add("play");
        psi.ArgumentList.Add(gameExe);
        psi.ArgumentList.Add("--preload");
        PreloadGuard.LimitPlayPreload(psi, "DONNIE_");
        PortEnv.Clean(psi, Donnie.Key); // nada das VICTORY_* e SIXMOON_* dos outros ports (inclui o VICTORY_PRELOAD de cima)
        psi.Environment["DONNIE_PRELOAD_CONSOLE"] = "1";
        Donnie.Allow(psi);
        return psi;
    }

    /// <summary>Roda até terminar, dar erro ou Stop(); cada linha nova atualiza o estado e chama onChange.</summary>
    /// <param name="psi">VictoryStartInfo (NVIDIA) ou Xen.WarmStartInfo (AMD): os dois escrevem o progresso igual (warm.rs).</param>
    public async Task<PreloadState> RunAsync(ProcessStartInfo psi, Action<PreloadState> onChange, string? logPath = null)
    {
        var st = new PreloadState();
        _stopping = false;
        StreamWriter? log = null;
        try
        {
            if (logPath is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
                log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false)) { AutoFlush = true }; // o TERMINAL lê
            }
        }
        catch { log = null; }
        using var _log = log;
        Embedded(psi); // o progresso vem pela saída do programa: sem pedir, ler dava "StandardOut has not been redirected"
        _proc = Process.Start(psi) ?? throw new InvalidOperationException($"{Path.GetFileName(psi.FileName)} não abriu");
        PreloadGuard.TieToLauncher(_proc); // nada da pré-compilação continua rodando escondido se o launcher fechar
        _proc.StandardInput.Close();

        var gate = new object();
        void OnLine(string? line)
        {
            if (line is null) return;
            line = StripAnsi(line);
            bool end;
            lock (gate) { try { log?.WriteLine(line); } catch { /* disco cheio: só o log */ } end = Parse(st, line); }
            onChange(st);
            if (end) Kill(); // terminou: o Victory abriria o jogo agora
        }
        _proc.OutputDataReceived += (_, e) => OnLine(e.Data);
        _proc.ErrorDataReceived += (_, e) => OnLine(e.Data);
        _proc.BeginOutputReadLine();
        _proc.BeginErrorReadLine();
        await _proc.WaitForExitAsync();
        await Task.Delay(200); // as últimas linhas

        lock (gate)
        {
            var last = st.LastLines.LastOrDefault(l => l.Length > 0 && !l.StartsWith("Press any key", StringComparison.OrdinalIgnoreCase)
                                                        && !l.StartsWith("Pressione qualquer", StringComparison.OrdinalIgnoreCase));
            if (_stopping && !st.Finished) st.Stopped = true;
            else if (!st.Finished && st.Error is null && st.NothingYet) { /* acabou sem nada para montar: não é erro */ }
            else if (!st.Finished && st.Error is null && last is not null && PipesEnd.IsMatch(last))
            {
                // O XEN novo (Wave 13) guarda na biblioteca enquanto monta e sai logo depois do resumo
                // "N made in X s (...); ms each: ...", sem a linha "host pipeline library: ..." do antigo.
                st.Finished = true;
                st.Done.TryAdd(PreloadStage.Library, st.Done.GetValueOrDefault(PreloadStage.Pipelines) ?? "");
                foreach (var s in Enum.GetValues<PreloadStage>()) st.Done.TryAdd(s, "");
            }
            else if (!st.Finished && st.Error is null)
                st.Error = last ?? $"{Path.GetFileName(psi.FileName)} saiu (código {_proc.ExitCode})";
        }
        onChange(st);
        return st;
    }

    /// <summary>
    /// A preparação de um port que roda como programas em sequência (o "shaders" e o "warm" da engine dele, ou o script
    /// dele sem janela): as linhas vão para a mesma conta e para o log; vale o código de saída (0 = feito). Sem janela
    /// de terminal: o progresso aparece no launcher.
    /// </summary>
    public async Task<PreloadState> RunStepsAsync(IReadOnlyList<ProcessStartInfo> steps, Action<PreloadState> onChange, string? logPath)
    {
        var st = new PreloadState();
        _stopping = false;
        StreamWriter? log = null;
        try
        {
            if (logPath is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
                log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false)) { AutoFlush = true };
            }
        }
        catch { log = null; }
        var gate = new object();
        try
        {
            foreach (var psi in steps)
            {
                log?.WriteLine("> " + Path.GetFileName(psi.FileName) + " " + string.Join(' ', psi.ArgumentList.Count > 0 ? psi.ArgumentList : [psi.Arguments]));
                // cada etapa precisa da saída e da entrada redirecionadas (o progresso vem pela saída): o run.sh do VIctory
                // xmem chegava aqui sem isso e a pré-compilação parava com "StandardOut has not been redirected"
                Embedded(psi);
                _proc = Process.Start(psi) ?? throw new InvalidOperationException($"{Path.GetFileName(psi.FileName)} não abriu");
                PreloadGuard.TieToLauncher(_proc); // nada da pré-compilação continua rodando escondido se o launcher fechar
                try { _proc.StandardInput.Close(); } catch { /* sem entrada */ }
                void OnLine(string? line)
                {
                    if (line is null) return;
                    line = StripAnsi(line);
                    bool end;
                    lock (gate) { log?.WriteLine(line); end = Parse(st, line); }
                    onChange(st);
                    if (end && st.Error is not null) Kill(); // erro conhecido: não adianta esperar
                }
                _proc.OutputDataReceived += (_, e) => OnLine(e.Data);
                _proc.ErrorDataReceived += (_, e) => OnLine(e.Data);
                _proc.BeginOutputReadLine();
                _proc.BeginErrorReadLine();
                await _proc.WaitForExitAsync();
                await Task.Delay(200);
                var code = _proc.ExitCode;
                log?.WriteLine($"(saiu com o código {code})");
                if (_stopping) { st.Stopped = true; break; }
                if (st.Error is not null) break;
                if (code != 0)
                {
                    lock (gate) st.Error = ExitMessage(st.LastLines, Path.GetFileName(psi.FileName), code);
                    break;
                }
            }
            if (!st.Stopped && st.Error is null)
            {
                st.Finished = true;
                foreach (var s in Enum.GetValues<PreloadStage>()) st.Done.TryAdd(s, "");
            }
        }
        finally { log?.Dispose(); }
        onChange(st);
        return st;
    }

    /// <summary>
    /// O motivo de um programa ter saído com erro, em palavras: a linha "error: ..." que ele escreveu (o "For more
    /// information, try '--help'" que vem depois não diz nada), e a explicação do código 2 (argumento que a versão
    /// instalada não conhece).
    /// </summary>
    public static string ExitMessage(IReadOnlyList<string> lines, string program, int code)
    {
        var said = lines.LastOrDefault(l => l.StartsWith("error", StringComparison.OrdinalIgnoreCase) || l.StartsWith("Error:", StringComparison.Ordinal))
                   ?? lines.LastOrDefault(l => l.Length > 0 && !l.Contains("--help", StringComparison.OrdinalIgnoreCase))
                   ?? lines.LastOrDefault(l => l.Length > 0);
        var text = said is not null ? $"{said} (código {code})" : $"{program} saiu (código {code})";
        if (code == 2 && lines.Any(l => l.Contains("--help", StringComparison.OrdinalIgnoreCase)))
            text += "\n" + Tr.T("Essa versão do port não aceitou o comando de pré-compilar do launcher. Atualize o port (VERSÕES) ou mande o COPIAR DIAGNÓSTICO para a equipe.");
        return text;
    }

    /// <summary>Saída redirecionada para o launcher ler, sem janela de terminal.</summary>
    public static ProcessStartInfo Embedded(ProcessStartInfo psi)
    {
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardInput = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.StandardOutputEncoding = System.Text.Encoding.UTF8;
        psi.StandardErrorEncoding = System.Text.Encoding.UTF8;
        return psi;
    }

    public void Stop()
    {
        _stopping = true;
        Kill();
    }

    /// <summary>
    /// Tira os códigos de cor do terminal (ESC[32m, ESC[0m...): os ports escrevem colorido para a janela preta, e no
    /// terminal do launcher (e no log) eles apareciam crus no meio do texto.
    /// </summary>
    public static string StripAnsi(string s) => s.IndexOf('\u001b') < 0 ? s : AnsiCodes.Replace(s, "");
    private static readonly Regex AnsiCodes = new(@"\u001b(\[[0-9;?]*[ -/]*[@-~]|\][^\u0007]*(\u0007|\u001b\\)|[@-Z\\-_])", RegexOptions.Compiled);

    private void Kill()
    {
        try { if (_proc is { HasExited: false }) _proc.Kill(entireProcessTree: true); } catch { /* já saiu */ }
    }

    // ---- o que o Victory escreve (apps/victory/src/translate.rs, warm.rs, play.rs)
    private static readonly Regex ShadersAt = new(@"^(\d+) shaders in the cache, (\d+) s$");
    private static readonly Regex ShadersFile = new(@"^(\d+) shaders in the cache, file \d+ of \d+ \(\d+ %, (\d+) % of bytes\)");
    private static readonly Regex ShadersEnd = new(@"^(\d+) shaders in the cache, (\d+) do not translate, (\d+) s$");
    private static readonly Regex PipesStart = new(@"^(\d+) pipelines known, (\d+) made before .*; (\d+) to make, (\d+) processes$");
    private static readonly Regex PipesAt = new(@"^(\d+) of (\d+), (\d+) s$");
    private static readonly Regex PipesEnd = new(@"^(\d+) made in (\d+) s");
    private static readonly Regex LibStart = new(@"^into the pipeline library: (\d+) pipelines");
    private static readonly Regex LibAt = new(@"^(\d+) of (\d+) in the library, (\d+) s$");
    private static readonly Regex LibEnd = new(@"^(\d+) of (\d+) in the pipeline library in (\d+) s$");
    private static readonly Regex AllDone = new(@"^Shaders preloaded in ([\d.]+) min");
    // RAZDA4A XEN (warm --used): a última linha do warm.rs dele
    private static readonly Regex XenLibDone = new(@"^host pipeline library: (\d+) already stored, (\d+) stored now");

    /// <summary>Lê uma linha. true = a pré-compilação acabou (bem ou mal) e o processo pode ser encerrado.</summary>
    public static bool Parse(PreloadState st, string raw)
    {
        var line = raw.Trim();
        st.LastLines.Add(line);
        if (st.LastLines.Count > 12) st.LastLines.RemoveAt(0);
        Match m;
        if ((m = ShadersEnd.Match(line)).Success)
        {
            st.ShadersTotal = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            st.Done[PreloadStage.Shaders] = m.Groups[1].Value;
            Next(st, PreloadStage.Pipelines, 0);
        }
        else if ((m = ShadersFile.Match(line)).Success)
        {
            st.Stage = PreloadStage.Shaders;
            st.Count = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            st.ShaderPct = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        }
        else if ((m = ShadersAt.Match(line)).Success)
        {
            st.Stage = PreloadStage.Shaders;
            st.Count = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
        else if ((m = PipesStart.Match(line)).Success)
        {
            st.Done.TryAdd(PreloadStage.Shaders, "");
            st.NothingYet = m.Groups[1].Value == "0"; // nenhum pipeline anotado pelas partidas
            Next(st, PreloadStage.Pipelines, long.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        }
        else if ((m = LibAt.Match(line)).Success)
        {
            st.Stage = PreloadStage.Library;
            st.Count = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            st.Total = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        }
        else if ((m = LibEnd.Match(line)).Success)
        {
            st.Done[PreloadStage.Library] = m.Groups[1].Value;
            st.Count = st.Total = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        }
        else if ((m = PipesAt.Match(line)).Success)
        {
            st.Stage = PreloadStage.Pipelines;
            st.Count = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            st.Total = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        }
        else if ((m = PipesEnd.Match(line)).Success)
        {
            st.Done[PreloadStage.Pipelines] = m.Groups[1].Value;
            Next(st, PreloadStage.Library, 0);
        }
        else if ((m = LibStart.Match(line)).Success)
        {
            st.Done.TryAdd(PreloadStage.Pipelines, "");
            Next(st, PreloadStage.Library, long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
        }
        else if ((m = AllDone.Match(line)).Success)
        {
            st.Finished = true;
            st.Minutes = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            foreach (var s in Enum.GetValues<PreloadStage>()) st.Done.TryAdd(s, "");
            return true;
        }
        else if ((m = XenLibDone.Match(line)).Success)
        {
            st.Finished = true;
            st.Done[PreloadStage.Library] = (long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)
                                             + long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
            foreach (var s in Enum.GetValues<PreloadStage>()) st.Done.TryAdd(s, "");
            return true;
        }
        else if (line.Contains("no pipelines recorded", StringComparison.OrdinalIgnoreCase)
                 || line.Contains("no pipeline an earlier run drew with", StringComparison.OrdinalIgnoreCase))
        {
            // cool_fox: o "warm" ainda não tem o que montar (nenhuma partida anotou os pipelines); os shaders já foram
            st.NothingYet = true;
            st.Done.TryAdd(PreloadStage.Shaders, "");
            return true;
        }
        else if (line.StartsWith("[ERROR]", StringComparison.Ordinal))
        {
            st.Error = line["[ERROR]".Length..].Trim(); // mensagens dos .bat do XEN
            return true;
        }
        else if (line.StartsWith("The preload stopped", StringComparison.Ordinal))
        {
            st.Error = line;
            return true;
        }
        else if (line.StartsWith("The preload did not start", StringComparison.Ordinal))
        {
            st.Error = line;
            return true;
        }
        else if (line.StartsWith("Error: ", StringComparison.Ordinal))
        {
            st.Error = line["Error: ".Length..];
        }
        return false;
    }

    private static void Next(PreloadState st, PreloadStage stage, long total)
    {
        st.Stage = stage;
        st.Count = 0;
        st.Total = total;
    }
}
