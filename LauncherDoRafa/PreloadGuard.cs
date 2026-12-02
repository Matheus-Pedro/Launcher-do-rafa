using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LauncherDoRafa;

/// <summary>
/// A pré-compilação de shaders sem pesar o PC nem ficar rodando escondida:
/// - Quantos processos de uma vez: pela RAM e pelos núcleos. Sozinho, o "warm" do Victory abre dois terços dos núcleos
///   (8 processos num PC comum), e cada um carrega o compilador do driver: num PC de 16 GB a RAM ia a 100% e o PC
///   travava (o próprio Victory anota isso: "the warm-up's 8 processes compile at once on 16 GB PCs"). Sem janela,
///   parecia um programa escondido comendo a memória.
/// - Tudo o que a pré-compilação abre fica num "job" do Windows que morre junto com o launcher: se o launcher fechar,
///   cair ou for encerrado pelo Gerenciador de Tarefas, nenhum processo de compilação continua rodando escondido.
/// </summary>
public static class PreloadGuard
{
    /// <summary>Processos de compilação ao mesmo tempo: 1 a cada 4 GB de RAM, até dois terços dos núcleos.</summary>
    public static int Jobs()
    {
        var cores = Math.Max(1, Environment.ProcessorCount);
        var byCores = Math.Max(1, cores * 2 / 3);
        var ramGb = TotalRamGb();
        var byRam = ramGb is { } r ? Math.Max(1, (int)(r / 4)) : byCores;
        return Math.Clamp(Math.Min(byCores, byRam), 1, cores);
    }

    /// <summary>RAM do PC em GB (null fora do Windows ou sem resposta).</summary>
    public static double? TotalRamGb()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            var st = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            return GlobalMemoryStatusEx(ref st) ? st.TotalPhys / 1073741824.0 : null;
        }
        catch { return null; }
    }

    private static readonly Dictionary<string, (DateTime When, bool Has)> Known = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// O .exe do port conhece essa opção? (procura o nome dentro do arquivo). Uma versão antiga que não conhece
    /// "--set" ou a variável recusaria a linha inteira: nela, a pré-compilação segue como antes.
    /// </summary>
    public static bool ExeMentions(string exe, string text)
    {
        try
        {
            var when = File.GetLastWriteTimeUtc(exe);
            var key = exe + "|" + text;
            lock (Known)
                if (Known.TryGetValue(key, out var k) && k.When == when) return k.Has;
            var needle = System.Text.Encoding.ASCII.GetBytes(text);
            var has = false;
            using (var f = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20))
            {
                var buf = new byte[(1 << 20) + needle.Length];
                var carry = 0;
                int n;
                while (!has && (n = f.Read(buf, carry, buf.Length - carry)) > 0)
                {
                    var len = carry + n;
                    has = buf.AsSpan(0, len).IndexOf(needle) >= 0;
                    carry = Math.Min(needle.Length - 1, len);
                    Array.Copy(buf, len - carry, buf, 0, carry);
                }
            }
            lock (Known) Known[key] = (when, has);
            return has;
        }
        catch { return false; }
    }

    /// <summary>
    /// "play ... --set VICTORY_PRELOAD_JOBS=N" (ou SIXMOON_, DONNIE_; o Darner pré-compila com "preload --jobs", sem o play): o play limpa as VICTORY_* que não conhece antes de
    /// começar, então a variável só chega no "preload" pelo --set. Só se o .exe conhece a opção.
    /// </summary>
    public static void LimitPlayPreload(ProcessStartInfo psi, string prefix)
    {
        var name = prefix + "PRELOAD_JOBS";
        if (!ExeMentions(psi.FileName, name) || !ExeMentions(psi.FileName, "NAME=VALUE")) return;
        psi.ArgumentList.Add("--set");
        psi.ArgumentList.Add($"{name}={Jobs()}");
    }

    // ------------------------------------------------------------------ job do Windows (morre com o launcher)

    private static IntPtr _job;
    private static readonly object Gate = new();

    /// <summary>Põe o processo (e o que ele abrir depois) no job que o Windows encerra quando o launcher acaba.</summary>
    public static void TieToLauncher(Process p)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            lock (Gate)
            {
                if (_job == IntPtr.Zero)
                {
                    var job = CreateJobObjectW(IntPtr.Zero, null);
                    if (job == IntPtr.Zero) return;
                    var info = new JobObjectExtendedLimitInformation();
                    info.Basic.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
                    var size = Marshal.SizeOf<JobObjectExtendedLimitInformation>();
                    var ptr = Marshal.AllocHGlobal(size);
                    try
                    {
                        Marshal.StructureToPtr(info, ptr, false);
                        if (!SetInformationJobObject(job, JobObjectExtendedLimitInformationClass, ptr, (uint)size)) { CloseHandle(job); return; }
                    }
                    finally { Marshal.FreeHGlobal(ptr); }
                    _job = job; // fica aberto até o launcher acabar: aí o Windows fecha e encerra tudo o que está nele
                }
                AssignProcessToJobObject(_job, p.Handle);
            }
        }
        catch { /* sem o job: o Stop/Kill do launcher continua valendo */ }
    }

    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;
    private const int JobObjectExtendedLimitInformationClass = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters { public ulong R, W, O, RB, WB, OB; }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation Basic;
        public IoCounters Io;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObjectW(IntPtr attrs, string? name);
    [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint size);
    [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
}
