using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// Uma opção do CONFIGURAR: a variável, o nome e os valores (o primeiro é o padrão).
/// Section: título que aparece antes dela (separa os grupos na tela).
/// </summary>
public sealed record VictoryOption(string Var, string Label, string Help, (string Value, string Label)[] Values,
    string? OnlyWhenVar = null, string? OnlyWhenValue = null, string? Section = null);

/// <summary>
/// Lê e grava o mesmo arquivo que o menu F1 do Victory usa: victory-settings.txt em
/// %VICTORY_HOME% ou %LOCALAPPDATA%\victory. Formato: uma linha CHAVE=valor por opção
/// (valor vazio = desligado / padrão do build). O jogo aplica o arquivo a cada início.
/// Fonte: crates/victory-gpu/src/host/menu.rs no repositório do Victory NVIDIA.
/// </summary>
public static class VictorySettings
{
    private static readonly (string, string)[] OffOn = [("", "Desligado"), ("1", "Ligado")];

    /// <summary>As opções principais do F1. As avançadas continuam só no F1, dentro do jogo.</summary>
    public static readonly VictoryOption[] Options =
    [
        new("VICTORY_MENU_DLSS", "DLSS", "Qualidade do upscaling da NVIDIA. OFF usa o do próprio jogo.",
            [("quality", "Quality"), ("balanced", "Balanced"), ("performance", "Performance"), ("ultraperformance", "Ultra Performance"),
             ("dlaa", "DLAA (nativo)"), ("off", "Desligado")]),
        new("VICTORY_MENU_FRAMEGEN", "Geração de quadros", "Acima de 2x precisa de RTX 50. RTX 20/30 e outras: no máximo 2x (FSR 3).",
            [("0", "Desligada"), ("2", "2x"), ("3", "3x"), ("4", "4x"), ("5", "5x"), ("6", "6x (máximo)")]),
        new("VICTORY_MENU_FG_TYPE", "Tipo de geração de quadros", "AUTO: DLSS se a placa tiver, senão FSR 3.",
            [("auto", "Automático"), ("dlss", "DLSS"), ("fsr", "FSR 3 (placas antigas)")]),
        new("VICTORY_MENU_FPS", "Limite de FPS", "30 é o limite original do jogo.",
            [("1000", "Sem limite"), ("120", "120"), ("60", "60"), ("30", "30 (do jogo)")]),
        new("VICTORY_MENU_CONSOLE", "Perfil de console", "Series S é mais leve e mais suave na imagem.",
            [("series-x", "Series X"), ("series-s", "Series S (mais rápido)")]),
        new("VICTORY_MENU_RES", "Resolução (Series X)", "Tamanho da imagem no perfil Series X.",
            [("1440", "2560x1440"), ("1080to1440", "1080p → 1440p"), ("4k", "3840x2160")],
            OnlyWhenVar: "VICTORY_MENU_CONSOLE", OnlyWhenValue: "series-x"),
        new("VICTORY_MENU_S_RES", "Resolução (Series S)", "Fora de 720 precisa de DLSS ligado.",
            [("1080", "1920x1080 (DLAA)"), ("720", "1280x720 (do jogo)"), ("626", "1113x626"), ("540", "960x540"), ("360", "640x360 (mais rápido)")],
            OnlyWhenVar: "VICTORY_MENU_CONSOLE", OnlyWhenValue: "series-s"),
        // VICTORY_WINDOW_MAX (crates/victory-hle/src/modules/lifecycle.rs): limita a janela, a imagem é esticada nela.
        new("VICTORY_WINDOW_MAX", "Tamanho da janela", "Limite da janela do jogo. Não muda a resolução em que ele renderiza.",
            [("", "Automático (cabe na tela)"), ("1280x720", "1280x720"), ("1600x900", "1600x900"), ("1920x1080", "1920x1080"),
             ("2560x1440", "2560x1440"), ("3840x2160", "3840x2160")]),
        new("VICTORY_FULLSCREEN", "Tela cheia (sem borda)", "", OffOn),
        new("VICTORY_MOUSE_CAPTURE", "Prender o mouse na janela", "", OffOn),
        new("VICTORY_MNK", "Mouse e teclado", "Teclas e sensibilidade no bindings.ini (na mesma pasta das configurações).", OffOn),
        new("VICTORY_FPS_LINE", "FPS no topo da tela", "", [("1", "Ligado"), ("0", "Desligado")]),
        new("VICTORY_PANEL", "Painel de estatísticas (F3)", "Também abre e fecha com F3 no jogo.", [("0", "Desligado"), ("1", "Ligado")]),
        new("VICTORY_IME_ENGLISH", "Teclado em inglês", "", OffOn),
        new("VICTORY_MFG_UNLOCKER", "MFG Unlocker (mod, RTX 20/30)", "Mod de terceiros, não suportado pela NVIDIA. Se o jogo falhar, desligue.", OffOn),
    ];

    /// <summary>A pasta do Victory: %VICTORY_HOME% ou %LOCALAPPDATA%ictory (home() em play.rs).</summary>
    public static string Home
    {
        get
        {
            var home = Environment.GetEnvironmentVariable("VICTORY_HOME");
            return !string.IsNullOrWhiteSpace(home)
                ? home
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory");
        }
    }

    public static string FilePath => Path.Combine(Home, "victory-settings.txt");

    private static readonly SettingsFile File = new(() => FilePath, "VICTORY_");

    /// <summary>Todos os pares CHAVE=valor do arquivo, na ordem em que estão.</summary>
    public static List<KeyValuePair<string, string>> Read() => File.Read();

    /// <summary>Resolução do Series S de cada modo do DLSS (S_SIZES em apps/victory/src/play.rs).</summary>
    public static readonly (string Height, string Dlss)[] SeriesSSizes =
        [("1080", "dlaa"), ("720", "quality"), ("626", "balanced"), ("540", "performance"), ("360", "ultraperformance")];

    /// <summary>
    /// Valor atual de cada opção, como o Victory vai usar ao iniciar: o do arquivo, ou o padrão dele
    /// (o primeiro da lista). A resolução do Series S, sem valor salvo, segue o modo do DLSS.
    /// </summary>
    public static Dictionary<string, string> Current()
    {
        var file = Read().ToDictionary(p => p.Key, p => p.Value);
        var cur = Options.ToDictionary(o => o.Var,
            o => file.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : o.Values[0].Value);
        if (!file.ContainsKey("VICTORY_MENU_S_RES"))
            cur["VICTORY_MENU_S_RES"] = SeriesSSizes.FirstOrDefault(s => s.Dlss == cur["VICTORY_MENU_DLSS"]).Height ?? "720";
        return cur;
    }

    /// <summary>
    /// Grava só as opções que mudaram (como o F1 faz), por cima do arquivo, mantendo tudo o que
    /// já estava lá: as opções avançadas do F1 e valores que o launcher não conhece.
    /// </summary>
    public static void Save(IReadOnlyDictionary<string, string> changed) => File.Save(changed);

    /// <summary>Volta tudo ao padrão do Victory (apaga o arquivo, como diz o README dele).</summary>
    public static void Reset() => File.Reset();
}

/// <summary>
/// O arquivo de configurações que o menu F1 grava (Victory: victory-settings.txt; sixmoon: sixmoon-settings.txt;
/// Donnie: donnie-settings.txt).
/// Os dois vêm da mesma base e usam o mesmo formato: uma linha CHAVE=valor por opção (vazio = padrão do build).
/// </summary>
public sealed class SettingsFile(Func<string> path, string prefix)
{
    /// <summary>Todos os pares CHAVE=valor do arquivo com o prefixo do port, na ordem em que estão.</summary>
    public List<KeyValuePair<string, string>> Read()
    {
        var list = new List<KeyValuePair<string, string>>();
        try
        {
            var file = path();
            if (!System.IO.File.Exists(file)) return list;
            foreach (var line in System.IO.File.ReadAllLines(file))
            {
                var i = line.IndexOf('=');
                if (i <= 0) continue;
                var k = line[..i].Trim();
                if (!k.StartsWith(prefix, StringComparison.Ordinal)) continue;
                list.RemoveAll(p => p.Key == k);
                list.Add(new(k, line[(i + 1)..].Trim()));
            }
        }
        catch { /* sem acesso: trata como vazio */ }
        return list;
    }

    /// <summary>Grava só o que mudou, por cima do arquivo, mantendo o resto (opções avançadas do F1 etc.).</summary>
    public void Save(IReadOnlyDictionary<string, string> changed)
    {
        if (changed.Count == 0) return;
        var kept = Read();
        foreach (var (k, v) in changed)
        {
            kept.RemoveAll(p => p.Key == k);
            kept.Add(new(k, v));
        }

        var sb = new StringBuilder("# Saved by the F1 menu; applied over the play settings at every start (an empty value: unset).\r\n");
        foreach (var (k, v) in kept) sb.Append(k).Append('=').Append(v).Append("\r\n");
        var file = path();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        System.IO.File.WriteAllText(file, sb.ToString());
    }

    /// <summary>Volta tudo ao padrão do build (apaga o arquivo).</summary>
    public void Reset()
    {
        var file = path();
        if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
    }
}
