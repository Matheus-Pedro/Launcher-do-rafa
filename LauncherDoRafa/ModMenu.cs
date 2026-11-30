using System.IO.Compression;
using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// JOGAR COM MOD MENU (modo história): o ScriptHook VI com o menu, ligado pelo Carregador do Rafa (mods/rafa-loader).
///
/// Onde fica cada coisa (a pasta do jogo é a que tem o game_scarlett_master.exe):
///   &lt;jogo&gt;\shvi\                       o ScriptHook VI e o menu, um só para todos os ports
///   &lt;jogo&gt;\d3dcompiler_47.dll            o carregador do Victory NVIDIA (ao lado do victory.exe)
///   &lt;jogo&gt;\RAZDA4A-XEN\d3dcompiler_47.dll o carregador do RAZDA4A XEN (ao lado do RAZDA4A_XEN.exe)
/// O carregador só age no port da pasta em que está, e só quando o port abre com LAUNCHERDORAFA_MODS=1 (o botão MOD
/// MENU) ou, sem a variável, com um shvi\mods.on (teste à mão; o launcher apaga ao instalar). O JOGAR normal abre sem
/// a variável e sem o mods.on: sem mods. O cool_fox e o sixmoon não mudam.
///
/// O pacote vem da release "modmenu-..." deste repositório (workflow "Mod menu"): LauncherDoRafa-ModMenu.zip.
/// </summary>
public static class ModMenu
{
    public const string ReleasePrefix = "modmenu-";
    public const string AssetName = "LauncherDoRafa-ModMenu.zip";
    public const string LoaderFile = "d3dcompiler_47.dll";
    public const string EnvVar = "LAUNCHERDORAFA_MODS";
    /// <summary>Um d3dcompiler_47.dll que já estava lá e não é o carregador: guardado com este nome (volta ao tirar).</summary>
    private const string OriginalBackup = "d3dcompiler_47.dll.antes-do-mod-menu";
    /// <summary>Texto que só o carregador tem (para não confundir com um d3dcompiler_47.dll de verdade).</summary>
    private static readonly byte[] LoaderMarker = Encoding.ASCII.GetBytes("Carregador do Rafa");

    /// <summary>Os ports em que o mod menu funciona (os que importam d3dcompiler_47.dll e mapeiam o jogo com LoadLibraryExW).</summary>
    public static bool Supported(string port) => port is "nvidia" or "amd";

    public static string ShviDir(string game) => Path.Combine(game, "shvi");

    /// <summary>Onde vai o carregador: ao lado do .exe do port.</summary>
    public static string? PortDir(string port, string game) => port switch
    {
        "nvidia" => game,
        "amd" => Xen.Dir(game),
        _ => null,
    };

    public static bool IsLoader(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024) return false;
            return File.ReadAllBytes(path).AsSpan().IndexOf(LoaderMarker) >= 0;
        }
        catch { return false; }
    }

    /// <summary>Tudo no lugar para esse port?</summary>
    public static bool Installed(string port, string game)
    {
        var dir = PortDir(port, game);
        var shvi = ShviDir(game);
        return dir is not null
            && File.Exists(Path.Combine(shvi, "shvi_core.dll"))
            && Directory.Exists(Path.Combine(shvi, "plugins")) && Directory.EnumerateFiles(Path.Combine(shvi, "plugins"), "*.asi").Any()
            && IsLoader(Path.Combine(dir, LoaderFile));
    }

    /// <summary>
    /// Baixa a release mais nova do mod menu e põe cada arquivo no lugar (o shvi na pasta do jogo, o carregador ao lado
    /// do .exe do port). Devolve a tag instalada.
    /// </summary>
    public static async Task<string> InstallAsync(Config cfg, string port, string game, IProgress<(long done, long total)>? progress, CancellationToken ct)
    {
        var dir = PortDir(port, game) ?? throw new InvalidOperationException("Este port não tem mod menu.");
        if (!Directory.Exists(dir)) throw new InvalidOperationException("Instale o port antes de ligar o mod menu.");
        var release = await GitHub.LatestWithPrefixAsync(cfg.LauncherOwner, cfg.LauncherRepo, ReleasePrefix, ct)
                      ?? throw new InvalidOperationException("O mod menu ainda não foi publicado.");
        var tag = GitHub.Str(release, "tag_name");
        var asset = GitHub.Assets(release).FirstOrDefault(a => a.Name.Equals(AssetName, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException("A release do mod menu está sem o pacote.");

        Directory.CreateDirectory(GitHub.PartialDir);
        var zip = Path.Combine(GitHub.PartialDir, AssetName);
        await GitHub.DownloadAsync(asset, zip, progress, ct);
        try
        {
            using var archive = ZipFile.OpenRead(zip);
            var shvi = ShviDir(game);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue; // pasta
                var rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                string? dest = null;
                if (rel.StartsWith("shvi" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    if (entry.Name.Equals("mods.on", StringComparison.OrdinalIgnoreCase)) continue; // o launcher liga pela variável
                    dest = Path.GetFullPath(Path.Combine(game, rel));
                    if (!dest.StartsWith(Path.GetFullPath(shvi) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                }
                else if (entry.Name.Equals(LoaderFile, StringComparison.OrdinalIgnoreCase))
                {
                    dest = Path.Combine(dir, LoaderFile);
                    // um d3dcompiler_47.dll de verdade que já estava lá: guarda (o carregador repassa para o do Windows)
                    if (File.Exists(dest) && !IsLoader(dest) && !File.Exists(Path.Combine(dir, OriginalBackup)))
                        File.Move(dest, Path.Combine(dir, OriginalBackup));
                }
                if (dest is null) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest, overwrite: true);
            }
            // um mods.on de um teste manual ligaria o carregador mesmo no JOGAR normal: quem decide é o launcher
            try { File.Delete(Path.Combine(shvi, "mods.on")); } catch { /* sem ele, tudo bem */ }
        }
        finally { try { File.Delete(zip); } catch { /* fica para a limpeza */ } }
        if (!Installed(port, game)) throw new InvalidOperationException("O pacote do mod menu veio incompleto.");
        return tag;
    }

    /// <summary>Tira o carregador do port (o shvi pode ficar: sem o carregador, nada dele é usado).</summary>
    public static void Uninstall(string port, string game)
    {
        var dir = PortDir(port, game);
        if (dir is null) return;
        var loader = Path.Combine(dir, LoaderFile);
        if (IsLoader(loader)) File.Delete(loader);
        var backup = Path.Combine(dir, OriginalBackup);
        if (File.Exists(backup) && !File.Exists(loader)) File.Move(backup, loader);
    }

    /// <summary>Liga o carregador para o próximo jogo aberto (o port herda as variáveis do launcher), ou tira a variável.</summary>
    public static void SetForNextLaunch(bool on) => Environment.SetEnvironmentVariable(EnvVar, on ? "1" : null);
}
