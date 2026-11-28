using System.Text;

namespace LauncherDoRafa;

/// <summary>Uma opção do menu F1 do Victory: a variável, o nome e os valores (o primeiro é o padrão).</summary>
public sealed record VictoryOption(string Var, string Label, string Help, (string Value, string Label)[] Values,
    string? OnlyWhenVar = null, string? OnlyWhenValue = null);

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
            [("quality", "Quality"), ("balanced", "Balanced"), ("performance", "Performance"), ("dlaa", "DLAA (nativo)"), ("off", "Desligado")]),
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
            [("1080", "1920x1080 (DLAA)"), ("720", "1280x720 (do jogo)"), ("626", "1113x626"), ("540", "960x540 (mais rápido)")],
            OnlyWhenVar: "VICTORY_MENU_CONSOLE", OnlyWhenValue: "series-s"),
        new("VICTORY_FULLSCREEN", "Tela cheia (sem borda)", "", OffOn),
        new("VICTORY_MOUSE_CAPTURE", "Prender o mouse na janela", "", OffOn),
        new("VICTORY_FPS_LINE", "FPS no topo da tela", "", [("1", "Ligado"), ("0", "Desligado")]),
        new("VICTORY_PANEL", "Painel de estatísticas (F3)", "Também abre e fecha com F3 no jogo.", [("0", "Desligado"), ("1", "Ligado")]),
        new("VICTORY_IME_ENGLISH", "Teclado em inglês", "", OffOn),
        new("VICTORY_MFG_UNLOCKER", "MFG Unlocker (mod, RTX 20/30)", "Mod de terceiros, não suportado pela NVIDIA. Se o jogo falhar, desligue.", OffOn),
    ];

    public static string FilePath
    {
        get
        {
            var home = Environment.GetEnvironmentVariable("VICTORY_HOME");
            var dir = !string.IsNullOrWhiteSpace(home)
                ? home
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory");
            return Path.Combine(dir, "victory-settings.txt");
        }
    }

    /// <summary>Todos os pares CHAVE=valor do arquivo, na ordem em que estão.</summary>
    public static List<KeyValuePair<string, string>> Read()
    {
        var list = new List<KeyValuePair<string, string>>();
        try
        {
            if (!File.Exists(FilePath)) return list;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var i = line.IndexOf('=');
                if (i <= 0) continue;
                var k = line[..i].Trim();
                if (!k.StartsWith("VICTORY_", StringComparison.Ordinal)) continue;
                list.RemoveAll(p => p.Key == k);
                list.Add(new(k, line[(i + 1)..].Trim()));
            }
        }
        catch { /* sem acesso: trata como vazio */ }
        return list;
    }

    /// <summary>Valor atual de cada opção conhecida (o padrão quando o arquivo não tem a chave).</summary>
    public static Dictionary<string, string> Current()
    {
        var file = Read().ToDictionary(p => p.Key, p => p.Value);
        return Options.ToDictionary(o => o.Var,
            o => file.TryGetValue(o.Var, out var v) && o.Values.Any(x => x.Value == v) ? v : o.Values[0].Value);
    }

    /// <summary>
    /// Grava as mudanças por cima do arquivo, mantendo as chaves que o launcher não mostra
    /// (as opções avançadas que alguém mudou no F1).
    /// </summary>
    public static void Save(IReadOnlyDictionary<string, string> values)
    {
        var kept = Read();
        var before = Current();
        foreach (var o in Options)
        {
            if (!values.TryGetValue(o.Var, out var v)) continue;
            var inFile = kept.Any(p => p.Key == o.Var);
            if (!inFile && v == before[o.Var]) continue; // continua no padrão: não escreve nada
            kept.RemoveAll(p => p.Key == o.Var);
            kept.Add(new(o.Var, v));
        }

        var sb = new StringBuilder("# Saved by the F1 menu; applied over the play settings at every start (an empty value: unset).\r\n");
        foreach (var (k, v) in kept) sb.Append(k).Append('=').Append(v).Append("\r\n");
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, sb.ToString());
    }

    /// <summary>Volta tudo ao padrão do Victory (apaga o arquivo, como diz o README dele).</summary>
    public static void Reset()
    {
        if (File.Exists(FilePath)) File.Delete(FilePath);
    }
}
