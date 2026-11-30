using System.Runtime.InteropServices;

namespace LauncherDoRafa;

/// <summary>Um botão (ou direção) do controle, já com a repetição de segurar aplicada.</summary>
public enum PadButton { Up, Down, Left, Right, A, B, X, Y, Start, View, LB, RB, LT, RT }

/// <summary>
/// O controle no launcher: lê o XInput (controle de Xbox e os que se passam por ele: Steam Input, DS4Windows, x360ce),
/// como o Victory lê. Transforma em "apertou" (com repetição ao segurar uma direção) e no analógico direito para rolar.
/// Só é lido com a janela do launcher na frente: com o jogo aberto, o controle é só do jogo.
/// </summary>
public sealed class Gamepad
{
    private const ushort DUp = 0x0001, DDown = 0x0002, DLeft = 0x0004, DRight = 0x0008, Start = 0x0010, Back = 0x0020,
                         LShoulder = 0x0100, RShoulder = 0x0200, BtnA = 0x1000, BtnB = 0x2000, BtnX = 0x4000, BtnY = 0x8000;
    private const short StickDead = 16000;   // metade do analógico: só um empurrão de verdade conta como direção
    private const byte TriggerDown = 120;
    private static readonly TimeSpan RepeatFirst = TimeSpan.FromMilliseconds(380), RepeatNext = TimeSpan.FromMilliseconds(120);

    private uint? _slot;
    private DateTime _nextScan;
    private readonly HashSet<PadButton> _held = new();
    private readonly Dictionary<PadButton, DateTime> _repeatAt = new();
    private bool _ignoreHeld;

    /// <summary>Algum controle XInput ligado (da última leitura).</summary>
    public bool Connected => _slot is not null;

    /// <summary>
    /// Lê o controle: devolve o que foi apertado agora (ou repetido por estar segurando uma direção) e quanto o
    /// analógico direito pede para rolar (-1 a 1, para cima é positivo).
    /// </summary>
    public (List<PadButton> Pressed, double Scroll) Poll()
    {
        var pressed = new List<PadButton>();
        if (!OperatingSystem.IsWindows()) return (pressed, 0);
        var now = DateTime.UtcNow;
        XInputState st = default;
        try
        {
            // procurar controle em slots vazios é lento no XInput: só a cada 2 s, e o achado é lido direto
            if (_slot is { } s && XInputGetState(s, out st) != 0) _slot = null;
            if (_slot is null && now >= _nextScan)
            {
                _nextScan = now.AddSeconds(2);
                for (uint i = 0; i < 4; i++)
                    if (XInputGetState(i, out st) == 0) { _slot = i; break; }
            }
        }
        catch { _slot = null; } // sem xinput1_4.dll (Windows muito antigo)
        if (_slot is null) { _held.Clear(); return (pressed, 0); }

        var down = new HashSet<PadButton>();
        var b = st.Buttons;
        if ((b & DUp) != 0 || st.LY > StickDead) down.Add(PadButton.Up);
        if ((b & DDown) != 0 || st.LY < -StickDead) down.Add(PadButton.Down);
        if ((b & DLeft) != 0 || st.LX < -StickDead) down.Add(PadButton.Left);
        if ((b & DRight) != 0 || st.LX > StickDead) down.Add(PadButton.Right);
        if ((b & BtnA) != 0) down.Add(PadButton.A);
        if ((b & BtnB) != 0) down.Add(PadButton.B);
        if ((b & BtnX) != 0) down.Add(PadButton.X);
        if ((b & BtnY) != 0) down.Add(PadButton.Y);
        if ((b & Start) != 0) down.Add(PadButton.Start);
        if ((b & Back) != 0) down.Add(PadButton.View);
        if ((b & LShoulder) != 0) down.Add(PadButton.LB);
        if ((b & RShoulder) != 0) down.Add(PadButton.RB);
        if (st.LT > TriggerDown) down.Add(PadButton.LT);
        if (st.RT > TriggerDown) down.Add(PadButton.RT);

        if (_ignoreHeld)
        {
            // logo depois de voltar para a janela: o que já estava apertado só conta depois de soltar
            _ignoreHeld = false;
            _held.Clear();
            _held.UnionWith(down);
            return (pressed, 0);
        }
        foreach (var btn in down)
        {
            var isDir = btn is PadButton.Up or PadButton.Down or PadButton.Left or PadButton.Right;
            if (!_held.Contains(btn))
            {
                pressed.Add(btn);
                _repeatAt[btn] = now + RepeatFirst;
            }
            else if (isDir && now >= _repeatAt.GetValueOrDefault(btn))
            {
                pressed.Add(btn); // segurando a direção: anda sozinho, mais rápido depois da primeira
                _repeatAt[btn] = now + RepeatNext;
            }
        }
        _held.Clear();
        _held.UnionWith(down);

        var ry = st.RY / 32767.0;
        var scroll = Math.Abs(ry) < 0.25 ? 0 : ry;
        return (pressed, scroll);
    }

    /// <summary>Ao voltar para a janela: o que estiver apertado agora (o A que abriu o jogo, por exemplo) só vale depois de soltar.</summary>
    public void Reset()
    {
        _repeatAt.Clear();
        _ignoreHeld = true;
    }

    // ---- "a pessoa está usando o controle?" (para o FPS em jogo), sem ler quais botões
    private static uint? _actSlot;
    private static uint _actPacket;
    private static DateTime _actChanged, _actScan;

    /// <summary>
    /// O controle mudou de estado (mexeu num botão ou analógico) nos últimos <paramref name="within"/>? Lê só o número
    /// do pacote do XInput, que muda quando algo mexe. Barato: um slot, e procura outro a cada 30 s.
    /// </summary>
    public static bool ControllerActiveRecently(TimeSpan within)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var now = DateTime.UtcNow;
        try
        {
            if (_actSlot is { } s && XInputGetState(s, out var st) == 0)
            {
                if (st.Packet != _actPacket) { _actPacket = st.Packet; _actChanged = now; }
            }
            else if (now >= _actScan)
            {
                _actSlot = null;
                _actScan = now.AddSeconds(30);
                for (uint i = 0; i < 4; i++)
                    if (XInputGetState(i, out var st2) == 0) { _actSlot = i; _actPacket = st2.Packet; break; }
            }
        }
        catch { return false; }
        return now - _actChanged <= within;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState(uint slot, out XInputState state);
}
