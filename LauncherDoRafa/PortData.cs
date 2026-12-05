namespace LauncherDoRafa;

/// <summary>
/// A pasta de dados do Victory, do sixmoon e do Donnie (saves, configurações, logs e o cache de shaders, que passa de 10 GB):
/// por padrão em %LOCALAPPDATA%\victory e \sixmoon, no disco do Windows. Os dois aceitam outra pasta pela variável
/// VICTORY_HOME / SIXMOON_HOME / DONNIE_HOME / DARNER_HOME (home() no play.rs de cada um). O launcher deixa escolher outra pasta (outro disco),
/// move o que já existe para lá e grava a variável:
/// - no próprio processo, para tudo o que o launcher abre (JOGAR, pré-compilar) e para o que ele mesmo lê;
/// - na conta do Windows (variável de usuário, como o README do sixmoon ensina com "setx"), para o port achar a pasta
///   mesmo aberto sem o launcher.
/// O RAZDA4A XEN não usa isso: os scripts dele já mandam cache e saves para a pasta dele, na pasta do jogo.
/// </summary>
public static class PortData
{
    /// <summary>
    /// "nvidia" (Victory), "sixmoon" ou "coolfox". O cool_fox não tem variável própria (VICTORY_DATA_DIR também valeria
    /// para o Victory e o XEN): a pasta dele fica só no launcher, que passa ao abrir (CoolFox.StartInfo).
    /// </summary>
    public static string? Variable(string port) => port switch { "sixmoon" => "SIXMOON_HOME", Donnie.Key => "DONNIE_HOME", Darner.Key => "DARNER_HOME", "coolfox" or "foxhound" or "vamd" or Donnie.AmdKey or JaxeNvidia.Key or "mandy" or "scarlett" or "revictory" or OldWolf.Key or Belobug.Key or Larp.Key or Larp.AmdKey or SandBar.Key or MiniVi.Key or Turing.Key or Leila.Key or "xmem" or Whiplash.AmdKey or Whiplash.NvidiaKey => null, _ => "VICTORY_HOME" };

    private static string FolderName(string port) => port switch { "sixmoon" => "sixmoon", Donnie.Key => Donnie.Folder, Darner.Key => Darner.Folder, "coolfox" => CoolFox.Folder, "foxhound" => Foxhound.Folder, _ => "victory" };

    /// <summary>
    /// A pasta padrão (%LOCALAPPDATA%\&lt;port&gt;). O Darner fica em %LOCALAPPDATA%\darner-ldr, não na \darner dele: sem
    /// DARNER_HOME, a primeira abertura dele leva a %LOCALAPPDATA%\victory do Victory NVIDIA embora (Darner.cs).
    /// </summary>
    public static string DefaultHome(string port) => port == Darner.Key ? Darner.DefaultHome :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName(port));

    public static string Home(string port) => port switch { "sixmoon" => Sixmoon.Home, Donnie.Key => Donnie.Home, Darner.Key => Darner.Home, "coolfox" => CoolFox.Home, "foxhound" => Foxhound.Home, _ => VictorySettings.Home };

    /// <summary>
    /// Variáveis a mais, junto com a do port. O sixmoon apaga as SIXMOON_* que não estão na lista KEPT do play.rs
    /// antes de abrir o jogo, e SIXMOON_HOME não está: as configurações e os logs iam para a pasta escolhida, mas os
    /// saves e o cache iam para %LOCALAPPDATA%\sixmoon (o jogo nunca via o save pronto nem o restaurado).
    /// SIXMOON_DATA_DIR e SIXMOON_CACHE_DIR estão na KEPT: com elas, saves e cache ficam na pasta escolhida. O Donnie é o
    /// sixmoon com outro nome: o mesmo, com DONNIE_DATA_DIR e DONNIE_CACHE_DIR.
    /// </summary>
    private static (string Name, string Value)[] ExtraVariables(string port, string home) => port switch
    {
        "sixmoon" => [("SIXMOON_DATA_DIR", Path.Combine(home, "data")), ("SIXMOON_CACHE_DIR", Path.Combine(home, "cache"))],
        Donnie.Key => [("DONNIE_DATA_DIR", Path.Combine(home, "data")), ("DONNIE_CACHE_DIR", Path.Combine(home, "cache"))],
        _ => [],
    };

    /// <summary>Ao abrir o launcher: a pasta escolhida antes vale para este processo (e o que ele abrir).</summary>
    public static void Apply(Settings settings)
    {
        foreach (var (port, dir) in settings.PortHomes)
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;
            if (port == "coolfox") CoolFox.HomeOverride = dir;
            else if (Variable(port) is { } v) Environment.SetEnvironmentVariable(v, dir);
            foreach (var (name, value) in ExtraVariables(port, dir)) Environment.SetEnvironmentVariable(name, value);
        }
    }

    /// <summary>
    /// A pasta que será usada ao escolher <paramref name="chosen"/>: uma "victory" ou "sixmoon" dentro dela
    /// (para não espalhar os arquivos do port no meio de outras coisas), a não ser que já seja ela.
    /// </summary>
    public static string TargetFor(string port, string chosen)
    {
        var full = Path.GetFullPath(chosen).TrimEnd('\\', '/');
        return Path.GetFileName(full).Equals(FolderName(port), StringComparison.OrdinalIgnoreCase)
            ? full : Path.Combine(full, FolderName(port));
    }

    /// <summary>
    /// Move a pasta de dados do port para <paramref name="target"/> e passa a usar ela.
    /// <paramref name="target"/> null = de volta ao padrão (%LOCALAPPDATA%).
    /// Lança InvalidOperationException com a explicação quando não dá (pasta dentro da outra, destino com coisas).
    /// </summary>
    public static async Task MoveAsync(Settings settings, string port, string? target,
        IProgress<(long Done, long Total)> progress, CancellationToken ct)
    {
        var from = Path.GetFullPath(Home(port)).TrimEnd('\\', '/');
        var to = Path.GetFullPath(target ?? DefaultHome(port)).TrimEnd('\\', '/');
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return;
        if (Inside(to, from) || Inside(from, to))
            throw new InvalidOperationException(Tr.T("Escolha uma pasta fora da pasta atual (e que não contenha ela)."));
        if (Directory.Exists(to) && Directory.EnumerateFileSystemEntries(to).Any() && Directory.Exists(from))
            throw new InvalidOperationException(Tr.T("Já tem arquivos nessa pasta. Escolha uma pasta vazia (ou outro lugar)."));

        if (Directory.Exists(from))
            await Task.Run(() => MoveTree(from, to, progress, ct), ct);
        Directory.CreateDirectory(to);

        // a escolha da pasta dos saves apontava para dentro da pasta antiga? acompanha
        foreach (var (p, d) in settings.SaveSourceDirs.ToList())
            if (d.Length > 0 && Inside(d, from)) settings.SaveSourceDirs[p] = to + d[from.Length..];

        var isDefault = target is null;
        if (isDefault) settings.PortHomes.Remove(port);
        else settings.PortHomes[port] = to;
        settings.Save();
        if (port == "coolfox") { CoolFox.HomeOverride = isDefault ? null : to; return; } // só no launcher
        Environment.SetEnvironmentVariable(Variable(port)!, isDefault ? null : to);
        var extra = ExtraVariables(port, to);
        foreach (var (name, value) in extra) Environment.SetEnvironmentVariable(name, isDefault ? null : value);
        if (OperatingSystem.IsWindows())
        {
            // a variável de usuário avisa todas as janelas do Windows: pode demorar uns segundos
            await Task.Run(() =>
            {
                try
                {
                    Environment.SetEnvironmentVariable(Variable(port)!, isDefault ? null : to, EnvironmentVariableTarget.User);
                    foreach (var (name, value) in extra) Environment.SetEnvironmentVariable(name, isDefault ? null : value, EnvironmentVariableTarget.User);
                }
                catch { /* sem elas: pelo launcher funciona igual */ }
            }, CancellationToken.None);
        }
    }

    /// <summary>
    /// Conserta quem já mudou a pasta do sixmoon antes desta versão: o jogo gravou os saves em
    /// %LOCALAPPDATA%\sixmoon\data (veja ExtraVariables), e o launcher agora manda ele usar a pasta escolhida. Para cada
    /// jogo (data\&lt;id&gt;) com saves lá: se a pasta escolhida não tem saves desse jogo, ou tem mais antigos, traz os de lá
    /// (guardando antes um backup do que estava na escolhida). Também grava as variáveis novas na conta do Windows.
    /// Devolve quantos jogos trouxe.
    /// </summary>
    public static int FixSixmoonStrays(Settings settings)
    {
        if (!settings.PortHomes.TryGetValue("sixmoon", out var home) || string.IsNullOrWhiteSpace(home)) return 0;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                foreach (var (name, value) in ExtraVariables("sixmoon", home))
                    if (Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User) != value)
                        Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.User);
            }
            catch { /* pelo launcher funciona igual */ }
        }
        var strayData = Path.Combine(DefaultHome("sixmoon"), "data");
        var data = Path.Combine(home, "data");
        if (!Directory.Exists(strayData) || Inside(strayData, home) || Inside(home, DefaultHome("sixmoon"))) return 0;
        var moved = 0;
        foreach (var stray in Directory.GetDirectories(strayData))
        {
            try
            {
                var straySaves = Path.Combine(stray, "saves");
                if (!Directory.Exists(straySaves) || !Directory.EnumerateFiles(straySaves, "*", SearchOption.AllDirectories).Any()) continue;
                var target = Path.Combine(data, Path.GetFileName(stray));
                var targetSaves = Path.Combine(target, "saves");
                if (Directory.Exists(targetSaves) && Directory.EnumerateFiles(targetSaves, "*", SearchOption.AllDirectories).Any())
                {
                    if (Newest(targetSaves) >= Newest(straySaves)) continue; // a da pasta escolhida é a mais nova: fica
                    var backups = settings.SaveBackupDir.Length > 0 ? settings.SaveBackupDir : SaveBackups.DefaultBackupDir;
                    SaveBackups.Create(target, backups, auto: false, label: "sixmoon antes de trazer da pasta padrão ");
                    Directory.Delete(target, recursive: true);
                }
                CopyDir(stray, target);
                Directory.Delete(stray, recursive: true);
                moved++;
            }
            catch { /* em uso ou sem permissão: fica para a próxima abertura */ }
        }
        return moved;
    }

    private static DateTime Newest(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine(to, Path.GetRelativePath(from, f)), overwrite: true);
    }

    /// <summary>Apaga o que está dentro da pasta do cache (o port monta de novo quando precisar).</summary>
    public static Task<long> ClearAsync(string dir) => Task.Run(() =>
    {
        long freed = 0;
        if (!Directory.Exists(dir)) return freed;
        foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
        {
            try { var len = f.Length; f.IsReadOnly = false; f.Delete(); freed += len; }
            catch { /* em uso: fica */ }
        }
        foreach (var d in Directory.GetDirectories(dir).OrderByDescending(d => d.Length))
        {
            try { Directory.Delete(d, recursive: true); } catch { /* sobrou algo em uso */ }
        }
        return freed;
    });

    private static bool Inside(string path, string dir)
    {
        var p = Path.GetFullPath(path).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        var d = Path.GetFullPath(dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        return p.StartsWith(d, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Mesmo disco: só renomeia (na hora). Outro disco: copia arquivo por arquivo (com o andamento) e só apaga a
    /// pasta antiga depois que tudo foi copiado; se der erro no meio, a antiga fica inteira e a cópia pela metade é apagada.
    /// </summary>
    private static void MoveTree(string from, string to, IProgress<(long, long)> progress, CancellationToken ct)
    {
        if (string.Equals(Path.GetPathRoot(from), Path.GetPathRoot(to), StringComparison.OrdinalIgnoreCase) && !Directory.Exists(to))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            Directory.Move(from, to);
            return;
        }
        var files = new DirectoryInfo(from).GetFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true });
        var total = files.Sum(f => f.Length);
        var free = new DriveInfo(Path.GetPathRoot(to)!).AvailableFreeSpace;
        if (free < total + (256L << 20))
            throw new InvalidOperationException(Tr.F("Não cabe: precisa de {0} GB livres nesse disco.",
                ((total + (256L << 20)) / 1073741824.0).ToString("0.0", Tr.Culture)));
        var createdTo = !Directory.Exists(to);
        long done = 0;
        try
        {
            foreach (var f in files)
            {
                ct.ThrowIfCancellationRequested();
                var dest = Path.Combine(to, Path.GetRelativePath(from, f.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                f.CopyTo(dest, overwrite: true);
                done += f.Length;
                progress.Report((done, total));
            }
            foreach (var d in new DirectoryInfo(from).GetDirectories("*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d.FullName)));
        }
        catch
        {
            if (createdTo) try { Directory.Delete(to, recursive: true); } catch { /* ignora */ }
            throw;
        }
        try { Directory.Delete(from, recursive: true); } catch { /* algo em uso: a cópia já vale; sobra lixo na antiga */ }
    }
}
