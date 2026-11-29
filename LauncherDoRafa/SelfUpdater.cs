using System.Diagnostics;
using System.Reflection;

namespace LauncherDoRafa;

public static class AppInfo
{
    public static Version Version { get; } =
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
}

public sealed record LauncherRelease(Version Version, string Tag, ReleaseAsset Asset);

/// <summary>
/// Atualiza o próprio Launcher do Rafa a partir das releases "launcher-v*" do repositório.
/// No Windows dá para renomear um .exe em execução: o atual vira ".old", o novo entra no lugar
/// e é aberto; o ".old" é apagado na próxima abertura.
/// </summary>
public sealed class SelfUpdater(Config cfg)
{
    private static string? ExePath => Environment.ProcessPath;
    private static string OldPath(string exe) => exe + ".old";

    /// <summary>Apaga o .old deixado por uma atualização anterior.</summary>
    public static void CleanupOld()
    {
        if (ExePath is not { } exe) return;
        try { if (File.Exists(OldPath(exe))) File.Delete(OldPath(exe)); } catch { /* ainda em uso: fica pra próxima */ }
    }

    /// <summary>Retorna a release nova, ou null se já está na mais recente.</summary>
    public async Task<LauncherRelease?> CheckAsync(CancellationToken ct)
    {
        if (!cfg.SelfUpdate || !OperatingSystem.IsWindows()) return null;
        // Rodando pelo "dotnet run" (dll) não há .exe para trocar.
        if (ExePath is not { } exe || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) return null;

        var r = await GitHub.LatestWithPrefixAsync(cfg.LauncherOwner, cfg.LauncherRepo, cfg.LauncherTagPrefix, ct);
        if (r is null) return null;

        var tag = GitHub.Str(r.Value, "tag_name");
        if (!Version.TryParse(tag[cfg.LauncherTagPrefix.Length..], out var v)) return null;
        if (Normalize(v) <= Normalize(AppInfo.Version)) return null;

        var asset = GitHub.Assets(r.Value).FirstOrDefault(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
        return asset is null ? null : new LauncherRelease(v, tag, asset);
    }

    /// <summary>Baixa, troca o .exe e abre a versão nova. Depois disso o chamador deve fechar.</summary>
    public async Task ApplyAsync(LauncherRelease rel, IProgress<(long done, long total)> progress, CancellationToken ct)
    {
        var exe = ExePath ?? throw new InvalidOperationException("Caminho do launcher desconhecido.");
        var dir = Path.GetDirectoryName(exe)!;
        var tmp = Path.Combine(dir, $".LauncherDoRafa.{Guid.NewGuid():N}.download");
        try
        {
            await GitHub.DownloadAsync(rel.Asset, tmp, progress, ct);
            var old = OldPath(exe);
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(tmp, exe); }
            catch { File.Move(old, exe); throw; } // desfaz: o launcher atual continua funcionando
            Process.Start(new ProcessStartInfo(exe, SingleInstance.RelaunchArg) { UseShellExecute = true, WorkingDirectory = dir });
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignora */ }
        }
    }

    private static Version Normalize(Version v) => new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));
}
