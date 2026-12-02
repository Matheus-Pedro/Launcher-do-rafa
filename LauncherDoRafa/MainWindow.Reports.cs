using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Net.Http.Json;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>
/// A aba PROBLEMAS COMUNS da página Reports: os problemas mais comuns de cada port (o /problemas do servidor: juntos, anônimos, 7 dias). Só
/// lê quando a pessoa abre a tela, com o launcher na frente: nada roda enquanto o jogo está aberto.
/// </summary>
public partial class MainWindow
{
    private string _reportsPort = "nvidia";
    private int _reportsLoad;

    /// <summary>A aba PROBLEMAS COMUNS (carrega quando a pessoa abre a aba).</summary>
    private void OpenCommonProblems()
    {
        _reportsPort = PortKey;
        BuildReportsPorts();
        _ = LoadReportsAsync();
    }

    private void BuildReportsPorts()
    {
        ReportsPorts.Children.Clear();
        foreach (var port in AllPorts)
        {
            var info = InfoOf(port);
            var on = port == _reportsPort;
            var b = new Button
            {
                Classes = { "ghost" }, Padding = new Thickness(11, 5), FontSize = 11, Margin = new Thickness(0, 0, 6, 6),
                Content = new TextBlock { Text = info.Name },
                Background = new SolidColorBrush(Color.Parse(on ? "#55FF2A6D" : "#14FFFFFF")),
                BorderBrush = new SolidColorBrush(Color.Parse(on ? "#FF2A6D" : "#33FFFFFF")),
            };
            b.Click += (_, _) => { _reportsPort = port; BuildReportsPorts(); _ = LoadReportsAsync(); };
            ReportsPorts.Children.Add(b);
        }
    }

    private static TextBlock Line(string text, double size, string color, FontWeight weight = FontWeight.Normal) => new()
    {
        Text = text, FontSize = size, Foreground = new SolidColorBrush(Color.Parse(color)), FontWeight = weight, TextWrapping = TextWrapping.Wrap,
    };

    private static string Tops(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var list) && list.GetArrayLength() > 0
            ? string.Join(" · ", list.EnumerateArray().Select(x => $"{x.GetProperty("name").GetString()} ({x.GetProperty("count").GetInt32()})"))
            : "?";

    private async Task LoadReportsAsync()
    {
        var load = ++_reportsLoad;
        var port = _reportsPort;
        ReportsTitle.Text = T("RELATÓRIOS") + " · " + InfoOf(port).Name.ToUpperInvariant();
        ReportsList.Children.Clear();
        ReportsNote.Text = T("Carregando…");
        if (!Online.Enabled(_cfg)) { ReportsNote.Text = T("Sem o servidor do launcher: não dá para ver os relatórios."); return; }
        try
        {
            using var doc = await GitHub.Http.GetFromJsonAsync<JsonDocument>($"{_cfg.OnlineUrl.TrimEnd('/')}/problemas?port={port}&days=7", _cts.Token);
            if (load != _reportsLoad || doc is null) return;
            RenderReports(doc.RootElement);
        }
        catch (OperationCanceledException) { }
        catch
        {
            if (load == _reportsLoad) ReportsNote.Text = T("Não deu para carregar os relatórios agora.");
        }
    }

    /// <summary>Para as prévias: a tela com um /problemas de exemplo.</summary>
    internal void DemoReports(string json)
    {
        _reportsPort = "nvidia";
        ReportsOverlay.IsVisible = true;
        ShowReportsTab("common");
        BuildReportsPorts();
        ReportsTitle.Text = T("RELATÓRIOS") + " · " + InfoOf("nvidia").Name.ToUpperInvariant();
        ReportsList.Children.Clear();
        using var doc = JsonDocument.Parse(json);
        RenderReports(doc.RootElement);
    }

    private void RenderReports(JsonElement root)
    {
        {
            var totals = root.GetProperty("totals");
            int sessions = totals.TryGetProperty("sessions", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt32() : 0;
            int failed = totals.TryGetProperty("failed", out var f) && f.ValueKind == JsonValueKind.Number ? f.GetInt32() : 0;
            int pcs = totals.TryGetProperty("pcs", out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : 0;
            ReportsNote.Text = F("{0} partidas em {1} PCs nos últimos 7 dias · {2}% caíram ou não abriram.",
                sessions.ToString("N0", Tr.Culture), pcs.ToString("N0", Tr.Culture), sessions > 0 ? Math.Round(100.0 * failed / sessions) : 0);
            var issues = root.GetProperty("issues");
            if (issues.GetArrayLength() == 0)
            {
                ReportsList.Children.Add(Line(T("Nenhum problema relatado nesse port nos últimos 7 dias."), 12.5, "#3DDC97", FontWeight.SemiBold));
                return;
            }
            foreach (var i in issues.EnumerateArray())
            {
                var known = i.TryGetProperty("known", out var k) && k.ValueKind == JsonValueKind.String && k.GetString() is { Length: > 0 };
                var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                head.Children.Add(Line(T(i.GetProperty("kind").GetString() ?? "") + (known ? "  ·  " + T("conhecido, com solução") : ""), 12, known ? "#3DDC97" : "#FF9AA5", FontWeight.Bold));
                var count = Line(F("{0} vezes · {1} PCs", i.GetProperty("count").GetInt32(), i.GetProperty("pcs").GetInt32()), 11, "#CCFFFFFF", FontWeight.SemiBold);
                Grid.SetColumn(count, 1);
                head.Children.Add(count);
                var body = new StackPanel { Spacing = 3 };
                body.Children.Add(head);
                if (i.GetProperty("line").GetString() is { Length: > 0 } line)
                    body.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Color.Parse("#40000000")), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 4),
                        Child = new TextBlock { Text = line, FontFamily = new FontFamily("Consolas,Menlo,monospace"), FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#E6FFFFFF")), TextWrapping = TextWrapping.Wrap },
                    });
                body.Children.Add(Line(T("Placas") + ": " + Tops(i, "gpus"), 10.5, "#A6FFFFFF"));
                body.Children.Add(Line(T("Drivers") + ": " + Tops(i, "drivers") + "   ·   " + T("Versões") + ": " + Tops(i, "versions"), 10.5, "#A6FFFFFF"));
                ReportsList.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.Parse("#D90D0619")), BorderBrush = new SolidColorBrush(Color.Parse("#26FFFFFF")),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10), Child = body,
                });
            }
        }
    }
}
