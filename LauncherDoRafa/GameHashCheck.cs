using System.Security.Cryptography;
using System.Text.Json;

namespace LauncherDoRafa;

/// <summary>
/// Confere os arquivos do jogo (o dump da pessoa) pelo SHA-256, contra a lista de referência do Whiplash Launcher
/// (data/known-good.json dele, MIT): o game_scarlett_master.exe 1.0.2.1, o MicrosoftGame.Config e as DLLs da raiz.
/// Um arquivo diferente quer dizer outra versão do jogo ou um dump corrompido; um que falta, um dump incompleto. Vale
/// para todos os ports (todos rodam essa mesma versão).
///
/// Ler uns 125 MB leva alguns segundos: o resultado de cada arquivo fica guardado por caminho, tamanho e data
/// (conferencia-jogo.json, na pasta do launcher) e só é refeito quando o arquivo muda.
/// </summary>
public static class GameHashCheck
{
    public sealed record Known(string Name, long Size, string Sha256);

    /// <summary>A lista de referência (titleId 7952987A, versão 1.0.2.1), a mesma do Whiplash Launcher.</summary>
    public static readonly Known[] Files =
    [
        new("game_scarlett_master.exe", 120181760, "E95020B2FA4A721DB3DF59FDECF75621730AC559D8835252F6C3B658D5A08993"),
        new("MicrosoftGame.Config", 2542, "D0D5E4777460045916046619CD0FD433AA251D4A74F4D91E83987588F907F80C"),
        new("amd_fidelityfx_loader_xbox.dll", 13312, "431BDD2E26C0C8214FD7601140EB9FE6D8A249F5000539453A9A9B6A0B7C0EE8"),
        new("amd_fidelityfx_upscaler_xbox.dll", 786432, "FAFF02F294A7E9149CE079DFFE3DEDBCABE99B1F180AB14222AA8689E00A75FA"),
        new("Bink2Scarlett.dll", 255488, "9EAF045D004CD7D6A8382AAFF0C6EA23A29FEC4EF8BFACD726B54F5BC26FAFD0"),
        new("concrt140.dll", 298992, "554168B99726CBE982B542EC97C493F48483B20A4EA4E54E102BA3A0D098E75F"),
        new("libHttpClient.GDK.dll", 975856, "14D97B3D071E0CE461E758DBCF1511941AE5C0BDD6E32ED33CB87AAAE0414D3A"),
        new("msvcp140.dll", 565232, "6036FDB3EE3A5813EF0B17462219EBCEE5F06B46EF738BACDE07AA797E6D2B75"),
        new("msvcp140_1.dll", 26104, "C56B530E0894D9C4D11B12D389786FEF40463DBD81D4438B8414F909D6226211"),
        new("msvcp140_2.dll", 187888, "276813083C55C079120E0DB49898088BB0C8D1C912ED59EC0D00FEDF56A694A8"),
        new("msvcp140_atomic_wait.dll", 57312, "B7F879662095F71DC08EFCBC0D24AC3C0FF2DDE8D475F92F5C5646A39BF8F2C3"),
        new("msvcp140_codecvt_ids.dll", 22008, "89CF5B07B98709277E8511D9A402CE72279E8DF3AE24A8DD641AB0265C799A0C"),
        new("vccorlib140.dll", 336888, "79EE6FA49AA2C6F0DFBC1279273FD619E1A9285995FF53A8BC183000C8895B91"),
        new("vcomp140.dll", 72176, "91E249C0F66F827BCACD0BE4931B1CEC3E4907CC05EA0A5BCD83696C70908963"),
        new("vcruntime140.dll", 97776, "9385104CC3E031DBBCB63F156134A0F6AFFF455E0FF6887F5A9E1C5F7E2706B0"),
        new("vcruntime140_1.dll", 37848, "0DBD6859F825AB8ACAB1FA25B6BD1A091D35CA2DBE3185C1187192F2D2AC8154"),
        new("XboxBvhBuilder.dll", 884224, "99F803AC22C01EF329DDDB1D40BE67238D2A812D01E8D040B3CB5135BC23707E"),
        new("XCurl.dll", 199152, "D11BA4E4A07F42F8D80C48553C5C2588AB4114ECDBE023305F5F8FA8262131F8"),
    ];

    public sealed record Result(List<string> Missing, List<string> Different)
    {
        public bool Ok => Missing.Count == 0 && Different.Count == 0;
    }

    private static string CacheFile => Path.Combine(Settings.Dir, "conferencia-jogo.json");
    private static readonly object CacheLock = new();

    /// <summary>Confere a pasta do jogo (usa o que já foi conferido e não mudou). null = sem a pasta.</summary>
    public static Result? Check(string gameDir)
    {
        if (!Directory.Exists(gameDir)) return null;
        Dictionary<string, string> cache;
        lock (CacheLock)
        {
            try { cache = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(CacheFile)) ?? []; }
            catch { cache = []; }
        }
        var missing = new List<string>();
        var different = new List<string>();
        var changed = false;
        // os nomes sem diferença de maiúscula e minúscula (MicrosoftGame.config ou .Config)
        var present = Directory.EnumerateFiles(gameDir).ToDictionary(f => Path.GetFileName(f), f => f, StringComparer.OrdinalIgnoreCase);
        foreach (var k in Files)
        {
            if (!present.TryGetValue(k.Name, out var path)) { missing.Add(k.Name); continue; }
            var info = new FileInfo(path);
            if (info.Length != k.Size) { different.Add(k.Name); continue; }
            var key = $"{Path.GetFullPath(path).ToLowerInvariant()}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
            if (!cache.TryGetValue(key, out var sha))
            {
                try
                {
                    using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20);
                    sha = Convert.ToHexString(SHA256.HashData(f));
                }
                catch { continue; } // em uso ou sem permissão: não dá para dizer que está errado
                cache[key] = sha;
                changed = true;
            }
            if (!sha.Equals(k.Sha256, StringComparison.OrdinalIgnoreCase)) different.Add(k.Name);
        }
        if (changed)
            lock (CacheLock)
            {
                try
                {
                    Directory.CreateDirectory(Settings.Dir);
                    // só o que ainda existe (pastas trocadas não acumulam)
                    var keep = cache.Where(p => File.Exists(p.Key.Split('|')[0])).Take(200).ToDictionary(p => p.Key, p => p.Value);
                    var tmp = CacheFile + ".tmp";
                    File.WriteAllText(tmp, JsonSerializer.Serialize(keep));
                    File.Move(tmp, CacheFile, overwrite: true);
                }
                catch { /* sem o cache, só confere de novo da próxima vez */ }
            }
        return new Result(missing, different);
    }

    /// <summary>O item do SEU PC ESTÁ PRONTO? null = não deu para conferir.</summary>
    public static PcItem? Item(string gameDir)
    {
        Result? r;
        try { r = Check(gameDir); } catch { return null; }
        if (r is null) return null;
        if (r.Ok) return new PcItem("game-hash", PcItem.Ok, Tr.T("Arquivos do jogo conferidos"), Tr.T("O game_scarlett_master.exe e as DLLs batem com a versão 1.0.2.1 (SHA-256)."));
        if (r.Missing.Contains("game_scarlett_master.exe"))
            return null; // sem o jogo nem a pasta é a certa: o aviso da pasta do jogo já diz isso
        if (r.Missing.Count > 0)
            return new PcItem("game-hash", PcItem.Bad, Tr.T("Faltam arquivos do jogo"),
                Tr.F("Não estão na pasta do jogo: {0}. O dump está incompleto: copie a pasta inteira de novo.", string.Join(", ", r.Missing)), FixAction.ChangeFolder, Tr.T("ESCOLHER OUTRA PASTA"));
        var exe = r.Different.Contains("game_scarlett_master.exe");
        return new PcItem("game-hash", PcItem.Warn, exe ? Tr.T("O jogo não é a versão 1.0.2.1") : Tr.T("Arquivos do jogo diferentes do esperado"),
            exe ? Tr.T("O game_scarlett_master.exe não bate com a versão 1.0.2.1, a que os ports rodam: é outra versão ou o arquivo está corrompido. O jogo pode não abrir ou cair.")
                : Tr.F("Não batem com a versão 1.0.2.1: {0}. Pode ser um dump corrompido; se o jogo cair, copie a pasta inteira de novo.", string.Join(", ", r.Different)));
    }
}
