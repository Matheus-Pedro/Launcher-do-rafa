using System.Text;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>
/// O progresso da preparação dos shaders lido de um arquivo que um port escreve enquanto prepara (o prepare.log do
/// foxhound; o que o script do mandy escreve no JOGAR). As linhas são as do Victory: "N shaders in the cache",
/// "N pipelines known ...; M to make", "N of M, S s" e "N made in S s".
/// </summary>
public static class PrepLog
{
    /// <summary>Etapa 1 = traduzir os shaders, 2 = montar os pipelines. Total 0 = ainda não se sabe. Ended = acabou.</summary>
    public sealed record Progress(int Step, long Done, long Total, bool Ended = false);

    private static readonly Regex ShadersFile = new(@"^(\d+) shaders in the cache, file \d+ of \d+ \(\d+ %, (\d+) % of bytes\)");
    private static readonly Regex ShadersAt = new(@"^(\d+) shaders in the cache");
    private static readonly Regex PipesAt = new(@"^(\d+) of (\d+), ");
    private static readonly Regex PipesStart = new(@"^(\d+) pipelines known.*?; (\d+) to make");
    private static readonly Regex PipesEnd = new(@"^(\d+) made in ");

    /// <summary>Onde a preparação está, pelo arquivo escrito desde "since". null = nada desta preparação ainda.</summary>
    public static Progress? Read(string path, DateTime since, long shaderTotalGuess)
    {
        try
        {
            if (!File.Exists(path) || File.GetLastWriteTime(path) < since.AddSeconds(-5)) return null;
            return Parse(ReadTail(path), shaderTotalGuess);
        }
        catch { return null; }
    }

    /// <summary>O fim do arquivo (o log da tradução tem milhares de linhas), respeitando UTF-16 (Tee-Object do PowerShell 5).</summary>
    private static string ReadTail(string path)
    {
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var head = new byte[2];
        var unicode = f.Read(head, 0, 2) == 2 && head[0] == 0xFF && head[1] == 0xFE;
        var start = Math.Max(unicode ? 2 : 0, f.Length - 65536);
        if (unicode && (start & 1) == 1) start++;
        f.Seek(start, SeekOrigin.Begin);
        using var r = new StreamReader(f, unicode ? Encoding.Unicode : Encoding.UTF8, detectEncodingFromByteOrderMarks: !unicode);
        return r.ReadToEnd();
    }

    public static Progress? Parse(string text, long shaderTotalGuess)
    {
        foreach (var raw in text.Split('\n').Reverse())
        {
            var line = raw.Trim();
            Match m;
            if ((m = PipesEnd.Match(line)).Success) return new(2, 1, 1, Ended: true);
            if ((m = PipesAt.Match(line)).Success) return new(2, long.Parse(m.Groups[1].Value), long.Parse(m.Groups[2].Value));
            if ((m = PipesStart.Match(line)).Success) return new(2, 0, long.Parse(m.Groups[2].Value));
            if (line.StartsWith("> victory.exe warm", StringComparison.Ordinal) || line.StartsWith("Precompiling the pipelines", StringComparison.Ordinal)
                || line.StartsWith("Precompiling every", StringComparison.Ordinal) // o play-nvidia.ps1 do jaxe NVIDIA (o completo)
                || line.StartsWith("Step 2/2", StringComparison.Ordinal)) // o .cmd do jaxe.ps1 / donnie.ps1 (VIctory AMD, Donnie AMD)
                return new(2, 0, 0);
            if ((m = ShadersFile.Match(line)).Success) return new(1, long.Parse(m.Groups[2].Value), 100);
            if ((m = ShadersAt.Match(line)).Success)
            {
                var done = long.Parse(m.Groups[1].Value);
                return new(1, done, Math.Max(shaderTotalGuess, done));
            }
            if (line.StartsWith("> victory.exe shaders", StringComparison.Ordinal) || line.StartsWith("Precompiling shaders", StringComparison.Ordinal)
                || line.StartsWith("Step 1/2", StringComparison.Ordinal))
                return new(1, 0, 0);
        }
        return null;
    }
}
