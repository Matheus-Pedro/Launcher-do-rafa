namespace LauncherDoRafa;

/// <summary>
/// Acha a pasta do build: a que tem o game_scarlett_master.exe (o seu próprio dump do jogo).
/// O launcher não fornece esse arquivo, só procura por ele.
/// </summary>
public static class GameLocator
{
    public static bool LooksLikeGameFolder(Config cfg, string path) =>
        cfg.GameExeNames.Count == 0 || cfg.GameExeNames.Any(n => File.Exists(Path.Combine(path, n)));

    /// <summary>
    /// Arquivos do próprio jogo que ficam ao lado do game_scarlett_master.exe no dump e que nenhum port traz: as DLLs
    /// (sem elas o port para com "the title's own DLLs are missing") e os 4 arquivos de dados .rpf (sem eles o Victory
    /// para com "N of the game's archives are not beside ...: data.rpf; packs.rpf; script.rpf; shaders.rpf").
    /// </summary>
    public static readonly string[] RequiredFiles =
        ["XboxBvhBuilder.dll", "amd_fidelityfx_loader_xbox.dll", "libHttpClient.GDK.dll", "Bink2Scarlett.dll",
         "data.rpf", "packs.rpf", "script.rpf", "shaders.rpf"];

    /// <summary>As DLLs do jogo que faltam na pasta (vazio = está completa, ou nem é a pasta do jogo).</summary>
    public static List<string> MissingFiles(Config cfg, string path) =>
        !LooksLikeGameFolder(cfg, path) || cfg.GameExeNames.Count == 0 ? []
        : RequiredFiles.Where(f => !File.Exists(Path.Combine(path, f))).ToList();

    /// <summary>A pasta é a do RAZDA4A XEN (a que o launcher instala dentro da pasta do jogo), e não o jogo.</summary>
    public static bool IsPortFolder(string path) =>
        Path.GetFileName(Path.GetFullPath(path).TrimEnd('\\', '/')).Equals(Xen.Folder, StringComparison.OrdinalIgnoreCase)
        || File.Exists(Path.Combine(path, Xen.RuntimeExe));

    /// <summary>
    /// Corrige uma escolha comum: a pasta do XEN (às vezes com uma cópia do game_scarlett_master.exe dentro, sem o
    /// resto do dump). Se a pasta de cima tem o jogo, devolve ela; senão, a própria pasta.
    /// </summary>
    public static string FixPortFolder(Config cfg, string path)
    {
        if (!IsPortFolder(path)) return path;
        var parent = Path.GetDirectoryName(Path.GetFullPath(path).TrimEnd('\\', '/'));
        return parent is not null && LooksLikeGameFolder(cfg, parent) ? parent : path;
    }

    /// <summary>
    /// A pasta parece ser o código-fonte de um port baixado do GitHub ("Download ZIP": VIctory-main etc.),
    /// e não o dump: tem Cargo.toml e a pasta crates.
    /// </summary>
    public static bool LooksLikeSourceCode(string path) =>
        File.Exists(Path.Combine(path, "Cargo.toml")) && Directory.Exists(Path.Combine(path, "crates"));

    /// <summary>
    /// Se a pasta escolhida não é a do build, procura até 2 níveis abaixo dela
    /// (ex.: escolheu "F:\" e o build está em "F:\GTA6.Xbox.v1.0.2.1").
    /// </summary>
    public static string? FindBelow(Config cfg, string path, int depth = 2)
    {
        if (cfg.GameExeNames.Count == 0) return null;
        if (LooksLikeGameFolder(cfg, path)) return path;
        if (depth <= 0) return null;
        foreach (var dir in SafeDirs(path))
        {
            var found = FindBelow(cfg, dir, depth - 1);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>Procura nas raízes dos discos e em pastas comuns de jogos (rápido: só 1-2 níveis).</summary>
    public static string? Detect(Config cfg)
    {
        if (!OperatingSystem.IsWindows() || cfg.GameExeNames.Count == 0) return null;

        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady))
        {
            var root = drive.RootDirectory.FullName;
            foreach (var dir in SafeDirs(root))
            {
                var name = Path.GetFileName(dir);
                if (name.Equals("Windows", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("$", StringComparison.Ordinal) ||
                    name.Equals("ProgramData", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Users", StringComparison.OrdinalIgnoreCase)) continue;

                if (LooksLikeGameFolder(cfg, dir)) return dir;
                // Games\<build>, Jogos\<build>, XboxGames\<build> ...
                if (name is "Games" or "Jogos" or "XboxGames" or "Program Files" or "Program Files (x86)")
                    foreach (var sub in SafeDirs(dir))
                        if (LooksLikeGameFolder(cfg, sub)) return sub;
            }
        }
        return null;
    }

    private static IEnumerable<string> SafeDirs(string path)
    {
        try { return Directory.GetDirectories(path); }
        catch { return []; }
    }
}
