using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LauncherDoRafa;

/// <summary>
/// "Modo jogo": enquanto o jogo roda e o launcher está escondido perto do relógio (para contar quem está jogando e
/// voltar quando o jogo fechar), ele não pode tirar nada do jogo. Então:
///   - prioridade "ociosa" no Windows: só usa o processador quando nada mais quer (o jogo sempre passa na frente);
///   - modo de eficiência (EcoQoS, Windows 10 1709+ / 11): o Windows põe o launcher nos núcleos econômicos e em
///     frequência baixa, sem disputar com o jogo;
///   - devolve a memória: coleta o que sobrou e tira as páginas da RAM (o Windows usa para o jogo; o launcher só
///     volta a usar se precisar). Importa nos PCs de 16 GB, onde falta memória é a queda mais comum.
/// A janela escondida não desenha nada (não usa a placa de vídeo), e as animações e buscas param (MainWindow).
/// Ao sair do modo (o jogo fechou ou a pessoa abriu a janela), tudo volta ao normal.
/// </summary>
public static class QuietMode
{
    public static bool Active { get; private set; }

    public static void Enter()
    {
        if (Active) return;
        Active = true;
        SetPriority(ProcessPriorityClass.Idle);
        SetEfficiency(true);
        Trim();
    }

    public static void Leave()
    {
        if (!Active) return;
        Active = false;
        SetEfficiency(false);
        SetPriority(ProcessPriorityClass.Normal);
    }

    /// <summary>Devolve ao Windows a memória que o launcher não está usando.</summary>
    public static void Trim()
    {
        try
        {
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            if (OperatingSystem.IsWindows()) SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
        }
        catch { /* não é importante */ }
    }

    private static void SetPriority(ProcessPriorityClass p)
    {
        try { using var me = Process.GetCurrentProcess(); me.PriorityClass = p; }
        catch { /* sem permissão: segue como está */ }
    }

    /// <summary>EcoQoS: PROCESS_POWER_THROTTLING_EXECUTION_SPEED ligado (economia) ou desligado (normal).</summary>
    private static void SetEfficiency(bool on)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var state = new PowerThrottlingState { Version = 1, ControlMask = ExecutionSpeed, StateMask = on ? ExecutionSpeed : 0 };
            SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf<PowerThrottlingState>());
        }
        catch { /* Windows antigo: só a prioridade */ }
    }

    private const int ProcessPowerThrottling = 4;
    private const uint ExecutionSpeed = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottlingState
    {
        public uint Version, ControlMask, StateMask;
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);
    [DllImport("kernel32.dll")] private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PowerThrottlingState info, uint size);
}
