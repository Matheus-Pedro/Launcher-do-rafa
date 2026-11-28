using System.Text.Json;

namespace LauncherDoRafa;

public sealed class InstallRecord
{
    public string Tag { get; set; } = "";
    /// <summary>Executável instalado, relativo à pasta do jogo.</summary>
    public string Exe { get; set; } = "";
    /// <summary>Tamanho do arquivo baixado (para detectar se foi trocado/corrompido).</summary>
    public long Size { get; set; }
}

public sealed class TorrentFileRecord
{
    /// <summary>Relativo à pasta do jogo.</summary>
    public string Path { get; set; } = "";
    public long Size { get; set; }
}

/// <summary>Um torrent da pasta Extras que já terminou de baixar numa pasta do jogo.</summary>
public sealed class TorrentRecord
{
    public string Name { get; set; } = "";
    public List<TorrentFileRecord> Files { get; set; } = [];
}

/// <summary>Preferências de cada usuário, salvas em %APPDATA%\LauncherDoRafa\settings.json (migra do VictoryLauncher antigo).</summary>
public sealed class Settings
{
    public string GamePath { get; set; } = "";
    public Dictionary<string, InstallRecord> Installed { get; set; } = new();
    /// <summary>Já perguntamos sobre os atalhos (área de trabalho / Menu Iniciar)? Pergunta uma vez só.</summary>
    public bool ShortcutsAsked { get; set; }
    /// <summary>Torrents concluídos: pasta do jogo -> (infohash -> arquivos baixados).</summary>
    public Dictionary<string, Dictionary<string, TorrentRecord>> Torrents { get; set; } = new();

    public TorrentRecord? TorrentFor(string path, string key) =>
        Torrents.GetValueOrDefault(Key(path))?.GetValueOrDefault(key);

    public void SetTorrent(string path, string key, TorrentRecord rec)
    {
        if (!Torrents.TryGetValue(Key(path), out var d)) Torrents[Key(path)] = d = new();
        d[key] = rec;
    }

    private static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static string Dir => Path.Combine(AppData, "LauncherDoRafa");
    private static string OldFilePath => Path.Combine(AppData, "VictoryLauncher", "settings.json");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    private static string Key(string path) =>
        Path.GetFullPath(path).TrimEnd('\\', '/').ToLowerInvariant();

    public InstallRecord? InstalledFor(string path) =>
        string.IsNullOrWhiteSpace(path) ? null : Installed.GetValueOrDefault(Key(path));

    public void SetInstalled(string path, InstallRecord rec) => Installed[Key(path)] = rec;

    public static Settings Load()
    {
        try
        {
            var path = File.Exists(FilePath) ? FilePath : OldFilePath;
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new Settings();
        }
        catch { /* arquivo corrompido: começa do zero */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* não é fatal */ }
    }
}
