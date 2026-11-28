using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace LauncherDoRafa;

/// <summary>Controles ligados no PC, separados pelo que o Victory consegue ler.</summary>
public sealed class ControllerScan
{
    /// <summary>Controles XInput (Xbox e os que se passam por ele: Steam Input, DS4Windows, x360ce...).</summary>
    public int Xbox;
    /// <summary>DualShock 4 / DualSense / DualSense Edge: o Victory lê direto (playstation.rs).</summary>
    public readonly List<string> PlayStation = new();
    /// <summary>Controles que o Victory não lê (Switch, DualShock 3, genéricos...).</summary>
    public readonly List<string> Unsupported = new();

    public bool Any => Xbox > 0 || PlayStation.Count > 0;
}

/// <summary>
/// Acha os controles como o Victory acha (crates/victory-hle/src/modules/gameinput.rs): XInput nos
/// slots 0-3 e, por HID, os de PlayStation (DualShock 4, DualSense, DualSense Edge). Outros controles HID
/// (Switch Pro, DualShock 3, genéricos) aparecem como "não lidos".
/// </summary>
public static partial class Controllers
{
    public static ControllerScan Scan()
    {
        var scan = new ControllerScan();
        if (!OperatingSystem.IsWindows()) return scan;
        try
        {
            for (uint slot = 0; slot < 4; slot++)
                if (XInputGetState(slot, out _) == 0) scan.Xbox++;
        }
        catch { /* sem xinput1_4.dll */ }

        var seen = new HashSet<(int, int)>();
        foreach (var (path, ids) in HidDevices()) Classify(scan, seen, path, ids);
        return scan;
    }

    /// <summary>Um dispositivo HID: caminho (com vid/pid) e ids de hardware (com o tipo, UP:0001_U:0005 = gamepad).</summary>
    public static void Classify(ControllerScan scan, HashSet<(int, int)> seen, string path, string[] ids)
    {
        var lower = path.ToLowerInvariant();
        if (lower.Contains("ig_")) return; // a parte HID de um controle XInput: já contado acima
        var m = UsbIds().Match(lower);
        if (!m.Success) m = BluetoothIds().Match(lower);
        if (!m.Success) return;
        var vid = Convert.ToInt32(m.Groups[1].Value, 16);
        var pid = Convert.ToInt32(m.Groups[2].Value, 16);
        var isPad = ids.Any(c => c.Contains("UP:0001_U:0005", StringComparison.OrdinalIgnoreCase)
                                     || c.Contains("UP:0001_U:0004", StringComparison.OrdinalIgnoreCase));
        var sony = SonyPad(vid, pid);
        if (sony is null && !isPad) return;
        if (!seen.Add((vid, pid))) return; // Bluetooth e coleções repetidas
        if (sony is not null) scan.PlayStation.Add(sony);
        else scan.Unsupported.Add(Name(vid, pid));
    }

    /// <summary>As mesmas ids de playstation.rs (Sony::of).</summary>
    private static string? SonyPad(int vid, int pid) => (vid, pid) switch
    {
        (0x054C, 0x05C4 or 0x09CC or 0x0BA0) => "DualShock 4",
        (0x054C, 0x0CE6) => "DualSense",
        (0x054C, 0x0DF2) => "DualSense Edge",
        _ => null,
    };

    private static string Name(int vid, int pid) => (vid, pid) switch
    {
        (0x054C, 0x0268) => "DualShock 3",
        (0x057E, _) => "Nintendo (Switch)",
        (0x045E, _) => Tr.T("Xbox (sem XInput)"),
        _ => Tr.F("controle genérico ({0})", $"{vid:X4}:{pid:X4}"),
    };

    [GeneratedRegex(@"vid_([0-9a-f]{4}).*?pid_([0-9a-f]{4})")]
    private static partial Regex UsbIds();
    [GeneratedRegex(@"vid&0002([0-9a-f]{4})_pid&([0-9a-f]{4})")]
    private static partial Regex BluetoothIds();

    // ---- XInput (o mesmo que o Victory pergunta)
    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState(uint slot, out XInputState state);

    // ---- dispositivos HID presentes (SetupAPI)
    private static readonly Guid HidInterface = new("4D1E55B2-F16F-11CF-88CB-001111000030");
    private const uint DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10, SPDRP_HARDWAREID = 0x1, SPDRP_COMPATIBLEIDS = 0x2;

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData { public int Size; public Guid Class; public int DevInst; public IntPtr Reserved; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(in Guid cls, IntPtr enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, in Guid cls, int index, ref SpDeviceInterfaceData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail, int size,
        out int required, ref SpDevinfoData info);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr set, ref SpDevinfoData info, uint property, out uint type,
        byte[]? buffer, int size, out int required);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    private static List<(string Path, string[] Compatible)> HidDevices()
    {
        var list = new List<(string, string[])>();
        var set = SetupDiGetClassDevsW(HidInterface, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;
        try
        {
            for (var i = 0; ; i++)
            {
                var iface = new SpDeviceInterfaceData { Size = Marshal.SizeOf<SpDeviceInterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, HidInterface, i, ref iface)) break;
                var info = new SpDevinfoData { Size = Marshal.SizeOf<SpDevinfoData>() };
                SetupDiGetDeviceInterfaceDetailW(set, ref iface, IntPtr.Zero, 0, out var needed, ref info);
                if (needed <= 0) continue;
                var buf = Marshal.AllocHGlobal(needed);
                try
                {
                    // cbSize da SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 em 64 bits
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetailW(set, ref iface, buf, needed, out _, ref info)) continue;
                    var path = Marshal.PtrToStringUni(buf + 4) ?? "";
                    // o tipo (HID_DEVICE_UP:0001_U:0005 = gamepad) vem nas ids de hardware da coleção HID
                    list.Add((path, [.. MultiSz(set, ref info, SPDRP_HARDWAREID), .. MultiSz(set, ref info, SPDRP_COMPATIBLEIDS)]));
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return list;
    }

    private static string[] MultiSz(IntPtr set, ref SpDevinfoData info, uint property)
    {
        SetupDiGetDeviceRegistryPropertyW(set, ref info, property, out _, null, 0, out var size);
        if (size <= 0) return [];
        var bytes = new byte[size];
        if (!SetupDiGetDeviceRegistryPropertyW(set, ref info, property, out _, bytes, size, out _)) return [];
        return System.Text.Encoding.Unicode.GetString(bytes).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }
}
