using System.Reflection;
using System.Text;

namespace LauncherDoRafa;

/// <summary>Uma versão no NOVIDADES.md: o título e as mudanças (uma por linha).</summary>
public sealed record ChangelogSection(string Title, Version? Version, List<string> Items);

/// <summary>
/// O NOVIDADES.md (na raiz do repositório) vai dentro do .exe. A seção "## Próxima versão" é a desta compilação
/// (o publicar.cmd só troca o título pelo número depois de compilar); as outras têm "## v3.0.19 · data".
/// </summary>
public static class Changelog
{
    public const string NextTitle = "Próxima versão";

    public static List<ChangelogSection> All()
    {
        var list = new List<ChangelogSection>();
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("NOVIDADES.md");
            if (s is null) return list;
            using var r = new StreamReader(s, Encoding.UTF8);
            ChangelogSection? cur = null;
            var inComment = false;
            while (r.ReadLine() is { } raw)
            {
                var line = raw.Trim();
                if (line.StartsWith("<!--")) inComment = true;
                if (inComment) { if (line.EndsWith("-->")) inComment = false; continue; }
                if (line.StartsWith("## "))
                {
                    var title = line[3..].Trim();
                    Version? v = null;
                    if (title.Equals(NextTitle, StringComparison.OrdinalIgnoreCase)) v = Current;
                    else if (title.TrimStart('v', 'V').Split(' ', '·')[0] is var num && Version.TryParse(num, out var parsed)) v = parsed;
                    cur = new ChangelogSection(v == Current && title.Equals(NextTitle, StringComparison.OrdinalIgnoreCase) ? $"v{Current.ToString(3)}" : title, v, []);
                    list.Add(cur);
                }
                else if (cur is not null && line.StartsWith("- ")) cur.Items.Add(line[2..].Trim());
            }
        }
        catch { /* sem novidades: tudo bem */ }
        return list.Where(x => x.Items.Count > 0).ToList();
    }

    public static Version Current => Normalize(AppInfo.Version);

    public static Version Normalize(Version v) => new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));

    /// <summary>As versões depois de <paramref name="lastSeen"/> até esta (a mais nova primeiro).</summary>
    public static List<ChangelogSection> Since(Version lastSeen) =>
        All().Where(x => x.Version is { } v && Normalize(v) > Normalize(lastSeen) && Normalize(v) <= Current)
             .OrderByDescending(x => x.Version).ToList();
}
