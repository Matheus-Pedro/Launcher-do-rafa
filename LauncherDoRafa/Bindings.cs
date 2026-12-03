using System.Globalization;
using System.Text;

namespace LauncherDoRafa;

/// <summary>Uma ação do controle que o mouse e teclado do Victory imita.</summary>
public sealed record BindingAction(string Name, string Label, string Group);

/// <summary>
/// Teclas do mouse e teclado do Victory: bindings.ini na pasta do Victory (%LOCALAPPDATA%\victory),
/// lido por crates/victory-hle/src/modules/mnk.rs. Formato: "Ação = Tecla1, Tecla2" e "Sensitivity = 0.135".
/// Uma linha que o Victory não entende desliga o mouse e teclado inteiro, então aqui só se grava
/// nome de tecla válido, e ação sem tecla fica fora do arquivo (em vez de "Ação =").
/// </summary>
public static class Bindings
{
    public static readonly BindingAction[] Actions =
    [
        new("MoveUp", "Andar para frente", "Movimento (analógico esquerdo)"),
        new("MoveDown", "Andar para trás", "Movimento (analógico esquerdo)"),
        new("MoveLeft", "Andar para a esquerda", "Movimento (analógico esquerdo)"),
        new("MoveRight", "Andar para a direita", "Movimento (analógico esquerdo)"),
        new("RT", "Gatilho direito (RT)", "Gatilhos e ombros"),
        new("LT", "Gatilho esquerdo (LT)", "Gatilhos e ombros"),
        new("RB", "Ombro direito (RB)", "Gatilhos e ombros"),
        new("LB", "Ombro esquerdo (LB)", "Gatilhos e ombros"),
        new("A", "Botão A", "Botões"),
        new("B", "Botão B", "Botões"),
        new("X", "Botão X", "Botões"),
        new("Y", "Botão Y", "Botões"),
        new("LS", "Apertar analógico esquerdo (LS)", "Botões"),
        new("RS", "Apertar analógico direito (RS)", "Botões"),
        new("Menu", "Menu (☰)", "Botões"),
        new("View", "View (⧉)", "Botões"),
        new("DpadUp", "Direcional para cima", "Direcional"),
        new("DpadDown", "Direcional para baixo", "Direcional"),
        new("DpadLeft", "Direcional para a esquerda", "Direcional"),
        new("DpadRight", "Direcional para a direita", "Direcional"),
    ];

    /// <summary>O bindings.ini que vem com o Victory (o que ele grava na primeira vez).</summary>
    public static readonly Dictionary<string, string[]> Defaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MoveUp"] = ["W"], ["MoveDown"] = ["S"], ["MoveLeft"] = ["A"], ["MoveRight"] = ["D"],
        ["RT"] = ["Mouse1"], ["LT"] = ["Mouse2"], ["A"] = ["Shift", "Enter"], ["B"] = ["R", "Backspace"],
        ["X"] = ["Space"], ["Y"] = ["F"], ["LB"] = ["Tab"], ["RB"] = ["Q"], ["LS"] = ["Ctrl"], ["RS"] = ["Mouse3"],
        ["Menu"] = ["Esc"], ["View"] = ["V"], ["DpadUp"] = ["Up"], ["DpadDown"] = ["Down"],
        ["DpadLeft"] = ["Left"], ["DpadRight"] = ["Right"],
    };
    public const double DefaultSensitivity = 0.135;

    /// <summary>
    /// As teclas padrão do port aberto, quando não são as do Victory (o Donnie grava as dele no bindings.ini da primeira
    /// vez: o mesmo formato, outros botões). null = as do Victory.
    /// </summary>
    public static Dictionary<string, string[]>? DefaultsOverride { get; set; }
    /// <summary>Linhas que o padrão do port tem além das ações daqui (no Donnie: a câmera pelo teclado, LookUp = I...).</summary>
    public static string[] DefaultOther { get; set; } = [];
    /// <summary>O port aceita a rodinha do mouse como tecla (WheelUp / WheelDown: o Donnie aceita, o Victory não).</summary>
    public static bool AllowWheel { get; set; }

    private static Dictionary<string, string[]> CurrentDefaults => DefaultsOverride ?? Defaults;

    /// <summary>O bindings.ini que o Donnie grava na primeira vez (bindings.ini do repositório dele).</summary>
    public static readonly Dictionary<string, string[]> DonnieDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MoveUp"] = ["W"], ["MoveDown"] = ["S"], ["MoveLeft"] = ["A"], ["MoveRight"] = ["D"],
        ["RT"] = ["Mouse1"], ["LT"] = ["Mouse2"], ["A"] = ["Space", "Enter"], ["B"] = ["C", "Backspace"],
        ["X"] = ["R"], ["Y"] = ["F", "E"], ["LB"] = ["Tab"], ["RB"] = ["Q"], ["LS"] = ["Shift"], ["RS"] = ["Mouse3", "X"],
        ["Menu"] = ["Esc", "P"], ["View"] = ["M"], ["DpadUp"] = ["Up"], ["DpadDown"] = ["Down"],
        ["DpadLeft"] = ["Left"], ["DpadRight"] = ["Right"],
    };
    public static readonly string[] DonnieOther = ["LookUp = I", "LookDown = K", "LookLeft = J", "LookRight = L"];

    /// <summary>Nomes que o Victory aceita além de A-Z, 0-9 e códigos 0xNN (key() em mnk.rs).</summary>
    private static readonly string[] Named =
        ["Mouse1", "Mouse2", "Mouse3", "Mouse4", "Mouse5", "Backspace", "Tab", "Enter", "Shift", "Ctrl", "Alt",
         "Esc", "Space", "Left", "Up", "Right", "Down"];

    /// <summary>Nomes amigáveis para códigos 0xNN que o launcher grava (F1, Num 0...).</summary>
    private static readonly Dictionary<int, string> CodeNames = BuildCodeNames();

    /// <summary>A pasta do bindings.ini: a do Victory, ou a do ScarlettPort (%LOCALAPPDATA%\scarlett, o mesmo formato).</summary>
    /// null = a do Victory (lida na hora: a pasta do Victory pode mudar em PASTAS).
    public static string? DirOverride { get; set; }

    public static string Dir => DirOverride ?? VictorySettings.Home;

    public static string FilePath => Path.Combine(Dir, "bindings.ini");

    public sealed class State
    {
        public double Sensitivity = DefaultSensitivity;
        public Dictionary<string, List<string>> Keys = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Linhas de ações que o launcher não conhece: ficam como estão.</summary>
        public List<string> Other = new();
        public bool FromFile;
    }

    public static bool IsValidKey(string name)
    {
        var n = name.Trim();
        if (n.Length == 1 && char.IsAsciiLetterOrDigit(n[0])) return true;
        if (n.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return int.TryParse(n[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) && v is > 0 and < 255;
        if (AllowWheel && (n.Equals("WheelUp", StringComparison.OrdinalIgnoreCase) || n.Equals("WheelDown", StringComparison.OrdinalIgnoreCase))) return true;
        return Named.Any(k => k.Equals(n, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Como mostrar uma tecla gravada ("0x70" vira "F1", "Mouse1" vira "Clique esquerdo").</summary>
    public static string Display(string key)
    {
        if (key.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(key[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)
            && CodeNames.TryGetValue(code, out var name))
            return Tr.T(name);
        return Tr.T(key.ToLowerInvariant() switch
        {
            "mouse1" => "Clique esquerdo",
            "mouse2" => "Clique direito",
            "mouse3" => "Clique do meio",
            "mouse4" => "Mouse lateral 1",
            "mouse5" => "Mouse lateral 2",
            "wheelup" => "Rodinha para cima",
            "wheeldown" => "Rodinha para baixo",
            "backspace" => "Backspace",
            "enter" => "Enter",
            "shift" => "Shift",
            "ctrl" => "Ctrl",
            "alt" => "Alt",
            "esc" => "Esc",
            "space" => "Espaço",
            "left" => "←",
            "right" => "→",
            "up" => "↑",
            "down" => "↓",
            "tab" => "Tab",
            _ => key.ToUpperInvariant(),
        });
    }

    public static State Load()
    {
        var st = new State();
        foreach (var a in Actions) st.Keys[a.Name] = CurrentDefaults[a.Name].ToList();
        if (!File.Exists(FilePath)) { st.Other.AddRange(DefaultOther); return st; }
        st.FromFile = true;
        foreach (var a in Actions) st.Keys[a.Name] = new List<string>(); // o arquivo manda: ação ausente = sem tecla
        foreach (var raw in File.ReadAllLines(FilePath))
        {
            var line = raw.Split('#')[0].Trim();
            if (line.Length == 0) continue;
            var i = line.IndexOf('=');
            if (i <= 0) continue; // linha quebrada: o Victory recusaria o arquivo inteiro
            var name = line[..i].Trim();
            var value = line[(i + 1)..].Trim();
            if (name.Equals("Sensitivity", StringComparison.OrdinalIgnoreCase))
            {
                if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s > 0)
                    st.Sensitivity = s;
                continue;
            }
            var action = Actions.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (action is null) { st.Other.Add(raw); continue; }
            st.Keys[action.Name].AddRange(value.Split(',').Select(k => k.Trim()).Where(k => k.Length > 0));
        }
        return st;
    }

    public static void Save(State st)
    {
        var sb = new StringBuilder();
        sb.Append("# Edit while the game is closed, or save for your next launch.\r\n");
        sb.Append("# Multiple keys for one button are separated by commas. Mouse1 = left, Mouse2 = right.\r\n");
        sb.Append("# A-Z, 0-9, named keys below, or Windows virtual key codes such as 0xA2.\r\n");
        sb.Append("# Sensitivity is stick deflection per cursor pixel over an 8 ms polling interval.\r\n");
        sb.Append("# (Saved by the Launcher do Rafa.)\r\n");
        sb.Append("Sensitivity = ").Append(st.Sensitivity.ToString("0.###", CultureInfo.InvariantCulture)).Append("\r\n");
        foreach (var a in Actions)
        {
            var keys = st.Keys.GetValueOrDefault(a.Name)?.Where(IsValidKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (keys is { Count: > 0 }) sb.Append(a.Name).Append(" = ").Append(string.Join(", ", keys)).Append("\r\n");
        }
        foreach (var line in st.Other) sb.Append(line).Append("\r\n");
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, sb.ToString());
    }

    public static void Reset()
    {
        var st = new State();
        foreach (var a in Actions) st.Keys[a.Name] = CurrentDefaults[a.Name].ToList();
        st.Other.AddRange(DefaultOther);
        Save(st);
    }

    /// <summary>Tecla apertada no launcher → nome que o Victory entende (null: tecla que não dá para usar).</summary>
    public static string? FromAvaloniaKey(Avalonia.Input.Key key)
    {
        if (key is >= Avalonia.Input.Key.A and <= Avalonia.Input.Key.Z) return key.ToString();
        if (key is >= Avalonia.Input.Key.D0 and <= Avalonia.Input.Key.D9) return ((char)('0' + (key - Avalonia.Input.Key.D0))).ToString();
        if (key is >= Avalonia.Input.Key.NumPad0 and <= Avalonia.Input.Key.NumPad9) return Hex(0x60 + (key - Avalonia.Input.Key.NumPad0));
        if (key is >= Avalonia.Input.Key.F1 and <= Avalonia.Input.Key.F24) return Hex(0x70 + (key - Avalonia.Input.Key.F1));
        return key switch
        {
            Avalonia.Input.Key.Back => "Backspace",
            Avalonia.Input.Key.Tab => "Tab",
            Avalonia.Input.Key.Enter => "Enter",
            Avalonia.Input.Key.LeftShift or Avalonia.Input.Key.RightShift => "Shift",
            Avalonia.Input.Key.LeftCtrl or Avalonia.Input.Key.RightCtrl => "Ctrl",
            Avalonia.Input.Key.LeftAlt or Avalonia.Input.Key.RightAlt => "Alt",
            Avalonia.Input.Key.Escape => "Esc",
            Avalonia.Input.Key.Space => "Space",
            Avalonia.Input.Key.Left => "Left",
            Avalonia.Input.Key.Up => "Up",
            Avalonia.Input.Key.Right => "Right",
            Avalonia.Input.Key.Down => "Down",
            Avalonia.Input.Key.CapsLock => Hex(0x14),
            Avalonia.Input.Key.PageUp => Hex(0x21),
            Avalonia.Input.Key.PageDown => Hex(0x22),
            Avalonia.Input.Key.End => Hex(0x23),
            Avalonia.Input.Key.Home => Hex(0x24),
            Avalonia.Input.Key.Insert => Hex(0x2D),
            Avalonia.Input.Key.Delete => Hex(0x2E),
            Avalonia.Input.Key.Multiply => Hex(0x6A),
            Avalonia.Input.Key.Add => Hex(0x6B),
            Avalonia.Input.Key.Subtract => Hex(0x6D),
            Avalonia.Input.Key.Decimal => Hex(0x6E),
            Avalonia.Input.Key.Divide => Hex(0x6F),
            Avalonia.Input.Key.OemSemicolon => Hex(0xBA),
            Avalonia.Input.Key.OemPlus => Hex(0xBB),
            Avalonia.Input.Key.OemComma => Hex(0xBC),
            Avalonia.Input.Key.OemMinus => Hex(0xBD),
            Avalonia.Input.Key.OemPeriod => Hex(0xBE),
            Avalonia.Input.Key.OemQuestion => Hex(0xBF),
            Avalonia.Input.Key.OemTilde => Hex(0xC0),
            Avalonia.Input.Key.OemOpenBrackets => Hex(0xDB),
            Avalonia.Input.Key.OemPipe => Hex(0xDC),
            Avalonia.Input.Key.OemCloseBrackets => Hex(0xDD),
            Avalonia.Input.Key.OemQuotes => Hex(0xDE),
            Avalonia.Input.Key.OemBackslash => Hex(0xE2),
            _ => null,
        };
    }

    private static string Hex(int code) => "0x" + code.ToString("X2", CultureInfo.InvariantCulture);

    private static Dictionary<int, string> BuildCodeNames()
    {
        var d = new Dictionary<int, string>
        {
            [0x14] = "Caps Lock", [0x21] = "Page Up", [0x22] = "Page Down", [0x23] = "End", [0x24] = "Home",
            [0x2D] = "Insert", [0x2E] = "Delete", [0x6A] = "Num *", [0x6B] = "Num +", [0x6D] = "Num -",
            [0x6E] = "Num ,", [0x6F] = "Num /", [0xBA] = "Ç", [0xBB] = "=", [0xBC] = ",", [0xBD] = "-",
            [0xBE] = ".", [0xBF] = ";", [0xC0] = "'", [0xDB] = "´", [0xDC] = "]", [0xDD] = "[", [0xDE] = "~",
            [0xE2] = "\\", [0xA0] = "Shift esquerdo", [0xA1] = "Shift direito", [0xA2] = "Ctrl esquerdo",
            [0xA3] = "Ctrl direito", [0xA4] = "Alt esquerdo", [0xA5] = "Alt direito",
        };
        for (var i = 0; i < 10; i++) d[0x60 + i] = $"Num {i}";
        for (var i = 0; i < 24; i++) d[0x70 + i] = $"F{i + 1}";
        return d;
    }
}
