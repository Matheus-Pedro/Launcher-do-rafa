using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>Um disco do PC para a tela de instalação.</summary>
public sealed record DriveChoice(string Root, string Label, long Free, long Total, bool IsSystem);

/// <summary>
/// "Instalar" o Launcher do Rafa numa pasta escolhida (de preferência num disco com espaço): tudo o que é dele e
/// dos ports fica junto em &lt;pasta&gt;:
///   LauncherDoRafa.exe      o próprio launcher (copiado de onde a pessoa baixou)
///   victory\  sixmoon\  donnie\  darner\   os dados dos ports (saves, configurações, logs e o cache de shaders, o que pesa)
///   Backups de saves\       os zips do botão de backup
/// Os dados dos ports vão pela mesma mudança do PASTAS (PortData: VICTORY_HOME / SIXMOON_HOME / DONNIE_HOME / DARNER_HOME). O RAZDA4A XEN fica
/// na pasta do jogo, como sempre. As preferências continuam em %APPDATA%\LauncherDoRafa (são pequenas e é onde o
/// launcher procura ao abrir).
/// </summary>
public static class Installer
{
    public const string ExeName = "LauncherDoRafa.exe";
    public const string FolderName = "Launcher do Rafa";
    /// <summary>Passado para o launcher novo, com o caminho do antigo: ele apaga o antigo depois que este fechar.</summary>
    public const string InstalledFromArg = "--installed-from";

    public static List<DriveChoice> Drives()
    {
        var system = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "";
        var list = new List<DriveChoice>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType is not DriveType.Fixed || !d.IsReady) continue;
                list.Add(new DriveChoice(d.RootDirectory.FullName, d.VolumeLabel, d.AvailableFreeSpace, d.TotalSize,
                    system.Length > 0 && d.RootDirectory.FullName.Equals(system, StringComparison.OrdinalIgnoreCase)));
            }
            catch { /* disco que não responde: fica de fora */ }
        }
        return list.OrderBy(d => d.Root, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Sugestão: o disco com mais espaço livre (o do Windows só se não tiver outro com folga).</summary>
    public static string Suggested()
    {
        var drives = Drives();
        var best = drives.Where(d => !d.IsSystem && d.Free > (30L << 30)).OrderByDescending(d => d.Free).FirstOrDefault()
                   ?? drives.OrderByDescending(d => d.Free).FirstOrDefault();
        return Path.Combine(best?.Root ?? Path.GetPathRoot(AppContext.BaseDirectory) ?? "C:\\", FolderName);
    }

    /// <summary>Uma pasta "Launcher do Rafa" dentro da escolhida, a não ser que já seja ela.</summary>
    public static string BaseFor(string chosen)
    {
        var full = Path.GetFullPath(chosen).TrimEnd('\\', '/');
        if (Path.GetPathRoot(full)?.TrimEnd('\\', '/') == full) return Path.Combine(full + Path.DirectorySeparatorChar, FolderName);
        return Path.GetFileName(full).Equals(FolderName, StringComparison.OrdinalIgnoreCase) ? full : Path.Combine(full, FolderName);
    }

    /// <summary>O launcher já está rodando de dentro da pasta de instalação?</summary>
    public static bool RunningFrom(string baseDir) =>
        Environment.ProcessPath is { } exe && baseDir.Length > 0
        && string.Equals(Path.GetDirectoryName(Path.GetFullPath(exe))?.TrimEnd('\\', '/'), Path.GetFullPath(baseDir).TrimEnd('\\', '/'),
                         StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Instala em <paramref name="baseDir"/>. Devolve o .exe novo quando o launcher precisa se reabrir de lá
    /// (null = já estava rodando de lá). Para no primeiro erro, sem apagar nada do que já existia.
    /// </summary>
    public static async Task<string?> InstallAsync(Settings settings, string baseDir, IProgress<string> step,
        IProgress<(long Done, long Total)> bytes, CancellationToken ct)
    {
        Directory.CreateDirectory(baseDir);
        var probe = Path.Combine(baseDir, $".rafa_write_test_{Guid.NewGuid():N}");
        await File.WriteAllTextAsync(probe, "", ct); // sem permissão (Program Files etc.): para aqui, antes de mover algo
        File.Delete(probe);

        // 1. dados dos ports (o que pesa)
        // (o foxhound e o VIctory AMD ficam onde estão: as pastas deles são fixas no launcher de cada um)
        foreach (var (port, name) in new[] { ("nvidia", "Victory"), ("sixmoon", "sixmoon"), (Donnie.Key, "Donnie"), (Darner.Key, "Darner"), ("coolfox", "cool_fox") })
        {
            var target = PortData.TargetFor(port, baseDir);
            if (string.Equals(Path.GetFullPath(PortData.Home(port)).TrimEnd('\\', '/'), target, StringComparison.OrdinalIgnoreCase)) continue;
            step.Report(Tr.F("Levando os dados do {0}...", name));
            await PortData.MoveAsync(settings, port, target, bytes, ct);
        }

        // 2. backups dos saves (se a pessoa não escolheu outra pasta para eles)
        if (settings.SaveBackupDir.Length == 0)
        {
            step.Report(Tr.T("Levando os backups dos saves..."));
            var dest = Path.Combine(baseDir, "Backups de saves");
            await Task.Run(() =>
            {
                Directory.CreateDirectory(dest);
                var old = SaveBackups.DefaultBackupDir;
                if (!Directory.Exists(old)) return;
                foreach (var f in Directory.GetFiles(old))
                {
                    var to = Path.Combine(dest, Path.GetFileName(f));
                    if (!File.Exists(to)) File.Move(f, to);
                }
                try { if (!Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old); } catch { /* ignora */ }
            }, ct);
            settings.SaveBackupDir = dest;
        }

        // 3. o próprio launcher
        settings.InstallDir = baseDir;
        settings.InstallAsked = true;
        settings.Save();
        var current = Environment.ProcessPath;
        if (current is null || RunningFrom(baseDir)) return null;
        step.Report(Tr.T("Copiando o launcher..."));
        var exe = Path.Combine(baseDir, ExeName);
        await Task.Run(() =>
        {
            File.Copy(current, exe, overwrite: true);
            var json = Path.Combine(Path.GetDirectoryName(current)!, "launcher.json");
            if (File.Exists(json)) File.Copy(json, Path.Combine(baseDir, "launcher.json"), overwrite: true);
        }, ct);
        return exe;
    }

    /// <summary>Abre o launcher instalado, avisando de onde veio (ele apaga o antigo).</summary>
    public static void Relaunch(string exe)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
        if (Environment.ProcessPath is { } old)
        {
            psi.ArgumentList.Add(InstalledFromArg);
            psi.ArgumentList.Add(old);
        }
        Process.Start(psi);
    }

    /// <summary>
    /// No launcher recém-instalado: apaga o .exe de onde ele foi copiado (Downloads etc.), quando aquele fechar.
    /// Só um LauncherDoRafa*.exe, e nunca o próprio.
    /// </summary>
    public static void CleanupOld(string[] args)
    {
        var i = Array.IndexOf(args, InstalledFromArg);
        if (i < 0 || i + 1 >= args.Length) return;
        var old = args[i + 1];
        var name = Path.GetFileName(old);
        if (!name.StartsWith("LauncherDoRafa", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return;
        if (Environment.ProcessPath is { } me && string.Equals(Path.GetFullPath(me), Path.GetFullPath(old), StringComparison.OrdinalIgnoreCase)) return;
        _ = Task.Run(async () =>
        {
            for (var n = 0; n < 20 && File.Exists(old); n++)
            {
                try { File.Delete(old); }
                catch { await Task.Delay(500); } // o antigo ainda está fechando
            }
        });
    }
}
