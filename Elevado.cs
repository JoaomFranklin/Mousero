using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

// O Windows não entrega teclas e cliques de um programa comum a um aberto como administrador, nem deixa ouvir os atalhos nele.
static class Elevation
{
    public const string Reopened = "--reabrir";
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int size, out int needed);

    public static readonly bool Mine = Of(Process.GetCurrentProcess().Id);
    static IntPtr last;

    public static bool Of(int pid)
    {
        var process = OpenProcess(0x1000, false, pid); // só a identificação; não lê a memória
        if (process == IntPtr.Zero) return false; // sem certeza, não avisa
        try
        {
            IntPtr token;
            if (!OpenProcessToken(process, 8, out token)) return Marshal.GetLastWin32Error() == 5; // recusado: o outro tem mais permissão
            int value, needed;
            try { return GetTokenInformation(token, 20, out value, 4, out needed) && value != 0; }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }

    // nome do programa que acabou de vir para a frente e não recebe nada daqui, ou null
    public static string Blocking()
    {
        if (Mine) return null;
        var window = GetForegroundWindow();
        if (window == last) return null;
        last = window;
        uint pid;
        GetWindowThreadProcessId(window, out pid);
        if (pid == 0 || !Of((int)pid)) return null;
        try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName; }
        catch (ArgumentException) { return null; } // fechou no meio
        catch (InvalidOperationException) { return null; }
    }

    // false = a pessoa recusou o pedido do Windows
    public static bool Reopen()
    {
        try { using (Process.Start(new ProcessStartInfo(Application.ExecutablePath, Reopened) { UseShellExecute = true, Verb = "runas" })) return true; }
        catch (Win32Exception e) { if (e.NativeErrorCode == 1223) return false; throw; }
    }

    // único aberto? Quem foi reaberto espera o anterior terminar de salvar.
    public static bool Alone(string name, bool wait, out Mutex mutex)
    {
        bool first;
        mutex = null;
        try { mutex = new Mutex(true, name, out first); }
        catch (UnauthorizedAccessException) { return false; } // o que está aberto é de administrador
        if (first || !wait) return first;
        try { return mutex.WaitOne(15000); }
        catch (AbandonedMutexException) { return true; }
    }

    // aberto como administrador, o atualizador comum ainda precisa conseguir pedir para sair
    public static EventWaitHandle Signal(string name)
    {
        var rules = new EventWaitHandleSecurity();
        rules.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        bool created;
        return new EventWaitHandle(false, EventResetMode.AutoReset, name, out created, rules);
    }
}
