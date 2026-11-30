using Avalonia;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// A campanha das estrelas: depois da abertura, uma tela pedindo uma estrela no GitHub, com os números de agora (quantos
/// estão com o launcher aberto e quantas estrelas tem) e a barra até a meta. Insistente, mas sem prender: o "Agora não"
/// libera em poucos segundos, volta no máximo a cada 6 horas, e some de vez com "JÁ DEI ESTRELA", quando bate a meta ou
/// quando a campanha acaba (Config.StarsCampaignUntil). Só o próprio GitHub dá a estrela: o botão abre o repositório.
/// </summary>
public partial class MainWindow
{
    private const int StarsNagWait = 4;              // segundos até liberar o "Agora não" e o ✕
    private static readonly TimeSpan StarsNagEvery = TimeSpan.FromHours(6);
    private int? _nagOnline;
    private int? _nagStars;
    private Avalonia.Threading.DispatcherTimer? _nagTimer;
    private DateTime _nagShownAt;
    private readonly List<Path> _nagStarShapes = [];
    private bool _nagClicked;

    private bool StarsCampaignOn =>
        DateTime.TryParse(_cfg.StarsCampaignUntil, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var until)
        && DateTime.Now.Date <= until.Date && !_settings.StarsNagDone && !(_nagStars >= _cfg.StarsGoal);

    private void InitStarsNag()
    {
        StarsNagGoBtn.Click += (_, _) =>
        {
            OpenUrl(RepoUrl);
            _nagClicked = true;
            StarsNagGoText.Text = T("VALEU! JÁ DEI A ESTRELA");
            StarsNagLaterBtn.IsEnabled = StarsNagCloseBtn.IsEnabled = true;
            _settings.StarsNagLast = DateTime.Now;
            _settings.Save();
        };
        StarsNagDoneBtn.Click += (_, _) => { _settings.StarsNagDone = true; _settings.Save(); CloseStarsNag(); SetStatus(T("Valeu demais! Cada estrela ajuda o projeto a crescer."), Green); };
        StarsNagLaterBtn.Click += (_, _) => CloseStarsNag();
        StarsNagCloseBtn.Click += (_, _) => CloseStarsNag();
        for (var i = 0; i < 6; i++)
        {
            var star = new Path
            {
                Data = Geometry.Parse(StarGeometry), Width = 34, Height = 34, Stretch = Stretch.Uniform,
                Fill = new SolidColorBrush(Color.Parse("#33FFFFFF")), Stroke = new SolidColorBrush(Color.Parse("#66FFFFFF")), StrokeThickness = 1,
                RenderTransformOrigin = RelativePoint.Center, RenderTransform = new ScaleTransform(1, 1),
            };
            _nagStarShapes.Add(star);
            StarsNagStars.Children.Add(star);
        }
    }

    /// <summary>Depois da abertura: mostra a tela se a campanha está valendo e não apareceu nas últimas horas.</summary>
    private async Task MaybeShowStarsNagAsync()
    {
        if (PreviewMode || !StarsCampaignOn) return;
        if (_settings.StarsNagLast is { } last && DateTime.Now - last < StarsNagEvery) return;
        await Task.Delay(900); // deixa a tela assentar
        if (!StarsCampaignOn || SaveBackups.GameRunning() || IntroOverlay.IsVisible) return;
        ShowStarsNag();
    }

    private void ShowStarsNag()
    {
        _nagClicked = false;
        StarsNagGoText.Text = T("DAR MINHA ESTRELA");
        StarsNagLaterBtn.IsEnabled = StarsNagCloseBtn.IsEnabled = false;
        UpdateStarsNag();
        StarsNagOverlay.IsVisible = true;
        _nagShownAt = DateTime.Now;
        _settings.StarsNagLast = DateTime.Now;
        _settings.Save();
        _nagTimer?.Stop();
        _nagTimer = new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(40), Avalonia.Threading.DispatcherPriority.Background, (_, _) => AnimateStarsNag());
        _nagTimer.Start();
    }

    private void CloseStarsNag()
    {
        if (!StarsNagLaterBtn.IsEnabled && !_nagClicked) return; // ainda contando
        StarsNagOverlay.IsVisible = false;
        _nagTimer?.Stop();
    }

    /// <summary>Os números de agora (o contador do servidor e as estrelas do GitHub).</summary>
    private void UpdateStarsNag()
    {
        var goal = _cfg.StarsGoal;
        var stars = _nagStars;
        StarsNagFact.Text = (_nagOnline, stars) switch
        {
            ({ } on, { } st) when on > st => F("Agora tem {0} pessoas com o launcher aberto... e o projeto só tem {1} estrelas no GitHub. Bora virar esse jogo?",
                on.ToString("N0", Tr.Culture), st.ToString("N0", Tr.Culture)),
            ({ } on, { } st) => F("{0} pessoas com o launcher aberto agora e {1} estrelas no GitHub. Falta a sua!", on.ToString("N0", Tr.Culture), st.ToString("N0", Tr.Culture)),
            (null, { } st) => F("O projeto tem só {0} estrelas no GitHub. Se cada um que usa der a sua, a gente explode!", st.ToString("N0", Tr.Culture)),
            _ => T("Milhares de pessoas usam o launcher, e pouca gente deu estrela no GitHub. Bora mudar isso?"),
        };
        StarsNagBar.Value = stars is { } s ? Math.Min(100, 100.0 * s / goal) : 0;
        StarsNagProgressText.Text = stars is { } s2 ? F("{0} estrelas", s2.ToString("N0", Tr.Culture)) : "";
        StarsNagGoalText.Text = F("META: {0}", goal.ToString("N0", Tr.Culture));
        StarsNagBar.IsVisible = StarsNagProgressText.IsVisible = stars is not null;
    }

    /// <summary>As seis estrelas acendem uma por uma e piscam (o nível de procurado no máximo); o botão "respira".</summary>
    private void AnimateStarsNag()
    {
        if (!StarsNagOverlay.IsVisible) { _nagTimer?.Stop(); return; }
        var t = (DateTime.Now - _nagShownAt).TotalSeconds;
        var gold = Color.Parse("#FFD54A");
        for (var i = 0; i < _nagStarShapes.Count; i++)
        {
            var lit = t > 0.25 + i * 0.18;
            var blink = t > 1.5 && Math.Sin((t - 1.5) * 6) > 0.55;
            var star = _nagStarShapes[i];
            star.Fill = new SolidColorBrush(lit && !blink ? gold : Color.Parse("#33FFFFFF"));
            star.Stroke = new SolidColorBrush(lit ? Color.Parse("#FFF1A8") : Color.Parse("#66FFFFFF"));
            var pop = lit ? 1 + 0.35 * Math.Max(0, 1 - (t - (0.25 + i * 0.18)) * 4) : 0.8;
            ((ScaleTransform)star.RenderTransform!).ScaleX = ((ScaleTransform)star.RenderTransform!).ScaleY = pop;
        }
        var pulse = 1 + 0.035 * Math.Sin(t * 4);
        StarsNagGoBtn.RenderTransform = new ScaleTransform(pulse, pulse);
        if (!StarsNagLaterBtn.IsEnabled && !_nagClicked)
        {
            var left = StarsNagWait - (int)t;
            if (left <= 0)
            {
                StarsNagLaterBtn.IsEnabled = StarsNagCloseBtn.IsEnabled = true;
                StarsNagLaterBtn.Content = T("Agora não");
            }
            else StarsNagLaterBtn.Content = F("Agora não ({0})", left);
        }
    }

    /// <summary>Para as prévias: a tela no meio da animação, com números de exemplo.</summary>
    internal void DemoStarsNag()
    {
        _nagOnline = 642; _nagStars = 311;
        ShowStarsNag();
        _nagShownAt = DateTime.Now.AddSeconds(-1.2);
        AnimateStarsNag();
        _nagTimer?.Stop();
    }
}
