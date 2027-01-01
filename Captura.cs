using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Raw Input numa janela oculta: contagens reais do mouse, mesmo com o ponteiro travado e outra janela em foco.
class RawCapture : NativeWindow
{
    [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; }

    [StructLayout(LayoutKind.Explicit, Size = 48)]
    struct RawInput // x64: cabeçalho de 24 bytes
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(24)] public ushort MouseFlags;
        [FieldOffset(28)] public ushort Buttons;
        [FieldOffset(30)] public short Notch;
        [FieldOffset(36)] public int X;
        [FieldOffset(40)] public int Y;
        [FieldOffset(44)] public uint MouseExtra;
        [FieldOffset(24)] public ushort MakeCode;
        [FieldOffset(26)] public ushort KeyFlags;
        [FieldOffset(30)] public ushort VKey;
        [FieldOffset(36)] public uint KeyExtra;
    }

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle, uint command, out RawInput data, ref uint size, uint header);

    static readonly Keys[] ButtonKeys = { Keys.LButton, Keys.RButton, Keys.MButton, Keys.XButton1, Keys.XButton2 };
    readonly Action<double, int, int> move;
    readonly Action<double, Keys, bool> key;
    readonly Action<double, uint, bool> own; // o que o próprio Mousero enviou, só para o diagnóstico
    Control owner; // só para encerrar a thread certa

    RawCapture(Action<double, int, int> move, Action<double, Keys, bool> key, Action<double, uint, bool> own) { this.move = move; this.key = key; this.own = own; }

    // os avisos chegam na thread da captura
    public static RawCapture Start(Action<double, int, int> move, Action<double, Keys, bool> key, Action<double, uint, bool> own = null)
    {
        var c = new RawCapture(move, key, own);
        Exception error = null;
        using (var ready = new ManualResetEvent(false))
        {
            var t = new Thread(() =>
            {
                try
                {
                    c.owner = new Control();
                    c.owner.CreateControl();
                    var force = c.owner.Handle;
                    c.CreateHandle(new CreateParams { Caption = "MouseroRaw" });
                    Register(0x100, c.Handle); // RIDEV_INPUTSINK
                }
                catch (Exception e) { error = e; }
                ready.Set();
                if (error == null) Application.Run();
            }) { IsBackground = true, Priority = ThreadPriority.Highest };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            ready.WaitOne();
        }
        if (error != null) throw error;
        return c;
    }

    static void Register(uint flags, IntPtr target)
    {
        var d = new[] { new Device { Page = 1, Usage = 2, Flags = flags, Target = target }, new Device { Page = 1, Usage = 6, Flags = flags, Target = target } };
        if (!RegisterRawInputDevices(d, 2, (uint)Marshal.SizeOf(typeof(Device)))) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    // ao voltar daqui nenhum aviso chega mais
    public void Stop()
    {
        owner.Invoke((Action)(() => { Register(1, IntPtr.Zero); DestroyHandle(); Application.ExitThread(); }));
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xFF)
        {
            double now = Clock.Now;
            RawInput r;
            uint size = 48;
            if ((int)GetRawInputData(m.LParam, 0x10000003, out r, ref size, 24) > 0)
            {
                uint mine = Native.Mine.ToUInt32();
                if (r.Type == 0 && r.MouseExtra != mine)
                {
                    // mouse absoluto (mesa digitalizadora, área de trabalho remota) não tem contagem relativa
                    if ((r.MouseFlags & 1) == 0 && (r.X != 0 || r.Y != 0)) move(now, r.X, r.Y);
                    for (int i = 0; i < 5; i++)
                    {
                        if ((r.Buttons & (1 << 2 * i)) != 0) key(now, ButtonKeys[i], true);
                        if ((r.Buttons & (2 << 2 * i)) != 0) key(now, ButtonKeys[i], false);
                    }
                }
                else if (own != null && r.Type == 0 && r.MouseExtra == mine)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        if ((r.Buttons & (1 << 2 * i)) != 0) own(now, Native.Code(ButtonKeys[i]), true);
                        if ((r.Buttons & (2 << 2 * i)) != 0) own(now, Native.Code(ButtonKeys[i]), false);
                    }
                    if ((r.Buttons & 0x400) != 0) own(now, Native.Code(r.Notch > 0 ? Config.WheelUp : Config.WheelDown), true);
                }
                else if (own != null && r.Type == 1 && r.KeyExtra == mine) own(now, r.MakeCode | ((r.KeyFlags & 2) != 0 ? 0xE000u : 0u), (r.KeyFlags & 1) == 0);
                else if (r.Type == 1 && r.KeyExtra != mine && r.VKey < 255) key(now, (Keys)r.VKey, (r.KeyFlags & 1) == 0);
            }
        }
        base.WndProc(ref m);
    }
}
