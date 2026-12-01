using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Abrir um port sem janela preta, com o que ele escreve num arquivo (o TERMINAL da página do port lê esse arquivo).
///
/// Pelo cmd.exe escondido, com a saída redirecionada para o arquivo ("&gt; log 2&gt;&amp;1"), e não por um pipe do launcher:
/// assim o port continua escrevendo mesmo se o launcher fechar (num pipe quebrado, os programas em Rust caem ao
/// escrever). A entrada vem do NUL: um "Press any key" ou um "pause" não fica esperando para sempre numa janela que
/// ninguém vê. O código de saída do cmd é o do port.
/// </summary>
public static class HiddenRun
{
    public static ProcessStartInfo ToFile(ProcessStartInfo psi, string log)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        string inner;
        if (Path.GetFileName(psi.FileName).Equals("cmd.exe", StringComparison.OrdinalIgnoreCase))
        {
            // um .bat já montado como /c ""<bat>" <args>": o que está entre as aspas de fora
            var a = psi.Arguments.Trim();
            int i = a.IndexOf('"'), j = a.LastIndexOf('"');
            inner = i >= 0 && j > i ? a[(i + 1)..j] : a.StartsWith("/c ", StringComparison.OrdinalIgnoreCase) ? a[3..] : a;
        }
        else
            inner = Quote(psi.FileName) + (psi.ArgumentList.Count > 0 ? " " + string.Join(' ', psi.ArgumentList.Select(Quote))
                                           : psi.Arguments.Length > 0 ? " " + psi.Arguments : "");
        var w = new ProcessStartInfo("cmd.exe")
        {
            Arguments = $"/d /s /c \"{inner} < NUL > {Quote(log)} 2>&1\"",
            WorkingDirectory = psi.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        // as variáveis do port (as limpas pelo PortEnv, as do CONFIGURAR e as extras), não as do launcher
        w.Environment.Clear();
        foreach (var (k, v) in psi.Environment) w.Environment[k] = v;
        return w;
    }

    /// <summary>Um argumento entre aspas (as aspas de dentro com barra, como os programas do Windows leem).</summary>
    public static string Quote(string a) => "\"" + a.Replace("\"", "\\\"") + "\"";

    /// <summary>
    /// Para os scripts PowerShell dos ports (VIctory AMD, mandy): troca o Start-Process deles, só nesta execução, por
    /// um que abre o programa no mesmo console escondido (-NoNewWindow) com a saída nos arquivos do launcher. Sem isso
    /// o jogo abriria a janela preta dele. filesFor: o nome do programa → (saída, erros), ou null para deixar como está.
    /// </summary>
    public static string PowerShellStartProcessOverride(params (string Like, string Out, string Err)[] rules)
    {
        static string Q(string v) => "'" + v.Replace("'", "''") + "'";
        var cases = string.Concat(rules.Select(r =>
            $"if ($n -like {Q(r.Like)}) {{ Microsoft.PowerShell.Management\\Start-Process @args -NoNewWindow -RedirectStandardOutput {Q(r.Out)} -RedirectStandardError {Q(r.Err)}; return }} "));
        // quem já pediu o mesmo console ou já redireciona a saída: fica como está (parâmetro repetido daria erro)
        return "function Start-Process { $i = [array]::IndexOf($args, '-FilePath'); $n = if ($i -ge 0) { [IO.Path]::GetFileName([string]$args[$i + 1]) } else { '' }; " +
               "if ($args -contains '-NoNewWindow' -or $args -contains '-RedirectStandardOutput') { $n = '' }; " +
               cases + "Microsoft.PowerShell.Management\\Start-Process @args }; ";
    }
}
