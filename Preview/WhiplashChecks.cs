using System.Reflection;
using Avalonia.Controls;
using LauncherDoRafa;

internal static class WhiplashChecks
{
    public static void Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "ldr-whiplash-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        try
        {
            foreach (var port in new[] { Whiplash.AmdKey, Whiplash.NvidiaKey })
            {
                var w = new MainWindow(autoStart: false);
                w.Show(); w.DemoState(port == Whiplash.AmdKey ? "whipamdsettings" : "whipnvsettings");
                var settings = (Settings)typeof(MainWindow).GetField("_settings", flags)!.GetValue(w)!;
                settings.GamePath = root;
                settings.ExtraEnv[port] = "VICTORY_TEST_OLD=1";
                var folder = Whiplash.Folder(port);
                var oldExe = Path.Combine(folder, Whiplash.ExeName(port));
                var newExe = Path.Combine(folder, "v2", port == Whiplash.AmdKey ? "whiplash.exe" : "whiplash-nvidia.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, newExe))!);
                File.WriteAllText(Path.Combine(root, oldExe), "fixture");
                File.WriteAllText(Path.Combine(root, newExe), "fixture");
                var marker = System.Text.Json.JsonSerializer.Serialize(new { generation = 2, port = port == Whiplash.AmdKey ? "amd" : "nvidia", executable = Path.GetFileName(newExe), defaults = new Dictionary<string, string>() });
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.Combine(root, newExe))!, "whiplash-runtime.json"), marker);
                var refresh = typeof(MainWindow).GetMethod("RefreshWhiplashGeneration", flags)
                    ?? throw new Exception("Missing install/rollback refresh hook");
                string[] Keys() => ((Dictionary<string, ComboBox>)typeof(MainWindow).GetField("_settingsCombos", flags)!.GetValue(w)!).Keys.ToArray();
                settings.SetInstalled(root, new InstallRecord { Tag = "v2.0.0", Exe = newExe }, port);
                refresh.Invoke(w, [false]);
                if (!Keys().All(k => k.StartsWith("W2_")) || Keys().Length == 0) throw new Exception("v1 -> v2 retained stale controls: " + port);
                var envText = typeof(MainWindow).GetMethod("ExtraEnvText", flags)!;
                if ((string)envText.Invoke(w, [port])! != "") throw new Exception("v2 inherited legacy advanced settings");
                var prefixes = typeof(MainWindow).GetMethod("EnvPrefixes", flags)!;
                if (!((string[])prefixes.Invoke(w, [port])!).Contains("WHIPLASH_")) throw new Exception("v2 rejects its WHIPLASH variables");
                settings.SetInstalled(root, new InstallRecord { Tag = "v2026.11.29-b1", Exe = oldExe }, port);
                refresh.Invoke(w, [true]);
                if (Keys().Any(k => k.StartsWith("W2_")) || Keys().Length == 0) throw new Exception("v2 -> v1 retained stale controls: " + port);
                if ((string)envText.Invoke(w, [port])! != "VICTORY_TEST_OLD=1") throw new Exception("Rollback lost legacy advanced settings");
                w.Close();
            }
            Console.WriteLine("PASS: AMD and NVIDIA live upgrade/rollback settings");
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
