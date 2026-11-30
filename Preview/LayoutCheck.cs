using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

/// <summary>
/// Verificador de layout: em cada tela de demonstração, acha os textos que não cabem no espaço deles (vazam para fora
/// do cartão ou da janela, ou ficam cortados sem reticências) e os que ficam por cima de um botão que não é deles.
/// Roda em cada idioma (os textos em inglês, espanhol e russo são mais compridos). Uso: Preview --check [idioma].
/// </summary>
public static class LayoutCheck
{
    public sealed record Problem(string State, string Kind, string Text, string Where);

    public static List<Problem> Run(Window window, string state)
    {
        // as medidas dentro da área de conteúdo (DesignRoot), antes do aumento do Viewbox: tamanho e posição na mesma escala
        Control w = window.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "DesignRoot") ?? window;
        var problems = new List<Problem>();
        var all = w.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0).ToList();
        var layerOf = all.ToDictionary(c => c, Layer);

        foreach (var tb in all.OfType<TextBlock>())
        {
            var text = tb.Text ?? string.Concat(tb.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text) ?? []);
            if (string.IsNullOrWhiteSpace(text) || tb.Bounds.Height <= 0) continue;
            if (tb.FindAncestorOfType<Popup>() is not null) continue;      // menus abertos (só na prévia)
            if (tb.GetVisualAncestors().OfType<Control>().Any(a => a.Name is "IntroOverlay" or "EasterEggBox")) continue;
            var rect = Visible(tb, w);
            if (rect is null) continue; // fora da área visível (rolagem): não aparece
            var r = rect.Value;
            var natural = Natural(tb);

            // 1) não cabe na própria caixa: sem quebra e sem "…" → o texto passa da caixa (fica cortado ou invade)
            if (tb.TextWrapping == TextWrapping.NoWrap && tb.TextTrimming == TextTrimming.None && natural > tb.Bounds.Width + 1.5)
                problems.Add(new(state, "não cabe na caixa", text, Where(tb)));

            // 2) a caixa passa do espaço que o pai dá (sai do cartão / da janela)
            var limit = Container(tb, w);
            var full = Rect(tb, w)!.Value; // a caixa inteira: um cartão que corta o texto esconderia o problema
            if (limit is { } box && (full.Right > box.Right + 1.5 || full.X < box.X - 1.5 || full.Bottom > box.Bottom + 1.5))
                problems.Add(new(state, "sai do espaço", text, Where(tb)));

            // 3) por cima de um botão que não é dele (na mesma camada: tela principal ou a mesma janela de cima)
            foreach (var b in all.OfType<Button>())
            {
                if (layerOf[b] != layerOf[tb] || tb.GetVisualAncestors().Contains(b) || b.GetVisualAncestors().Contains(tb)) continue;
                if (b.FindAncestorOfType<ScrollBar>() is not null) continue; // a barra de rolagem fica por cima de propósito
                if (Visible(b, w) is not { } br) continue;
                var cut = r.Intersect(br);
                // a caixa de um texto grande tem folga em cima e embaixo das letras: encostar até 22% da altura não é sobrepor
                if (cut.Width > 2 && cut.Height > Math.Max(2, r.Height * 0.22)) problems.Add(new(state, "por cima de botão", text, Where(tb) + " ⟂ " + Where(b)));
            }
        }
        return problems.DistinctBy(p => (p.Kind, p.Text, p.Where)).ToList();
    }

    /// <summary>A largura que o texto precisa numa linha só.</summary>
    private static double Natural(TextBlock tb)
    {
        var copy = new TextBlock
        {
            Text = tb.Text, FontSize = tb.FontSize, FontWeight = tb.FontWeight, FontFamily = tb.FontFamily,
            LetterSpacing = tb.LetterSpacing, FontStyle = tb.FontStyle, TextWrapping = TextWrapping.NoWrap,
        };
        if (tb.Text is null && tb.Inlines is { Count: > 0 })
            copy.Text = string.Concat(tb.Inlines.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text));
        copy.Measure(Size.Infinity);
        return copy.DesiredSize.Width - tb.Padding.Left - tb.Padding.Right;
    }

    /// <summary>A parte que aparece: a caixa cortada pelas áreas de rolagem e pelos cartões que cortam o conteúdo.</summary>
    private static Rect? Visible(Visual v, Visual root)
    {
        if (Rect(v, root) is not { } r) return null;
        foreach (var a in v.GetVisualAncestors().OfType<Visual>())
        {
            if (a is not (Avalonia.Controls.Presenters.ScrollContentPresenter or ScrollViewer) && !a.ClipToBounds) continue;
            if (Rect(a, root) is not { } clip) continue;
            r = r.Intersect(clip);
            if (r.Width <= 1 || r.Height <= 1) return null;
        }
        return r;
    }

    private static Rect? Rect(Visual v, Visual root)
    {
        var p = v.TranslatePoint(new Point(0, 0), root);
        return p is { } pt ? new Rect(pt, v.Bounds.Size) : null;
    }

    /// <summary>O espaço que vale para o texto: o cartão (Border com fundo) ou a janela de cima mais perto; senão a janela.</summary>
    private static Rect? Container(Control tb, Control w)
    {
        foreach (var a in tb.GetVisualAncestors().OfType<Control>())
        {
            if (a is Avalonia.Controls.Presenters.ScrollContentPresenter or ScrollViewer) return null; // dentro de rolagem: pode passar (rola)
            if (a is Border { Background: not null } or Button && Rect(a, w) is { } r) return r;
        }
        return new Rect(w.Bounds.Size);
    }

    /// <summary>A camada: a janela de cima (Border "...Overlay") em que está, ou a tela principal.</summary>
    private static string Layer(Control c) =>
        c.GetVisualAncestors().OfType<Control>().FirstOrDefault(a => a.Name?.EndsWith("Overlay") == true || a.Name is "UpdateBanner")?.Name ?? "main";

    private static string Where(Control c)
    {
        var names = c.GetVisualAncestors().OfType<Control>().Prepend(c).Select(a => a.Name).Where(n => !string.IsNullOrEmpty(n)).Take(2);
        return $"{c.GetType().Name}({string.Join("<", names)})";
    }
}
