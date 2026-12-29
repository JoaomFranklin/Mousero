using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// --test desempenho: quanto o programa pesa. Processador contado em ciclos do próprio processo, que outros programas abertos quase não mudam.
// Fica de fora, porque o teste não instala ganchos nem registra atalhos: a viagem do Windows até o gancho e o Tick de AimHost. O gancho e o Poll são chamados direto.
// Limites: de 3 a 10 vezes o medido num Ryzen 7 5700X, para só acusar piora de verdade. 10 ms por segundo = 1% de um núcleo.
// Sobra de objetos: quase zero, porque vazamento não depende da máquina.
static class PerfTest
{
    [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
    [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process, int kind);
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjects(uint count, IntPtr handles, bool all, uint ms, uint mask);

    static readonly List<string> over = new List<string>();
    static double perMs; // ciclos em 1 ms de processador

    static ulong Cycles { get { ulong c; QueryProcessCycleTime(GetCurrentProcess(), out c); return c; } }
    static ulong Mine { get { ulong c; QueryThreadCycleTime(GetCurrentThread(), out c); return c; } }
    static long Bytes { get { return AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize; } }

    static void Say(string what, double value, string unit, double limit)
    {
        bool ok = value <= limit;
        Console.WriteLine((ok ? "ok    " : "FALHA ") + what + ": " + value.ToString("0.##") + " " + unit + (limit < double.MaxValue ? " (limite " + limit + ")" : ""));
        if (!ok) over.Add(what);
    }

    // dorme de verdade entre as mensagens, como o laço do Windows Forms; devolve quantas vezes acordou
    static int Pump(int ms)
    {
        int woke = 0;
        for (double end = Clock.Now + ms, left; (left = end - Clock.Now) > 0; woke++) { MsgWaitForMultipleObjects(0, IntPtr.Zero, false, (uint)Math.Ceiling(left), 0x4FF); Application.DoEvents(); }
        return woke;
    }

    // parado: processador e memória pedida por segundo
    static void Rest(string what, double limit, int ms = 3000)
    {
        Pump(300);
        ulong c = Cycles; long b = Bytes; double t = Clock.Now;
        int woke = Pump(ms);
        double s = (Clock.Now - t) / 1000;
        Say(what, (Cycles - c) / perMs / s, "ms de processador por segundo; " + ((Bytes - b) / 1024 / s).ToString("0") + " KB/s pedidos; acordou " + (int)(woke / s) + "/s", limit);
    }

    // custo de uma chamada, nesta thread
    static void Cost(string what, int times, double limit, Action act)
    {
        act(); act();
        long b = Bytes; ulong c = Mine;
        for (int i = 0; i < times; i++) act();
        c = Mine - c;
        Say(what, c / perMs / times * 1000, "us; " + (Bytes - b) / times + " bytes", limit);
    }

    static Action Hidden(object of, string method) { return (Action)Delegate.CreateDelegate(typeof(Action), of, of.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)); }

    static IEnumerable<Control> Descend(Control c) { return c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(Descend(x))); }

    static string Sample(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "config.xml"), warning;
        var ds = Config.Load(path, out warning);
        for (int i = 0; i < 20; i++)
        {
            var m = Config.AddMacro(ds, Config.Sequence, "Sequência " + i); m["Ligar"] = "Ctrl+" + (char)('A' + i);
            for (int k = 0; k < 6; k++) Config.AddStep(ds, m["id"], "3", Config.Click, 25, 50);
        }
        Config.Save(ds, path);
        return path;
    }

    public static void Run(string dir)
    {
        Native.Isolated = true;
        AppDomain.MonitoringIsEnabled = true;
        Native.DpiAware();
        Application.EnableVisualStyles();
        for (int i = 0; i < 5; i++) { ulong c = Mine; double t = Clock.Now; while (Clock.Now - t < 20) { } perMs = Math.Max(perMs, (Mine - c) / (Clock.Now - t)); }
        var me = Process.GetCurrentProcess();
        var path = Sample(Path.Combine(dir, "desempenho"));

        ulong from = Cycles; double wall = Clock.Now;
        using (var w = new MainWindow(path))
        {
            w.Show(); w.Activate(); Application.DoEvents();
            Say("abrir a janela, processador", (Cycles - from) / perMs, "ms", 2500);
            Console.WriteLine("      de relógio: " + (Clock.Now - wall).ToString("0") + " ms (varia com o que mais está rodando); do início do processo: " + (DateTime.Now - me.StartTime).TotalMilliseconds.ToString("0") + " ms");
            Prefs.Now.Chuva = false;
            foreach (Area a in Enum.GetValues(typeof(Area))) { w.Go(a); Rest("janela aberta em " + T.AreaName(a), 25, 2000); }

            w.Go(Area.Macros);
            me.Refresh();
            Say("memória própria", me.PrivateMemorySize64 / 1048576.0, "MB", 120); Say("memória em uso", me.WorkingSet64 / 1048576.0, "MB", 180);
            // a área de trabalho do teste não tem janela em primeiro plano, e sem isso a animação para: os quadros são pedidos daqui, no mesmo ritmo
            var rain = Descend(w).OfType<Rain>().First(); var step = Hidden(rain, "Step");
            int every = ((Timer)typeof(Rain).GetField("timer", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(rain)).Interval;
            Prefs.Now.Chuva = true;
            using (var t = new Timer { Interval = every }) { t.Tick += (s, e) => { step(); rain.Invalidate(); }; t.Start(); Rest("animação ligada", 25); }
            Cost("quadro da animação", 200, 1000, () => { step(); rain.Refresh(); });
            Prefs.Now.Chuva = false;

            using (var x = new Crosshair(() => w.Handle))
            {
                var p = new Profile { MiraLigada = true, MiraAutoOcultar = false }; x.Configure(p);
                if (!x.Shown) throw new Exception("FALHOU: a mira não apareceu");
                w.Hide(); w.Show(); Rest("mira na tela", 30);
                p.MiraAutoOcultar = true; x.Configure(p); Rest("mira na tela, some com a luneta", 40);
            }
            w.WindowState = FormWindowState.Minimized; Rest("minimizada", 10);
            w.WindowState = FormWindowState.Normal; Application.DoEvents(); w.Hide(); Rest("na bandeja", 10);

            using (var t = new Timer { Interval = 10 })
            {
                t.Tick += (s, e) => w.Host.Poll(); t.Start();
                Rest("na bandeja, com o Poll de 10 ms", 30);
                Native.timeEndPeriod(1); Rest("o mesmo, sem o relógio de 1 ms do Windows", 30); Native.timeBeginPeriod(1);
            }
            w.Show(); Application.DoEvents();

            Cost("Poll, nada apertado", 1000, 100, w.Host.Poll);
            var hook = (Func<int, IntPtr, IntPtr, IntPtr>)Delegate.CreateDelegate(typeof(Func<int, IntPtr, IntPtr, IntPtr>), typeof(Input).GetMethod("OnMouse", BindingFlags.NonPublic | BindingFlags.Static));
            var keys = (Func<int, IntPtr, IntPtr, IntPtr>)Delegate.CreateDelegate(typeof(Func<int, IntPtr, IntPtr, IntPtr>), typeof(Input).GetMethod("OnKey", BindingFlags.NonPublic | BindingFlags.Static));
            var data = Marshal.AllocHGlobal(64);
            for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(data, i, 0);
            Cost("gancho, mouse andando", 20000, 5, () => hook(0, (IntPtr)0x200, data));
            Cost("gancho, clique (aperta e solta)", 5000, 20, () => { hook(0, (IntPtr)0x207, data); hook(0, (IntPtr)0x208, data); });
            Marshal.WriteInt32(data, (int)Keys.F24);
            Cost("gancho, tecla", 5000, 10, () => keys(0, (IntPtr)0x100, data));
            Marshal.FreeHGlobal(data);
            Cost("olhar a janela da frente", 2000, 50, () => { Foreground.BrowserProblem("x"); Foreground.PointerLocked(); });
            w.Host.Poll();

            Action beat = Hidden(w, "Beat"), slow = Hidden(w, "Slow");
            Cost("Slow (4 por segundo)", 200, 100, slow);
            foreach (Area a in Enum.GetValues(typeof(Area))) { w.Go(a); Application.DoEvents(); Cost("Beat em " + T.AreaName(a) + " (10 por segundo)", 100, 1500, beat); }
            foreach (Area a in Enum.GetValues(typeof(Area))) { var pane = w.AreaOf(a); Cost("Reload de " + T.AreaName(a), 10, 10000, pane.Reload); }
            w.Go(Area.Macros); Application.DoEvents();
            var row = w.Host.Rows.Last(); int n = 0;
            Cost("mudar um campo até a tela responder", 10, 60000, () => { w.Host.Set(row, "Intervalo", 100 + ++n % 2); beat(); Application.DoEvents(); });

            foreach (Area a in Enum.GetValues(typeof(Area))) { var to = a; Cost("abrir " + T.AreaName(a), 20, 150000, () => { w.Go(to == Area.Options ? Area.Look : Area.Options); w.Go(to); Application.DoEvents(); }); }
            Action tour = () => { for (int i = 0; i < 200; i++) { w.Go((Area)(i % 5)); Application.DoEvents(); } GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Application.DoEvents(); };
            tour(); // a primeira volta cria o que ainda não existia
            Func<int[]> held = () => { me.Refresh(); return new[] { GetGuiResources(GetCurrentProcess(), 0), GetGuiResources(GetCurrentProcess(), 1), me.HandleCount, (int)(me.PrivateMemorySize64 >> 20) }; };
            var before = held(); ulong start = Cycles;
            tour();
            double each = (Cycles - start) / perMs / 200;
            var after = held();
            Say("trocar de área", each, "ms", 80);
            var names = new[] { "objetos GDI", "objetos USER", "handles", "MB" }; var room = new[] { 15, 15, 30, 5 };
            for (int i = 0; i < 4; i++) Say("sobra de 200 trocas de área, " + names[i] + " (de " + before[i] + " para " + after[i] + ")", after[i] - before[i], "", room[i]);

            var area = w.AreaOf(Area.Macros); w.Go(Area.Macros);
            Action pick = () => { foreach (var v in area.Views.ToList()) { area.View(v); Application.DoEvents(); } GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Application.DoEvents(); };
            pick(); before = held(); for (int i = 0; i < 5; i++) pick(); after = held();
            for (int i = 0; i < 4; i++) Say("sobra de 105 trocas de macro, " + names[i] + " (de " + before[i] + " para " + after[i] + ")", after[i] - before[i], "", room[i]);
            w.Finish();
        }
        if (over.Count > 0) throw new Exception("FALHOU: acima do limite: " + string.Join("; ", over));
    }
}
