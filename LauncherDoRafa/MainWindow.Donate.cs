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
/// Para quem é de fora, o PayPal (/doar/paypal, servidor-online/paypal.py): abre a página do PayPal no navegador e o
/// launcher espera o pagamento cair do mesmo jeito. Em português só aparece o Pix; nos outros idiomas, só o PayPal.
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

    // o PayPal (em dólar): o servidor diz se tem Pix, PayPal ou os dois
    private static readonly decimal[] PayPalValues = [2, 5, 10, 20];
    private bool _donatePix, _donatePayPal, _donateMethodsKnown;
    private bool _donateUsePayPal;
    private decimal _payPalValue = 5;
    private string _payPalCurrency = "USD";
    private (decimal Value, string Id, string Url)? _payPalOrder; // o pedido já aberto: o botão abre o mesmo de novo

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
                if (doc is not null)
                {
                    var r = doc.RootElement;
                    _donateServer = r.TryGetProperty("ativo", out var a) && a.ValueKind == JsonValueKind.True;
                    // servidor antigo (só "ativo"): era só o Pix
                    _donatePix = r.TryGetProperty("pix", out var px) ? px.ValueKind == JsonValueKind.True : _donateServer;
                    _donatePayPal = r.TryGetProperty("paypal", out var pp) && pp.ValueKind == JsonValueKind.True;
                    if (r.TryGetProperty("moeda_paypal", out var m) && m.GetString() is { Length: 3 } cur) _payPalCurrency = cur;
                    _donateMethodsKnown = true;
                }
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
        DonatePayPalBtn.Click += async (_, _) => await PayPalAsync();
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
        // o aviso da caixinha (/doar/meta) pode ligar o servidor antes do /doar/ativo responder: aí é o Pix, como antes
        if (!_donateMethodsKnown) _donatePix = _donateServer;
        var pixOk = _donatePix || _cfg.DonationPixKey.Trim().Length > 0;
        var payPalOk = _donatePayPal && (Online.Enabled(_cfg) || PreviewMode);
        // no Brasil (o launcher em português) só o Pix; nos outros idiomas só o PayPal. Se o jeito daquela pessoa estiver
        // desligado no servidor, vale o outro (melhor do que a caixinha vazia)
        _donateUsePayPal = Tr.Lang == "pt" ? !pixOk && payPalOk : payPalOk;
        _payPalOrder = null;
        DonateThanksPanel.IsVisible = false;
        BuildDonateAmounts();
        ShowDonate();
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
        var payPal = _donateUsePayPal;
        var current = payPal ? _payPalValue : _donateValue;
        foreach (var v in payPal ? PayPalValues : DonateValues)
        {
            var b = new Button { Classes = { "libfilter" }, Margin = new Avalonia.Thickness(3), Content = new TextBlock { Text = payPal ? UsdMoney(v) : Money(v) } };
            b.Classes.Set("selected", v == current);
            b.Click += (_, _) =>
            {
                if (payPal) _payPalValue = v; else _donateValue = v;
                BuildDonateAmounts();
                ShowDonate();
            };
            DonateAmounts.Children.Add(b);
        }
        // outro valor: digita e o QR muda na hora
        var other = new TextBox
        {
            Watermark = T("Outro"), Width = 76, Height = 26, MinHeight = 26, FontSize = 11, Margin = new Avalonia.Thickness(3), Padding = new Avalonia.Thickness(8, 3),
            Text = (payPal ? PayPalValues : DonateValues).Contains(current) ? "" : current.ToString("0.##", Tr.Culture),
        };
        other.TextChanged += (_, _) =>
        {
            var t = (other.Text ?? "").Replace("R$", "").Replace("US$", "").Replace("$", "").Trim().Replace(',', '.');
            if (decimal.TryParse(t, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v)
                && v >= 1 && v <= (payPal ? 500 : 10000))
            {
                if (payPal) _payPalValue = Math.Round(v, 2); else _donateValue = Math.Round(v, 2);
                foreach (var c in DonateAmounts.Children.OfType<Button>()) c.Classes.Set("selected", false);
                ShowDonate();
            }
        };
        DonateAmounts.Children.Add(other);
    }

    private string UsdMoney(decimal v) =>
        _payPalCurrency == "USD" ? v.ToString("C" + (v % 1 == 0 ? "0" : "2"), System.Globalization.CultureInfo.GetCultureInfo("en-US"))
            : $"{_payPalCurrency} {v.ToString(v % 1 == 0 ? "0" : "0.00", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>Mostra o Pix (QR) ou o PayPal (o botão), com o valor escolhido.</summary>
    private void ShowDonate()
    {
        DonatePixPanel.IsVisible = !_donateUsePayPal;
        DonatePayPalPanel.IsVisible = _donateUsePayPal;
        if (!_donateUsePayPal) { ShowDonateQr(); return; }
        _donateReq++; // para o Pix que estava sendo criado ou conferido
        _donateId = null;
        DonatePayPalValue.Text = UsdMoney(_payPalValue);
        DonatePayPalBtn.IsEnabled = true;
        DonatePayPalBtn.Content = T(_payPalOrder?.Value == _payPalValue ? "ABRIR O PAYPAL DE NOVO" : "DOAR COM PAYPAL");
        DonatePayPalNote.Text = "";
    }

    /// <summary>DOAR COM PAYPAL: o servidor cria o pedido, o navegador abre a página do PayPal e o launcher confere a cada
    /// 5 s se caiu (o mesmo /doar/status do Pix). Clicar de novo com o mesmo valor reabre o mesmo pedido.</summary>
    private async Task PayPalAsync()
    {
        if (PreviewMode || !Online.Enabled(_cfg)) return;
        var value = _payPalValue;
        if (_payPalOrder is { } open && open.Value == value)
        {
            OpenUrl(open.Url);
            return;
        }
        var req = ++_donateReq;
        DonatePayPalBtn.IsEnabled = false;
        DonatePayPalNote.Text = T("Abrindo o PayPal…");
        try
        {
            using var resp = await GitHub.Http.PostAsync($"{_cfg.OnlineUrl.TrimEnd('/')}/doar/paypal", Json(new { valor = value }), _cts.Token);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(_cts.Token));
            if (req != _donateReq) return;
            var r = doc.RootElement;
            if (resp.IsSuccessStatusCode && r.TryGetProperty("url", out var u) && u.GetString() is { } url
                && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && r.TryGetProperty("id", out var idp) && idp.GetString() is { } id)
            {
                _payPalOrder = (value, id, url);
                _donateId = id;
                OpenUrl(url);
                DonatePayPalBtn.Content = T("ABRIR O PAYPAL DE NOVO");
                DonatePayPalNote.Text = T("Esperando o pagamento no PayPal. Depois de pagar, volte aqui.");
                DonatePayPalBtn.IsEnabled = true;
                _ = WatchDonationAsync(req, id);
                return;
            }
            DonatePayPalNote.Text = r.TryGetProperty("erro", out var e) && resp.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                ? T(e.GetString() ?? "") : T("Não deu para abrir o PayPal agora. Tente de novo daqui a pouco.");
        }
        catch (OperationCanceledException) { return; }
        catch { if (req == _donateReq) DonatePayPalNote.Text = T("Não deu para abrir o PayPal agora. Tente de novo daqui a pouco."); }
        if (req == _donateReq) DonatePayPalBtn.IsEnabled = true;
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

    /// <summary>Com a caixinha aberta, confere a cada 5 s se o Pix (ou o PayPal) caiu: aí agradece.</summary>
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
                var st = doc?.RootElement.TryGetProperty("status", out var s) == true ? s.GetString() : null;
                if (st == "approved" && req == _donateReq)
                {
                    ShowDonateThanks(id);
                    return;
                }
                if (st == "cancelled" && req == _donateReq && _donateUsePayPal)
                {
                    _payPalOrder = null;
                    DonatePayPalBtn.Content = T("DOAR COM PAYPAL");
                    DonatePayPalNote.Text = T("Pagamento cancelado no PayPal. Nada foi cobrado.");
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
        _payPalOrder = null;
        DonatePixPanel.IsVisible = DonatePayPalPanel.IsVisible = false;
        DonateThanksPanel.IsVisible = true;
        DonateMsg.Text = DonateNick.Text = "";
        DonateMsg.IsEnabled = DonateNick.IsEnabled = DonateSendBtn.IsEnabled = true;
        DonateSendNote.Text = T("Links e palavrões saem sozinhos. O valor não aparece.");
    }

    /// <summary>Para as prévias: a caixinha com uma chave de exemplo.</summary>
    internal void DemoDonate(bool payPal = false)
    {
        if (payPal) { _donatePix = false; _donatePayPal = _donateMethodsKnown = true; }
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
