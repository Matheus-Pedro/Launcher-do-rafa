using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace LauncherDoRafa;

public static class Elevation
{
    public static bool IsAdmin
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Reabre o launcher pedindo permissão de administrador (UAC). Retorna false se o usuário recusar.</summary>
    public static bool RelaunchAsAdmin()
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is null) return false;
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath, SingleInstance.RelaunchArg) { UseShellExecute = true, Verb = "runas" });
            return true;
        }
        catch (Win32Exception) { return false; }
    }
}
