using Avalonia;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Media;

namespace LauncherDoRafa;

/// <summary>
/// O "alerta de procurado": depois da abertura, de vez em quando, uma tela pedindo uma estrela no GitHub, com os números
/// de agora (quantos estão com o launcher aberto e quantas estrelas tem) e a barra até a meta. Só aparece enquanto tem
/// mais gente online do que estrelas, no máximo a cada 2 dias; o "Agora não" libera em poucos segundos. Quem diz "JÁ DEI
/// ESTRELA" continua vendo a cada 5 aberturas do launcher, com o agradecimento e o pedido para indicar um amigo (o botão
/// copia um convite com o link); some de vez quando bate a meta (Config.StarsGoal). Só o GitHub dá a estrela: o botão
/// abre o repositório.
/// </summary>
public partial class MainWindow
{
    private const int StarsNagWait = 4;              // segundos até liberar o "Agora não" e o ✕
    private static readonly TimeSpan StarsNagEvery = TimeSpan.FromDays(2);
    /// <summary>Depois do "JÁ DEI ESTRELA": volta a cada quantas aberturas do launcher (indicar um amigo).</summary>
    private const int StarsNagDoneEveryStarts = 5;
    private int? _nagOnline;
    private int? _nagStars;
    private Avalonia.Threading.DispatcherTimer? _nagTimer;
    private DateTime _nagShownAt;
    private readonly List<Path> _nagStarShapes = [];
    private bool _nagClicked;

    /// <summary>Vale pedir: a pessoa não disse que já deu, não bateu a meta, e tem mais gente online agora do que estrelas.</summary>
    private bool StarsCampaignOn =>
        _nagOnline is { } on && _nagStars is { } st && on > st && st < _cfg.StarsGoal;

    private void InitStarsNag()
    {
        StarsNagGoBtn.Click += async (_, _) =>
        {
            if (_settings.StarsNagDone)
            {
                // quem já deu estrela: o convite para um amigo vai para a área de transferência
                if (Clipboard is { } cb) await cb.SetTextAsync(InviteText);
                _nagClicked = true;
                StarsNagGoText.Text = T("✓ COPIADO! AGORA É SÓ COLAR");
                StarsNagLaterBtn.IsEnabled = StarsNagCloseBtn.IsEnabled = true;
                return;
            }
            OpenUrl(RepoUrl);
            _nagClicked = true;
            StarsNagGoText.Text = T("VALEU! JÁ DEI A ESTRELA");
            StarsNagLaterBtn.IsEnabled = StarsNagCloseBtn.IsEnabled = true;
            _settings.StarsNagLast = DateTime.Now;
            _settings.Save();
        };
        StarsNagDoneBtn.Click += (_, _) =>
        {
            if (_settings.StarsNagDone) { OpenUrl(RepoUrl); return; } // CONFERIR MINHA ESTRELA
            // a partir daqui só os lembretes de agradecimento (poucos, uma vez por semana)
            if (!_settings.StarsNagDone) { _settings.StarsNagDone = true; _settings.StarsNagAfterDone = 0; }
            _settings.Save();
            StarsNagLaterBtn.IsEnabled = true;
            CloseStarsNag();
            SetStatus(T("Valeu demais! Cada estrela ajuda o projeto a crescer."), Green);
        };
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
        if (PreviewMode) return;
        if (_settings.StarsNagDone)
        {
            // quem já deu estrela: uma vez a cada 5 aberturas, pedindo para indicar um amigo
            _settings.StarsNagStarts++;
            _settings.Save();
            if (_settings.StarsNagStarts < StarsNagDoneEveryStarts) return;
        }
        else if (_settings.StarsNagLast is { } last && DateTime.Now - last < StarsNagEvery) return;
        // os números (online e estrelas) chegam do servidor logo depois da abertura: espera até 30 s por eles
        for (var i = 0; i < 30 && (_nagOnline is null || _nagStars is null); i++) await Task.Delay(1000);
        await Task.Delay(900); // deixa a tela assentar
        var on = _settings.StarsNagDone ? _nagStars is not { } st || st < _cfg.StarsGoal : StarsCampaignOn;
        if (!on || SaveBackups.GameRunning() || IntroOverlay.IsVisible) return;
        ShowStarsNag();
    }

    private void ShowStarsNag()
    {
        _nagClicked = false;
        var done = _settings.StarsNagDone;
        StarsNagGoText.Text = done ? T("COPIAR O CONVITE") : T("DAR MINHA ESTRELA");
        // já deu estrela: o ícone vira o de copiar, e o convite que vai ser copiado aparece em cima do botão
        StarsNagGoIcon.Data = Geometry.Parse(done
            ? "M5,0 L14,0 C15.1,0 16,0.9 16,2 L16,11 L14,11 L14,2 L5,2 Z M2,4 L11,4 C12.1,4 13,4.9 13,6 L13,16 C13,17.1 12.1,18 11,18 L2,18 C0.9,18 0,17.1 0,16 L0,6 C0,4.9 0.9,4 2,4 Z"
            : StarGeometry);
        StarsNagInvite.IsVisible = done;
        StarsNagInviteText.Text = InviteText;
        StarsNagSteps.IsVisible = !done;
        StarsNagDoneBtn.Content = done ? T("CONFERIR MINHA ESTRELA") : T("JÁ DEI ESTRELA ✓");
        StarsNagTitle.Text = done ? T("AGORA CHAMA UM AMIGO!") : T("O LAUNCHER PRECISA DE VOCÊ!");
        StarsNagWhy.Text = done
            ? T("Manda o convite no grupo, no Discord ou pra aquele amigo que ainda joga sem o launcher. Quanto mais gente usando e dando estrela, mais os ports melhoram.")
            : T("O launcher é de graça e feito na raça. Cada estrela faz ele aparecer pra mais gente no GitHub e dá gás pra quem faz os ports continuar. É grátis e leva 10 segundos.");
        StarsNagSteps.Text = done
            ? T("1. Copie o convite  ·  2. Mande pra um amigo  ·  3. Peça pra ele dar a estrela também")
            : T("1. Clique no botão  ·  2. Entre no GitHub (criar conta é grátis)  ·  3. Clique em \"Star\"");
        if (done && !PreviewMode) { _settings.StarsNagAfterDone++; _settings.StarsNagStarts = 0; }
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
        StarsNagFact.Text = _settings.StarsNagDone
            ? (_nagOnline, stars) switch
            {
                ({ } on, { } st) => F("Valeu pela estrela! Agora são {0} pessoas com o launcher aberto e só {1} estrelas. Indica o launcher pra quem joga com você?",
                    on.ToString("N0", Tr.Culture), st.ToString("N0", Tr.Culture)),
                _ => T("Valeu pela estrela! Indica o launcher pra quem joga com você: cada amigo que chega e dá estrela ajuda o projeto a crescer."),
            }
            : (_nagOnline, stars) switch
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

    /// <summary>O convite que vai para a área de transferência (para colar no grupo ou mandar pra um amigo).</summary>
    private string InviteText => F("Bora jogar GTA VI no PC com o Launcher do Rafa! Instala e atualiza os ports com um clique: {0} (e dá uma estrela lá ⭐)", RepoUrl);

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
