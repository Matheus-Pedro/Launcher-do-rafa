using System.Text.Json;
using System.IO.Compression;
using LauncherDoRafa;

var root = Path.Combine(Path.GetTempPath(), "ldr-whiplash-v2-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
int passed = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); passed++; }
try
{
    var package = Path.Combine(root, "package");
    Directory.CreateDirectory(package);
    var exe = Path.Combine(package, "whiplash-nvidia.exe");
    File.WriteAllText(exe, "fixture");
    Check(SaveBackups.NotASaveFolder(package), "Whiplash binary folder must never be treated as a save folder");
    Check(!WhiplashV2.IsV2(exe), "Unmarked legacy executable must remain legacy");
    File.WriteAllText(Path.Combine(package, "whiplash-runtime.json"), "{\"generation\":2,\"port\":\"nvidia\",\"executable\":\"whiplash-nvidia.exe\",\"defaults\":{}}");
    Check(WhiplashV2.IsV2(exe), "v2 manifest must be recognized");
    var options = new Dictionary<string, string> { ["W2_CONSOLE"] = "s", ["W2_FPS"] = "40" };
    var nv = WhiplashV2.PlayInfo(Whiplash.NvidiaKey, exe, Path.Combine(root, "game with spaces"), options, Path.Combine(root, "nv-home"));
    Check(nv.ArgumentList[0] == "run" && nv.ArgumentList.Contains("--execute"), "NVIDIA v2 must use run --execute");
    Check(!nv.ArgumentList.Contains("play"), "NVIDIA v2 must never use play");
    Check(nv.ArgumentList.Contains("series-s"), "Console selection must reach CLI");
    Check(nv.Environment["WHIPLASH_FRAME_RATE"] == "40", "FPS launch override must reach runtime");
    Check(nv.Environment["WHIPLASH_DATA_DIR"] == Path.Combine(root, "nv-home", "data"), "v2 data must be isolated");
    Check(nv.Environment["WHIPLASH_DLSS_PATH"]!.Contains("nvidia-sdk"), "Direct NGX must receive DLSS path");
    var amd = WhiplashV2.PlayInfo(Whiplash.AmdKey, exe, root, new(), Path.Combine(root, "amd-home"));
    Check(amd.ArgumentList[0] == "run", "AMD v2 CLI");
    Check(amd.Environment["WHIPLASH_MEMORY_CARD_MB"] is not null, "AMD memory budget must be supplied");
    Check(!amd.Environment.Keys.Any(k => k.StartsWith("VICTORY_")), "v2 cannot inherit legacy environment");

    var legacy = Path.Combine(root, "old"); var current = Path.Combine(root, "v2");
    var oldSave = Path.Combine(legacy, "data", Whiplash.TitleId, "saves");
    var newSave = Path.Combine(current, "data", Whiplash.TitleId, "saves");
    Directory.CreateDirectory(oldSave); File.WriteAllText(Path.Combine(oldSave, "slot.dat"), "old-progress");
    var oldStorage = Path.Combine(legacy, "data", Whiplash.TitleId, "storage");
    Directory.CreateDirectory(oldStorage); File.WriteAllText(Path.Combine(oldStorage, "profile.dat"), "old-profile");
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(oldSave)!, "settings.ini"), "old-graphics");
    WhiplashV2.CopySaves(legacy, current);
    Check(File.ReadAllText(Path.Combine(newSave, "slot.dat")) == "old-progress", "Initial save copy");
    Check(File.Exists(Path.Combine(current, "data", Whiplash.TitleId, "storage", "profile.dat")), "Copy storage together with saves");
    Check(!File.Exists(Path.Combine(current, "data", Whiplash.TitleId, "settings.ini")), "Do not import old graphics config");
    File.WriteAllText(Path.Combine(newSave, "slot.dat"), "new-progress");
    WhiplashV2.CopySaves(legacy, current);
    Check(File.ReadAllText(Path.Combine(newSave, "slot.dat")) == "new-progress", "Never overwrite v2 progress");
    Check(File.ReadAllText(Path.Combine(oldSave, "slot.dat")) == "old-progress", "Never change legacy save");
    var noManifestSave = Path.Combine(legacy, "data", "00000000", "saves");
    Directory.CreateDirectory(noManifestSave); File.WriteAllText(Path.Combine(noManifestSave, "slot.dat"), "no-manifest-progress");
    var noManifestHome = Path.Combine(root, "v2-no-manifest");
    WhiplashV2.CopySaves(legacy, noManifestHome, "00000000");
    Check(File.ReadAllText(Path.Combine(noManifestHome, "data", "00000000", "saves", "slot.dat")) == "no-manifest-progress", "Preserve progress without MicrosoftGame.config");

    var cfg = new Config();
    var source = PortSource.WhipNv(cfg);
    Check(source.MirrorPrefix == "whiplash-v2-nvidia-", "New releases must be invisible to legacy clients");
    Check(source.SubDir.Replace('\\', '/').EndsWith("/v2"), "New install must not mix binaries with legacy");
    Check(source.LegacySource?.MirrorPrefix == "whiplash-nvidia-", "Legacy versions remain available");
    Check(Updater.IsLegacyWhiplashVersion("v2026.11.29-b1"), "Date tags are legacy");
    Check(!Updater.IsLegacyWhiplashVersion("v2.0.0"), "v2 semver is current");
    var legacyPackage = Path.Combine(root, "legacy-package"); Directory.CreateDirectory(legacyPackage);
    var legacyNv = Path.Combine(legacyPackage, "whiplash-nvidia.exe"); File.WriteAllText(legacyNv, "fixture");
    var settings = new Settings();
    var legacyStart = Whiplash.PlayInfo(Whiplash.NvidiaKey, legacyNv, root, settings);
    Check(legacyStart.ArgumentList[0] == "play", "Old NVIDIA must retain play command");
    Check(legacyStart.Environment["VICTORY_HOME"] == Whiplash.Home(Whiplash.NvidiaKey), "Old data path stays unchanged");
    var legacyAmd = Whiplash.PlayInfo(Whiplash.AmdKey, Path.Combine(legacyPackage, "victory.exe"), root, settings);
    Check(legacyAmd.Environment.ContainsKey("VICTORY_GAME_DIR"), "Old AMD retains VICTORY environment");
    Check(Whiplash.PreloadSteps(Whiplash.NvidiaKey, exe, root, settings).Length == 0, "v2 NVIDIA has no fake preload step");
    WhiplashV2.Saved(Whiplash.AmdKey, settings)["W2_FPS"] = "40";
    Check(settings.WhipAmdOptions.Count == 0, "v2 settings never overwrite legacy settings");
    using (var memory = new MemoryStream())
    using (var zip = new ZipArchive(memory, ZipArchiveMode.Update))
    {
        bool rejected = false;
        try { WhiplashV2.ValidatePackage(zip, "whiplash-nvidia.exe"); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "Incomplete v2 packages must be rejected before installation");
    }
    foreach (var file in args.Where(File.Exists))
    {
        using var zip = ZipFile.OpenRead(file);
        var binary = Path.GetFileName(file).Contains("-amd-") ? "whiplash.exe" : "whiplash-nvidia.exe";
        WhiplashV2.ValidatePackage(zip, binary);
        Check(zip.GetEntry("LICENSE") is not null && zip.GetEntry("THIRD-PARTY-NOTICES.txt") is not null, "Real package must carry licenses");
        Console.WriteLine("Verified compiled package: " + Path.GetFileName(file));
    }
    Console.WriteLine($"PASS: {passed} Whiplash assertions");
}
finally { Directory.Delete(root, recursive: true); }
