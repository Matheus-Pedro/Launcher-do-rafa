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

    private bool DonateSeason =>
        DateTime.TryParse(_cfg.DonationUntil, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var until)
        && (DateTime.Now.Month == 12 || DateTime.Now.Date <= until.Date && DateTime.Now.Year == until.Year);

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
        DonateBtn.IsVisible = DonateOn;
    }

    private void InitDonate()
    {
        DonateBtn.IsVisible = DonateOn;
        _ = CheckDonateAsync();
        DonateBtn.Click += (_, _) => OpenDonate();
        DonateCloseBtn.Click += (_, _) => { DonateOverlay.IsVisible = false; _donateReq++; };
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
        BuildDonateAmounts();
        ShowDonateQr();
        DonateOverlay.IsVisible = true;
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
                using var resp = await GitHub.Http.PostAsJsonAsync($"{_cfg.OnlineUrl.TrimEnd('/')}/doar", new { valor = value }, _cts.Token);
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
                    DonateQr.Opacity = 0.15;
                    DonateValue.Text = T("Recebido! Valeu demais!");
                    DonateCopyBtn.IsEnabled = false;
                    return;
                }
            }
            catch (OperationCanceledException) { return; }
            catch { /* tenta de novo */ }
        }
    }

    /// <summary>Para as prévias: a caixinha com uma chave de exemplo.</summary>
    internal void DemoDonate()
    {
        _cfg.DonationPixKey = "123e4567-e12b-12d1-a456-426655440000";
        _cfg.DonationName = "Launcher do Rafa";
        _cfg.DonationCity = "Sao Paulo";
        DonateBtn.IsVisible = true;
        OpenDonate();
    }
}
