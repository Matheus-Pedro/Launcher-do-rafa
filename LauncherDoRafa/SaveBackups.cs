using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;

namespace LauncherDoRafa;

/// <summary>Um backup na pasta de backups.</summary>
public sealed record SaveBackup(string Path, string Name, DateTime When, long Size, bool Auto);

/// <summary>
/// Backup dos saves do jogo em zip.
///
/// O save fica em &lt;data&gt;\&lt;id do jogo&gt;, nas pastas "saves" e "storage" (crates/victory-gpu/src/save_share.rs):
/// NVIDIA em %LOCALAPPDATA%\victory\data (ou %VICTORY_HOME%\data), AMD em &lt;pasta do XEN&gt;\data. Nesse caso o zip
/// leva saves/ e storage/ na raiz, o mesmo formato do EXPORT SAVE do F1 (dá para importar pelo F1 também).
/// Se a pessoa escolher outra pasta, o zip leva a pasta inteira.
/// </summary>
/// <summary>Um save pronto que vem dentro do launcher (pasta SavesProntos), no mesmo formato dos backups.</summary>
public sealed record ReadySave(string Resource, string Title, string Detail)
{
    /// <summary>Os que existem. O arquivo fica em LauncherDoRafa/SavesProntos/&lt;nome&gt;.zip.</summary>
    public static readonly ReadySave[] All =
    [
        new("SavesProntos/historia-70.zip", "70% da história",
            "Para testar sem jogar desde o começo: a história já bem adiantada."),
        new("SavesProntos/historia-70-dinheiro.zip", "70% da história + dinheiro",
            "O mesmo ponto da história (Carros da companhia), com 999.999.999 de dinheiro. Feito pela comunidade."),
    ];

    public bool Available => typeof(ReadySave).Assembly.GetManifestResourceNames().Contains(Resource);

    /// <summary>Copia o zip de dentro do .exe para um arquivo temporário (o Restore lê de um arquivo).</summary>
    public string ExtractToTemp()
    {
        var tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rafa_save_{Guid.NewGuid():N}.zip");
        using var res = typeof(ReadySave).Assembly.GetManifestResourceStream(Resource) ?? throw new FileNotFoundException(Resource);
        using var file = File.Create(tmp);
        res.CopyTo(file);
        return tmp;
    }
}

public static class SaveBackups
{
    private static readonly string[] Parts = ["saves", "storage"];
    public const string AutoPrefix = "auto ";
    public const int KeepAuto = 10;
    /// <summary>Id do jogo: a pasta do save é &lt;data&gt;952987A (o SCID ...7952987a do save_share.rs do Victory).</summary>
    public const string TitleId = "7952987A";

    /// <summary>Sem o MicrosoftGame.config ao lado do jogo, os ports usam o id 0 (run.rs: "A missing manifest leaves id 0").</summary>
    public const string NoManifestFolder = "00000000";

    /// <summary>
    /// A pasta (dentro de "data") que o port vai usar para ESTE dump: o &lt;TitleId&gt; do MicrosoftGame.config ao lado do
    /// game_scarlett_master.exe, em 8 dígitos hexadecimais, como o Victory, o sixmoon e o XEN fazem (run.rs:
    /// data_subdir("{id:08X}/storage"), saves ao lado). Sem o arquivo (vários repacks vêm sem), "00000000": o save
    /// colocado em 7952987A nunca seria visto pelo jogo.
    /// </summary>
    public static string TitleFolderFor(string? gameDir)
    {
        if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)) return TitleId;
        var manifest = Path.Combine(gameDir, "MicrosoftGame.config");
        if (!File.Exists(manifest)) return NoManifestFolder;
        try
        {
            var text = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(manifest), "<!--.*?-->", "",
                System.Text.RegularExpressions.RegexOptions.Singleline);
            var m = System.Text.RegularExpressions.Regex.Match(text, @"<TitleId>\s*([0-9A-Fa-f]{1,8})\s*</TitleId>");
            return m.Success ? Convert.ToUInt32(m.Groups[1].Value, 16).ToString("X8") : NoManifestFolder;
        }
        catch { return TitleId; }
    }

    /// <summary>Pasta padrão dos backups: Documentos\Launcher do Rafa\Backups de saves.</summary>
    public static string DefaultBackupDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Launcher do Rafa", "Backups de saves");

    /// <summary>A pasta do save dentro de uma pasta "data": a subpasta (id do jogo) com "saves", a mexida por último.</summary>
    public static string? FindIn(string? dataDir)
    {
        if (string.IsNullOrWhiteSpace(dataDir) || !Directory.Exists(dataDir)) return null;
        if (Directory.Exists(Path.Combine(dataDir, "saves"))) return dataDir;
        try
        {
            return Directory.GetDirectories(dataDir)
                .Where(d => Directory.Exists(Path.Combine(d, "saves")))
                .OrderByDescending(Directory.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }
        catch { return null; }
    }

    /// <summary>É uma pasta no formato do Victory (com "saves")? Então o zip leva só saves/ e storage/.</summary>
    public static bool IsVictoryLayout(string dir) => Directory.Exists(Path.Combine(dir, "saves"));

    /// <summary>Quando a pessoa salvou por último nessa pasta (o arquivo mais novo em saves\). null = sem save.</summary>
    public static DateTime? LastSaved(string? dir)
    {
        if (dir is null) return null;
        var saves = Path.Combine(dir, "saves");
        if (!Directory.Exists(saves)) return null;
        try
        {
            DateTime? newest = null;
            foreach (var f in Directory.EnumerateFiles(saves, "*", SearchOption.AllDirectories).Take(5000))
            {
                var t = File.GetLastWriteTime(f);
                if (newest is null || t > newest) newest = t;
            }
            return newest;
        }
        catch { return null; }
    }

    /// <summary>
    /// Tem save de verdade? No formato do Victory, só conta arquivo dentro de saves\ (a pasta storage\ sozinha não é save:
    /// pode ter gigas que o jogo guarda, e o backup antes de atualizar ficava zipando aquilo sem fim para quem nem tinha
    /// save). Em outra pasta, qualquer arquivo.
    /// </summary>
    public static bool HasSomething(string? dir)
    {
        if (dir is null || !Directory.Exists(dir)) return false;
        try
        {
            var where = IsVictoryLayout(dir) ? Path.Combine(dir, "saves") : dir;
            return Directory.EnumerateFiles(where, "*", SearchOption.AllDirectories).Any();
        }
        catch { return false; }
    }

    /// <summary>O jogo está aberto? Com ele aberto não se restaura (ele grava o save de novo por cima).</summary>
    public static bool GameRunning() =>
        GameNames.Any(n => { var ps = Process.GetProcessesByName(n); foreach (var p in ps) p.Dispose(); return ps.Length > 0; });

    private static readonly string[] GameNames = ["game_scarlett_master", "victory", "jaxe", "sixmoon", "donnie", "darner", "RAZDA4A_XEN", "Foxhound", "leonida", "leonida_sm", "ScarlettPort-Runtime", "scarlett", "whiplash", "whiplash-nvidia", "MiniVI", "larp"];

    /// <summary>Os processos do jogo e do port abertos agora (quem chama guarda e confere HasExited, que é barato).</summary>
    public static Process[] GameProcesses() =>
        GameNames.SelectMany(n => { try { return Process.GetProcessesByName(n); } catch { return []; } }).ToArray();

    /// <summary>Faz o zip. Escreve com outro nome primeiro: nunca fica um zip pela metade.</summary>
    /// <summary>
    /// Teto de um backup. Um save do jogo tem poucos MB (o maior visto: ~3 MB). Passou disso, a pasta não é (só) de save
    /// (a pasta do port inteira, com os gigas do cache de shaders, escolhida como pasta dos saves): zipar isso levava
    /// horas e deixava um .part de 13 GB no disco.
    /// </summary>
    public const long MaxBackupBytes = 1L << 30;

    /// <summary>A pasta escolhida tem muito mais que um save: o backup não é feito.</summary>
    public sealed class TooBigException(long bytes) : IOException(Tr.F("A pasta escolhida para os saves tem mais de {0} MB: não parece ser só o save (talvez a pasta inteira do port, com o cache). Escolha a pasta do save em SAVES.", bytes / 1048576))
    {
        public long Bytes { get; } = bytes;
    }

    /// <summary>Quanto o zip levaria (o mesmo que o Create põe dentro), parando de contar ao passar do teto.</summary>
    public static long BackupSize(string source)
    {
        long total = 0;
        try
        {
            IEnumerable<string> dirs = IsVictoryLayout(source) ? PartsToBackup(source).Select(p => Path.Combine(source, p)) : [source];
            foreach (var dir in dirs)
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                    if ((total += new FileInfo(f).Length) > MaxBackupBytes) return total;
        }
        catch { /* sem acesso: o Create diz */ }
        return total;
    }

    /// <summary>
    /// Os .zip.part que ficaram de um backup interrompido (o launcher fechado no meio): ocupam espaço à toa e nunca
    /// viram backup. Apaga os que não estão sendo escritos agora (mais de 10 minutos sem mexer).
    /// </summary>
    public static void CleanLeftovers(string? backupDir)
    {
        if (string.IsNullOrWhiteSpace(backupDir) || !Directory.Exists(backupDir)) return;
        try
        {
            foreach (var part in Directory.GetFiles(backupDir, "*.zip.part"))
                if (DateTime.Now - File.GetLastWriteTime(part) > TimeSpan.FromMinutes(10))
                    try { File.Delete(part); } catch { /* preso: na próxima */ }
        }
        catch { /* sem acesso */ }
    }

    /// <summary>
    /// A pasta não pode ser a dos saves: a do jogo (tem o game_scarlett_master.exe), a de um port (tem o .exe dele) ou
    /// grande demais para ser save. Escolhida por engano em SAVES, o backup tentava zipar o jogo inteiro (209 GB).
    /// </summary>
    public static bool NotASaveFolder(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return false;
        try
        {
            string[] exes = ["game_scarlett_master.exe", "victory.exe", "jaxe.exe", "sixmoon.exe", "donnie.exe", "darner.exe", "RAZDA4A_XEN.exe", "leonida.exe", "Foxhound.exe", "whiplash.exe", "whiplash-nvidia.exe", "MiniVI.exe", "larp.exe"];
            if (exes.Any(e => File.Exists(Path.Combine(dir, e)))) return true;
            return BackupSize(dir) > MaxBackupBytes;
        }
        catch { return false; }
    }

    /// <summary>As pastas de saves escolhidas que não são de save (veja NotASaveFolder): os ports delas.</summary>
    public static List<string> BadCustomDirs(IReadOnlyDictionary<string, string> dirs) =>
        dirs.Where(p => NotASaveFolder(p.Value)).Select(p => p.Key).ToList();

    /// <summary>
    /// IMPORTAR SAVE: de um .zip ou de uma pasta qualquer, um .zip no formato que o Restore usa (saves/ e storage/ na
    /// raiz), numa pasta temporária. Acha o save onde estiver: o zip ou a pasta podem ter a pasta "data", a do jogo
    /// (7952987A), a "saves" em si, ou vir de dentro de outras pastas. Lança InvalidDataException com a explicação
    /// quando não tem save ali.
    /// </summary>
    public static string PrepareImport(string path)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "LauncherDoRafa", $"importar-{Guid.NewGuid():N}.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(tmp)!);
        if (Directory.Exists(path))
        {
            var root = SaveRootIn(path) ?? throw new InvalidDataException(Tr.T("Não achei um save nessa pasta (uma pasta \"saves\" com arquivos dentro)."));
            if (BackupSize(root) > MaxBackupBytes) throw new TooBigException(BackupSize(root));
            using var zip = ZipFile.Open(tmp, ZipArchiveMode.Create);
            foreach (var p in PartsToBackup(root)) AddFolder(zip, Path.Combine(root, p), p);
            return tmp;
        }
        using (var src = ZipFile.OpenRead(path))
        {
            // onde está o "saves/" dentro do zip: o prefixo mais curto antes dele
            string? prefix = null;
            foreach (var e in src.Entries)
            {
                var n = e.FullName.Replace('\\', '/');
                var i = n.StartsWith("saves/", StringComparison.OrdinalIgnoreCase) ? 0 : n.IndexOf("/saves/", StringComparison.OrdinalIgnoreCase) is var j and >= 0 ? j + 1 : -1;
                if (i < 0 || e.FullName.EndsWith('/')) continue;
                var pre = n[..i];
                if (prefix is null || pre.Length < prefix.Length) prefix = pre;
            }
            if (prefix is null) throw new InvalidDataException(Tr.T("Esse .zip não tem um save (uma pasta \"saves\" com arquivos dentro)."));
            long total = 0;
            using var zip = ZipFile.Open(tmp, ZipArchiveMode.Create);
            foreach (var e in src.Entries)
            {
                var n = e.FullName.Replace('\\', '/');
                if (!n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                var rel = n[prefix.Length..];
                if (!Parts.Any(p => rel.StartsWith(p + "/", StringComparison.OrdinalIgnoreCase)) || rel.Contains("../")) continue;
                if (rel.EndsWith('/')) { zip.CreateEntry(rel); continue; }
                if ((total += e.Length) > MaxBackupBytes) throw new TooBigException(total);
                using var input = e.Open();
                using var output = zip.CreateEntry(rel, CompressionLevel.Optimal).Open();
                input.CopyTo(output);
            }
        }
        return tmp;
    }

    /// <summary>A pasta com "saves" (com arquivos) dentro de <paramref name="dir"/>, até 4 níveis abaixo, ou ela mesma.</summary>
    private static string? SaveRootIn(string dir)
    {
        static bool HasSaves(string d) =>
            Directory.Exists(Path.Combine(d, "saves")) && Directory.EnumerateFiles(Path.Combine(d, "saves"), "*", SearchOption.AllDirectories).Any();
        var full = Path.GetFullPath(dir).TrimEnd('\\', '/');
        if (Path.GetFileName(full).Equals("saves", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(full) is { } up && HasSaves(up)) return up;
        var queue = new Queue<(string Dir, int Depth)>([(full, 0)]);
        string? best = null;
        DateTime bestWhen = DateTime.MinValue;
        while (queue.Count > 0)
        {
            var (d, depth) = queue.Dequeue();
            try
            {
                if (HasSaves(d))
                {
                    var when = LastSaved(d) ?? DateTime.MinValue; // várias (um jogo por id): a mexida por último
                    if (best is null || when > bestWhen) { best = d; bestWhen = when; }
                    continue;
                }
                if (depth < 4)
                    foreach (var sub in Directory.EnumerateDirectories(d).Take(200)) queue.Enqueue((sub, depth + 1));
            }
            catch { /* pasta sem acesso */ }
        }
        return best;
    }

    public static string Create(string source, string backupDir, bool auto, string? label = null)
    {
        if (BackupSize(source) is var size && size > MaxBackupBytes) throw new TooBigException(size);
        CleanLeftovers(backupDir); // .part de um backup que foi interrompido antes
        Directory.CreateDirectory(backupDir);
        var stamp = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);
        var name = (label ?? (auto ? AutoPrefix + "save " : "save ")) + stamp;
        var to = Path.Combine(backupDir, name + ".zip");
        for (var n = 2; File.Exists(to); n++) to = Path.Combine(backupDir, $"{name} ({n}).zip");
        var part = to + ".part";
        try
        {
            using (var zip = ZipFile.Open(part, ZipArchiveMode.Create))
            {
                if (IsVictoryLayout(source))
                {
                    foreach (var p in PartsToBackup(source)) AddFolder(zip, Path.Combine(source, p), p);
                }
                else AddFolder(zip, source, "");
            }
            File.Move(part, to);
        }
        finally { try { if (File.Exists(part)) File.Delete(part); } catch { /* ignora */ } }
        if (auto) Prune(backupDir);
        return to;
    }

    /// <summary>
    /// Confere o zip contra a pasta de onde ele saiu: cada arquivo do save tem que estar no zip, com o mesmo tamanho e o
    /// mesmo conteúdo (SHA-256). É o que garante que o backup de antes de trocar a versão do port abre de verdade.
    /// </summary>
    public static bool Verify(string zipPath, string source)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var entries = zip.Entries.Where(e => !e.FullName.EndsWith('/'))
                .ToDictionary(e => e.FullName.Replace('\\', '/'), StringComparer.OrdinalIgnoreCase);
            var files = new List<(string File, string Entry)>();
            if (IsVictoryLayout(source))
            {
                foreach (var p in PartsToBackup(source))
                {
                    var dir = Path.Combine(source, p);
                    files.AddRange(Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                        .Select(f => (f, p + "/" + Path.GetRelativePath(dir, f).Replace('\\', '/'))));
                }
            }
            else
                files.AddRange(Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
                    .Select(f => (f, Path.GetRelativePath(source, f).Replace('\\', '/'))));
            if (files.Count == 0 || files.Count != entries.Count) return false;
            foreach (var (file, name) in files)
            {
                if (!entries.TryGetValue(name, out var entry) || entry.Length != new FileInfo(file).Length) return false;
                using var a = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var b = entry.Open();
                if (!System.Security.Cryptography.SHA256.HashData(a).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(b)))
                    return false;
            }
            return true;
        }
        catch { return false; }
    }

    /// <summary>Até quanto a pasta storage\ entra no backup. Acima disso é o que o jogo guarda (não o save) e só deixaria o backup lento.</summary>
    private const long MaxStorageBytes = 256L * 1024 * 1024;

    /// <summary>As partes do formato do Victory que vão no zip: saves\ sempre; storage\ só se for pequena.</summary>
    private static List<string> PartsToBackup(string source)
    {
        var parts = new List<string>();
        foreach (var p in Parts)
        {
            var dir = Path.Combine(source, p);
            if (!Directory.Exists(dir)) continue;
            if (p == "storage")
            {
                long total = 0;
                try
                {
                    foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                        if ((total += new FileInfo(f).Length) > MaxStorageBytes) break;
                }
                catch { continue; }
                if (total > MaxStorageBytes) continue;
            }
            parts.Add(p);
        }
        return parts;
    }

    private static void AddFolder(ZipArchive zip, string dir, string prefix)
    {
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(dir, file).Replace('\\', '/');
            var entry = prefix.Length > 0 ? prefix + "/" + rel : rel;
            // aberto para leitura compartilhada: o jogo pode estar com o arquivo aberto
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var output = zip.CreateEntry(entry, CompressionLevel.Optimal).Open();
            input.CopyTo(output);
        }
        foreach (var sub in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories))
            if (!Directory.EnumerateFileSystemEntries(sub).Any())
            {
                var rel = Path.GetRelativePath(dir, sub).Replace('\\', '/');
                zip.CreateEntry((prefix.Length > 0 ? prefix + "/" : "") + rel + "/");
            }
    }

    /// <summary>Os backups da pasta, do mais novo para o mais velho.</summary>
    public static List<SaveBackup> List(string? backupDir)
    {
        if (string.IsNullOrWhiteSpace(backupDir) || !Directory.Exists(backupDir)) return [];
        try
        {
            return Directory.GetFiles(backupDir, "*.zip")
                .Select(f => new FileInfo(f))
                .Select(f => new SaveBackup(f.FullName, Path.GetFileNameWithoutExtension(f.Name), f.LastWriteTime, f.Length,
                    f.Name.StartsWith(AutoPrefix, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(b => b.When)
                .ToList();
        }
        catch { return []; }
    }

    /// <summary>Automáticos: guarda só os últimos 10. Os feitos na mão nunca são apagados.</summary>
    private static void Prune(string backupDir)
    {
        foreach (var old in List(backupDir).Where(b => b.Auto).Skip(KeepAuto))
            try { File.Delete(old.Path); } catch { /* fica para a próxima */ }
    }

    /// <summary>
    /// Restaura com o jogo fechado: faz antes um backup do save atual ("antes de restaurar ..."), apaga o
    /// que o zip traz (saves/ e storage/, ou a pasta inteira) e descompacta. Devolve o backup de segurança.
    /// </summary>
    /// <param name="keepGameSettings">
    /// Save pronto (de outra pessoa): mantém o perfil de configurações do jogo de quem está restaurando (a pasta
    /// SettingsProfileSettings~ dos saves: brilho, HDR, imagem, áudio, controles). Com o de outro PC o jogo podia
    /// carregar o save com a tela preta (som rodando, imagem não). Nos backups da própria pessoa: false (volta tudo).
    /// </param>
    public static string? Restore(string zipPath, string source, string backupDir, bool keepGameSettings = false)
    {
        if (GameRunning()) throw new InvalidOperationException("game running");
        string? safety = HasSomething(source) ? Create(source, backupDir, auto: false, label: "antes de restaurar ") : null;

        using var zip = ZipFile.OpenRead(zipPath);
        var root = Path.GetFullPath(source) + Path.DirectorySeparatorChar;
        var names = zip.Entries.Select(e => e.FullName.Replace('\\', '/')).ToList();
        var victory = names.Any(n => n.StartsWith("saves/", StringComparison.OrdinalIgnoreCase));
        // confere tudo antes de apagar qualquer coisa
        foreach (var n in names)
        {
            var full = Path.GetFullPath(Path.Combine(source, n));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(n);
            if (victory && !Parts.Any(p => n.StartsWith(p + "/", StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException(n);
        }
        Directory.CreateDirectory(source);
        // guarda o perfil de configurações do jogo da pessoa antes de trocar os saves (volta depois, mesmo se o zip trouxer um)
        var kept = new List<(string Rel, string Temp)>();
        var savesDir = Path.Combine(source, "saves");
        if (victory && keepGameSettings && Directory.Exists(savesDir))
        {
            foreach (var d in Directory.GetDirectories(savesDir, "SettingsProfileSettings~*", SearchOption.AllDirectories))
            {
                var temp = Path.Combine(Path.GetTempPath(), $"rafa_settings_{Guid.NewGuid():N}");
                CopyDir(d, temp);
                kept.Add((Path.GetRelativePath(source, d), temp));
            }
        }
        if (victory)
        {
            foreach (var p in Parts)
                if (names.Any(n => n.StartsWith(p + "/", StringComparison.OrdinalIgnoreCase)) && Directory.Exists(Path.Combine(source, p)))
                    Directory.Delete(Path.Combine(source, p), recursive: true);
        }
        else
        {
            foreach (var f in Directory.GetFiles(source)) File.Delete(f);
            foreach (var d in Directory.GetDirectories(source)) Directory.Delete(d, recursive: true);
        }
        foreach (var e in zip.Entries)
        {
            var full = Path.GetFullPath(Path.Combine(source, e.FullName));
            if (e.FullName.EndsWith('/')) { Directory.CreateDirectory(full); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            e.ExtractToFile(full, overwrite: true);
        }
        foreach (var (rel, temp) in kept)
        {
            // sempre o da pessoa: um zip de outra pessoa que traga o perfil dela não passa por cima
            var back = Path.Combine(source, rel);
            if (Directory.Exists(back)) Directory.Delete(back, recursive: true);
            CopyDir(temp, back);
            try { Directory.Delete(temp, recursive: true); } catch { /* temporário */ }
        }
        return safety;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine(to, Path.GetRelativePath(from, f)), overwrite: true);
    }
}
