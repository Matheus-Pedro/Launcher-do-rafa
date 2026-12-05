using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// As boas-vindas para quem usa o launcher em persa (فارسی): aparecem uma vez, por cima de tudo, na primeira abertura
/// nesse idioma. O texto é só em persa (é para eles) e fica aqui, fora do Tr, porque não tem versão nos outros idiomas.
/// Em português: "Bem-vindos! O Launcher do Rafa agora também fala persa. Do Brasil, com respeito e amizade, um abraço
/// para todos vocês. Desejamos dias cheios de vida e liberdade, para todos, e para cada pessoa que vive com coragem."
/// </summary>
public partial class MainWindow
{
    private const string PersianTitle = "خوش آمدید!";

    private const string PersianBody =
        "لانچر رافا حالا فارسی هم صحبت می‌کند. از برزیل، با احترام و دوستی، به همه‌ی شما سلام می‌کنیم.";

    private const string PersianWish =
        "برایتان روزهایی پر از زندگی و آزادی آرزو می‌کنیم؛ برای همه، و برای هر کسی که با شجاعت زندگی می‌کند.";

    private const string PersianButton = "ممنون، بزن بریم!";

    private void ShowPersianWelcomeOnce()
    {
        if (Tr.Lang != "fa" || _settings.PersianWelcomeSeen || PreviewMode && !_demoPersianWelcome) return;
        if (NoticeOverlay.Parent is not Panel host) return;

        Border? overlay = null;
        var ok = new Button
        {
            Content = PersianButton, Classes = { "primary" }, HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(22, 10), FontSize = 14, FontWeight = FontWeight.Bold,
        };
        ok.Click += (_, _) =>
        {
            if (overlay is not null) host.Children.Remove(overlay);
            _settings.PersianWelcomeSeen = true;
            _settings.Save();
        };
        var card = new Border
        {
            Width = 520, Background = new SolidColorBrush(Color.Parse("#F7120724")),
            BorderBrush = new SolidColorBrush(Color.Parse("#66FF6B9D")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16), ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Children =
                {
                    new Border
                    {
                        Height = 4,
                        Background = new LinearGradientBrush
                        {
                            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                            GradientStops = { new GradientStop(Color.Parse("#FF2A6D"), 0), new GradientStop(Color.Parse("#FFC14D"), 1) },
                        },
                    },
                    new StackPanel
                    {
                        Margin = new Thickness(28, 22, 28, 24), Spacing = 14,
                        Children =
                        {
                            new TextBlock { Text = PersianTitle, FontSize = 24, FontWeight = FontWeight.Black, Foreground = Brushes.White },
                            new TextBlock { Text = PersianBody, FontSize = 15, TextWrapping = TextWrapping.Wrap, LineHeight = 26, Foreground = new SolidColorBrush(Color.Parse("#E6FFFFFF")) },
                            new TextBlock { Text = PersianWish, FontSize = 15, TextWrapping = TextWrapping.Wrap, LineHeight = 26, Foreground = new SolidColorBrush(Color.Parse("#FFD166")) },
                            ok,
                        },
                    },
                },
            },
        };
        overlay = new Border { Background = new SolidColorBrush(Color.Parse("#D905010C")), Child = card };
        host.Children.Add(overlay);
    }

    /// <summary>Só para a prévia: mostra as boas-vindas em persa (fora da prévia elas valem uma vez).</summary>
    private bool _demoPersianWelcome;
}
