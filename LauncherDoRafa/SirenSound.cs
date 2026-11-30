using System.Runtime.InteropServices;

namespace LauncherDoRafa;

/// <summary>
/// A sirene da abertura: Assets/sirene.wav (2,6 s, o tempo da introdução, com o volume subindo no começo e sumindo no
/// fim). Sem o arquivo, uma sirene feita aqui mesmo (Build). Toca pelo próprio Windows (PlaySound, da memória, sem esperar).
/// </summary>
public static class SirenSound
{
    private const int Rate = 22050;
    private static byte[]? _wav;
    private static GCHandle _pinned;

    /// <summary>O WAV (mono, 16 bits) de <paramref name="seconds"/> segundos.</summary>
    public static byte[] Build(double seconds)
    {
        var n = (int)(seconds * Rate);
        var samples = new short[n];
        double phaseA = 0, phaseB = 0;
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)Rate;
            // wail: 650 Hz até 1350 Hz e volta, a cada 1,3 s; a segunda sirene um pouco atrás e mais grave
            var fA = 650 + 700 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * t / 1.3));
            var fB = 600 + 650 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * (t - 0.35) / 1.45));
            phaseA += 2 * Math.PI * fA / Rate;
            phaseB += 2 * Math.PI * fB / Rate;
            // um pouco de harmônicos dá o timbre de alto-falante de viatura (sem chiado)
            var a = Math.Sin(phaseA) + 0.30 * Math.Sin(2 * phaseA) + 0.12 * Math.Sin(3 * phaseA);
            var b = Math.Sin(phaseB) + 0.30 * Math.Sin(2 * phaseB) + 0.12 * Math.Sin(3 * phaseB);
            var bIn = Math.Clamp((t - 0.35) / 0.4, 0, 1); // a segunda chega depois
            var env = Math.Clamp(t / 0.25, 0, 1) * Math.Clamp((seconds - t) / 0.6, 0, 1);
            var v = 0.16 * env * (a + 0.7 * bIn * b);
            samples[i] = (short)Math.Clamp(v * short.MaxValue, short.MinValue, short.MaxValue);
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        var data = n * 2;
        w.Write("RIFF"u8); w.Write(36 + data); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(data);
        foreach (var s in samples) w.Write(s);
        w.Flush();
        return ms.ToArray();
    }

    private static byte[]? _ready;

    /// <summary>Lê o som antes (em segundo plano), para o Play começar na hora, junto com a imagem.</summary>
    public static void Prepare()
    {
        try { _ready ??= FromAssets() ?? Build(2.6); } catch { /* sem som */ }
    }

    /// <summary>Começa a tocar (sem esperar). Fora do Windows ou sem som: não faz nada.</summary>
    public static void Play(double seconds)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            Stop();
            _wav = _ready ?? FromAssets() ?? Build(seconds);
            _pinned = GCHandle.Alloc(_wav, GCHandleType.Pinned); // o Windows lê da memória enquanto toca
            PlaySound(_pinned.AddrOfPinnedObject(), IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
        }
        catch { /* sem som: a introdução segue igual */ }
    }

    /// <summary>O som da abertura que vai dentro do launcher (Assets/sirene.wav), se tiver.</summary>
    private static byte[]? FromAssets()
    {
        try
        {
            var uri = new Uri("avares://LauncherDoRafa/Assets/sirene.wav");
            if (!Avalonia.Platform.AssetLoader.Exists(uri)) return null;
            using var s = Avalonia.Platform.AssetLoader.Open(uri);
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }
        catch { return null; }
    }

    public static void Stop()
    {
        if (!OperatingSystem.IsWindows()) return;
        try { PlaySound(IntPtr.Zero, IntPtr.Zero, 0); } catch { /* ignora */ }
        if (_pinned.IsAllocated) _pinned.Free();
        _wav = null;
    }

    private const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_MEMORY = 0x0004;

    [DllImport("winmm.dll", SetLastError = false)]
    private static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);
}
