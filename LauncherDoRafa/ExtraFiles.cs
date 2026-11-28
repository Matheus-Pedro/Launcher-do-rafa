using System.Reflection;

namespace LauncherDoRafa;

/// <summary>
/// Arquivos extras embutidos no launcher (tudo que estiver na pasta "Extras" na hora do build).
/// Ao rodar, copia para a pasta do jogo (junto do Victory) os que ainda não existem lá.
/// </summary>
public static class ExtraFiles
{
    private const string Prefix = "Extras/";

    /// <summary>Tudo que está embutido da pasta Extras (caminhos relativos, ex.: "arquivo.exe", "sub/pasta/x.dll").</summary>
    public static IReadOnlyList<(string Resource, string RelPath)> Embedded { get; } =
        Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Select(r => (Resource: r, Norm: r.Replace('\\', '/')))
            .Where(x => x.Norm.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            .Select(x => (x.Resource, RelPath: x.Norm[Prefix.Length..]))
            .ToList();

    /// <summary>Os que são copiados para a pasta do jogo (.torrent e magnet.txt não: esses viram download).</summary>
    public static IReadOnlyList<(string Resource, string RelPath)> All { get; } =
        Embedded.Where(f => !TorrentDownloads.IsTorrentRecipe(f.RelPath)).ToList();

    /// <summary>Quais extras ainda não estão na pasta.</summary>
    public static List<(string Resource, string RelPath)> Missing(string gameDir) =>
        All.Where(f => !File.Exists(Path.Combine(gameDir, f.RelPath))).ToList();

    /// <summary>Copia para a pasta os extras que faltam. Retorna quantos foram copiados.</summary>
    public static int EnsureInstalled(string gameDir)
    {
        var missing = Missing(gameDir);
        if (missing.Count == 0) return 0;

        var asm = Assembly.GetExecutingAssembly();
        foreach (var (resource, relPath) in missing)
        {
            var target = Path.Combine(gameDir, relPath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);

            // grava num temporário ao lado e renomeia no fim: se der erro no meio, não fica arquivo pela metade
            var tmp = target + ".victory_tmp";
            try
            {
                using (var src = asm.GetManifestResourceStream(resource)
                                 ?? throw new IOException($"Recurso embutido não encontrado: {relPath}"))
                using (var dst = File.Create(tmp))
                    src.CopyTo(dst, 1 << 20);
                File.Move(tmp, target, overwrite: true);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignora */ }
            }
        }
        return missing.Count;
    }
}
