using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Native
{
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    struct MOUSEINPUT
    {
        [FieldOffset(0)] public int Dx;
        [FieldOffset(4)] public int Dy;
        [FieldOffset(8)] public uint Data;
        [FieldOffset(12)] public uint Flags;
        [FieldOffset(16)] public uint Time;
        [FieldOffset(24)] public UIntPtr Extra;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct KEYBDINPUT
    {
        [FieldOffset(0)] public ushort Vk;
        [FieldOffset(2)] public ushort Scan;
        [FieldOffset(4)] public uint Flags;
        [FieldOffset(8)] public uint Time;
        [FieldOffset(16)] public UIntPtr Extra;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public MOUSEINPUT Mouse;
        [FieldOffset(8)] public KEYBDINPUT Keyboard;
    }

    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint count, ref INPUT input, int size);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] public static extern IntPtr GetMessageExtraInfo();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public static bool KeyState(Keys k) { return (GetAsyncKeyState((int)k) & 0x8000) != 0; }
    [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr process, int kind, uint[] info, int size);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr thread, int priority);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, int[] value, uint flags);

    // sem isto as esperas têm precisão de ~15 ms; o Windows 11 ignora timeBeginPeriod com a janela escondida, daí a segunda chamada
    public static void PreciseTimer()
    {
        timeBeginPeriod(1);
        try { SetProcessInformation(GetCurrentProcess(), 4, new uint[] { 1, 4, 0 }, 12); }
        catch (EntryPointNotFoundException) { } // Windows 7 não tem nem precisa
    }

    // precisa vir antes de qualquer janela
    public static void DpiAware()
    {
        try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } // PER_MONITOR_AWARE_V2
        catch (EntryPointNotFoundException) { }
        SetProcessDPIAware();
    }

    public static void TimeCritical() { SetThreadPriority(GetCurrentThread(), 15); }

    // "Aprimorar precisão do ponteiro" ligado muda o tamanho do movimento conforme a velocidade
    public static bool MouseAcceleration()
    {
        var v = new int[3];
        return SystemParametersInfo(3, 0, v, 0) && v[2] != 0;
    }

    public static bool Isolated; // teste de tela: não ouve nem mexe no mouse e no teclado de quem está usando o computador
    public static readonly UIntPtr Mine = new UIntPtr(0x4D4D4143); // marca os eventos gerados pela macro

    static readonly Keys[] Extended = { Keys.Left, Keys.Up, Keys.Right, Keys.Down, Keys.Insert, Keys.Delete,
        Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown, Keys.Divide, Keys.LWin,
        Keys.MediaPlayPause, Keys.MediaNextTrack, Keys.MediaPreviousTrack, Keys.VolumeMute, Keys.VolumeUp, Keys.VolumeDown };

    // Código físico, com 0xE0 na frente nas teclas estendidas (tabela "Scan Codes" em learn.microsoft.com/windows/win32/inputdev/about-keyboard-input).
    public static uint Scan(Keys k)
    {
        if (k == Keys.PrintScreen) return 0xE037; // MapVirtualKey dá 0x54, que é o de Alt+Print Screen
        return MapVirtualKey((uint)k, 0) | (Extended.Contains(k) ? 0xE000u : 0u);
    }

    static int Mouse(uint flags, int dx, int dy, uint data)
    {
        if (Isolated) return 0;
        var i = new INPUT { Type = 0, Mouse = new MOUSEINPUT { Dx = dx, Dy = dy, Data = data, Flags = flags, Extra = Mine } };
        return Check(SendInput(1, ref i, 40), Marshal.GetLastWin32Error());
    }

    // Recusa do Windows nunca passa em silêncio. Um programa aberto como administrador é outro caso: o Windows descarta
    // e pode responder que aceitou; quem avisa disso é Elevation.Blocking.
    static int refused;
    public static int Refused { get { return refused; } }
    public static volatile int RefusedError;
    public static volatile SendLog Watch; // só com a janela de diagnóstico aberta

    public static int Check(uint accepted, int error) // 0 = aceito
    {
        if (accepted == 1) return 0;
        RefusedError = error == 0 ? -1 : error;
        Interlocked.Increment(ref refused);
        return RefusedError;
    }

    // como o evento volta pelo Raw Input
    public static uint Code(Keys k) { return Config.IsMouse(k) ? 0x10000u | (uint)k : Scan(k); }

    // deslocamento relativo: a única forma de mover a mira neste programa
    public static void Move(int dx, int dy) { Mouse(0x0001, dx, dy, 0); }

    public static void Send(Keys k, bool down)
    {
        if (Isolated || k == Keys.Escape) return; // o navegador usa Esc para soltar o ponteiro
        if (!down && (k == Config.WheelUp || k == Config.WheelDown)) return; // um dente; a roda não tem o que soltar
        var log = Watch;
        var entry = log == null ? null : log.Sending(k, down);
        int error = Put(k, down);
        if (entry != null) log.Sent(entry, error);
    }

    static int Put(Keys k, bool down)
    {
        switch (k)
        {
            case Keys.LButton: return Mouse(down ? 0x02u : 0x04u, 0, 0, 0);
            case Keys.RButton: return Mouse(down ? 0x08u : 0x10u, 0, 0, 0);
            case Keys.MButton: return Mouse(down ? 0x20u : 0x40u, 0, 0, 0);
            case Keys.XButton1: return Mouse(down ? 0x80u : 0x100u, 0, 0, 1);
            case Keys.XButton2: return Mouse(down ? 0x80u : 0x100u, 0, 0, 2);
            case Config.WheelUp: return Mouse(0x0800u, 0, 0, 120); // MOUSEEVENTF_WHEEL
            case Config.WheelDown: return Mouse(0x0800u, 0, 0, unchecked((uint)-120));
            default:
                uint scan = Scan(k), flags = 0x0008u | (down ? 0u : 2u) | (scan > 0xFF ? 1u : 0u);
                var i = new INPUT { Type = 1, Keyboard = new KEYBDINPUT { Scan = (ushort)(scan & 0xFF), Flags = flags, Extra = Mine } };
                return Check(SendInput(1, ref i, 40), Marshal.GetLastWin32Error());
        }
    }
}

static class Clock
{
    static readonly double PerMs = Stopwatch.Frequency / 1000.0;
    public static double Now { get { return Stopwatch.GetTimestamp() / PerMs; } } // QueryPerformanceCounter

    // Dorme enquanto falta mais de 2 ms e termina em espera ativa. true = mandaram parar.
    public static bool WaitUntil(double target, WaitHandle stop)
    {
        for (double left = target - Now; left > 2; left = target - Now)
            if (stop.WaitOne((int)(left - 1))) return true;
        while (Now < target) Thread.SpinWait(20);
        return stop.WaitOne(0);
    }
}
