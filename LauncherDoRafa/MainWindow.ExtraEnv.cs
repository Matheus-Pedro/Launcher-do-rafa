using System.Diagnostics;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// CONFIGURAR → AVANÇADO: variáveis extras do port (uma NOME=valor por linha), para quem sabe o que está fazendo (o
/// autor do port pediu para testar uma, o README dele fala de outra). Vão em todo JOGAR e PRÉ-COMPILAR desse port.
/// Só as do próprio port passam (VICTORY_ no Victory, SIXMOON_ no sixmoon, DONNIE_ no Donnie, DARNER_ no Darner, LEONIDA_ no mandy, SCARLETT_ no
/// ScarlettPort...): nada de mexer em variáveis do Windows. No foxhound é o mesmo campo "Further switches" da janela
/// dele (o launcher.ini); o VIctory AMD tira as variáveis que herda, então lá não tem.
/// </summary>
public partial class MainWindow
{
    private static readonly Regex EnvName = new(@"^[A-Za-z_][A-Za-z0-9_]*$");

    /// <summary>Os prefixos que cada port lê. null = o port não aceita variáveis de fora.</summary>
    private bool IsWhiplashV2For(string port) => Whiplash.IsWhiplash(port) && (port == PortKey ? IsWhiplashV2 : WhiplashV2.Installed(port, _settings));
    private string ExtraEnvKey(string port) => IsWhiplashV2For(port) ? port + "-v2" : port;

    private string[]? EnvPrefixes(string port) => IsWhiplashV2For(port) ? ["WHIPLASH_", "MIMALLOC_"] : port switch
    {
        "sixmoon" => ["SIXMOON_", "MIMALLOC_"],
        Donnie.Key => ["DONNIE_", "MIMALLOC_"],
        Darner.Key => ["DARNER_", "MIMALLOC_"],
        "mandy" => ["LEONIDA_", "MIMALLOC_"],
        JaxeNvidia.Key => ["JAXE_", "MIMALLOC_"], // as JAXE_* vão pelo -More do play-nvidia.ps1 (ele apaga as do ambiente)
        "scarlett" => ["SCARLETT_", "MIMALLOC_"],
        "vamd" or Donnie.AmdKey => null, // o script deles tira as variáveis que herda
        "xmem" => null, // o run.sh dele tira as VICTORY_* que herda: as opções vão pelo CONFIGURAR (VAR=valor)
        _ => ["VICTORY_", "MIMALLOC_"], // Victory NVIDIA, XEN, cool_fox, foxhound (no foxhound sem o prefixo também vale)
    };

    /// <summary>As linhas válidas do texto (NOME=valor de um prefixo do port) e as que ficaram de fora.</summary>
    private (Dictionary<string, string> Ok, List<string> Ignored) ParseExtraEnv(string port, string text)
    {
        var ok = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var ignored = new List<string>();
        var prefixes = EnvPrefixes(port) ?? [];
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var eq = line.IndexOf('=');
            var name = eq > 0 ? line[..eq].Trim() : "";
            if (port == "foxhound" && name.Length > 0 && !name.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("MIMALLOC_", StringComparison.OrdinalIgnoreCase)) name = "VICTORY_" + name; // como o Foxhound.exe faz
            if (eq <= 0 || !EnvName.IsMatch(name) || !prefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            {
                ignored.Add(line);
                continue;
            }
            ok[name.ToUpperInvariant()] = line[(eq + 1)..].Trim();
        }
        return (ok, ignored);
    }

    /// <summary>O texto guardado do port (no foxhound, o "extra" do launcher.ini dele, sem as pastas que o launcher põe).</summary>
    private string ExtraEnvText(string port)
    {
        if (port != "foxhound") return _settings.ExtraEnv.GetValueOrDefault(ExtraEnvKey(port), "");
        var extra = Foxhound.ReadIni().GetValueOrDefault("extra", "");
        return string.Join("\n", extra.Split('\n').Select(l => l.TrimEnd('\r'))
            .Where(l => !l.TrimStart().StartsWith("VICTORY_DATA_DIR=", StringComparison.OrdinalIgnoreCase)
                        && !l.TrimStart().StartsWith("VICTORY_CACHE_DIR=", StringComparison.OrdinalIgnoreCase)));
    }

    private void SaveExtraEnvText(string port, string text, string? storageKey = null)
    {
        text = text.Replace("\r", "").Trim();
        if (port == "foxhound")
        {
            // o mesmo campo da janela dele: as pastas separadas do launcher continuam no fim (EnsureSeparateFolders)
            Foxhound.SetValues(new Dictionary<string, string> { ["extra"] = text });
            Foxhound.EnsureSeparateFolders();
            return;
        }
        var key = storageKey ?? ExtraEnvKey(port);
        if (text.Length == 0) _settings.ExtraEnv.Remove(key); else _settings.ExtraEnv[key] = text;
        _settings.Save();
    }

    /// <summary>Põe as variáveis extras do port no programa que vai abrir (o foxhound lê do launcher.ini dele).</summary>
    private void ApplyExtraEnv(ProcessStartInfo psi, string port)
    {
        if (port is "foxhound" or "vamd" or Donnie.AmdKey || psi.UseShellExecute) return;
        // o "play" do Darner apaga as DARNER_* do ambiente (menos as de pasta, placa, log e mouse): nele elas vão pelo --set;
        // o do SandBar, o do MiniVI e o do Turing, as VICTORY_* (menos as de pasta e poucas outras)
        var setPrefix = psi.ArgumentList.FirstOrDefault() != "play" ? null : port == Darner.Key ? "DARNER_" : port is SandBar.Key or MiniVi.Key or Turing.Key ? "VICTORY_" : null;
        foreach (var (k, v) in ParseExtraEnv(port, ExtraEnvText(port)).Ok)
        {
            if (setPrefix is not null && k.StartsWith(setPrefix, StringComparison.OrdinalIgnoreCase)) { psi.ArgumentList.Add("--set"); psi.ArgumentList.Add($"{k}={v}"); }
            else psi.Environment[k] = v;
        }
    }

    private bool HasExtraEnv(string port) => port is not ("foxhound" or "vamd" or Donnie.AmdKey) && ParseExtraEnv(port, ExtraEnvText(port)).Ok.Count > 0;

    /// <summary>A seção AVANÇADO no fim do CONFIGURAR (fechada; abre num clique).</summary>
    private Control? BuildExtraEnvRow()
    {
        var port = PortKey;
        var storageKey = ExtraEnvKey(port); // a removed v1 text box may lose focus after installing v2
        if (EnvPrefixes(port) is not { } prefixes) return null;
        var help = new SolidColorBrush(Color.Parse("#8CFFFFFF"));
        var box = new TextBox
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, Height = 86, FontSize = 11.5,
            FontFamily = new FontFamily("Consolas, Cascadia Mono, monospace"),
            Text = ExtraEnvText(port), Watermark = prefixes[0] + "NOME=valor",
        };
        var note = new TextBlock { FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Foreground = help };
        void Check()
        {
            var (ok, ignored) = ParseExtraEnv(port, box.Text ?? "");
            note.Foreground = ignored.Count > 0 ? Yellow : help;
            note.Text = ignored.Count > 0
                ? F("Fora (o {0} só lê {1}): {2}", EngineName, string.Join(", ", prefixes.Select(p => p + "…")), string.Join(" · ", ignored.Take(3)))
                : ok.Count > 0 ? F("{0} variáveis valendo no JOGAR e no PRÉ-COMPILAR.", ok.Count)
                : T("Uma NOME=valor por linha. Só mude se souber o que faz (o README do port ou o autor dele diz quais existem).");
        }
        box.LostFocus += (_, _) => { SaveExtraEnvText(port, box.Text ?? "", storageKey); Check(); };
        box.TextChanged += (_, _) => Check();
        Check();
        var content = new StackPanel { Spacing = 6, Margin = new Thickness(0, 6, 0, 0) };
        content.Children.Add(new TextBlock
        {
            Text = port == "foxhound" ? T("O mesmo campo \"Further switches\" da janela do foxhound (sem o VICTORY_ também vale).")
                : F("Vão em todo JOGAR e PRÉ-COMPILAR do {0}. Só as que começam com {1}.", EngineName, string.Join(" ou ", prefixes)),
            FontSize = 10.5, Foreground = help, TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(box);
        content.Children.Add(note);
        var expander = new Expander
        {
            Header = new TextBlock { Text = T("AVANÇADO: VARIÁVEIS EXTRAS"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 2, Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")) },
            Content = content, IsExpanded = ExtraEnvText(port).Trim().Length > 0, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 12, 0, 0),
        };
        return expander;
    }
}
