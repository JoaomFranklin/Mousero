using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

// Janela em que o usuário está
static class Foreground
{
    [StructLayout(LayoutKind.Sequential)] struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public Point Pos; }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, [Out] char[] text, int max);
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    static readonly string[] Chromium = { "chrome", "msedge", "brave", "vivaldi", "opera", "chromium" };
    static readonly object gate = new object(); // a janela e o motor consultam ao mesmo tempo
    static IntPtr last;
    static string program = "";
    static bool browser;
    static readonly char[] text = new char[512]; // reaproveitado: a mira na tela consulta sem alocar

    // chamar com o gate; devolve a janela e deixa o título em text
    static IntPtr Look(out int length)
    {
        var window = GetForegroundWindow();
        if (window != last) // descobrir o processo é caro; só quando a janela muda
        {
            last = window;
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            try { using (var p = Process.GetProcessById((int)pid)) program = p.ProcessName; }
            catch (Exception) { program = ""; last = IntPtr.Zero; } // fechou no meio: conta como outro programa e tenta de novo
            browser = Chromium.Contains(program.ToLowerInvariant());
        }
        length = GetWindowText(window, text, text.Length);
        return window;
    }

    static string Read(out string title)
    {
        lock (gate)
        {
            int length;
            Look(out length);
            title = new string(text, 0, length);
            return program;
        }
    }

    // janela do jogo, ou zero se ele não está em foco
    public static IntPtr Game(string wantedTitle)
    {
        lock (gate)
        {
            int length;
            var window = Look(out length);
            return browser && Contains(text, length, wantedTitle) ? window : IntPtr.Zero;
        }
    }

    // jogo instalado, escolhido em Opções, em foco; senão zero
    public static IntPtr Installed(string wantedProgram)
    {
        if (wantedProgram == "") return IntPtr.Zero;
        lock (gate)
        {
            int length;
            var window = Look(out length);
            return !browser && Fits(program, "", wantedProgram, "") ? window : IntPtr.Zero;
        }
    }

    public static bool Contains(char[] text, int length, string wanted)
    {
        for (int i = 0; i + wanted.Length <= length; i++)
        {
            int j = 0;
            while (j < wanted.Length && char.ToUpperInvariant(text[i + j]) == char.ToUpperInvariant(wanted[j])) j++;
            if (j == wanted.Length) return true;
        }
        return false;
    }

    public static bool Matches(string wantedProgram, string wantedTitle)
    {
        if (wantedProgram == "" && wantedTitle == "") return true;
        string title, name = Read(out title);
        return Fits(name, title, wantedProgram, wantedTitle);
    }

    public static bool Fits(string program, string title, string wantedProgram, string wantedTitle)
    {
        if (wantedProgram.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) wantedProgram = wantedProgram.Substring(0, wantedProgram.Length - 4);
        return (wantedProgram == "" || program.Equals(wantedProgram, StringComparison.OrdinalIgnoreCase))
            && title.IndexOf(wantedTitle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // null = o jogo está em foco
    public static string BrowserProblem(string wantedTitle)
    {
        string title, name = Read(out title);
        if (!Chromium.Contains(name.ToLowerInvariant())) return "o navegador não está em foco";
        if (title.IndexOf(wantedTitle, StringComparison.OrdinalIgnoreCase) < 0) return "o título da aba não contém \"" + wantedTitle + "\"";
        if (MonitorFromWindow(GetForegroundWindow(), 0) == IntPtr.Zero) return "a janela está fora de qualquer monitor";
        return null;
    }

    // Ponteiro escondido: contador negativo (sem CURSOR_SHOWING) ou cursor nulo, conforme a versão do navegador
    public static bool PointerLocked()
    {
        var i = new CursorInfo { Size = Marshal.SizeOf(typeof(CursorInfo)) };
        return GetCursorInfo(ref i) && ((i.Flags & 1) == 0 || i.Cursor == IntPtr.Zero);
    }

    public static Rectangle MonitorBounds()
    {
        var i = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
        GetMonitorInfo(MonitorFromWindow(GetForegroundWindow(), 2), ref i);
        return Rectangle.FromLTRB(i.Monitor.L, i.Monitor.T, i.Monitor.R, i.Monitor.B);
    }
}
