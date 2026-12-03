using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LauncherDoRafa;

/// <summary>
/// Placa(s) de vídeo e versão do driver. A pré-compilação do Victory vale para a placa e o driver em que foi feita
/// (warm.rs: o driver guarda os pipelines por programa e placa), então mudou aqui, vale pré-compilar de novo.
///
/// Quais placas: as que o DirectX (DXGI) vê agora. A lista de placas do registro guarda também as que já foram
/// tiradas do PC (trocou a GTX 1060 por uma RTX 4060: a 1060 continua lá, e vinha primeiro na ordem alfabética).
/// Do registro vem só a versão do driver, das placas que o DXGI confirmou. Sem DXGI, a lista do registro inteira.
/// </summary>
public static class GpuInfo
{
    private const string DisplayClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    private static readonly Lazy<string> Cached = new(Read);

    /// <summary>Ex.: "NVIDIA GeForce RTX 4070 32.0.15.6094". Vazio se não deu para ler.</summary>
    public static string Current => Cached.Value;

    /// <summary>
    /// Se duas leituras (a de uma pré-compilação e a de agora) são dos mesmos drivers. Uma placa a mais ou a menos na
    /// lista não é driver novo: num notebook com duas placas, a dedicada some do DXGI quando está desligada, e a lista
    /// mudava de uma abertura para a outra (o launcher pedia para refazer os shaders toda hora). Só conta como driver
    /// novo quando cada lado tem uma placa que o outro não tem igual (a mesma placa com outra versão).
    /// </summary>
    public static bool SameDrivers(string a, string b)
    {
        if (a == b) return true;
        var x = a.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var y = b.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return x.IsSubsetOf(y) || y.IsSubsetOf(x);
    }

    private static ulong _vram;

    /// <summary>A maior memória de vídeo dedicada entre as placas (bytes; 0 = não deu para saber).</summary>
    public static ulong VideoMemory { get { _ = Cached.Value; return _vram; } }

    private sealed record RegCard(string Desc, string Version, string Matching);

    private static string Read()
    {
        if (!OperatingSystem.IsWindows()) return "";
        try
        {
            var reg = RegistryCards();
            var present = PresentAdapters();
            List<string> cards;
            if (present is { Count: > 0 })
            {
                _vram = present.Max(a => a.Vram);
                cards = present.Select(a =>
                {
                    // ven_10de&dev_2882 no MatchingDeviceId do registro = a mesma placa: de lá vem a versão do driver
                    var id = $"ven_{a.Vendor:x4}&dev_{a.Device:x4}";
                    var r = reg.FirstOrDefault(x => x.Matching.Contains(id, StringComparison.OrdinalIgnoreCase));
                    return $"{r?.Desc ?? a.Name} {r?.Version}".Trim();
                }).ToList();
            }
            else cards = reg.Select(r => $"{r.Desc} {r.Version}".Trim()).ToList();
            cards.Sort(StringComparer.Ordinal);
            return string.Join(" | ", cards.Distinct());
        }
        catch { return ""; }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")] // só chamada depois do OperatingSystem.IsWindows() do Read
    private static List<RegCard> RegistryCards()
    {
        var list = new List<RegCard>();
        using var cls = Registry.LocalMachine.OpenSubKey(DisplayClass);
        if (cls is null) return list;
        foreach (var name in cls.GetSubKeyNames())
        {
            if (name.Length != 4 || !name.All(char.IsAsciiDigit)) continue;
            using var k = cls.OpenSubKey(name);
            if (k?.GetValue("DriverDesc") is not string desc || desc.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(new RegCard(desc, k.GetValue("DriverVersion") as string ?? "", k.GetValue("MatchingDeviceId") as string ?? ""));
        }
        return list;
    }

    // ------------------------------------------------------------------ DXGI: as placas que existem agora

    private readonly record struct Adapter(string Name, uint Vendor, uint Device, ulong Vram);

    /// <summary>As placas físicas que o DXGI enumera (sem o "Microsoft Basic Render", que é software). null = não deu.</summary>
    private static List<Adapter>? PresentAdapters()
    {
        IntPtr factory = IntPtr.Zero;
        try
        {
            var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
            if (CreateDXGIFactory1(ref iid, out factory) < 0 || factory == IntPtr.Zero) return null;
            var enumAdapters1 = Method<EnumAdapters1Fn>(factory, 12);
            var list = new List<Adapter>();
            for (uint i = 0; i < 16; i++)
            {
                if (enumAdapters1(factory, i, out var adapter) < 0 || adapter == IntPtr.Zero) break; // DXGI_ERROR_NOT_FOUND: acabou
                try
                {
                    if (Method<GetDesc1Fn>(adapter, 10)(adapter, out var desc) < 0) continue;
                    if ((desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) != 0) continue;
                    list.Add(new Adapter(desc.Description.Trim(), desc.VendorId, desc.DeviceId, desc.DedicatedVideoMemory.ToUInt64()));
                }
                finally { Release(adapter); }
            }
            return list;
        }
        catch { return null; }
        finally { if (factory != IntPtr.Zero) Release(factory); }
    }

    private const uint DXGI_ADAPTER_FLAG_SOFTWARE = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public uint AdapterLuidLow;
        public int AdapterLuidHigh;
        public uint Flags;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1Fn(IntPtr self, uint index, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1Fn(IntPtr self, out DXGI_ADAPTER_DESC1 desc);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseFn(IntPtr self);

    /// <summary>A função número <paramref name="slot"/> da tabela do objeto COM (IUnknown = 0..2).</summary>
    private static T Method<T>(IntPtr com, int slot) where T : Delegate
    {
        var vtable = Marshal.ReadIntPtr(com);
        return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(vtable, slot * IntPtr.Size));
    }

    private static void Release(IntPtr com)
    {
        try { Method<ReleaseFn>(com, 2)(com); } catch { /* ignora */ }
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);
}
