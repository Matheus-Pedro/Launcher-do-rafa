using System.Diagnostics;
using System.Reflection;
using System.Text.Json;

namespace LauncherDoRafa;

public static class AppInfo
{
    public static Version Version { get; } =
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

    /// <summary>
    /// Esta é a versão beta (o visual novo, publicada com publicar.ps1 -Beta, release "launcher-beta-v*")? Vem do
    /// AssemblyMetadata "LauncherChannel" que o publicar põe no build.
    /// </summary>
    public static bool IsBeta { get; } = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
        .Any(a => a.Key == "LauncherChannel" && a.Value == "beta");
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

    /// <summary>
    /// Retorna a release nova, ou null se já está na mais recente. <paramref name="beta"/>: a pessoa escolheu o visual
    /// novo (beta) em PASTAS. Trocou de canal (está na estável e quer a beta, ou o contrário): vale a mais nova do outro
    /// canal mesmo que o número seja menor (voltar da beta para a estável).
    /// </summary>
    public async Task<LauncherRelease?> CheckAsync(bool beta, CancellationToken ct)
    {
        var prefix = beta ? cfg.LauncherBetaTagPrefix : cfg.LauncherTagPrefix;
        var switching = beta != AppInfo.IsBeta;
        if (!cfg.SelfUpdate || !OperatingSystem.IsWindows()) return null;
        // Rodando pelo "dotnet run" (dll) não há .exe para trocar.
        if (ExePath is not { } exe || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) return null;

        JsonElement? r = null;
        try { r = await GitHub.LatestWithPrefixAsync(cfg.LauncherOwner, cfg.LauncherRepo, prefix, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* API no limite e nada guardado: tenta pela página abaixo */ }

        if (r is { } rel)
        {
            var tag = GitHub.Str(rel, "tag_name");
            if (Version.TryParse(tag[prefix.Length..], out var v) && (switching || Normalize(v) > Normalize(AppInfo.Version))
                && GitHub.Assets(rel).FirstOrDefault(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) is { } asset)
                return new LauncherRelease(v, tag, asset);
        }
        return beta ? null : await FromPageAsync(switching, ct); // sem a API, só a estável tem endereço fixo (releases/latest)
    }

    /// <summary>
    /// Sem a API (limite de 60 por hora): a lista de releases da página diz a versão mais nova, e o .exe e o
    /// .sha256 dela têm endereço fixo. O SHA-256 vem do .sha256 publicado junto; sem ele, não atualiza.
    /// </summary>
    private async Task<LauncherRelease?> FromPageAsync(bool switching, CancellationToken ct)
    {
        // a release do launcher é a "latest" (os backups dos ports saem com --latest=false): o releases/latest acha
        // ela mesmo depois de muitas releases de backup novas, que tiram ela da lista curta do releases.atom
        var tag = await GitHub.LatestReleaseTagAsync(cfg.LauncherOwner, cfg.LauncherRepo, ct) is { } l
                  && l.StartsWith(cfg.LauncherTagPrefix, StringComparison.OrdinalIgnoreCase) ? l
            : (await GitHub.ReleaseTagsAsync(cfg.LauncherOwner, cfg.LauncherRepo, ct))
                .FirstOrDefault(t => t.StartsWith(cfg.LauncherTagPrefix, StringComparison.OrdinalIgnoreCase));
        if (tag is null || !Version.TryParse(tag[cfg.LauncherTagPrefix.Length..], out var v) || (!switching && Normalize(v) <= Normalize(AppInfo.Version)))
            return null;
        var baseUrl = $"https://github.com/{cfg.LauncherOwner}/{cfg.LauncherRepo}/releases/download/{Uri.EscapeDataString(tag)}/";
        try
        {
            var line = await GitHub.Http.GetStringAsync(baseUrl + "LauncherDoRafa.exe.sha256", ct);
            var sha = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant() ?? "";
            if (sha.Length != 64 || !sha.All(Uri.IsHexDigit)) return null;
            return new LauncherRelease(v, tag, new ReleaseAsset("LauncherDoRafa.exe", baseUrl + "LauncherDoRafa.exe", 0, sha));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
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
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = dir });
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignora */ }
        }
    }

    private static Version Normalize(Version v) => new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));
}
