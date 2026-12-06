using System.Net.Http.Json;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>
/// O aviso da caixinha: um cartão pequeno no canto, de vez em quando ao abrir o launcher, com a conta de verdade (quantos
/// PCs jogaram pelo launcher nos últimos 30 dias, do servidor: "se cada um mandasse R$ 1, seriam R$ X, Y% de um PC de
/// testes"). Amigável e sem pressão: nunca nas duas primeiras aberturas, no máximo uma vez a cada 3 dias, não aparece
/// com o jogo aberto nem por cima de outra tela, não trava nada (só um cartão) e "Agora não" fecha. Só quando a caixinha
/// está ligada (DonateOn) e o servidor respondeu com o número.
/// </summary>
public partial class MainWindow
{
    private static readonly TimeSpan DonateNudgeEvery = TimeSpan.FromDays(3);

    private void InitDonateNudge()
    {
        DonateNudgeGoBtn.Click += (_, _) => { DonateNudge.IsVisible = false; OpenDonate(); };
        DonateNudgeLaterBtn.Click += (_, _) => DonateNudge.IsVisible = false;
        DonateNudgeCloseBtn.Click += (_, _) => DonateNudge.IsVisible = false;
    }

    private async Task MaybeShowDonateNudgeAsync()
    {
        if (PreviewMode) return;
        _settings.DonateNudgeOpens++;
        _settings.Save();
        if (_settings.DonateNudgeOpens <= 2) return; // a pessoa acabou de chegar: primeiro ela conhece o launcher
        if (_settings.DonateNudgeLast is { } last && DateTime.Now - last < DonateNudgeEvery) return;
        if (!Online.Enabled(_cfg)) return;
        int pcs, goal;
        try
        {
            using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{_cfg.OnlineUrl.TrimEnd('/')}/doar/meta", _cts.Token);
            if (doc is null) return;
            pcs = doc.RootElement.GetProperty("pcs_30d").GetInt32();
            goal = doc.RootElement.GetProperty("meta").GetInt32();
            if (doc.RootElement.TryGetProperty("ativo", out var a) && a.ValueKind == JsonValueKind.True) _donateServer = true;
        }
        catch { return; } // sem servidor, sem número: não inventa conta
        await Task.Delay(TimeSpan.FromSeconds(12)); // deixa a pessoa olhar a tela antes
        if (!DonateOn || pcs < 50 || goal <= 0) return;
        if (SaveBackups.GameRunning() || IntroOverlay.IsVisible || StarsNagOverlay.IsVisible || DonateOverlay.IsVisible || Progress.IsVisible) return;
        ShowDonateNudge(pcs, goal);
        _settings.DonateNudgeLast = DateTime.Now;
        _settings.Save();
    }

    private void ShowDonateNudge(int pcs, int goal)
    {
        var pct = Math.Min(100, pcs * 100.0 / goal);
        var n = pcs.ToString("N0", Tr.Culture);
        var payPal = Tr.Lang != "pt" && _donateMethodsKnown && _donatePayPal;
        DonateNudgeTitle.Text = T(payPal ? "💜 PayPal disponível!" : "💜 Uma ajudinha?");
        DonateNudgeText.Text = pcs >= goal
            ? F("Nos últimos 30 dias, {0} PCs jogaram pelo launcher. Se cada um mandasse R$ 1, já daria o PC de testes inteiro (R$ {1}), para eu rodar o jogo de verdade e deixar os ports cada vez melhores.", n, goal.ToString("N0", Tr.Culture))
            : F("Nos últimos 30 dias, {0} PCs jogaram pelo launcher. Se cada um mandasse R$ 1, seriam R$ {0}: {1}% de um PC de testes (R$ {2}) para eu rodar o jogo de verdade e deixar os ports cada vez melhores.",
                n, pct.ToString("0", Tr.Culture), goal.ToString("N0", Tr.Culture));
        DonateNudgeBar.Value = pct;
        DonateNudgeNote.Text = T("Ninguém é obrigado: o launcher continua grátis para todo mundo. Obrigado por jogar! 💜");
        if (payPal)
            DonateNudgeNote.Text = T("Você já pode ajudar pelo PayPal, em dólar. Abra a caixinha para doar pelo navegador. O launcher continua grátis para todo mundo. 💜");
        DonateNudgeLaterBtn.Content = T("AGORA NÃO");
        DonateNudgeGoBtn.Content = T(payPal ? "DOAR COM PAYPAL" : "QUERO AJUDAR");
        DonateNudge.IsVisible = true;
    }
}
