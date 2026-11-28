namespace LauncherDoRafa;

public enum ShortcutPlace { Desktop, StartMenu }

/// <summary>
/// Atalhos "Launcher do Rafa" na área de trabalho e no Menu Iniciar do usuário atual (sem precisar de administrador).
/// O launcher não tem instalador: o atalho aponta para onde o .exe estiver, e a auto-atualização troca o .exe
/// no mesmo caminho, então o atalho continua valendo. Se a pessoa mudar o .exe de pasta, Refresh() corrige.
/// </summary>
public static class Shortcuts
{
    private const string Name = "Launcher do Rafa.lnk";

    public static bool Supported => OperatingSystem.IsWindows() && Environment.ProcessPath is not null;

    private static string? Exe => Environment.ProcessPath;

    public static string PathOf(ShortcutPlace place) => System.IO.Path.Combine(
        Environment.GetFolderPath(place == ShortcutPlace.Desktop
            ? Environment.SpecialFolder.DesktopDirectory   // segue a área de trabalho do OneDrive, se houver
            : Environment.SpecialFolder.Programs),         // Menu Iniciar > Programas, do usuário
        Name);

    public static bool Exists(ShortcutPlace place) => Supported && File.Exists(PathOf(place));

    /// <summary>Cria (ou recria apontando para o .exe atual) ou remove o atalho.</summary>
    public static void Set(ShortcutPlace place, bool enabled)
    {
        if (!Supported) return;
        var lnk = PathOf(place);
        if (!enabled)
        {
            if (File.Exists(lnk)) File.Delete(lnk);
            return;
        }
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(lnk)!);
        Write(lnk, Exe!);
    }

    /// <summary>Atalhos que já existem mas apontam para outro lugar (o .exe mudou de pasta) são corrigidos.</summary>
    public static void Refresh()
    {
        if (!Supported) return;
        foreach (var place in Enum.GetValues<ShortcutPlace>())
        {
            try
            {
                var lnk = PathOf(place);
                if (!File.Exists(lnk)) continue;
                if (!string.Equals(TargetOf(lnk), Exe, StringComparison.OrdinalIgnoreCase)) Write(lnk, Exe!);
            }
            catch { /* atalho é conforto, nunca impede o launcher de abrir */ }
        }
    }

    // WScript.Shell é o jeito padrão do Windows de ler/gravar .lnk sem dependências extras.
    private static dynamic Shell() => OperatingSystem.IsWindows()
        ? Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!
        : throw new PlatformNotSupportedException();

    private static void Write(string lnk, string exe)
    {
        var s = Shell().CreateShortcut(lnk);
        s.TargetPath = exe;
        s.WorkingDirectory = System.IO.Path.GetDirectoryName(exe);
        s.IconLocation = exe + ",0";
        s.Description = "Launcher do Rafa · Victory NVIDIA";
        s.Save();
    }

    private static string TargetOf(string lnk) => (string)Shell().CreateShortcut(lnk).TargetPath;
}
