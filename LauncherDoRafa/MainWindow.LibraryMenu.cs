using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// O "⋯" de cada card da biblioteca: parar ou voltar a atualizar sozinho (fixa a versão instalada, como na tela
/// VERSÕES), escolher a versão, abrir a pasta do port e desinstalar (com confirmação; saves e configurações ficam).
/// </summary>
public partial class MainWindow
{
    private Button BuildCardMenuButton(string port)
    {
        var dots = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M2,0 A2,2 0 1 0 2,4 A2,2 0 1 0 2,0 Z M9,0 A2,2 0 1 0 9,4 A2,2 0 1 0 9,0 Z M16,0 A2,2 0 1 0 16,4 A2,2 0 1 0 16,0 Z"),
            Width = 14, Height = 4, Stretch = Stretch.Uniform, Fill = new SolidColorBrush(Color.Parse("#B3FFFFFF")),
        };
        var b = new Button { Classes = { "win" }, Width = 26, Height = 20, Padding = new Thickness(0), Content = dots, VerticalAlignment = VerticalAlignment.Top };
        ToolTip.SetTip(b, T("Mais opções"));
        b.Click += (_, e) =>
        {
            e.Handled = true; // não deixa o clique chegar no card (que abriria o port)
            var fly = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };
            fly.Content = CardMenu(port, fly);
            fly.ShowAt(b);
        };
        return b;
    }

    private static Button MenuItem(string text, Action click, string? color = null)
    {
        var b = new Button
        {
            Classes = { "ghost" }, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 7), BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            Content = new TextBlock { Text = text, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse(color ?? "#E6FFFFFF")) },
        };
        b.Click += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    private Control CardMenu(string port, Flyout fly)
    {
        var info = InfoOf(port);
        var rec = HasFolder ? _settings.InstalledFor(_settings.GamePath, port) : null;
        var pinned = _settings.PinnedVersion.GetValueOrDefault(port) is { Length: > 0 } p ? p : null;
        var box = new StackPanel { Width = 250, Spacing = 2 };
        box.Children.Add(new TextBlock { Text = info.Name, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(10, 4, 10, 2) });
        box.Children.Add(new TextBlock
        {
            Text = rec?.Tag is { Length: > 0 } tag ? (pinned is null ? F("Instalado: {0} · atualiza sozinho", tag) : F("Fixo na {0} · não atualiza sozinho", pinned)) : T("Não instalado nesta pasta do jogo"),
            FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#99FFFFFF")), Margin = new Thickness(10, 0, 10, 6), TextWrapping = TextWrapping.Wrap,
        });
        AddSidebarPlaceItems(box, port, fly);
        if (rec is null)
        {
            box.Children.Add(MenuItem(T("Abrir o port para instalar"), async () => { fly.Hide(); ShowPortView(); await SwitchVendorAsync(port); }));
            return box;
        }
        if (port != "amd" && rec.Tag is { Length: > 0 } installed) // o XEN segue as waves pela tela VERSÕES
            box.Children.Add(pinned is null
                ? MenuItem(F("Parar de atualizar sozinho (ficar na {0})", installed), () => { fly.Hide(); SetPortPin(port, installed); })
                : MenuItem(T("Voltar a atualizar sozinho"), () => { fly.Hide(); SetPortPin(port, null); }));
        if (PreviousOf(port) is { Length: > 0 } prev)
            box.Children.Add(MenuItem(F("Voltar para a {0} (a de antes)", prev), async () => { fly.Hide(); await RollbackAsync(port); }));
        box.Children.Add(MenuItem(T("Escolher a versão…"), async () =>
        {
            fly.Hide(); ShowPortView(); await SwitchVendorAsync(port); await OpenVersionsAsync();
        }));
        if (PortProgramDir(port) is { } dir && Directory.Exists(dir))
            box.Children.Add(MenuItem(T("Abrir a pasta do port"), () => { fly.Hide(); OpenFolder(dir); }));
        box.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#1FFFFFFF")), Margin = new Thickness(6, 4) });
        box.Children.Add(MenuItem(T("Desinstalar…"), () => fly.Content = UninstallConfirm(port, fly), "#FF9AA5"));
        return box;
    }

    private Control UninstallConfirm(string port, Flyout fly)
    {
        var box = new StackPanel { Width = 250, Spacing = 8, Margin = new Thickness(6) };
        box.Children.Add(new TextBlock
        {
            Text = F("Desinstalar o {0}? Os saves, o cache e as configurações ficam: se instalar de novo, está tudo lá.", InfoOf(port).Name),
            FontSize = 11.5, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap,
        });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Classes = { "ghost" }, Content = T("CANCELAR"), Padding = new Thickness(12, 5) };
        cancel.Click += (_, _) => fly.Hide();
        var ok = new Button { Classes = { "ghost" }, Content = T("DESINSTALAR"), Padding = new Thickness(12, 5), Background = new SolidColorBrush(Color.Parse("#55FF2A6D")), BorderBrush = new SolidColorBrush(Color.Parse("#FF2A6D")) };
        ok.Click += async (_, _) => { fly.Hide(); await UninstallPortAsync(port); };
        row.Children.Add(cancel);
        row.Children.Add(ok);
        box.Children.Add(row);
        return box;
    }

    private void SetPortPin(string port, string? tag)
    {
        if (tag is null) _settings.PinnedVersion.Remove(port); else _settings.PinnedVersion[port] = tag;
        _settings.Save();
        SetStatus(tag is null ? F("O {0} volta a atualizar sozinho.", InfoOf(port).Name) : F("O {0} fica na {1} e não atualiza sozinho (dá para mudar no ⋯ ou em VERSÕES).", InfoOf(port).Name, tag), Green);
        if (port == PortKey) UpdateVersionRow();
        if (LibraryShown) BuildLibrary();
    }

    /// <summary>A pasta do programa do port dentro da pasta do jogo (null no Victory NVIDIA, que fica solto na pasta do jogo).</summary>
    private string? PortProgramDir(string port)
    {
        if (!HasFolder) return null;
        var game = _settings.GamePath;
        return port switch
        {
            "amd" => Xen.Dir(game),
            "sixmoon" => System.IO.Path.Combine(game, "sixmoon"),
            Donnie.Key => System.IO.Path.Combine(game, Donnie.Folder),
            Darner.Key => System.IO.Path.Combine(game, Darner.Folder),
            "coolfox" => System.IO.Path.Combine(game, CoolFox.Folder),
            "foxhound" => Foxhound.InstallDir(game),
            "vamd" => System.IO.Path.Combine(game, VictoryAmd.Folder),
            Donnie.AmdKey => System.IO.Path.Combine(game, Donnie.AmdFolder),
            "mandy" => System.IO.Path.Combine(game, Mandy.Folder),
            JaxeNvidia.Key => System.IO.Path.Combine(game, JaxeNvidia.Folder),
            "scarlett" => System.IO.Path.Combine(game, Scarlett.Folder),
            "revictory" => System.IO.Path.Combine(game, ReVictory.Folder),
            OldWolf.Key => System.IO.Path.Combine(game, OldWolf.Folder),
            Belobug.Key => System.IO.Path.Combine(game, Belobug.Folder),
            Larp.Key or Larp.AmdKey => System.IO.Path.Combine(game, Larp.Of(port).Folder),
            SandBar.Key => System.IO.Path.Combine(game, SandBar.Folder),
            MiniVi.Key => System.IO.Path.Combine(game, MiniVi.Folder),
            Turing.Key => System.IO.Path.Combine(game, Turing.Folder),
            Leila.Key => System.IO.Path.Combine(game, Leila.Folder),
            Whiplash.AmdKey or Whiplash.NvidiaKey => System.IO.Path.Combine(game, Whiplash.Folder(port)),
            _ => null,
        };
    }

    /// <summary>
    /// Tira o programa do port da pasta do jogo: a pasta dele (ou, no Victory NVIDIA, só o .exe instalado) e o
    /// carregador do mod menu. Saves, cache e configurações ficam (estão nas pastas de dados de cada port).
    /// </summary>
    private async Task UninstallPortAsync(string port)
    {
        if (!HasFolder) return;
        if (SaveBackups.GameRunning()) { SetStatus(T("Feche o jogo antes."), Yellow); return; }
        if (UpdateBusy) { WarnWhileBusy(T("Espere terminar o que está rodando.")); return; }
        var game = System.IO.Path.GetFullPath(_settings.GamePath).TrimEnd('\\', '/');
        var rec = _settings.InstalledFor(game, port);
        try
        {
            try { ModMenu.Uninstall(port, game); } catch { /* sem mod menu */ }
            await Task.Run(() =>
            {
                if (PortProgramDir(port) is { } dir)
                {
                    var full = System.IO.Path.GetFullPath(dir).TrimEnd('\\', '/');
                    // só uma pasta de dentro da pasta do jogo, nunca a própria
                    if (!full.StartsWith(game + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(T("A pasta do port não está dentro da pasta do jogo."));
                    if (!Directory.Exists(full)) { }
                    else if (port is "amd" or "vamd" or Donnie.AmdKey or JaxeNvidia.Key)
                    {
                        // o XEN e o VIctory AMD guardam saves, cache, logs e opções dentro da própria pasta: só o programa sai
                        // (o jaxe NVIDIA, os saves e o arquivo do F1)
                        Func<string, bool> keep = port == "amd" ? Xen.KeepOnUpdate : port == JaxeNvidia.Key ? JaxeNvidia.KeepOnUninstall : VictoryAmd.KeepOnUninstall;
                        foreach (var entry in Directory.EnumerateFileSystemEntries(full).ToList())
                        {
                            if (keep(System.IO.Path.GetFileName(entry))) continue;
                            if (Directory.Exists(entry)) Directory.Delete(entry, true); else File.Delete(entry);
                        }
                    }
                    else Directory.Delete(full, true);
                }
                else if (rec?.Exe is { Length: > 0 } exe)
                {
                    var file = System.IO.Path.GetFullPath(System.IO.Path.Combine(game, exe));
                    if (file.StartsWith(game, StringComparison.OrdinalIgnoreCase) && File.Exists(file)
                        && System.IO.Path.GetFileName(file).StartsWith("victory", StringComparison.OrdinalIgnoreCase))
                        File.Delete(file);
                }
            });
            _settings.RemoveInstalled(game, port);
            _settings.PinnedVersion.Remove(port);
            _settings.Save();
            SetStatus(F("{0} desinstalado. Os saves e as configurações ficaram.", InfoOf(port).Name), Green);
            if (port == PortKey) { RefreshPath(); await CheckAndUpdateAsync(); }
            if (LibraryShown) { BuildLibrary(); RefreshContinue(); }
        }
        catch (Exception ex) { SetStatus(F("Não deu para desinstalar: {0}", ex.Message), Red); }
    }
}
