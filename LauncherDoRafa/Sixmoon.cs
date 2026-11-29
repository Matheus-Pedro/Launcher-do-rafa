namespace LauncherDoRafa;

/// <summary>
/// sixmoon (srmooon/sixmoon), em teste no launcher: o sixmoon.exe fica em &lt;pasta do jogo&gt;\sixmoon e abre o jogo com
/// "sixmoon.exe play &lt;game_scarlett_master.exe&gt;". Configurações, teclas e pré-tradução dos shaders ficam no menu F1
/// dele, dentro do jogo. Saves, logs, cache e configurações ficam em %SIXMOON_HOME% ou %LOCALAPPDATA%\sixmoon.
/// </summary>
public static class Sixmoon
{
    /// <summary>A pasta do sixmoon: %SIXMOON_HOME% ou %LOCALAPPDATA%\sixmoon (home() em play.rs).</summary>
    public static string Home
    {
        get
        {
            var home = Environment.GetEnvironmentVariable("SIXMOON_HOME");
            return !string.IsNullOrWhiteSpace(home)
                ? home
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "sixmoon");
        }
    }

    /// <summary>Onde ficam os saves (data\&lt;id do jogo&gt;\saves).</summary>
    public static string DataDir => Path.Combine(Home, "data");
}
