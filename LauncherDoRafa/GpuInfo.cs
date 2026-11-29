using Microsoft.Win32;

namespace LauncherDoRafa;

/// <summary>
/// Placa(s) de vídeo e versão do driver, do registro do Windows. A pré-compilação do Victory vale para a
/// placa e o driver em que foi feita (warm.rs: o driver guarda os pipelines por programa e placa), então
/// mudou aqui, vale pré-compilar de novo.
/// </summary>
public static class GpuInfo
{
    private const string DisplayClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    private static readonly Lazy<string> Cached = new(Read);

    /// <summary>Ex.: "NVIDIA GeForce RTX 4070 32.0.15.6094". Vazio se não deu para ler.</summary>
    public static string Current => Cached.Value;

    private static string Read()
    {
        if (!OperatingSystem.IsWindows()) return "";
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(DisplayClass);
            if (cls is null) return "";
            var cards = new List<string>();
            foreach (var name in cls.GetSubKeyNames())
            {
                if (name.Length != 4 || !name.All(char.IsAsciiDigit)) continue;
                using var k = cls.OpenSubKey(name);
                if (k?.GetValue("DriverDesc") is not string desc || desc.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)) continue;
                cards.Add($"{desc} {k.GetValue("DriverVersion") as string}".Trim());
            }
            cards.Sort(StringComparer.Ordinal);
            return string.Join(" | ", cards.Distinct());
        }
        catch { return ""; }
    }
}
