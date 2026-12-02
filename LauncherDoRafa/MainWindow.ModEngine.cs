using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// A escolha do mod menu, no botão MOD MENU ao lado do JOGAR: o LRafa Menu (o nosso, no SDK do Z-ROX), o Menu do Rafa
/// (ScriptHook VI) ou o Z-ROX (mods/zrox), os dois do Z-ROX ligados de dentro do port pelo Carregador do Rafa. Os três
/// vêm no mesmo pacote; a escolha fica nas preferências e cada partida vai para o painel com o mod menu usado
/// ("engine"), para comparar os três com o tempo.
/// </summary>
public partial class MainWindow
{
    private void InitModEngine()
    {
        ModEngineBtn.Click += (_, _) => ShowModEngineMenu();
        RefreshModEngine();
    }

    private void RefreshModEngine()
    {
        var engine = ModMenuEngine;
        ModEngineText.Text = engine switch
        {
            ModMenu.EngineLrafa => "LRAFA MENU",
            ModMenu.EngineZrox => "Z-ROX",
            _ => T("MENU DO RAFA"),
        };
        ToolTip.SetTip(ModPlayBtn, engine switch
        {
            ModMenu.EngineLrafa => T("Ligado, o JOGAR abre com o LRafa Menu (NOVO, modo história), no idioma do launcher: no jogo, F4 ou RB + seta esquerda no controle abre o menu. Atalhos: F5 veículo, F6 armas, F7 tira o procurado, F8 nunca procurado, F9 invencível."),
            ModMenu.EngineZrox => T("Ligado, o JOGAR abre com o Z-ROX (EM TESTE, modo história): no jogo, F4 ou RB + seta esquerda no controle abre o menu. Atalhos: F5 veículo, F6 armas, F7 tira o procurado, F8 nunca procurado, F9 invencível, F10 companheiro, F11 objeto."),
            _ => T("Ligado, o JOGAR abre com o Menu do Rafa (EM TESTE, modo história): no jogo, F4 ou RB + seta esquerda no controle abre o menu. Pode travar o jogo: se acontecer, conte no Discord."),
        });
    }

    private void ShowModEngineMenu()
    {
        // Cartões grandes, um por mod menu, com o escolhido em destaque (antes eram linhas de menu miúdas).
        var flyout = new Flyout { Placement = PlacementMode.TopEdgeAlignedLeft, ShowMode = FlyoutShowMode.Standard };
        flyout.Content = ModEngineCards(() => flyout.Hide());
        flyout.ShowAt(ModEngineBtn);
    }

    /// <summary>Os cartões do seletor de mod menu (público para a prévia desenhar sem abrir o flyout).</summary>
    public Control ModEngineCards(Action close)
    {
        var list = new StackPanel { Spacing = 8, Width = 360, Margin = new Avalonia.Thickness(4) };
        list.Children.Add(new TextBlock { Text = T("ESCOLHA O MOD MENU"), FontSize = 11, FontWeight = FontWeight.Black, LetterSpacing = 1.5,
                                          Foreground = new SolidColorBrush(Color.Parse("#FF7AA2")), Margin = new Avalonia.Thickness(2, 0, 0, 2) });
        foreach (var (engine, title, badge, badgeColor, about) in new[]
        {
            (ModMenu.EngineLrafa, "LRAFA MENU", T("RECOMENDADO"), "#3DDC97", T("O nosso mod menu completo, no idioma do launcher: Modo Deus, teleporte com lugares salvos, veículos, armas, procurado, personagens, roupas, clima, noclip.")),
            (ModMenu.EngineShvi, T("MENU DO RAFA"), "SCRIPTHOOK VI", "#9AA0FF", T("Pelo ScriptHook VI: em português, com controle e atalhos F5 a F9.")),
            (ModMenu.EngineZrox, "Z-ROX", T("EM TESTE"), "#FFD166", T("Trocar de personagem, roupas, companheiro, objetos, sem NPCs, noclip, pular missão. O menu é desenhado pelo próprio jogo.")),
        })
        {
            var on = ModMenuEngine == engine;
            var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            // a bolinha de escolha
            head.Children.Add(new Border
            {
                Width = 16, Height = 16, CornerRadius = new Avalonia.CornerRadius(8), VerticalAlignment = VerticalAlignment.Center,
                BorderThickness = new Avalonia.Thickness(2), BorderBrush = new SolidColorBrush(Color.Parse(on ? "#FF7AA2" : "#66FFFFFF")),
                Child = on ? new Border { Width = 8, Height = 8, CornerRadius = new Avalonia.CornerRadius(4), Background = new SolidColorBrush(Color.Parse("#FF7AA2")),
                                          HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null,
            });
            head.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Black, FontSize = 14, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(new Border
            {
                CornerRadius = new Avalonia.CornerRadius(5), Padding = new Avalonia.Thickness(6, 1), VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.Parse(badgeColor)) { Opacity = 0.2 },
                Child = new TextBlock { Text = badge, FontSize = 9, FontWeight = FontWeight.Black, LetterSpacing = 0.5, Foreground = new SolidColorBrush(Color.Parse(badgeColor)) },
            });
            var card = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Cursor = new Cursor(StandardCursorType.Hand),
                Padding = new Avalonia.Thickness(12, 10), CornerRadius = new Avalonia.CornerRadius(10), BorderThickness = new Avalonia.Thickness(on ? 2 : 1),
                Background = new SolidColorBrush(Color.Parse(on ? "#2EFF2A6D" : "#14FFFFFF")),
                BorderBrush = new SolidColorBrush(Color.Parse(on ? "#FF7AA2" : "#26FFFFFF")),
                Content = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        head,
                        new TextBlock { Text = about, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Avalonia.Thickness(24, 0, 0, 0),
                                        Foreground = new SolidColorBrush(Color.Parse("#C8FFFFFF")) },
                    },
                },
            };
            ToolTip.SetTip(card, on ? T("Este é o mod menu escolhido.") : T("Clique para usar este mod menu."));
            card.Click += (_, _) => { close(); SetModEngine(engine); };
            list.Children.Add(card);
        }
        return list;
    }

    private void SetModEngine(string engine)
    {
        if (ModMenuEngine == engine && _settings.ModMenuEngineChosen) return;
        _settings.ModMenuEngine = engine;
        _settings.ModMenuEngineChosen = true;
        _settings.Save();
        RefreshModEngine();
        SetStatus(engine switch
        {
            ModMenu.EngineLrafa => T("Mod menu: LRafa Menu. Ligue a chavinha e clique em JOGAR; no jogo, F4 abre o menu."),
            ModMenu.EngineZrox => T("Mod menu: Z-ROX (em teste). Ligue a chavinha e clique em JOGAR; no jogo, F4 abre o menu."),
            _ => T("Mod menu: Menu do Rafa. Ligue a chavinha e clique em JOGAR; no jogo, F4 abre o menu."),
        }, Green);
    }
}
