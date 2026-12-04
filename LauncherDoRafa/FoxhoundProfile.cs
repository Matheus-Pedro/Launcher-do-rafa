using System.IO.Compression;
using System.Text;

namespace LauncherDoRafa;

/// <summary>
/// O perfil do título do foxhound feito pelo Launcher do Rafa, com a liberação da equipe do foxhound (04/12): da 0.8.3
/// em diante os dados do jogo saíram do foxhound e vêm à parte (profile.toml e bcpack-tables.bin). O launcher monta o
/// perfil com o que a 0.8.2 tinha no código e guarda no backup, numa release fixa (<see cref="Tag"/>), fora do código
/// do launcher.
///
/// O pacote (<see cref="AssetName"/>) traz:
///   profile.toml.template   o perfil, com {{EXE_BLAKE3}} no lugar do hash do executável do jogo
///   bcpack-tables.bin       as tabelas do BCPack (o perfil confere o hash delas)
///   versao.txt              o número do pacote; muda quando o perfil muda, e o launcher reinstala
///   para-todos.txt          (opcional) se existir, vale para todos; sem ele, só para o canal beta do launcher
///
/// O perfil nomeia o executável pelo BLAKE3 do arquivo: o launcher calcula o do game_scarlett_master.exe da pessoa e
/// preenche. Cada alteração do perfil ainda confere os bytes originais antes de escrever, então um executável diferente
/// só deixa de receber a alteração. Vai para %LOCALAPPDATA%\foxhound\profiles\&lt;hash&gt;, o primeiro lugar onde o
/// foxhound procura (e o que o botão "Load title profile..." dele usa). Um perfil que não é do launcher (o oficial,
/// posto pela pessoa) nunca é sobrescrito. Sem a liberação (sem para-todos.txt, fora do beta), o do launcher é tirado:
/// dá para voltar atrás só trocando o pacote, sem publicar o launcher.
/// </summary>
public static class FoxhoundProfile
{
    public const string Tag = "foxhound-perfil";
    public const string AssetName = "foxhound-perfil.zip";
    private const string Marker = "launcherdorafa.txt";
    private const string Placeholder = "{{EXE_BLAKE3}}";
    private const string TablesFile = "bcpack-tables.bin";

    private static Task<Package?>? _package; // baixado uma vez por abertura do launcher

    private sealed record Package(string Version, bool ForAll, string Template, byte[] Tables);

    /// <summary>A pasta do perfil para um executável (pelo hash do arquivo).</summary>
    private static string ProfileDir(string exeHash) => Path.Combine(Foxhound.Home, "profiles", exeHash);

    /// <summary>Algum perfil do launcher instalado (em qualquer pasta de hash).</summary>
    public static bool OursInstalled()
    {
        try
        {
            var root = Path.Combine(Foxhound.Home, "profiles");
            return Directory.Exists(root) && Directory.EnumerateDirectories(root).Any(d => File.Exists(Path.Combine(d, Marker)));
        }
        catch { return false; }
    }

    /// <summary>
    /// Instala, atualiza ou tira o perfil do launcher conforme o pacote do backup. Sem internet ou sem o pacote, não mexe
    /// em nada. Nunca lança (o JOGAR não depende disso).
    /// </summary>
    public static async Task EnsureAsync(Config cfg, Settings settings, string game, CancellationToken ct)
    {
        try
        {
            var exe = cfg.GameExeNames.Select(n => Path.Combine(game, n)).FirstOrDefault(File.Exists);
            if (exe is null) return;
            var pkg = await (_package ??= DownloadAsync(cfg));
            if (pkg is null) { _package = null; return; } // tenta de novo na próxima
            if (!(pkg.ForAll || AppInfo.IsBeta)) { RemoveOurs(); return; }

            var hash = await ExeHashAsync(exe, settings, ct);
            var dir = ProfileDir(hash);
            var marker = Path.Combine(dir, Marker);
            var profile = Path.Combine(dir, "profile.toml");
            if (File.Exists(profile) && !File.Exists(marker)) return; // perfil de outra fonte: é da pessoa
            if (File.Exists(marker) && File.ReadAllText(marker).Trim() == pkg.Version && File.Exists(Path.Combine(dir, TablesFile))) return;

            Directory.CreateDirectory(dir);
            await File.WriteAllBytesAsync(Path.Combine(dir, TablesFile), pkg.Tables, ct);
            await File.WriteAllTextAsync(profile, pkg.Template.Replace(Placeholder, hash), new UTF8Encoding(false), ct);
            await File.WriteAllTextAsync(marker, pkg.Version, ct);
        }
        catch (OperationCanceledException) { }
        catch { /* sem perfil do launcher: fica como estava */ }
    }

    private static void RemoveOurs()
    {
        try
        {
            var root = Path.Combine(Foxhound.Home, "profiles");
            if (!Directory.Exists(root)) return;
            foreach (var d in Directory.EnumerateDirectories(root))
                if (File.Exists(Path.Combine(d, Marker)))
                    try { Directory.Delete(d, recursive: true); } catch { }
        }
        catch { }
    }

    /// <summary>
    /// O BLAKE3 do executável do jogo, guardado por tamanho e data (ler 120 MB leva um ou dois segundos). O cálculo vai
    /// para outra thread; o Settings é gravado de volta na de quem chamou (a da janela).
    /// </summary>
    private static async Task<string> ExeHashAsync(string exe, Settings settings, CancellationToken ct)
    {
        var info = new FileInfo(exe);
        var stamp = $"{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        if (settings.FoxhoundExeStamp == stamp && settings.FoxhoundExeBlake3 is { Length: 64 } cached) return cached;
        var hash = await Task.Run(() => Blake3.HashFileHex(exe), ct);
        settings.FoxhoundExeStamp = stamp;
        settings.FoxhoundExeBlake3 = hash;
        settings.Save();
        return hash;
    }

    private static async Task<Package?> DownloadAsync(Config cfg)
    {
        try
        {
            var url = $"https://github.com/{cfg.LauncherOwner}/{cfg.LauncherRepo}/releases/download/{Tag}/{AssetName}";
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
            using var resp = await GitHub.Http.SendAsync(req, cts.Token);
            if (!resp.IsSuccessStatusCode) return null;
            var bytes = await resp.Content.ReadAsByteArrayAsync(cts.Token);
            if (bytes.Length > 4 * 1024 * 1024) return null;
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            string? Text(string name)
            {
                var e = zip.GetEntry(name);
                if (e is null) return null;
                using var r = new StreamReader(e.Open(), Encoding.UTF8);
                return r.ReadToEnd();
            }
            var template = Text("profile.toml.template");
            var version = Text("versao.txt")?.Trim();
            var tablesEntry = zip.GetEntry(TablesFile);
            if (template is null || string.IsNullOrEmpty(version) || tablesEntry is null || !template.Contains(Placeholder)) return null;
            using var ms = new MemoryStream();
            using (var s = tablesEntry.Open()) await s.CopyToAsync(ms, cts.Token);
            var tables = ms.ToArray();
            // o perfil nomeia as tabelas pelo hash: um pacote que não bate não é instalado
            if (!template.Contains(Blake3.HashHex(tables), StringComparison.OrdinalIgnoreCase)) return null;
            return new Package(version, zip.GetEntry("para-todos.txt") is not null, template, tables);
        }
        catch { return null; }
    }
}
