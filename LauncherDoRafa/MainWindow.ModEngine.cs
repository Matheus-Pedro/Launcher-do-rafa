using Avalonia.Controls;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// A escolha do mod menu, no botão MOD MENU ao lado do JOGAR: o Menu do Rafa (ScriptHook VI) ou o Z-ROX (mods/zrox,
/// ligado de dentro do port pelo Carregador do Rafa). Os dois vêm no mesmo pacote; a escolha fica nas preferências e
/// cada partida vai para o painel com o mod menu usado ("engine"), para comparar os dois com o tempo.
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
        var zrox = ModMenuEngine == ModMenu.EngineZrox;
        ModEngineText.Text = zrox ? T("Z-ROX · EM TESTE") : T("MENU DO RAFA");
        ToolTip.SetTip(ModPlayBtn, zrox
            ? T("Ligado, o JOGAR abre com o Z-ROX (EM TESTE, modo história): no jogo, F4 ou RB + seta esquerda no controle abre o menu. Atalhos: F5 veículo, F6 armas, F7 tira o procurado, F8 nunca procurado, F9 invencível, F10 companheiro, F11 objeto.")
            : T("Ligado, o JOGAR abre com o Menu do Rafa (EM TESTE, modo história): no jogo, F4 ou RB + seta esquerda no controle abre o menu. Pode travar o jogo: se acontecer, conte no Discord."));
    }

    private void ShowModEngineMenu()
    {
        var flyout = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedLeft };
        foreach (var (engine, title, about) in new[]
        {
            (ModMenu.EngineShvi, T("MENU DO RAFA"), T("O nosso, pelo ScriptHook VI: em português, com controle e atalhos F5 a F9.")),
            (ModMenu.EngineZrox, T("Z-ROX (EM TESTE)"), T("Trocar de personagem, roupas, companheiro, objetos, sem NPCs, noclip, pular missão. O menu é desenhado pelo próprio jogo.")),
        })
        {
            var on = ModMenuEngine == engine;
            var item = new MenuItem
            {
                Header = new StackPanel
                {
                    Spacing = 2, MaxWidth = 300,
                    Children =
                    {
                        new TextBlock { Text = (on ? "✓  " : "     ") + title, FontWeight = FontWeight.Black, FontSize = 12,
                                        Foreground = new SolidColorBrush(Color.Parse(on ? "#FF7AA2" : "#FFFFFF")) },
                        new TextBlock { Text = about, FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Avalonia.Thickness(18, 0, 0, 0),
                                        Foreground = new SolidColorBrush(Color.Parse("#B3FFFFFF")) },
                    },
                },
            };
            item.Click += (_, _) => SetModEngine(engine);
            flyout.Items.Add(item);
        }
        flyout.ShowAt(ModEngineBtn);
    }

    private void SetModEngine(string engine)
    {
        if (ModMenuEngine == engine) return;
        _settings.ModMenuEngine = engine;
        _settings.Save();
        RefreshModEngine();
        SetStatus(engine == ModMenu.EngineZrox
            ? T("Mod menu: Z-ROX (em teste). Ligue a chavinha e clique em JOGAR; no jogo, F4 abre o menu.")
            : T("Mod menu: Menu do Rafa. Ligue a chavinha e clique em JOGAR; no jogo, F4 abre o menu."), Green);
    }
}
