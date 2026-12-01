using System.Net.Http.Json;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using QRCoder;

namespace LauncherDoRafa;

/// <summary>
/// A caixinha de Natal: um botão discreto lá em cima (o coração) que abre um Pix com o valor escolhido. Ninguém é
/// obrigado: não aparece sozinho, não tem aviso nem contagem. Só no Natal (dezembro até DonationUntil).
/// O Pix vem do servidor do launcher (/doar, pela API do Mercado Pago, com o token só lá): ele diz quando o pagamento
/// cai ("Recebido!"). Sem o servidor com a caixinha ligada, vale a chave Pix fixa do Config (DonationPixKey), se tiver.
/// </summary>
public partial class MainWindow
{
    private static readonly decimal[] DonateValues = [5, 10, 20, 50];
    private decimal _donateValue = 10;
    private string _donatePayload = "";

    private bool _donateServer; // o servidor tem a caixinha ligada (o token do Mercado Pago lá)
    private int _donateReq;
    private string? _donateId;
    private string? _donatePaidId; // o Pix pago: dá direito a uma mensagem no mural

    private bool DonateSeason =>
        DateTime.TryParse(_cfg.DonationUntil, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var until)
        // de novembro até o DonationUntil (antes só começava em 1º de dezembro: no fim de novembro o coração sumia)
        && (DateTime.Now.Month is 11 or 12 || DateTime.Now.Date <= until.Date && DateTime.Now.Year == until.Year);

    private bool DonateOn => DonateSeason && (_donateServer || _cfg.DonationPixKey.Trim().Length > 0);

    /// <summary>Pergunta ao servidor se a caixinha está ligada (uma vez, na abertura) e mostra o botão.</summary>
    private async Task CheckDonateAsync()
    {
        if (!DonateSeason) return;
        if (Online.Enabled(_cfg))
        {
            try
            {
                using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{_cfg.OnlineUrl.TrimEnd('/')}/doar/ativo", _cts.Token);
                _donateServer = doc?.RootElement.TryGetProperty("ativo", out var a) == true && a.GetBoolean();
            }
            catch { /* servidor fora: fica a chave fixa, se tiver */ }
        }
        // a resposta pode chegar fora da linha da tela (é chamada na abertura, antes de a janela aparecer): mexer no
        // botão de lá dava erro e o coração nunca aparecia
        Avalonia.Threading.Dispatcher.UIThread.Post(() => DonateBtn.IsVisible = DonateOn);
    }

    private void InitDonate()
    {
        DonateBtn.IsVisible = DonateOn;
        // pergunta ao servidor depois que a janela abriu (com a tela pronta), não no meio da montagem dela
        Opened += (_, _) => _ = CheckDonateAsync();
        DonateBtn.Click += (_, _) => OpenDonate();
        DonateCloseBtn.Click += (_, _) => { DonateOverlay.IsVisible = false; _donateReq++; };
        DonateSendBtn.Click += async (_, _) => await SendMuralAsync();
        DonateCopyBtn.Click += async (_, _) =>
        {
            if (Clipboard is { } cb && _donatePayload.Length > 0) await cb.SetTextAsync(_donatePayload);
            DonateCopyBtn.Content = T("✓ COPIADO");
            await Task.Delay(2000);
            DonateCopyBtn.Content = T("COPIAR PIX");
        };
    }

    private void OpenDonate()
    {
        DonatePixPanel.IsVisible = true;
        DonateThanksPanel.IsVisible = false;
        BuildDonateAmounts();
        ShowDonateQr();
        DonateOverlay.IsVisible = true;
        _ = LoadMuralAsync();
    }

    /// <summary>O mural: as últimas mensagens de quem fez um Pix pela caixinha (do servidor; o valor não aparece).</summary>
    private async Task LoadMuralAsync(IEnumerable<(string Nick, string Msg, double Ts)>? demo = null)
    {
        var items = demo?.ToList() ?? [];
        if (demo is null && _donateServer && Online.Enabled(_cfg))
        {
            try
            {
                using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{_cfg.OnlineUrl.TrimEnd('/')}/doar/mural", _cts.Token);
                if (doc is not null)
                    foreach (var m in doc.RootElement.GetProperty("mensagens").EnumerateArray())
                        items.Add((m.GetProperty("nick").GetString() ?? "", m.GetProperty("msg").GetString() ?? "", m.GetProperty("ts").GetDouble()));
            }
            catch { /* sem mural agora */ }
        }
        DonateMural.Children.Clear();
        if (items.Count == 0)
        {
            DonateMural.Children.Add(new TextBlock { Text = T("Ainda vazio. Que tal ser o primeiro?"), FontSize = 11.5, Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#80FFFFFF")), TextWrapping = Avalonia.Media.TextWrapping.Wrap });
            return;
        }
        foreach (var (nick, msg, ts) in items)
        {
            var head = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
            head.Children.Add(new TextBlock { Text = nick, FontSize = 11.5, FontWeight = Avalonia.Media.FontWeight.Bold, Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#FFD166")) });
            head.Children.Add(new TextBlock { Text = Ago(ts), FontSize = 10, Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#66FFFFFF")), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            var box = new StackPanel { Spacing = 1 };
            box.Children.Add(head);
            box.Children.Add(new TextBlock { Text = msg, FontSize = 11.5, Foreground = Avalonia.Media.Brushes.White, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
            DonateMural.Children.Add(box);
        }
    }

    private static string Ago(double ts)
    {
        var d = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds((long)(ts * 1000));
        return d.TotalMinutes < 60 ? F("há {0} min", Math.Max(1, (int)d.TotalMinutes))
            : d.TotalHours < 24 ? F("há {0} h", (int)d.TotalHours) : d.TotalDays < 2 ? T("ontem") : F("há {0} dias", (int)d.TotalDays);
    }

    /// <summary>DEIXAR NO MURAL: o servidor confere no Mercado Pago que este Pix foi pago antes de aceitar.</summary>
    private async Task SendMuralAsync()
    {
        if (_donatePaidId is null) return;
        var msg = (DonateMsg.Text ?? "").Trim();
        if (msg.Length < 2) { DonateSendNote.Text = T("Escreva uma mensagem."); return; }
        DonateSendBtn.IsEnabled = false;
        try
        {
            using var resp = await GitHub.Http.PostAsync($"{_cfg.OnlineUrl.TrimEnd('/')}/doar/mensagem",
                Json(new { id = _donatePaidId, apelido = (DonateNick.Text ?? "").Trim(), mensagem = msg }), _cts.Token);
            if (resp.IsSuccessStatusCode)
            {
                DonateSendNote.Text = T("✓ No mural! Valeu demais.");
                NavMuralBtn.IsVisible = true; // o MURAL do menu já mostra o recado
                _ = LoadMuralItemsAsync();
                DonateMsg.IsEnabled = DonateNick.IsEnabled = false;
                await LoadMuralAsync();
                return;
            }
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(_cts.Token));
            DonateSendNote.Text = doc.RootElement.TryGetProperty("erro", out var e) ? T(e.GetString() ?? "") : T("Não deu para mandar agora.");
        }
        catch { DonateSendNote.Text = T("Não deu para mandar agora."); }
        DonateSendBtn.IsEnabled = true;
    }

    private void BuildDonateAmounts()
    {
        DonateAmounts.Children.Clear();
        foreach (var v in DonateValues)
        {
            var b = new Button { Classes = { "libfilter" }, Margin = new Avalonia.Thickness(3), Content = new TextBlock { Text = Money(v) } };
            b.Classes.Set("selected", v == _donateValue);
            b.Click += (_, _) => { _donateValue = v; BuildDonateAmounts(); ShowDonateQr(); };
            DonateAmounts.Children.Add(b);
        }
        // outro valor: digita e o QR muda na hora
        var other = new TextBox
        {
            Watermark = T("Outro"), Width = 76, Height = 26, MinHeight = 26, FontSize = 11, Margin = new Avalonia.Thickness(3), Padding = new Avalonia.Thickness(8, 3),
            Text = DonateValues.Contains(_donateValue) ? "" : _donateValue.ToString("0.##", Tr.Culture),
        };
        other.TextChanged += (_, _) =>
        {
            var t = (other.Text ?? "").Replace("R$", "").Trim().Replace(',', '.');
            if (decimal.TryParse(t, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v) && v is >= 1 and <= 10000)
            {
                _donateValue = Math.Round(v, 2);
                foreach (var c in DonateAmounts.Children.OfType<Button>()) c.Classes.Set("selected", false);
                ShowDonateQr();
            }
        };
        DonateAmounts.Children.Add(other);
    }

    /// <summary>
    /// O corpo em JSON com o tamanho (Content-Length). O PostAsJsonAsync manda em pedaços (chunked), que o servidor
    /// antigo recusava ("pedido inválido"): era o "Não deu para gerar o Pix".
    /// </summary>
    private static StringContent Json(object body) =>
        new(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json");

    private static string Money(decimal v) => v.ToString("C" + (v % 1 == 0 ? "0" : "2"), System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));

    /// <summary>O Pix do valor escolhido: do servidor (Mercado Pago) ou, sem ele, da chave fixa.</summary>
    private async void ShowDonateQr()
    {
        var req = ++_donateReq;
        var value = _donateValue;
        DonateValue.Text = Money(value);
        DonateCopyBtn.IsEnabled = false;
        _donateId = null;
        if (_donateServer && Online.Enabled(_cfg) && !PreviewMode)
        {
            DonateQr.Opacity = 0.25;
            await Task.Delay(500); // digitando o valor: espera parar
            if (req != _donateReq) return;
            try
            {
                using var resp = await GitHub.Http.PostAsync($"{_cfg.OnlineUrl.TrimEnd('/')}/doar", Json(new { valor = value }), _cts.Token);
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(_cts.Token));
                if (req != _donateReq) return;
                if (resp.IsSuccessStatusCode && doc.RootElement.TryGetProperty("pix", out var pix) && pix.GetString() is { Length: > 0 } code)
                {
                    _donateId = doc.RootElement.GetProperty("id").GetString();
                    SetDonateQr(code);
                    _ = WatchDonationAsync(req, _donateId);
                    return;
                }
            }
            catch (OperationCanceledException) { return; }
            catch { /* abaixo: a chave fixa, se tiver */ }
            if (req != _donateReq) return;
        }
        if (_cfg.DonationPixKey.Trim().Length > 0) SetDonateQr(Pix.Payload(_cfg.DonationPixKey, _cfg.DonationName, _cfg.DonationCity, value));
        else { DonateQr.Source = null; DonateValue.Text = T("Não deu para gerar o Pix agora. Tente de novo daqui a pouco."); }
    }

    private void SetDonateQr(string payload)
    {
        _donatePayload = payload;
        DonateCopyBtn.IsEnabled = true;
        DonateQr.Opacity = 1;
        try
        {
            using var data = new QRCodeGenerator().CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
            var png = new PngByteQRCode(data).GetGraphic(8);
            using var ms = new MemoryStream(png);
            DonateQr.Source = new Bitmap(ms);
        }
        catch { DonateQr.Source = null; }
    }

    /// <summary>Com a caixinha aberta, confere a cada 5 s se o Pix caiu: aí agradece.</summary>
    private async Task WatchDonationAsync(int req, string? id)
    {
        if (id is null) return;
        for (var i = 0; i < 360 && req == _donateReq && DonateOverlay.IsVisible; i++)
        {
            await Task.Delay(5000);
            if (req != _donateReq || !DonateOverlay.IsVisible) return;
            try
            {
                using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>(
                    $"{_cfg.OnlineUrl.TrimEnd('/')}/doar/status?id={Uri.EscapeDataString(id)}", _cts.Token);
                if (doc?.RootElement.TryGetProperty("status", out var st) == true && st.GetString() == "approved" && req == _donateReq)
                {
                    ShowDonateThanks(id);
                    return;
                }
            }
            catch (OperationCanceledException) { return; }
            catch { /* tenta de novo */ }
        }
    }

    /// <summary>O Pix caiu: agradece e oferece o recado no mural.</summary>
    private void ShowDonateThanks(string id)
    {
        _donatePaidId = id;
        DonatePixPanel.IsVisible = false;
        DonateThanksPanel.IsVisible = true;
        DonateMsg.Text = DonateNick.Text = "";
        DonateMsg.IsEnabled = DonateNick.IsEnabled = DonateSendBtn.IsEnabled = true;
        DonateSendNote.Text = T("Links e palavrões saem sozinhos. O valor não aparece.");
    }

    /// <summary>Para as prévias: a caixinha com uma chave de exemplo.</summary>
    internal void DemoDonate()
    {
        _cfg.DonationPixKey = "123e4567-e12b-12d1-a456-426655440000";
        _cfg.DonationName = "Launcher do Rafa";
        _cfg.DonationCity = "Sao Paulo";
        DonateBtn.IsVisible = true;
        OpenDonate();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        _ = LoadMuralAsync([("Juvitando", "Bora tropa! Launcher brabo demais, valeu Rafa!", now - 600), ("Anônimo", "Feliz Natal pra galera dos ports", now - 7200),
                            ("Marquinhos", "Rodando liso na minha 4060, tamo junto", now - 90000)]);
    }
}
