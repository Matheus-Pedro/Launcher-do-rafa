using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace LauncherDoRafa;

/// <summary>
/// O launcher inteiro no controle (como a tela de um console):
///   direcional / analógico esquerdo  anda entre os botões e opções (a seleção fica em destaque)
///   A  escolhe · B  volta (fecha a janela de cima) · analógico direito  rola
///   na tela principal: ☰ Start  JOGAR · Y  CONFIGURAR · X  VERSÕES · ⧉ View  PASTAS · LB/RB  troca o port
///   numa lista (ComboBox): A abre, direcional escolhe, A confirma, B fecha
/// A legenda dos botões aparece embaixo quando o controle é usado e some quando o mouse mexe.
/// Só lê o controle com a janela do launcher na frente (com o jogo aberto, o controle é só do jogo).
/// </summary>
public partial class MainWindow
{
    private readonly Gamepad _pad = new();
    private DispatcherTimer? _padNavTimer;
    private DateTime _padUsedAt;
    private ComboBox? _padCombo;
    /// <summary>Onde estava a seleção na tela principal antes de abrir uma janela de cima (o B volta para lá).</summary>
    private Control? _padMainFocus;

    /// <summary>Botões que o controle não alcança (minimizar, maximizar, fechar: um A sem querer fecharia o launcher).</summary>
    private static readonly HashSet<string> PadSkip = ["MinBtn", "MaxBtn", "CloseBtn"];

    private void SetupGamepad()
    {
        _padNavTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Input, (_, _) => PollPad());
        _padNavTimer.Start();
        PointerMoved += (_, _) =>
        {
            if (PadHints.IsVisible && DateTime.UtcNow - _padUsedAt > TimeSpan.FromSeconds(1)) PadHints.IsVisible = false;
        };
        Activated += (_, _) => _pad.Reset(); // voltou do jogo: o botão que estava apertado lá não vale aqui
    }

    private void PollPad()
    {
        if (!IsVisible || _inBackground || QuietMode.Active || !IsActive) return;
        var (pressed, scroll) = _pad.Poll();
        if (scroll != 0) PadScroll(scroll);
        foreach (var b in pressed) OnPad(b);
    }

    private void OnPad(PadButton b)
    {
        _padUsedAt = DateTime.UtcNow;
        if (IntroOverlay.IsVisible) { EndIntro(); return; }

        // uma lista aberta pelo controle: o direcional escolhe, A confirma, B fecha
        if (_padCombo is { IsDropDownOpen: true } combo)
        {
            if (b is PadButton.Up or PadButton.Down)
                combo.SelectedIndex = Math.Clamp(combo.SelectedIndex + (b == PadButton.Down ? 1 : -1), 0, Math.Max(0, combo.ItemCount - 1));
            else if (b is PadButton.A or PadButton.B)
            {
                combo.IsDropDownOpen = false;
                combo.Focus(NavigationMethod.Directional);
                _padCombo = null;
            }
            ShowPadHints();
            return;
        }
        _padCombo = null;

        var layer = PadLayer();
        var main = layer == DesignRoot;
        if (main) _padMainFocus = PadFocused(layer) ?? _padMainFocus;
        switch (b)
        {
            case PadButton.Up or PadButton.Down or PadButton.Left or PadButton.Right:
                PadMove(layer, b);
                break;
            case PadButton.A:
                if (PadFocused(layer) is { } focused) PadActivate(focused);
                else PadMove(layer, PadButton.Down); // nada escolhido ainda: escolhe o principal
                break;
            case PadButton.B:
                PadBack();
                break;
            case PadButton.Start when main:
                PadActivate(LibraryShown ? ContinuePlayBtn : PrimaryBtn);
                break;
            case PadButton.Y when main:
                if (LibraryShown) ShowPortView(); // o CONFIGURAR é do port (a engrenagem lá em cima saiu: repetia)
                OpenSettings();
                break;
            case PadButton.X when main && VersionsBtn.IsEffectivelyVisible:
                PadActivate(VersionsBtn);
                break;
            case PadButton.View when main:
                PadActivate(NavFoldersBtn);
                break;
            case PadButton.LB or PadButton.RB when main:
                PadSwitchPort(b == PadButton.RB ? 1 : -1);
                break;
            case PadButton.LB or PadButton.RB:
                PadScroll(b == PadButton.LB ? 8 : -8); // numa janela de cima: rola uma página
                break;
        }
        // abriu uma janela de cima (ou um menu): já escolhe a primeira opção dela
        var after = PadLayer();
        if (after != layer && after != DesignRoot)
            Dispatcher.UIThread.Post(() => { var l = PadLayer(); if (PadFocused(l) is null) PadMove(l, PadButton.Down); }, DispatcherPriority.Background);
        ShowPadHints();
    }

    /// <summary>A camada em que o controle mexe: a janela de cima aberta (a mais da frente), o menu de idioma, ou a tela principal.</summary>
    private Control PadLayer()
    {
        if (LanguageBtn.Flyout is Flyout { IsOpen: true, Content: Control menu }) return menu;
        return DesignRoot.Children.OfType<Control>()
                   .LastOrDefault(c => c.IsVisible && c.Name is { } n && n.EndsWith("Overlay", StringComparison.Ordinal) && n != "IntroOverlay")
               ?? DesignRoot;
    }

    /// <summary>O que dá para escolher na camada: botões, listas e caixas de marcar, visíveis e ligados.</summary>
    private static List<Control> PadTargets(Control layer) =>
        layer.GetVisualDescendants().OfType<Control>()
            .Where(c => c is Button or ComboBox or ToggleSwitch or Slider
                        && c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.Focusable
                        && !(c.Name is { } n && PadSkip.Contains(n))
                        && c.FindAncestorOfType<ScrollBar>() is null
                        && c.Bounds.Width > 0 && c.Bounds.Height > 0)
            .ToList();

    private Control? PadFocused(Control layer)
    {
        var f = FocusManager?.GetFocusedElement() as Control;
        while (f is not null && f is not (Button or ComboBox or ToggleSwitch or Slider)) f = f.GetVisualParent() as Control;
        return f is not null && f.GetVisualAncestors().Contains(layer) && f.IsEffectivelyVisible ? f : null;
    }

    private static Point? Center(Control c, Visual root) =>
        c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), root);

    /// <summary>
    /// Anda para o mais perto na direção apertada (o que está mais à frente nela e mais alinhado). Sem nada escolhido:
    /// escolhe o principal da camada (JOGAR na tela principal; numa janela de cima, o primeiro que não é o ✕).
    /// </summary>
    private void PadMove(Control layer, PadButton dir)
    {
        var targets = PadTargets(layer);
        if (targets.Count == 0) return;
        var current = PadFocused(layer);
        if (current is null)
        {
            PadFocus(layer == DesignRoot && LibraryShown && ContinuePlayBtn.IsEffectivelyEnabled ? ContinuePlayBtn
                : layer == DesignRoot && PrimaryBtn.IsEffectivelyVisible && PrimaryBtn.IsEffectivelyEnabled ? PrimaryBtn : PadDefault(targets, layer));
            return;
        }
        if (Center(current, layer) is not { } from) return;
        // tela principal: a barra lateral (os ports) é uma coluna à parte. Para cima e para baixo fica na mesma coluna;
        // para a esquerda, do lado do jogo, entra no port escolhido; para a direita, da barra lateral, volta ao JOGAR.
        if (layer == DesignRoot)
        {
            var inSide = InSidebar(current);
            // do banner para baixo: entra nos cartões pelo de cima (a pasta do jogo)
            if (dir == PadButton.Down && !inSide && current.GetVisualAncestors().Contains(HeroContent) && ChangeFolderBtn.IsEffectivelyVisible
                && ChangeFolderBtn.IsEffectivelyEnabled && targets.Contains(ChangeFolderBtn))
            {
                PadFocus(ChangeFolderBtn);
                return;
            }
            if (dir is PadButton.Up or PadButton.Down)
            {
                var same = targets.Where(t => t == current || InSidebar(t) == inSide).ToList();
                if (same.Count > 1) targets = same;
            }
            else if (dir == PadButton.Right && inSide)
            {
                var main = LibraryShown ? (Control)ContinuePlayBtn : PrimaryBtn;
                if (main.IsEffectivelyVisible && main.IsEffectivelyEnabled && targets.Contains(main))
                {
                    PadFocus(main);
                    return;
                }
            }
        }
        // dentro de uma lista com rolagem: fica nela enquanto houver o que escolher naquela direção (só sai no fim)
        var list = current.FindAncestorOfType<ScrollViewer>();
        var best = (list is null ? null : Nearest(list)) ?? Nearest(null);
        if (best is null && layer == DesignRoot && dir == PadButton.Left && !InSidebar(current))
            best = SelectedPortButton(); // não tem mais nada à esquerda: entra na lista dos ports, no escolhido
        else if (best is not null && layer == DesignRoot && dir == PadButton.Left && !InSidebar(current) && InSidebar(best))
            best = SelectedPortButton() ?? best; // entra sempre pelo port escolhido
        if (best is not null) PadFocus(best);

        Control? Nearest(ScrollViewer? only)
        {
            Control? found = null;
            var bestScore = double.MaxValue;
            foreach (var t in targets)
            {
                if (t == current || (only is not null && t.FindAncestorOfType<ScrollViewer>() != only) || Center(t, layer) is not { } to) continue;
                double dx = to.X - from.X, dy = to.Y - from.Y;
                var ahead = dir switch { PadButton.Down => dy, PadButton.Up => -dy, PadButton.Right => dx, _ => -dx };
                var side = dir is PadButton.Up or PadButton.Down ? Math.Abs(dx) : Math.Abs(dy);
                if (ahead <= 4 || side > ahead * 3 + 60) continue; // só o que está mesmo naquela direção
                var score = ahead + side * 2.2;
                if (score < bestScore) { bestScore = score; found = t; }
            }
            return found;
        }
    }

    private bool InSidebar(Control c) => c.GetVisualAncestors().Contains(Sidebar);

    private Button? SelectedPortButton() =>
        new[] { VendorNvidiaBtn, VendorSixmoonBtn, VendorDonnieBtn, VendorDarnerBtn, VendorFoxhoundBtn, VendorAmdBtn, VendorVamdBtn, VendorCoolFoxBtn, VendorMandyBtn, VendorJaxeNvBtn, VendorScarlettBtn, VendorReVictoryBtn, VendorOldWolfBtn, VendorBelobugBtn, VendorLarpBtn, VendorLarpAmdBtn, VendorSandBarBtn, VendorMiniViBtn, VendorTuringBtn, VendorLeilaBtn, VendorWhipAmdBtn, VendorWhipNvBtn, VendorXmemBtn }
            .FirstOrDefault(b => b.Classes.Contains("selected") && b.IsEffectivelyVisible);

    private static Control PadDefault(List<Control> targets, Visual layer) =>
        targets.Where(t => t.Name?.EndsWith("CloseBtn", StringComparison.Ordinal) != true)
               .OrderBy(t => Center(t, layer)?.Y ?? 0).ThenBy(t => Center(t, layer)?.X ?? 0)
               .FirstOrDefault() ?? targets[0];

    private static void PadFocus(Control c)
    {
        c.Focus(NavigationMethod.Directional); // com destaque (o :focus-visible dos estilos)
        c.BringIntoView();                     // dentro de uma lista comprida, rola até ele
    }

    /// <summary>A: o mesmo que clicar (botão), abrir (lista) ou marcar (caixa de marcar).</summary>
    private void PadActivate(Control c)
    {
        if (!c.IsEffectivelyEnabled || !c.IsEffectivelyVisible) return;
        switch (c)
        {
            case ComboBox cb:
                _padCombo = cb;
                cb.IsDropDownOpen = true;
                break;
            case ToggleSwitch ts:
                ts.IsChecked = !(ts.IsChecked ?? false);
                break;
            case ToggleButton tb: // CheckBox e companhia
                tb.IsChecked = !(tb.IsChecked ?? false);
                tb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
            case Button btn:
                if (btn.Flyout is { } fly)
                {
                    fly.ShowAt(btn);
                    Dispatcher.UIThread.Post(() => PadMove(PadLayer(), PadButton.Down), DispatcherPriority.Background);
                }
                else if (btn.Command is { } cmd && cmd.CanExecute(btn.CommandParameter)) cmd.Execute(btn.CommandParameter);
                else btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
        }
    }

    /// <summary>B: fecha o menu de idioma ou a janela de cima (o mesmo que o Esc do teclado).</summary>
    private void PadBack()
    {
        if (LanguageBtn.Flyout is { IsOpen: true } fly) { fly.Hide(); LanguageBtn.Focus(NavigationMethod.Directional); return; }
        if (PadLayer() == DesignRoot)
        {
            if (!LibraryShown) { ShowLibrary(); Dispatcher.UIThread.Post(() => PadFocus(ContinuePlayBtn), DispatcherPriority.Background); } // B na tela do port: volta à biblioteca
            return;
        }
        RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Escape, Source = this });
        Dispatcher.UIThread.Post(() =>
        {
            // voltou para a tela principal: a seleção volta para onde estava antes de abrir a janela
            var layer = PadLayer();
            if (layer == DesignRoot && _padMainFocus is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } back) PadFocus(back);
            else if (PadFocused(layer) is null) PadMove(layer, PadButton.Down);
        }, DispatcherPriority.Background);
    }

    /// <summary>Analógico direito (ou LB/RB numa janela de cima): rola a lista em que está a seleção, ou a primeira da camada.</summary>
    private void PadScroll(double amount)
    {
        var layer = PadLayer();
        var sv = PadFocused(layer)?.FindAncestorOfType<ScrollViewer>()
                 ?? layer.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault(s => s.IsEffectivelyVisible && s.Extent.Height > s.Viewport.Height);
        if (sv is null) return;
        var y = Math.Clamp(sv.Offset.Y - amount * 22, 0, Math.Max(0, sv.Extent.Height - sv.Viewport.Height));
        sv.Offset = new Vector(sv.Offset.X, y);
        _padUsedAt = DateTime.UtcNow;
    }

    /// <summary>LB/RB na tela principal: o port anterior ou o próximo (NVIDIA, AMD, SIXMOON, COOL FOX).</summary>
    private void PadSwitchPort(int step)
    {
        // na ordem em que aparecem na barra lateral (do mais estável para o menos)
        var ports = RankedPorts().Where(_cards.ContainsKey).Select(p => _cards[p].Button).ToArray();
        if (ports.Length == 0) return;
        var now = Array.FindIndex(ports, p => p.Classes.Contains("selected"));
        var next = ports[((now < 0 ? 0 : now) + step + ports.Length) % ports.Length];
        PadActivate(next);
        PadFocus(next);
    }

    /// <summary>Para a prévia e os testes: aperta botões como se viessem do controle. Devolve o nome do que ficou escolhido.</summary>
    public string DemoPad(params PadButton[] presses)
    {
        foreach (var p in presses)
        {
            OnPad(p);
            Dispatcher.UIThread.RunJobs();
        }
        var f = PadFocused(PadLayer());
        return f is null ? "(nada)" : f.Name ?? (f as ContentControl)?.Content?.ToString() ?? f.GetType().Name;
    }

    // ------------------------------------------------------------------ legenda dos botões

    private string _padHintsFor = "";

    /// <summary>A legenda embaixo (o que cada botão faz agora). Muda conforme a tela: principal, janela de cima, lista aberta.</summary>
    private void ShowPadHints()
    {
        var layer = PadLayer();
        var kind = _padCombo is { IsDropDownOpen: true } ? "combo" : layer == DesignRoot ? "main" : "overlay";
        if (kind != _padHintsFor)
        {
            _padHintsFor = kind;
            PadHintsList.Children.Clear();
            var hints = kind switch
            {
                "combo" => new[] { ("✥", T("Escolher"), "#FFFFFF"), ("A", T("Confirmar"), "#5DC21E"), ("B", T("Fechar"), "#E63946") },
                "main" => new[] { ("A", T("Escolher"), "#5DC21E"), ("☰", T("Jogar"), "#FFFFFF"), ("Y", T("Configurar"), "#F5C400"),
                                  ("X", T("Versões"), "#2F8FFF"), ("⧉", T("Pastas"), "#FFFFFF"), ("LB RB", T("Port"), "#FFFFFF") },
                _ => new[] { ("A", T("Escolher"), "#5DC21E"), ("B", T("Voltar"), "#E63946"), ("RS", T("Rolar"), "#FFFFFF") },
            };
            foreach (var (key, label, color) in hints) PadHintsList.Children.Add(PadHint(key, label, color));
        }
        PadHints.IsVisible = true;
    }

    private static Control PadHint(string key, string label, string color)
    {
        var chip = new Border
        {
            MinWidth = 18, Height = 18, CornerRadius = new CornerRadius(9), Padding = new Thickness(key.Length > 1 ? 6 : 0, 0),
            Background = new SolidColorBrush(Color.Parse(color), 0.18), BorderBrush = new SolidColorBrush(Color.Parse(color)), BorderThickness = new Thickness(1.2),
            Child = new TextBlock
            {
                Text = key, FontSize = key.Length > 1 ? 8.5 : 10.5, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse(color)),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(chip);
        row.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#E6FFFFFF")), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }
}
