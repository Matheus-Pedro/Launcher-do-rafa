using System.Diagnostics;

namespace LauncherDoRafa;

/// <summary>
/// Abrir um port sem janela preta, com o que ele escreve num arquivo (o TERMINAL da página do port lê esse arquivo).
///
/// Pelo cmd.exe escondido, com a saída redirecionada para o arquivo ("&gt; log 2&gt;&amp;1"), e não por um pipe do launcher:
/// assim o port continua escrevendo mesmo se o launcher fechar (num pipe quebrado, os programas em Rust caem ao
/// escrever). A entrada vem do NUL: um "Press any key" ou um "pause" não fica esperando para sempre numa janela que
/// ninguém vê. O código de saída do cmd é o do port.
/// </summary>
public static class HiddenRun
{
    public static ProcessStartInfo ToFile(ProcessStartInfo psi, string log)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        string inner;
        if (Path.GetFileName(psi.FileName).Equals("cmd.exe", StringComparison.OrdinalIgnoreCase))
        {
            // um .bat já montado como /c ""<bat>" <args>": o que está entre as aspas de fora
            var a = psi.Arguments.Trim();
            int i = a.IndexOf('"'), j = a.LastIndexOf('"');
            inner = i >= 0 && j > i ? a[(i + 1)..j] : a.StartsWith("/c ", StringComparison.OrdinalIgnoreCase) ? a[3..] : a;
        }
        else
            inner = Quote(psi.FileName) + (psi.ArgumentList.Count > 0 ? " " + string.Join(' ', psi.ArgumentList.Select(Quote))
                                           : psi.Arguments.Length > 0 ? " " + psi.Arguments : "");
        var w = new ProcessStartInfo("cmd.exe")
        {
            Arguments = $"/d /s /c \"{inner} < NUL > {Quote(log)} 2>&1\"",
            WorkingDirectory = psi.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        // as variáveis do port (as limpas pelo PortEnv, as do CONFIGURAR e as extras), não as do launcher
        w.Environment.Clear();
        foreach (var (k, v) in psi.Environment) w.Environment[k] = v;
        return w;
    }

    /// <summary>Um argumento entre aspas (as aspas de dentro com barra, como os programas do Windows leem).</summary>
    public static string Quote(string a) => "\"" + a.Replace("\"", "\\\"") + "\"";

    /// <summary>
    /// Para os scripts PowerShell dos ports (VIctory AMD, mandy): troca o Start-Process deles, só nesta execução, por
    /// um que abre o programa no mesmo console escondido (-NoNewWindow) com a saída nos arquivos do launcher. Sem isso
    /// o jogo abriria a janela preta dele. filesFor: o nome do programa → (saída, erros), ou null para deixar como está.
    /// </summary>
    public static string PowerShellStartProcessOverride(params (string Like, string Out, string Err)[] rules)
    {
        static string Q(string v) => "'" + v.Replace("'", "''") + "'";
        var cases = string.Concat(rules.Select(r =>
            $"if ($n -like {Q(r.Like)}) {{ Microsoft.PowerShell.Management\\Start-Process @args -NoNewWindow -RedirectStandardOutput {Q(r.Out)} -RedirectStandardError {Q(r.Err)}; return }} "));
        // quem já pediu o mesmo console ou já redireciona a saída: fica como está (parâmetro repetido daria erro)
        return "function Start-Process { $i = [array]::IndexOf($args, '-FilePath'); $n = if ($i -ge 0) { [IO.Path]::GetFileName([string]$args[$i + 1]) } else { '' }; " +
               "if ($args -contains '-NoNewWindow' -or $args -contains '-RedirectStandardOutput') { $n = '' }; " +
               cases + "Microsoft.PowerShell.Management\\Start-Process @args }; ";
    }
}

/// <summary>
/// Abre um programa como filho direto do launcher, sem janela (CREATE_NO_WINDOW), com a saída e os erros num arquivo
/// e a entrada do NUL, pelo CreateProcessW do Windows. É o jeito do Windows deixar o jogo ficar na frente com o foco:
/// filho direto de quem está na frente (o launcher, no clique do JOGAR). Pelo cmd escondido no meio, o jogo era "neto"
/// e aparecia sem o foco (controle e teclado sem resposta). O arquivo continua recebendo mesmo se o launcher fechar.
/// </summary>
public static class DirectRun
{
    /// <summary>
    /// Started = o programa foi aberto (Process pode vir null se ele já saiu: não abrir de novo!). Started false = não
    /// abriu (fora do Windows ou o CreateProcess recusou): quem chama abre do outro jeito.
    /// </summary>
    public static (bool Started, System.Diagnostics.Process? Process) StartToFile(System.Diagnostics.ProcessStartInfo psi, string log)
    {
        if (!OperatingSystem.IsWindows()) return (false, null);
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        var inherit = new SecurityAttributes { Length = System.Runtime.InteropServices.Marshal.SizeOf<SecurityAttributes>(), InheritHandle = true };
        using var output = CreateFileW(log, GenericWrite, ShareAll, ref inherit, CreateAlways, FileAttributeNormal, IntPtr.Zero);
        using var input = CreateFileW("NUL", GenericRead, ShareAll, ref inherit, OpenExisting, 0, IntPtr.Zero);
        if (output.IsInvalid || input.IsInvalid) return (false, null);

        var exe = psi.FileName;
        if (!Path.IsPathRooted(exe) && Path.GetFileName(exe).Equals("cmd.exe", StringComparison.OrdinalIgnoreCase))
            exe = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var args = psi.ArgumentList.Count > 0 ? string.Join(' ', psi.ArgumentList.Select(QuoteArg)) : psi.Arguments;
        var cmdLine = new System.Text.StringBuilder(QuoteArg(exe) + (args.Length > 0 ? " " + args : ""), 32768);

        // as variáveis do port (as limpas pelo PortEnv, as do CONFIGURAR e as extras), em ordem, como o Windows pede
        var env = new System.Text.StringBuilder();
        foreach (var (k, v) in psi.Environment.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            if (!string.IsNullOrEmpty(k) && v is not null) env.Append(k).Append('=').Append(v).Append('\0');
        env.Append('\0');
        var envPtr = System.Runtime.InteropServices.Marshal.StringToHGlobalUni(env.ToString());
        try
        {
            var si = new StartupInfo
            {
                Cb = System.Runtime.InteropServices.Marshal.SizeOf<StartupInfo>(),
                Flags = StartfUseStdHandles,
                StdInput = input.DangerousGetHandle(),
                StdOutput = output.DangerousGetHandle(),
                StdError = output.DangerousGetHandle(),
            };
            var cwd = string.IsNullOrEmpty(psi.WorkingDirectory) ? null : psi.WorkingDirectory;
            if (!CreateProcessW(exe, cmdLine, IntPtr.Zero, IntPtr.Zero, true, CreateNoWindow | CreateUnicodeEnvironment, envPtr, cwd, ref si, out var pi))
                return (false, null);
            try { return (true, System.Diagnostics.Process.GetProcessById(pi.ProcessId)); }
            catch { return (true, null); } // abriu e já saiu (o terminal mostra o porquê): não abrir de novo
            finally { CloseHandle(pi.Thread); CloseHandle(pi.Process); }
        }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(envPtr); }
    }

    /// <summary>Um argumento como os programas do Windows leem (aspas e barras antes delas).</summary>
    public static string QuoteArg(string a)
    {
        if (a.Length > 0 && a.IndexOfAny([' ', '\t', '"']) < 0) return a;
        var b = new System.Text.StringBuilder("\"");
        for (var i = 0; i < a.Length; i++)
        {
            var slashes = 0;
            while (i < a.Length && a[i] == '\\') { slashes++; i++; }
            if (i == a.Length) { b.Append('\\', slashes * 2); break; }
            if (a[i] == '"') b.Append('\\', slashes * 2 + 1).Append('"');
            else b.Append('\\', slashes).Append(a[i]);
        }
        return b.Append('"').ToString();
    }

    private const uint GenericWrite = 0x40000000, GenericRead = 0x80000000, ShareAll = 7, CreateAlways = 2, OpenExisting = 3,
        FileAttributeNormal = 0x80, CreateNoWindow = 0x08000000, CreateUnicodeEnvironment = 0x00000400, StartfUseStdHandles = 0x100;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SecurityAttributes { public int Length; public IntPtr Descriptor; public bool InheritHandle; }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Cb; public IntPtr Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute; public uint Flags;
        public short ShowWindow, Reserved2Size; public IntPtr Reserved2, StdInput, StdOutput, StdError;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ProcessInformation { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, ref SecurityAttributes sa,
        uint disposition, uint flags, IntPtr template);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessW(string? app, System.Text.StringBuilder cmdLine, IntPtr procAttr, IntPtr threadAttr, bool inherit,
        uint flags, IntPtr env, string? cwd, ref StartupInfo si, out ProcessInformation pi);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr h);
}
