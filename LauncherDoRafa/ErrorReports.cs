using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>Um relatório de erro: o que aconteceu, com qual port e, se tiver, o log dele.</summary>
/// <param name="Kind">Título curto ("O jogo fechou sozinho", "Erro no launcher"...).</param>
/// <param name="Message">O que aconteceu, em uma ou poucas linhas.</param>
/// <param name="Port">Port e versão ("Victory NVIDIA v2026.11.29.01"). Vazio = não se aplica.</param>
/// <param name="LogFile">O log para anexar (só o fim dele vai). null = sem log.</param>
/// <param name="Signature">O que identifica "o mesmo erro" (para não mandar o mesmo várias vezes no dia).</param>
public sealed record ErrorReport(string Kind, string Message, string Port = "", string? LogFile = null, string? Signature = null);

/// <summary>
/// Manda os erros (o launcher que deu erro ou caiu, o jogo que não abriu ou fechou sozinho) para o canal de
/// erros no Discord da comunidade, por um webhook, com o fim do log do port. Ajuda a ver o que está quebrando sem
/// depender de cada um mandar o log na mão.
///
/// Privacidade: o nome do usuário do Windows e o nome do PC saem dos caminhos e do log antes de enviar; vai só o
/// fim do log (o que mostra o erro), a placa, a memória e a versão do Windows. Dá para desligar em PASTAS.
/// Sem spam: o mesmo erro vai uma vez por dia, e no máximo 6 relatórios por dia em cada PC.
/// </summary>
public static class ErrorReports
{
    private const int MaxPerDay = 6;
    /// <summary>Quanto do fim do log vai (o Discord aceita até 8 MB por mensagem sem impulso; sobra folga).</summary>
    private const int LogTailBytes = 1_500_000;

    /// <summary>Onde o launcher guarda um erro que o derrubou, para mandar quando abrir de novo.</summary>
    public static string PendingCrashFile => Path.Combine(Settings.Dir, "erro-pendente.txt");

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>
    /// Manda o relatório (em segundo plano; nunca joga erro). true = foi. Não manda se a pessoa desligou, se não
    /// tem webhook configurado, se o mesmo erro já foi hoje ou se já foram muitos hoje.
    /// </summary>
    public static async Task<bool> SendAsync(Settings settings, Config cfg, ErrorReport report)
    {
        try
        {
            if (!settings.SendErrorReports || string.IsNullOrWhiteSpace(cfg.ErrorWebhook)) return false;
            if (!cfg.ErrorWebhook.StartsWith("https://discord.com/api/webhooks/", StringComparison.OrdinalIgnoreCase)) return false;

            var now = DateTimeOffset.UtcNow;
            var sig = Hash(report.Signature ?? report.Kind + "|" + report.Message + "|" + report.Port);
            lock (settings.ErrorReportsSent)
            {
                foreach (var old in settings.ErrorReportsSent.Where(p => now - p.Value > TimeSpan.FromDays(1)).Select(p => p.Key).ToList())
                    settings.ErrorReportsSent.Remove(old);
                if (settings.ErrorReportsSent.ContainsKey(sig) || settings.ErrorReportsSent.Count >= MaxPerDay) return false;
                settings.ErrorReportsSent[sig] = now; // marca antes: dois erros iguais ao mesmo tempo não vão os dois
            }
            settings.Save();

            using var form = new MultipartFormDataContent();
            var payload = new
            {
                username = "Launcher do Rafa",
                content = Clip(Redact(Text(report)), 1990),
                allowed_mentions = new { parse = Array.Empty<string>() }, // um log com "@everyone" não chama ninguém
            };
            form.Add(new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"), "payload_json");
            if (report.LogFile is { } log && File.Exists(log) && Tail(log) is { Length: > 0 } tail)
            {
                var file = new ByteArrayContent(Encoding.UTF8.GetBytes(Redact(tail)));
                file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                form.Add(file, "files[0]", Path.GetFileNameWithoutExtension(log) + ".txt");
            }
            using var resp = await Http.PostAsync(cfg.ErrorWebhook, form);
            return resp.IsSuccessStatusCode;
        }
        catch { return false; } // sem internet, Discord fora: não atrapalha nada
    }

    /// <summary>A mensagem: o que foi, o port, o PC (sem nada que identifique a pessoa) e um código do PC para agrupar.</summary>
    private static string Text(ErrorReport r)
    {
        var sb = new StringBuilder();
        sb.Append("**💥 ").Append(r.Kind).Append("**  ·  Launcher v").Append(AppInfo.Version.ToString(3)).Append('\n');
        if (r.Port.Length > 0) sb.Append("**Port:** ").Append(r.Port).Append('\n');
        var gpu = GpuInfo.Current;
        if (gpu.Length > 0)
        {
            sb.Append("**Placa:** ").Append(gpu);
            if (GpuInfo.VideoMemory > 0) sb.Append($" · {GpuInfo.VideoMemory / (1UL << 30)} GB de vídeo");
            sb.Append('\n');
        }
        var ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        sb.Append("**PC:** ").Append(Environment.OSVersion.VersionString);
        if (ram > 0) sb.Append($" · {Math.Round(ram / (double)(1L << 30))} GB de RAM");
        sb.Append(" · id ").Append(Hash(Environment.MachineName + "|" + Environment.UserName)[..8]).Append('\n');
        sb.Append("```\n").Append(Clip(r.Message.Replace("```", "'''"), 1200)).Append("\n```");
        return sb.ToString();
    }

    /// <summary>Tira o nome do usuário e do PC (aparecem nos caminhos: C:\Users\&lt;nome&gt;\...).</summary>
    public static string Redact(string text)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length > 3) text = text.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        foreach (var name in new[] { Environment.UserName, Environment.MachineName })
            if (name.Length >= 3)
                text = System.Text.RegularExpressions.Regex.Replace(text, $@"(?<![\p{{L}}\p{{N}}]){System.Text.RegularExpressions.Regex.Escape(name)}(?![\p{{L}}\p{{N}}])",
                    "<oculto>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return text;
    }

    /// <summary>O fim do log (o erro fica no fim), começando numa linha inteira. O jogo pode estar escrevendo nele.</summary>
    private static string Tail(string path)
    {
        try
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var start = Math.Max(0, s.Length - LogTailBytes);
            s.Seek(start, SeekOrigin.Begin);
            using var r = new StreamReader(s, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var text = r.ReadToEnd();
            if (start > 0 && text.IndexOf('\n') is var nl and >= 0) text = $"[... começo do log cortado ...]\n{text[(nl + 1)..]}";
            return text;
        }
        catch { return ""; }
    }

    // ------------------------------------------------------------------ logs dos ports

    /// <summary>O log mais novo de uma pasta de logs (*.log ou *.txt). null = não tem.</summary>
    public static string? NewestLog(string? dir)
    {
        try
        {
            if (dir is null || !Directory.Exists(dir)) return null;
            return new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.TopDirectoryOnly)
                .Where(f => f.Extension.Equals(".log", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;
        }
        catch { return null; }
    }

    /// <summary>
    /// O jeito como os ports da família do Victory (Rust) caem: "panicked at", "memory allocation of N bytes failed",
    /// exceção do Windows (0xC0000005...), breakpoint (0x80000003). Devolve a linha do erro, ou null se o log não mostra queda.
    /// </summary>
    public static string? CrashLine(string path)
    {
        var tail = Tail(path);
        if (tail.Length == 0) return null;
        string[] marks = ["panicked at", "memory allocation of", "stack overflow", "exception_access_violation", "0xc0000005",
                          "0x80000003", "0xc0000409", "fatal error", "unhandled exception"];
        var lines = tail.Replace("\r", "").Split('\n');
        for (var i = lines.Length - 1; i >= 0 && i >= lines.Length - 400; i--)
        {
            var low = lines[i].ToLowerInvariant();
            if (marks.Any(low.Contains)) return lines[i].Trim();
        }
        return null;
    }

    private static string Clip(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
}
