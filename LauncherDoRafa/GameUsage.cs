using System.Runtime.InteropServices;

namespace LauncherDoRafa;

/// <summary>
/// O que o jogo usou do PC numa partida, medido pelo launcher em qualquer port (os números do F3 que não estão no
/// título da janela): a RAM do jogo, a memória reservada por ele, a memória de vídeo que ele ocupou, e o mínimo que
/// sobrou de RAM e de memória virtual no Windows. Vai junto da partida para o painel (SessionReport.Usage), para dar
/// para ver quem cai por falta de memória e quanto cada port pesa em cada placa.
///
/// Tudo lido de fora do jogo, numa thread do launcher, a cada 10 s (a memória de vídeo a cada 30 s): duas chamadas
/// do Windows por processo, nada dentro do jogo, nada por quadro.
/// </summary>
public static class GameUsage
{
    private const double GB = 1024.0 * 1024 * 1024;
    private static readonly object Gate = new();
    private static double _ramPeak, _commitPeak, _vramPeak;
    private static double _ramFreeMin = double.MaxValue, _commitFreeMin = double.MaxValue;
    private static int _samples, _busy;
    private static DateTime _last, _lastVram;

    public sealed record Result(double? RamGb, double? CommitGb, double? VramGb, double? RamFreeMinGb, double? CommitFreeMinGb, int Samples);

    /// <summary>Começa uma partida nova.</summary>
    public static void Reset()
    {
        lock (Gate)
        {
            _ramPeak = _commitPeak = _vramPeak = 0;
            _ramFreeMin = _commitFreeMin = double.MaxValue;
            _samples = 0;
            _last = _lastVram = DateTime.MinValue;
        }
    }

    /// <summary>Chamado no relógio da partida (2 s): mede no máximo a cada 10 s, fora da thread da tela.</summary>
    public static void Tick(IEnumerable<int> gamePids)
    {
        if (!OperatingSystem.IsWindows()) return;
        var now = DateTime.UtcNow;
        if (now - _last < TimeSpan.FromSeconds(10) || Interlocked.Exchange(ref _busy, 1) == 1) return;
        _last = now;
        var pids = gamePids.Distinct().ToArray();
        var withVram = now - _lastVram >= TimeSpan.FromSeconds(30);
        if (withVram) _lastVram = now;
        _ = Task.Run(() =>
        {
            try { Sample(pids, withVram); }
            catch { /* sem a medida: a partida vai sem ela */ }
            finally { Interlocked.Exchange(ref _busy, 0); }
        });
    }

    /// <summary>O resumo da partida (null onde não deu para medir).</summary>
    public static Result Take()
    {
        lock (Gate)
        {
            static double? Gb(double bytes) => bytes > 0 && bytes < double.MaxValue ? Math.Round(bytes / GB, 2) : null;
            return new Result(Gb(_ramPeak), Gb(_commitPeak), Gb(_vramPeak), Gb(_ramFreeMin), Gb(_commitFreeMin), _samples);
        }
    }

    private static void Sample(int[] pids, bool withVram)
    {
        double ram = 0, commit = 0;
        foreach (var pid in pids)
        {
            var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) continue;
            try
            {
                var c = new ProcessMemoryCountersEx { Cb = (uint)Marshal.SizeOf<ProcessMemoryCountersEx>() };
                if (K32GetProcessMemoryInfo(h, ref c, c.Cb)) { ram += (double)c.WorkingSetSize; commit += (double)c.PrivateUsage; }
            }
            finally { CloseHandle(h); }
        }
        if (ram <= 0) return; // o jogo já fechou
        var st = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        var ok = GlobalMemoryStatusEx(ref st);
        double vram = 0;
        if (withVram)
            foreach (var pid in pids) vram += DedicatedVideoMemory(pid);
        lock (Gate)
        {
            _samples++;
            _ramPeak = Math.Max(_ramPeak, ram);
            _commitPeak = Math.Max(_commitPeak, commit);
            _vramPeak = Math.Max(_vramPeak, vram);
            if (ok)
            {
                _ramFreeMin = Math.Min(_ramFreeMin, st.AvailPhys);
                _commitFreeMin = Math.Min(_commitFreeMin, st.AvailPageFile);
            }
        }
    }

    /// <summary>
    /// A memória de vídeo dedicada que o processo ocupa, pelo contador do Windows que o Gerenciador de Tarefas mostra
    /// ("GPU Process Memory", uma instância por placa: pid_N_luid_...). 0 = não deu para ler.
    /// </summary>
    private static double DedicatedVideoMemory(int pid)
    {
        if (PdhOpenQueryW(null, IntPtr.Zero, out var query) != 0) return 0;
        try
        {
            if (PdhAddEnglishCounterW(query, $@"\GPU Process Memory(pid_{pid}_*)\Dedicated Usage", IntPtr.Zero, out var counter) != 0) return 0;
            if (PdhCollectQueryData(query) != 0) return 0;
            uint size = 0, count = 0;
            var rc = PdhGetFormattedCounterArrayW(counter, PDH_FMT_LARGE, ref size, ref count, IntPtr.Zero);
            if (rc != PDH_MORE_DATA || size == 0) return 0;
            var buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArrayW(counter, PDH_FMT_LARGE, ref size, ref count, buf) != 0) return 0;
                double total = 0;
                // PDH_FMT_COUNTERVALUE_ITEM_W em 64 bits: nome (8), estado (4), folga (4), valor (8) = 24 bytes
                for (var i = 0; i < count; i++)
                {
                    var at = buf + i * 24;
                    if (Marshal.ReadInt32(at, 8) is 0 or PDH_CSTATUS_NEW_DATA) total += Marshal.ReadInt64(at, 16);
                }
                return total;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        finally { PdhCloseQuery(query); }
    }

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint PDH_FMT_LARGE = 0x400;
    private const uint PDH_MORE_DATA = 0x800007D2;
    private const int PDH_CSTATUS_NEW_DATA = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCountersEx
    {
        public uint Cb, PageFaultCount;
        public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
            QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage, PrivateUsage;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] private static extern bool K32GetProcessMemoryInfo(IntPtr h, ref ProcessMemoryCountersEx c, uint cb);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQueryW(string? source, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint size, ref uint count, IntPtr buffer);
    [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(IntPtr query);
}
