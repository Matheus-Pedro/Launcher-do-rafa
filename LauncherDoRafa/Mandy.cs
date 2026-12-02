using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// mandy (Leonida Continued, github.com/ProjectLeonida/mandy): a continuação do Leonida, da família do Victory, para
/// NVIDIA e AMD (Direct3D 12 com shader model 6.6 e mesh shaders). Código aberto (GPL-3.0).
///
/// O mandy não publica o programa pronto (cada um compila no próprio PC): o workflow build-mandy.yml do Launcher do
/// Rafa compila o código deles, sem mudanças, e publica as releases "mandy-v&lt;data&gt;-&lt;commit&gt;" aqui (sem o DLSS de
/// imagem, que liga uma biblioteca da NVIDIA que não pode ser repassada; o Frame Generation funciona). O pacote tem a
/// estrutura do repositório deles com o leonida.exe pronto e fica em &lt;pasta do jogo&gt;\mandy.
///
/// O jogo abre pelo script deles (scripts\play-d3d12.ps1): ele traduz os shaders que faltam antes de abrir (minutos na
/// primeira vez, segundos depois), acerta as opções do jogo e abre o leonida.exe. Os dados (cache, saves) ficam em
/// %LOCALAPPDATA%\Leonida\d3d12, os mesmos do launcher deles; os logs em %LOCALAPPDATA%\Leonida\logs.
/// No jogo: F1 opções, F3 painel, F4 o menu de trainer dele.
/// </summary>
public static class Mandy
{
    public const string Folder = "mandy";
    public const string Script = @"scripts\play-d3d12.ps1";
    public const string ExeName = "leonida.exe";

    private static string Leonida => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Leonida");
    /// <summary>A pasta de dados do script deles (o -Data padrão).</summary>
    public static string Home => Path.Combine(Leonida, "d3d12");
    public static string DataDir => Path.Combine(Home, "data");
    public static string CacheDir => Path.Combine(Home, "cache-2");
    public static string LogDir => Path.Combine(Leonida, "logs");

    /// <summary>A pasta do pacote (a que tem o scripts\play-d3d12.ps1): &lt;pasta do jogo&gt;\mandy, ou uma pasta dentro dela.</summary>
    public static string Dir(string game)
    {
        var root = Path.Combine(game, Folder);
        try
        {
            if (File.Exists(Path.Combine(root, Script)) || !Directory.Exists(root)) return root;
            var found = Directory.EnumerateFiles(root, "play-d3d12.ps1", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .Select(f => Path.GetDirectoryName(Path.GetDirectoryName(f))!)
                .FirstOrDefault(d => File.Exists(Path.Combine(d, Script)));
            return found ?? root;
        }
        catch { return root; }
    }

    /// <summary>Onde o script deles procura o Streamline da NVIDIA (o Frame Generation).</summary>
    public static string StreamlineDir(string dir) => Path.Combine(dir, "d3d12", "nvidia-sdk", "Streamline", "bin", "x64");

    // ---- as opções do CONFIGURAR: guardadas no launcher e passadas ao script deles a cada JOGAR

    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    public static readonly VictoryOption[] Options =
    [
        new("MANDY_PROFILE", "Perfil do console", "Series X é o padrão do mandy (de 1080 a 1440 linhas). Series S renderiza em 720p: bem mais leve, imagem mais mole.",
            [("", "Series X (padrão)"), ("S", "Series S (mais leve)")], Section: "IMAGEM"),
        new("MANDY_RESOLUTION", "Resolução renderizada", "Automática deixa o próprio jogo escolher entre a mínima e 1440 linhas pelo peso da cena. Fixar em 1440 deixa mais nítido e mais lento.",
            [("", "Automática (pelo jogo)"), ("1080", "Fixa em 1080"), ("1440", "Fixa em 1440 (mais lento)")], OnlyWhenVar: "MANDY_PROFILE", OnlyWhenValue: ""),
        new("MANDY_LOWEST", "Resolução mínima", "A menor altura que a resolução automática pode usar. 720 alivia a placa nas cenas pesadas.",
            [("", "1080 (padrão)"), ("720", "720 (mais leve)")], OnlyWhenVar: "MANDY_RESOLUTION", OnlyWhenValue: ""),
        new("MANDY_FRAMEGEN", "Geração de quadros", "Automática liga o Frame Generation da NVIDIA nas RTX 40 e 50 (precisa do Streamline, que o launcher baixa). Mostra o dobro de quadros; o jogo responde no ritmo de antes.",
            [("", "Automática"), ("0", "Desligada")]),
        new("MANDY_MOTIONBLUR", "Desfoque de movimento", "O desfoque do próprio jogo. Desligado por padrão: com o FPS de hoje ele borra em blocos ao girar a câmera.", OffOn),
        new("MANDY_RAYTRACING", "Ray tracing do jogo", "A luz do próprio jogo: mais bonita e bem mais lenta, os shaders demoram minutos na primeira vez e desliga a geração de quadros.",
            [("", "Desligado"), ("1", "Ligado (mais lento)")], Section: "LUZ"),
        new("MANDY_PRECOMPILE", "Preparar os shaders antes", "Antes de abrir, o mandy traduz os shaders que faltam (minutos na primeira vez, segundos depois). Desligado abre na hora, mas o jogo trava montando eles.",
            [("", "Ligado (recomendado)"), ("0", "Desligado")], Section: "AVANÇADO"),
    ];

    /// <summary>As escolhas do CONFIGURAR (vazio = o padrão do mandy).</summary>
    public static Dictionary<string, string> Current(Settings s) =>
        Options.ToDictionary(o => o.Var, o => s.MandyOptions.GetValueOrDefault(o.Var, ""));

    /// <summary>Os parâmetros do scripts\play-d3d12.ps1 para as escolhas.</summary>
    public static List<string> ArgsFor(IReadOnlyDictionary<string, string> o)
    {
        var a = new List<string>();
        string V(string k) => o.GetValueOrDefault(k, "");
        var seriesS = V("MANDY_PROFILE") == "S";
        if (seriesS) a.Add("-SeriesS");
        else if (V("MANDY_RESOLUTION") is "1080" or "1440") a.AddRange(["-Resolution", V("MANDY_RESOLUTION")]);
        else if (V("MANDY_LOWEST") == "720") a.AddRange(["-Lowest", "720"]);
        if (V("MANDY_FRAMEGEN") == "0" || V("MANDY_RAYTRACING") == "1") a.Add("-NoFrameGen");
        if (V("MANDY_MOTIONBLUR") == "1") a.Add("-MotionBlur");
        if (V("MANDY_RAYTRACING") == "1") a.Add("-RayTracing");
        if (V("MANDY_PRECOMPILE") == "0") a.Add("-NoPrecompile");
        return a;
    }

    /// <summary>
    /// As LEONIDA_* que o launcher passa pelo -More do script (o script apaga as do ambiente: só entram por ali).
    /// </summary>
    public static Dictionary<string, string> MoreFor(IReadOnlyDictionary<string, string> o)
    {
        // O jogo encerra o próprio processo (escrita no endereço 0) quando a linha principal fica 30 s parada, o que uma
        // carga longa ou o driver compilando alcança num PC. O mandy desliga isso por padrão só a partir do 43489ce3
        // (01/12); antes, só pedindo.
        var more = new Dictionary<string, string> { ["LEONIDA_NO_WATCHDOG"] = "1" };
        // Series S: a resolução dinâmica do próprio jogo descia para 1152x648, 960x540 e até 640x360 nas cenas pesadas,
        // e o FSR 4 dele (que no Series S só aceita 1280x720) dividia por zero: "unhandled exception 0xc0000094 at
        // leonida-image+0x28f03e8", com "FSR4 configuration mismatch ... received 640x360" no log (27 quedas em
        // 01-02/12, todas no perfil Series S, o "Desempenho"). A escala presa em 720 de 1080 linhas (a mesma conta do
        // -Resolution 720 do script) segura o jogo nos 1280x720 de sempre; o resto do caminho do Series S fica igual.
        if (o.GetValueOrDefault("MANDY_PROFILE", "") == "S") more["LEONIDA_RENDER_SCALE"] = SeriesSScale;
        return more;
    }

    /// <summary>720 de 1080 linhas, escrito como o script do mandy escreve (0.####).</summary>
    public const string SeriesSScale = "0.6667";

    /// <summary>
    /// O script deles, sem janela: abre o jogo (antes prepara os shaders que faltam; o launcher mostra o progresso). Com -Log, o log
    /// do jogo vai para %LOCALAPPDATA%\Leonida\logs (para o relatório de erro e para pedir ajuda).
    /// </summary>
    /// <param name="prepareOnly">
    /// PRÉ-COMPILAR: o script deles faz tudo o que faz antes de jogar (traduz os shaders e monta os pipelines das
    /// partidas anteriores, com as opções do CONFIGURAR) e não abre o jogo, com a saída redirecionada para a tela do
    /// launcher. O script não tem um modo só de preparar: o Start-Process que abriria o leonida.exe é trocado por nada.
    /// </param>
    public static ProcessStartInfo StartInfo(string dir, string game, IReadOnlyDictionary<string, string> options, bool prepareOnly = false)
    {
        var psi = new ProcessStartInfo("powershell.exe")
        {
            WorkingDirectory = dir,
            UseShellExecute = false,
            // sem janela de PowerShell: a preparação dos shaders aparece no launcher (o que o script escreve vai para o
            // arquivo StartOutput na hora, e o launcher mostra a etapa e a barra). O PRÉ-COMPILAR antigo, com janela, não existe mais.
            CreateNoWindow = true,
        };
        var args = new List<string> { "-Game", game.TrimEnd('\\', '/'), "-Log" };
        args.AddRange(ArgsFor(options).Where(a => !(prepareOnly && a == "-NoPrecompile")));
        var getD3d12 = Path.Combine(dir, "d3d12", "scripts", "get-d3d12.ps1");
        static string Q(string v) => "'" + v.Replace("'", "''") + "'";
        var play = $"& {Q(Path.Combine(dir, Script))} {string.Join(' ', args.Select(x => x.StartsWith('-') ? x : Q(x)))}"; // os nomes (-Game) sem aspas: com aspas viram texto
        // as LEONIDA_* do launcher (MoreFor): o script apaga as do ambiente, só entram pelo -More (aplicado depois do F1)
        play += " -More @{" + string.Join("; ", MoreFor(options).Select(p => $"{p.Key}={Q(p.Value)}")) + "}";
        // Windows 10: o Direct3D 12 dele não aceita os shaders do mandy (shader model 6.6). O get-d3d12.ps1 deles baixa o
        // novo da Microsoft (nuget.org, ~22 MB, conferido pela assinatura) uma vez, antes de abrir.
        var body = NeedsAgility(dir) && File.Exists(getD3d12) ? $"& {Q(getD3d12)}; {play}" : play;
        // o que o script escreve aparece na janela e fica num arquivo: se o jogo não abrir, o relatório leva o motivo
        var output = Q(StartOutput);
        psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-ExecutionPolicy"); psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-Command");
        if (prepareOnly)
        {
            const string skipGame =
                "function Start-Process { $i = [array]::IndexOf($args, '-FilePath'); " +
                "if ($i -ge 0 -and [IO.Path]::GetFileName([string]$args[$i + 1]) -like 'leonida*.exe') { return } " +
                "Microsoft.PowerShell.Management\\Start-Process @args }; ";
            // dentro do launcher (PRÉ-COMPILAR): sem janela; o que o script escreve vem para o launcher (etapa e %)
            ShaderPreload.Embedded(psi);
            psi.ArgumentList.Add("[Console]::OutputEncoding = [Text.Encoding]::UTF8; " + skipGame + $"& {{ {body} }} *>&1 | ForEach-Object {{ \"$_\" }}");
            PortEnv.Clean(psi, "mandy");
            return psi;
        }
        // Tee-Object -FilePath grava linha a linha: o launcher lê a preparação dos shaders enquanto ela acontece. O
        // script já abre o leonida.exe no mesmo console (-NoNewWindow), que aqui fica escondido: sem janela preta.
        // A pasta do arquivo tem que existir: num PC que nunca abriu o mandy (sem %LOCALAPPDATA%\Leonida) o Tee-Object
        // falhava antes de o script rodar, e o jogo "não abria" sem nenhuma linha de motivo (29 relatórios em 01-02/12).
        try { Directory.CreateDirectory(Leonida); } catch { /* o New-Item abaixo tenta de novo */ }
        var folder = Q(Leonida);
        psi.ArgumentList.Add($"New-Item -ItemType Directory -Force -Path {folder} | Out-Null; Remove-Item -LiteralPath {output} -ErrorAction SilentlyContinue; & {{ {body} }} *>&1 | Tee-Object -FilePath {output}");
        PortEnv.Clean(psi, "mandy"); // nada dos outros ports
        return psi;
    }

    /// <summary>O que o script escreveu da última vez que o launcher abriu o jogo (não é .log: não se mistura com o do jogo).</summary>
    public static string StartOutput => Path.Combine(Leonida, "launcher-do-rafa-abrir.out");

    /// <summary>O motivo de o jogo não ter aberto: a última linha que o script escreveu nesta tentativa. null = não tem.</summary>
    public static string? StartProblem(DateTime since)
    {
        try
        {
            if (!File.Exists(StartOutput) || File.GetLastWriteTime(StartOutput) < since.AddSeconds(-5)) return null;
            return File.ReadAllLines(StartOutput).Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) is { } last
                ? (last.Length > 300 ? last[..300] : last) : null;
        }
        catch { return null; }
    }

    /// <summary>Windows 10 sem o Direct3D 12 novo ao lado do leonida.exe (o Windows 11 já tem).</summary>
    public static bool NeedsAgility(string dir) =>
        OperatingSystem.IsWindows() && Environment.OSVersion.Version.Build < 22000
        && !File.Exists(Path.Combine(dir, "d3d12", "target", "diag", "D3D12", "D3D12Core.dll"));

    /// <summary>As opções principais (para o painel ligar FPS e configuração).</summary>
    public static Dictionary<string, string> MainSettings(Settings s) =>
        Current(s).ToDictionary(p => p.Key, p => p.Value.Length > 0 ? p.Value : "padrão");
}
