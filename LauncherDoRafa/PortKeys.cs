using System.Globalization;

namespace LauncherDoRafa;

/// <summary>
/// As teclas dos ports que o launcher não troca (para a tela TECLAS mostrar em todos): as do VIctory AMD (as do XEN,
/// pelo README dele), as do mandy (README dele, no estilo do GTA V de PC) e as do foxhound (lidas do controls.txt dele,
/// que se troca na janela do foxhound).
/// </summary>
public static class PortKeys
{
    public static readonly (string Group, string Label, string Hint, string[] Keys)[] Vamd =
    [
        ("A pé", "Andar", "", ["W", "A", "S", "D"]),
        ("A pé", "Olhar em volta", "F2 ou ~ liga e desliga o mouse na câmera; Esc solta o cursor", ["Mouse", "I", "J", "K", "L"]),
        ("A pé", "Atirar / atacar", "", ["Mouse1"]),
        ("A pé", "Mirar", "", ["Mouse2"]),
        ("A pé", "Olhar para trás", "", ["Mouse3", "C", "Caps Lock"]),
        ("A pé", "Roda de armas", "Gire a roda do mouse e mova o mouse para escolher", ["Roda do mouse", "Tab"]),
        ("A pé", "Correr", "", ["Shift"]),
        ("A pé", "Pular / escalar", "", ["Espaço"]),
        ("A pé", "Recarregar / corpo a corpo", "", ["R"]),
        ("A pé", "Entrar / sair do veículo", "", ["F"]),
        ("A pé", "Cobertura", "", ["Q"]),
        ("A pé", "Agachar / furtivo", "", ["Ctrl"]),
        ("A pé", "Interagir / falar", "", ["E", "→"]),
        ("A pé", "Celular", "", ["M", "↑"]),
        ("A pé", "Minimapa / roda de personagens", "", ["Z", "↓"]),
        ("A pé", "Arremessar", "", ["G", "←"]),
        ("A pé", "Trocar a câmera", "", ["V"]),
        ("A pé", "Pausa / mapa", "", ["Esc", "P"]),
        ("No veículo", "Acelerar / frear e ré", "", ["W", "S"]),
        ("No veículo", "Mirar / atirar", "", ["Mouse2", "Mouse1"]),
        ("No veículo", "Freio de mão", "", ["Q"]),
        ("Outros", "Painel de FPS", "", ["F3"]),
        ("Outros", "Tela cheia sem borda", "", ["F11", "Alt+Enter"]),
    ];

    public static readonly (string Group, string Label, string Hint, string[] Keys)[] Mandy =
    [
        ("A pé", "Andar", "", ["W", "A", "S", "D"]),
        ("A pé", "Olhar em volta", "Clique na janela do jogo para ele pegar o mouse; Esc pausa e solta", ["Mouse"]),
        ("A pé", "Atirar", "", ["Mouse1"]),
        ("A pé", "Mirar", "", ["Mouse2"]),
        ("A pé", "Pular / escalar", "", ["Espaço"]),
        ("A pé", "Correr", "", ["Shift"]),
        ("A pé", "Agachar", "", ["Ctrl"]),
        ("A pé", "Entrar no veículo", "", ["F"]),
        ("A pé", "Interagir", "", ["E"]),
        ("A pé", "Cobertura", "", ["Q"]),
        ("A pé", "Recarregar / corpo a corpo", "", ["R"]),
        ("A pé", "Roda de armas (segure)", "", ["Tab"]),
        ("A pé", "Olhar para trás", "", ["C"]),
        ("A pé", "Mapa", "", ["M"]),
        ("A pé", "Pausa", "", ["Esc", "P"]),
        ("A pé", "Celular e menus", "Para cima o celular; os outros lados o HUD, o rádio e o menu do parceiro", ["↑", "↓", "←", "→"]),
        ("A pé", "Aceitar / voltar (celular e menus)", "", ["Enter", "Backspace"]),
        ("A pé", "HUD e objetivo", "", ["Z"]),
        ("No veículo", "Acelerar / frear e ré / virar", "", ["W", "S", "A", "D"]),
        ("No veículo", "Freio de mão", "", ["Espaço"]),
        ("No veículo", "Sair", "", ["F"]),
        ("No veículo", "Buzina / rádio", "", ["E", "Q"]),
        ("No veículo", "Abaixar / faróis", "", ["X", "H"]),
        ("No veículo", "Inclinar a moto (frente / trás)", "", ["Shift", "Ctrl"]),
        ("Outros", "Opções / painel / trainer", "As teclas se trocam no F1, dentro do jogo", ["F1", "F3", "F4"]),
    ];

    /// <summary>
    /// Whiplash AMD (crates\victory-hle\src\modules\gameinput.rs dele): o teclado como um controle (o padrão) e, com
    /// "Mouse e teclado" ligado (VICTORY_PC_CONTROLS), o mouse na câmera. As teclas mudam no input.ini, ao lado dos saves.
    /// </summary>
    public static readonly (string Group, string Label, string Hint, string[] Keys)[] WhipAmd =
    [
        ("Como controle", "Andar (analógico esquerdo)", "", ["W", "A", "S", "D"]),
        ("Como controle", "Câmera (analógico direito)", "Com \"Mouse e teclado\" ligado, o mouse vira a câmera", ["I", "J", "K", "L"]),
        ("Como controle", "A / B / X / Y", "", ["Enter", "Backspace", "X", "Y"]),
        ("Como controle", "LB / RB", "", ["Q", "E"]),
        ("Como controle", "LT / RT (mirar / atirar)", "Com o mouse: botão direito e esquerdo", ["Z", "C"]),
        ("Como controle", "L3 / R3", "", ["F", "H"]),
        ("Como controle", "Direcional", "", ["↑", "↓", "←", "→"]),
        ("Como controle", "Menu / View", "", ["Esc", "Tab"]),
        ("Mouse e teclado", "Mirar / atirar", "", ["Mouse2", "Mouse1"]),
        ("Mouse e teclado", "Soltar o cursor", "", ["F1"]),
    ];

    /// <summary>
    /// ReVIctory com o "Mouse e teclado" ligado (VICTORY_KBM_GTA=1): o jeito do GTA V de PC no controle virtual dele
    /// (crates\victory-hle\src\modules\gameinput.rs, GTA_BUTTONS). Sem ele, o teclado não mexe no jogo: só o controle.
    /// </summary>
    public static readonly (string Group, string Label, string Hint, string[] Keys)[] ReVictory =
    [
        ("A pé", "Andar", "", ["W", "A", "S", "D"]),
        ("A pé", "Olhar em volta", "F2 ou ' liga e desliga a câmera no mouse; Esc solta o mouse", ["Mouse", "F2", "'"]),
        ("A pé", "Atirar", "", ["Mouse1"]),
        ("A pé", "Mirar", "", ["Mouse2"]),
        ("A pé", "Pular / escalar", "", ["Espaço"]),
        ("A pé", "Correr", "", ["Shift"]),
        ("A pé", "Agachar", "", ["Ctrl"]),
        ("A pé", "Entrar no veículo", "", ["F"]),
        ("A pé", "Interagir", "", ["E"]),
        ("A pé", "Cobertura", "", ["Q"]),
        ("A pé", "Recarregar / corpo a corpo", "", ["R"]),
        ("A pé", "Roda de armas (segure)", "", ["Tab"]),
        ("A pé", "Olhar para trás", "", ["C"]),
        ("A pé", "Pausa", "", ["Esc", "P"]),
        ("A pé", "Celular e menus", "Para cima o celular; os outros lados o HUD, o rádio e o menu do parceiro", ["↑", "↓", "←", "→"]),
        ("A pé", "Aceitar / voltar (celular e menus)", "", ["Enter", "Backspace"]),
        ("A pé", "HUD e objetivo", "", ["Z"]),
        ("No veículo", "Freio de mão", "", ["Q"]),
        ("No veículo", "Sair", "", ["F"]),
        ("Outros", "Opções / painel", "", ["F1", "F3"]),
    ];

    private static readonly (string Name, string Label)[] FoxhoundFunctions =
    [
        ("menu", "Menu (Start)"), ("view", "View (Back)"), ("a", "A"), ("b", "B"), ("x", "X"), ("y", "Y"),
        ("up", "Direcional para cima"), ("down", "Direcional para baixo"), ("left", "Direcional para a esquerda"), ("right", "Direcional para a direita"),
        ("lb", "Ombro esquerdo (LB)"), ("rb", "Ombro direito (RB)"), ("ls", "Clique do analógico esquerdo (LS)"), ("rs", "Clique do analógico direito (RS)"),
        ("lt", "Gatilho esquerdo (LT)"), ("rt", "Gatilho direito (RT)"), ("move_up", "Andar para a frente"), ("move_down", "Andar para trás"),
        ("move_left", "Andar para a esquerda"), ("move_right", "Andar para a direita"), ("look_up", "Olhar para cima"), ("look_down", "Olhar para baixo"),
        ("look_left", "Olhar para a esquerda"), ("look_right", "Olhar para a direita"),
    ];

    // os padrões do foxhound (launcher\Launcher.cs, ControlSet.Defaults): duas teclas por função, 0 = nenhuma
    private static readonly int[] FoxhoundDefaults =
    [
        0x1B, 0, 0x09, 0, 0x0D, 0x20, 0x08, 0, 0x58, 0, 0x59, 0, 0x26, 0, 0x28, 0, 0x25, 0, 0x27, 0,
        0x51, 0, 0x45, 0, 0x46, 0x10, 0x48, 0x04, 0x5A, 0x02, 0x43, 0x01,
        0x57, 0, 0x53, 0, 0x41, 0, 0x44, 0, 0x49, 0, 0x4B, 0, 0x4A, 0, 0x4C, 0,
    ];

    private static string KeyName(int vk) => vk switch
    {
        0x01 => "Mouse1", 0x02 => "Mouse2", 0x04 => "Mouse3", 0x05 => "Mouse4", 0x06 => "Mouse5",
        0x08 => "Backspace", 0x09 => "Tab", 0x0D => "Enter", 0x10 => "Shift", 0x11 => "Ctrl", 0x12 => "Alt", 0x14 => "Caps Lock",
        0x1B => "Esc", 0x20 => "Espaço", 0x25 => "←", 0x26 => "↑", 0x27 => "→", 0x28 => "↓",
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => "Num " + (vk - 0x60),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
        0xA0 => "Shift esq.", 0xA1 => "Shift dir.", 0xA2 => "Ctrl esq.", 0xA3 => "Ctrl dir.",
        _ => "0x" + vk.ToString("X2"),
    };

    /// <summary>As teclas do foxhound agora (o controls.txt dele, ou os padrões).</summary>
    public static (string Group, string Label, string Hint, string[] Keys)[] Foxhound()
    {
        var keys = (int[])FoxhoundDefaults.Clone();
        try
        {
            var file = Path.Combine(LauncherDoRafa.Foxhound.Home, "controls.txt");
            if (File.Exists(file))
                foreach (var line in File.ReadAllLines(file))
                {
                    var w = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                    var i = Array.FindIndex(FoxhoundFunctions, f => w.Length >= 2 && f.Name == w[0]);
                    if (i < 0) continue;
                    for (var k = 0; k < 2; k++)
                        keys[i * 2 + k] = w.Length > k + 1 && int.TryParse(w[k + 1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v : 0;
                }
        }
        catch { /* fica o padrão */ }
        return FoxhoundFunctions.Select((f, i) =>
        {
            var group = i < 6 ? "Botões" : i < 10 ? "Direcional" : i < 16 ? "Ombros, gatilhos e cliques" : i < 20 ? "Andar (analógico esquerdo)" : "Câmera (analógico direito)";
            var names = new[] { keys[i * 2], keys[i * 2 + 1] }.Where(v => v != 0).Select(KeyName).ToArray();
            return (group, f.Label, "", names.Length > 0 ? names : ["—"]);
        }).ToArray();
    }
}
