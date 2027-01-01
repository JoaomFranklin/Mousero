using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        float scale;
        int at = Array.IndexOf(args, "--escala");
        if (at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], out scale) && scale >= 100 && scale <= 300) MainWindow.TestScale = scale / 100;
        if (args.Contains("--test")) return SelfTest.Run(args.SkipWhile(a => a != "--test").Skip(1).FirstOrDefault());
        if (args.Length == 2 && (args[0] == "--catalogo-selar" || args[0] == "--catalogo-validar")) { AttachConsole(-1); return Catalog.Command(args[0], args[1]); }
        Mutex mutex;
        bool alone = Elevation.Alone("MacroMouse.SingleInstance", args.Contains(Elevation.Reopened), out mutex);
        using (mutex)
        {
            if (!alone) { Native.DpiAware(); Theme.Use(MainWindow.SystemScale()); Dialog.Ask(null, "Mousero", T.AlreadyOpen, T.Understood, ""); return 0; }
            Native.DpiAware();
            Application.EnableVisualStyles();
            Native.PreciseTimer();
            try { Application.Run(new MainWindow(Config.DefaultPath)); }
            finally { Native.timeEndPeriod(1); }
        }
        return 0;
    }
}

// Estado real das teclas, ignorando o que a própria macro envia.
// shortcut: um "soltar" dado numa tela de administrador/UAC não chega aqui; se incomodar, rodar o programa como administrador.
static class Input
{
    delegate IntPtr HookProc(int code, IntPtr msg, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr msg, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);

    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();

    [StructLayout(LayoutKind.Sequential)] struct MouseData { public Point Pt; public uint Data, Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct KeyData { public uint Vk, Scan, Flags, Time; public UIntPtr Extra; }

    static readonly HookProc mouseProc = OnMouse, keyProc = OnKey; // campos: o GC não pode recolher os callbacks
    static readonly bool[] down = new bool[256], tapped = new bool[256], twice = new bool[256];
    static readonly double[] at = new double[256]; // hora do último aperto
    static volatile bool any;

    // thread própria: a janela ocupada não pode atrasar o mouse do Windows
    public static void Start()
    {
        if (Native.Isolated) return;
        int error = 0;
        using (var ready = new ManualResetEvent(false))
        {
            new Thread(() =>
            {
                var module = GetModuleHandle(null);
                if (SetWindowsHookEx(14, mouseProc, module, 0) == IntPtr.Zero || SetWindowsHookEx(13, keyProc, module, 0) == IntPtr.Zero)
                    error = Marshal.GetLastWin32Error();
                ready.Set();
                Application.Run();
            }) { IsBackground = true, Priority = ThreadPriority.Highest }.Start();
            ready.WaitOne();
        }
        if (error != 0) throw new System.ComponentModel.Win32Exception(error);
    }

    // recebe cada aperto/soltura do usuário (na thread do hook) enquanto grava
    public static volatile Action<Keys, bool> Listener;

    public static bool IsDown(Keys k) { lock (down) return down[(int)k]; }

    // true uma vez por aperto, mesmo que já tenha soltado
    public static bool TakePress(Keys k) { lock (down) { bool t = tapped[(int)k]; tapped[(int)k] = false; return t; } }

    // houve algum aperto desde a última pergunta? Sem isto o Poll varreria todas as teclas a cada volta
    public static bool AnyPress() { if (!any) return false; any = false; return true; }

    public static bool Waiting { get { return any; } }
    public static volatile Action Woke; // na thread do gancho, a cada aperto

    // o último aperto veio logo depois do anterior, no tempo de clique duplo do Windows; o terceiro começa outra conta
    public static bool Twice(Keys k) { lock (down) return twice[(int)k]; }

    public static bool OverOwnWindow()
    {
        return Form.ActiveForm != null || Control.FromHandle(WindowFromPoint(Cursor.Position)) != null;
    }

    public static void Set(Keys k, bool isDown)
    {
        lock (down)
        {
            if (down[(int)k] == isDown) return; // repetição automática do teclado
            if (isDown)
            {
                double now = Clock.Now;
                twice[(int)k] = !twice[(int)k] && now - at[(int)k] <= GetDoubleClickTime();
                at[(int)k] = now;
                tapped[(int)k] = true; any = true;
            }
            down[(int)k] = isDown;
        }
        var woke = Woke;
        if (isDown && woke != null) woke();
        var listener = Listener;
        // clicar nos botões deste programa não entra na gravação
        if (listener != null && !(isDown && Config.IsMouse(k) && Control.FromHandle(WindowFromPoint(Cursor.Position)) != null)) listener(k, isDown);
    }

    // Rodas finas mandam menos de 120 por vez: soma até um dente inteiro (WM_MOUSEWHEEL). Cada dente é um aperto já solto.
    static int notch;
    static void Wheel(int delta)
    {
        if ((delta > 0) != (notch > 0)) notch = 0;
        notch += delta;
        if (Math.Abs(notch) < 120) return;
        var k = notch > 0 ? Config.WheelUp : Config.WheelDown;
        notch %= 120;
        Set(k, true); Set(k, false);
    }

    // ciclo de disparo: só o que veio do mouse de verdade
    public static volatile Action LeftDown;
    public static volatile bool TrustInjected = false; // o teste não tem dedo
    static volatile bool leftFinger, rightFinger;
    public static bool Physical(Keys k) { return k == Keys.LButton ? leftFinger : rightFinger; }

    // No meio de um pulso, a soltura do dedo é anotada mas não segue para o jogo: quem solta é o próprio pulso, no fim.
    public static Keys Shield { get { return (Keys)shield; } set { shield = (int)value; } }
    static volatile int shield;

    // Macro "no lugar do clique": true = este aperto não chega ao jogo. Chamado na thread do hook, só no aperto.
    public static volatile Func<Keys, bool> Replace;
    static readonly bool[] replaced = new bool[256], taken = new bool[256];

    // true uma vez por aperto trocado pela macro
    public static bool TakeReplaced(Keys k) { lock (down) { bool t = taken[(int)k]; taken[(int)k] = false; return t; } }

    // Quem engole o aperto engole a soltura, mesmo que a macro tenha sido desligada no meio.
    public static bool Swap(Keys k, bool isDown)
    {
        if (!isDown) { bool was = replaced[(int)k]; replaced[(int)k] = false; return was; }
        var replace = Replace;
        bool now = replaced[(int)k] = replace != null && replace(k);
        if (now) lock (down) taken[(int)k] = true;
        return now;
    }

    public static IntPtr OnMouse(int code, IntPtr msg, IntPtr data)
    {
        int m = (int)msg;
        bool swallow = false;
        if (code >= 0 && m >= 0x201 && m <= 0x20C) // só botões e roda; mover o mouse sai rápido
        {
            var d = (MouseData)Marshal.PtrToStructure(data, typeof(MouseData));
            if (d.Extra != Native.Mine && m <= 0x205 && ((d.Flags & 1) == 0 || TrustInjected)) // 1 = LLMHF_INJECTED: outro programa clicando não é o dedo
            {
                if (m == 0x204 || m == 0x205) rightFinger = m == 0x204;
                else if (m == 0x201 || m == 0x202)
                {
                    leftFinger = m == 0x201;
                    var fire = LeftDown;
                    if (leftFinger && fire != null) fire();
                }
            }
            if (d.Extra != Native.Mine)
                switch (m)
                {
                    case 0x201: case 0x202: Set(Keys.LButton, m == 0x201); break;
                    case 0x204: case 0x205: Set(Keys.RButton, m == 0x204); break;
                    case 0x207: case 0x208: Set(Keys.MButton, m == 0x207); break;
                    case 0x20A: Wheel((short)(d.Data >> 16)); break;
                    case 0x20B: case 0x20C: Set((d.Data >> 16) == 1 ? Keys.XButton1 : Keys.XButton2, m == 0x20B); break;
                }
            var up = m == 0x202 ? Keys.LButton : m == 0x205 ? Keys.RButton : m == 0x208 ? Keys.MButton : m != 0x20C ? Keys.None : (d.Data >> 16) == 1 ? Keys.XButton1 : Keys.XButton2;
            swallow = d.Extra != Native.Mine && up != Keys.None && up == Shield;
            var press = m == 0x201 ? Keys.LButton : m == 0x204 ? Keys.RButton : m == 0x207 ? Keys.MButton : m != 0x20B ? Keys.None : (d.Data >> 16) == 1 ? Keys.XButton1 : Keys.XButton2;
            var log = Native.Watch;
            if (log != null && d.Extra != Native.Mine && Control.FromHandle(WindowFromPoint(Cursor.Position)) == null) // clicar na própria janela de diagnóstico não conta
            {
                var k = m == 0x20A ? (short)(d.Data >> 16) > 0 ? Config.WheelUp : Config.WheelDown : press != Keys.None ? press : up;
                if (k != Keys.None) log.Outside(k, m == 0x20A || press != Keys.None, (d.Flags & 1) != 0);
            }
            if (d.Extra != Native.Mine && (press != Keys.None || up != Keys.None)) swallow |= Swap(press != Keys.None ? press : up, press != Keys.None);
        }
        if (swallow) return new IntPtr(1);
        return CallNextHookEx(IntPtr.Zero, code, msg, data);
    }

    // ajuste da mira na tela: recebe cada seta (na thread do hook), que então não chega ao jogo
    public static volatile Action<Keys> Arrows;
    static readonly bool[] eaten = new bool[4];

    // Quem engole o aperto engole também a repetição e a soltura; seta já apertada antes do ajuste segue normal.
    static bool Eat(Keys k, bool isDown)
    {
        if (k < Keys.Left || k > Keys.Down) return false;
        int i = k - Keys.Left;
        var arrows = Arrows;
        if (!isDown) { bool was = eaten[i]; eaten[i] = false; return was; }
        if (!eaten[i] && (arrows == null || IsDown(k))) return false;
        eaten[i] = true;
        if (arrows != null) arrows(k);
        return true;
    }

    public static IntPtr OnKey(int code, IntPtr msg, IntPtr data)
    {
        if (code >= 0)
        {
            var d = (KeyData)Marshal.PtrToStructure(data, typeof(KeyData));
            uint vk = d.Vk >= 160 && d.Vk <= 165 ? 16 + (d.Vk - 160) / 2 : d.Vk == 0x5C ? 0x5B : d.Vk; // Shift/Ctrl/Alt/Win esquerdo e direito viram um só
            if (d.Extra != Native.Mine && vk < 256)
            {
                var log = Native.Watch;
                if (log != null) log.Outside((Keys)vk, (d.Flags & 0x80) == 0, (d.Flags & 0x10) != 0); // 0x10 = LLKHF_INJECTED
                if (Eat((Keys)vk, (d.Flags & 0x80) == 0)) return new IntPtr(1);
                Set((Keys)vk, (d.Flags & 0x80) == 0);
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, msg, data);
    }
}

struct Step { public Keys Key; public string Action, Phase; public int Hold, Wait; }
struct InputEvent { public Keys Key; public bool Down; public long Ms; }

static class Config
{
    public const string None = "(nenhuma)", Click = "Clicar", Down = "Pressionar", Up = "Soltar", Pause = "Pausa";
    public const string AllLayers = "Todas", Mouse = "mouse", Sequence = "passos";
    public const string Once = "Uma vez", WhileHeld = "Enquanto segurar", Toggle = "Liga/desliga", Instead = "No lugar do clique", Release = "Ao soltar", ByPhase = "Apertar, segurar e soltar";
    public static readonly string[] Modes = { Once, WhileHeld, Toggle, Instead, Release, ByPhase }, Actions = { Click, Down, Up, Pause };
    // como o gatilho é apertado; e, no modo ByPhase, em que momento cada passo sai
    public const string TapNormal = "Normal", TapDouble = "Duplo", TapLong = "Longo";
    public const string PhaseDown = "Ao apertar", PhaseHold = "Enquanto segurar", PhaseUp = "Ao soltar";
    public static readonly string[] Taps = { TapNormal, TapDouble, TapLong }, Phases = { PhaseDown, PhaseHold, PhaseUp };
    // a roda não tem código de tecla no Windows: usa dois códigos que ele deixa vagos
    public const Keys WheelUp = (Keys)0x9E, WheelDown = (Keys)0x9F;
    public static bool IsWheel(Keys k) { return k == WheelUp || k == WheelDown; }
    public static bool IsMouse(Keys k) { return k <= Keys.XButton2 || IsWheel(k); }
    public static readonly string DefaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MacroMouse", "config.xml");
    public static readonly Dictionary<string, Keys> KeyMap = BuildKeys();

    static Dictionary<string, Keys> BuildKeys()
    {
        var m = new Dictionary<string, Keys> {
            { "Mouse esquerdo", Keys.LButton }, { "Mouse direito", Keys.RButton }, { "Mouse meio", Keys.MButton },
            { "Mouse lateral 1", Keys.XButton1 }, { "Mouse lateral 2", Keys.XButton2 } };
        for (int i = 1; i <= 12; i++) m.Add("F" + i, Keys.F1 + i - 1);
        for (char c = 'A'; c <= 'Z'; c++) m.Add(c.ToString(), (Keys)c);
        for (char c = '0'; c <= '9'; c++) m.Add(c.ToString(), (Keys)c);
        m.Add("Espaço", Keys.Space); m.Add("Enter", Keys.Enter); m.Add("Tab", Keys.Tab); m.Add("Esc", Keys.Escape);
        m.Add("Shift", Keys.ShiftKey); m.Add("Ctrl", Keys.ControlKey); m.Add("Alt", Keys.Menu);
        m.Add("Backspace", Keys.Back); m.Add("Caps Lock", Keys.CapsLock);
        m.Add("Seta esquerda", Keys.Left); m.Add("Seta direita", Keys.Right); m.Add("Seta cima", Keys.Up); m.Add("Seta baixo", Keys.Down);
        m.Add("Insert", Keys.Insert); m.Add("Delete", Keys.Delete); m.Add("Home", Keys.Home); m.Add("End", Keys.End);
        m.Add("Page Up", Keys.PageUp); m.Add("Page Down", Keys.PageDown);
        for (int i = 0; i <= 9; i++) m.Add("Num " + i, Keys.NumPad0 + i);
        m.Add("Num +", Keys.Add); m.Add("Num -", Keys.Subtract); m.Add("Num *", Keys.Multiply); m.Add("Num /", Keys.Divide);
        m.Add("Win", Keys.LWin); m.Add("Print Screen", Keys.PrintScreen);
        m.Add("Tocar ou pausar", Keys.MediaPlayPause); m.Add("Próxima faixa", Keys.MediaNextTrack); m.Add("Faixa anterior", Keys.MediaPreviousTrack);
        m.Add("Mudo", Keys.VolumeMute); m.Add("Aumentar volume", Keys.VolumeUp); m.Add("Diminuir volume", Keys.VolumeDown);
        m.Add("Roda para cima", WheelUp); m.Add("Roda para baixo", WheelDown);
        return m;
    }

    public static readonly string[] Layers = { "1", "2", "3", "4" };
    public static readonly string[] Modifiers = { "Ctrl", "Shift", "Alt" };

    // teclas simples e, para as de teclado, também com Ctrl, Shift ou Alt
    public static readonly string[] Shortcuts = new[] { None }.Concat(KeyMap.Keys).Concat(Modifiers.SelectMany(mod =>
        KeyMap.Where(k => k.Value > Keys.XButton2 && !Modifiers.Contains(k.Key)).Select(k => mod + "+" + k.Key))).ToArray();

    // a tecla de um atalho, sem o Ctrl, Shift ou Alt da frente
    public static Keys KeyOf(string shortcut)
    {
        var mod = Modifiers.FirstOrDefault(m => shortcut.StartsWith(m + "+"));
        Keys k;
        return KeyMap.TryGetValue(mod == null ? shortcut : shortcut.Substring(mod.Length + 1), out k) ? k : Keys.None;
    }

    static void Col(DataTable t, string name, object def)
    {
        t.Columns.Add(new DataColumn(name, def.GetType()) { DefaultValue = def, AllowDBNull = false });
    }

    public static DataSet Create()
    {
        var ds = new DataSet("MacroMouse");
        foreach (var name in new[] { "macro", "passo" })
        {
            var t = ds.Tables.Add(name);
            t.PrimaryKey = new[] { t.Columns.Add("id", typeof(int)) };
            t.Columns["id"].AutoIncrement = true;
        }
        DataTable m = ds.Tables["macro"], p = ds.Tables["passo"];
        Col(m, "Tipo", Mouse); Col(m, "Camada", AllLayers); Col(m, "Nome", "Nova macro"); Col(m, "Ligar", None);
        Col(m, "Desligar", None); Col(m, "Gatilho", None); Col(m, "Botao", "Mouse esquerdo"); Col(m, "Intervalo", 100); Col(m, "Segurar", 20); // só mouse
        Col(m, "Modo", Once); Col(m, "Vezes", 1); // só passos; onde Vezes e Toque valem: MacroHost.UsesTimes e UsesTap
        Col(m, "Toque", TapNormal);
        p.Columns.Add("macro", typeof(int));
        Col(p, "Tecla", "Mouse esquerdo"); Col(p, "Acao", Click); Col(p, "Segurar", 30); Col(p, "Esperar", 100); Col(p, "Fase", PhaseDown);
        var a = ds.Tables.Add("ajuste"); // uma linha só
        Col(a, "Camada", "1"); Col(a, "Programa", ""); Col(a, "Titulo", ""); Col(a, "Minimizado", false); Col(a, "ConjuntoSozinho", false);
        foreach (var layer in Layers) { Col(a, "Atalho" + layer, None); Col(a, "Programa" + layer, ""); Col(a, "Titulo" + layer, ""); } // programa que traz o conjunto
        ds.Relations.Add("passos", m.Columns["id"], p.Columns["macro"]);
        return ds;
    }

    public static DataRow AddMacro(DataSet ds, string type, string name)
    {
        var r = ds.Tables["macro"].NewRow();
        r["Tipo"] = type; r["Nome"] = name;
        ds.Tables["macro"].Rows.Add(r);
        return r;
    }

    public static DataRow AddStep(DataSet ds, object macroId, string key, string action, int hold, int wait)
    {
        var s = ds.Tables["passo"].NewRow();
        s["macro"] = macroId; s["Tecla"] = key; s["Acao"] = action; s["Segurar"] = hold; s["Esperar"] = wait;
        ds.Tables["passo"].Rows.Add(s);
        return s;
    }

    public static IEnumerable<DataRow> StepRows(DataRow macro) { return macro.GetChildRows("passos").OrderBy(s => (int)s["id"]); }

    public static DataRow Duplicate(DataSet ds, DataRow macro)
    {
        var x = MacroModel.From(macro);
        x.Ligar = x.Desligar = None; // sem atalho, para não disparar junto com a original
        return x.AddTo(ds, macro["Nome"] + T.CopySuffix);
    }

    public static void Save(DataSet ds, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        ds.WriteXml(path + ".tmp"); // grava ao lado e troca: uma queda no meio não perde a config
        if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
        else File.Move(path + ".tmp", path);
    }

    public static DataSet Load(string path, out string warning)
    {
        warning = null;
        var ds = Create();
        if (File.Exists(path))
        {
            try { ds.ReadXml(path, XmlReadMode.IgnoreSchema); Migrate(ds); AddSettings(ds); return ds; }
            catch (Exception e)
            {
                if (e is IOException || e is UnauthorizedAccessException) throw;
                File.Copy(path, path + ".invalida", true);
                warning = "A configuração estava corrompida. Cópia guardada em " + path + ".invalida";
                ds = Create();
            }
        }
        var m = AddMacro(ds, Mouse, "Segurar = vários cliques");
        m["Ligar"] = "F6"; m["Desligar"] = "F7"; m["Gatilho"] = "Mouse esquerdo";
        AddSettings(ds);
        return ds;
    }

    static void AddSettings(DataSet ds)
    {
        var t = ds.Tables["ajuste"];
        if (t.Rows.Count == 0) t.Rows.Add(t.NewRow());
    }

    // Antes toda macro tinha passos. Agora a de mouse só tem o botão; sequências viram uma macro de passos separada.
    static void Migrate(DataSet ds)
    {
        foreach (var m in ds.Tables["macro"].Rows.Cast<DataRow>().Where(r => (string)r["Tipo"] == Mouse).ToList())
        {
            var steps = StepRows(m).ToList();
            if (steps.Count == 0) continue;
            if (steps.Count == 1 && (string)steps[0]["Acao"] == Click)
            {
                m["Botao"] = steps[0]["Tecla"];
                if ((int)m["Intervalo"] <= 0) m["Intervalo"] = (int)steps[0]["Segurar"] + (int)steps[0]["Esperar"];
                steps[0].Delete();
                continue;
            }
            var seq = AddMacro(ds, Sequence, m["Nome"] + " (passos)");
            foreach (var s in steps) s["macro"] = seq["id"];
        }
    }

    public static Step[] Steps(DataRow m)
    {
        if ((string)m["Tipo"] == Mouse)
        {
            // Segurar longo com o mouse andando vira arrasto no navegador; zero não é visto por quem lê o botão por quadro.
            int interval = Math.Max(10, (int)m["Intervalo"]), hold = (int)m["Segurar"] <= 0 ? interval / 2 : Math.Min((int)m["Segurar"], interval / 2); // 0 = automático
            return new[] { new Step { Key = KeyMap[(string)m["Botao"]], Action = Click, Hold = hold, Wait = interval - hold } };
        }
        return StepRows(m).Select(s => new Step { Key = KeyMap[(string)s["Tecla"]], Action = (string)s["Acao"], Phase = (string)s["Fase"],
            Hold = (int)s["Segurar"], Wait = (int)s["Esperar"] }).ToArray();
    }

    // Aperta e solta sem nada no meio = "Clicar"; teclas sobrepostas (Shift + A) = Pressionar/Soltar.
    public static List<Step> FromRecording(IList<InputEvent> raw)
    {
        var held = new HashSet<Keys>();
        var ev = new List<InputEvent>();
        foreach (var e in raw) // descarta o "soltar" de algo apertado antes de gravar
            if (e.Key != Keys.Escape && KeyMap.ContainsValue(e.Key) && (e.Down ? held.Add(e.Key) : held.Remove(e.Key))) ev.Add(e);
        var steps = new List<Step>();
        for (int i = 0; i < ev.Count; i++)
        {
            int first = i;
            bool click = ev[i].Down && i + 1 < ev.Count && ev[i + 1].Key == ev[i].Key;
            if (click) i++;
            steps.Add(new Step { Key = ev[i].Key, Action = click ? Click : ev[i].Down ? Down : Up,
                Hold = click ? (int)(ev[i].Ms - ev[first].Ms) : 0, Wait = i + 1 < ev.Count ? (int)(ev[i + 1].Ms - ev[i].Ms) : 0 });
        }
        return steps;
    }
}

class Runner
{
    public static Action<Keys, bool> Send = Native.Send;
    readonly ManualResetEvent stop = new ManualResetEvent(false), released = new ManualResetEvent(false); // released: o dedo soltou, ou mandaram parar
    readonly HashSet<Keys> held = new HashSet<Keys>();
    readonly Thread thread;
    double next = Clock.Now;
    public bool Alive { get { return thread.IsAlive; } }

    // times: 0 = até parar; trigger: tecla que o dedo está segurando (Keys.None se não houver);
    // given: o primeiro clique é o que a pessoa acabou de dar; byPhase: cada passo sai no momento dele
    public Runner(Step[] steps, int times, Keys trigger, bool given = false, bool byPhase = false)
    {
        thread = new Thread(() => Run(steps, times, trigger, given, byPhase)) { IsBackground = true };
        thread.Start();
    }

    // conta a partir do horário previsto, para o atraso de uma espera não se somar à próxima
    bool Stopped(int ms, WaitHandle end)
    {
        next = Math.Max(next + ms, Clock.Now + 1);
        return Clock.WaitUntil(next, end);
    }

    void Run(Step[] steps, int times, Keys trigger, bool given, bool byPhase)
    {
        try
        {
            if (byPhase) { Phases(steps, trigger); return; }
            if (!FreeTrigger(steps, trigger)) return;
            if (given && Stopped(steps[0].Hold + steps[0].Wait, stop)) return; // não clica de novo, só espera o tempo dele
            for (int i = 0; times == 0 || i < times; i++)
                if (!Play(given && i == 0 ? steps.Skip(1) : steps, stop)) return;
        }
        finally { foreach (var k in held) Send(k, false); } // nunca deixa tecla presa
    }

    // Os de apertar saem inteiros, mesmo num toque curto; soltar corta os de segurar e chama os de soltar. Parar tudo não chama nenhum: só solta as teclas.
    void Phases(Step[] steps, Keys trigger)
    {
        Step[] first = steps.Where(s => s.Phase == Config.PhaseDown).ToArray(), during = steps.Where(s => s.Phase == Config.PhaseHold).ToArray(), last = steps.Where(s => s.Phase == Config.PhaseUp).ToArray();
        if (!FreeTrigger(first.Concat(during).ToArray(), trigger) || !Play(first, stop)) return;
        var kept = held.ToList();
        while (during.Length > 0 && !released.WaitOne(0) && Play(during, released)) { }
        released.WaitOne();
        if (stop.WaitOne(0)) return;
        foreach (var k in held.Except(kept).ToList()) { Send(k, false); held.Remove(k); }
        next = Clock.Now; // a espera cortada não conta
        Play(last, stop);
    }

    bool FreeTrigger(Step[] steps, Keys trigger)
    {
        if (trigger == Keys.None || !steps.Any(s => s.Key == trigger)) return true;
        Send(trigger, false); // o dedo já segura o botão: solta antes de começar
        return !Stopped(steps[steps.Length - 1].Wait, stop);
    }

    // false = cortado por end no meio
    bool Play(IEnumerable<Step> steps, WaitHandle end)
    {
        foreach (var s in steps)
        {
            if (s.Action == Config.Pause) { if (Stopped(s.Wait, end)) return false; continue; }
            if (s.Action != Config.Up) { held.Add(s.Key); Send(s.Key, true); }
            if (s.Action == Config.Click && s.Hold > 0 && Stopped(s.Hold, end)) return false;
            if (s.Action != Config.Down) { Send(s.Key, false); held.Remove(s.Key); }
            if (Stopped(s.Wait, end)) return false;
        }
        return true;
    }

    public void Release() { released.Set(); }
    public void Stop() { stop.Set(); released.Set(); thread.Join(1000); }
}

static class SelfTest
{
    static void Assert(bool ok, string what) { if (!ok) throw new Exception("FALHOU: " + what); }

    // clique trocado pela macro e disparo ao soltar, como o hook os entrega
    static void InGameModes(string file)
    {
        var log = new List<string>();
        Func<string> events = () => { lock (log) return string.Join(" ", log); };
        Runner.Send = (k, d) => { lock (log) log.Add(k + (d ? "+" : "-")); };
        var host = new MacroHost(file);
        bool game = true;
        host.InGame = () => game;
        Func<string, string, string, string[], DataRow> make = (name, trigger, mode, keys) =>
        {
            var m = host.Add(Config.Sequence);
            host.Set(m, "Nome", name); host.Set(m, "Ligar", name == "esq" ? "Num 5" : "Num 6"); host.Set(m, "Modo", mode);
            Assert(MacroHost.Missing(m) == T.NeedsMouseButton, "modo do jogo pede um botão do mouse");
            host.Set(m, "Gatilho", trigger);
            host.RemoveStep(Config.StepRows(m).First());
            foreach (var k in keys) { var s = host.AddStep(m); host.SetStep(s, "Tecla", k); host.SetStep(s, "Segurar", 5); host.SetStep(s, "Esperar", 5); }
            return m;
        };
        var left = make("esq", "Mouse esquerdo", Config.Instead, new[] { "Mouse direito", "Mouse esquerdo", "3", "1" });
        var right = make("dir", "Mouse direito", Config.Release, new[] { "Mouse esquerdo", "3", "1" });
        Action<int> wait = ms => { for (int i = 0; i < ms; i += 10) { host.Poll(); Thread.Sleep(10); } };
        Func<Keys, int, bool> press = (k, ms) =>
        {
            Input.Set(k, true); bool swallowed = Input.Swap(k, true); wait(ms);
            Input.Set(k, false); Assert(Input.Swap(k, false) == swallowed, "a soltura segue o aperto"); wait(150);
            return swallowed;
        };
        const string shot = "LButton+ LButton- D3+ D3- D1+ D1-", quick = "RButton+ RButton- " + shot;
        wait(20);
        Assert(!press(Keys.LButton, 30) && events() == "", "desligada: clique normal");
        host.Switch(left, true); host.Switch(right, true); wait(20);
        Assert(press(Keys.LButton, 30) && events() == quick, "esquerdo: mira, tiro, faca, arma: " + events());
        log.Clear();
        Assert(press(Keys.LButton, 400) && events() == quick, "segurar o esquerdo não repete: " + events());
        log.Clear();
        Assert(!press(Keys.RButton, 60) && events() == "", "direito curto: só o clique");
        Input.Set(Keys.RButton, true); Assert(!Input.Swap(Keys.RButton, true), "o direito abre a mira de verdade"); wait(300);
        Assert(events() == "", "não atira enquanto segura: " + events());
        Assert(!press(Keys.LButton, 30) && events() == "", "com a mira aberta à mão, o esquerdo é um clique normal");
        Input.Set(Keys.RButton, false); Input.Swap(Keys.RButton, false); wait(150);
        Assert(events() == shot, "direito: atira ao soltar: " + events());
        log.Clear();
        Input.Set(Keys.LButton, true); Assert(Input.Swap(Keys.LButton, true), "trocado"); game = false;
        Input.Set(Keys.LButton, false); Assert(Input.Swap(Keys.LButton, false), "saiu do jogo com o dedo no botão: a soltura também não chega"); wait(150);
        log.Clear();
        Assert(!press(Keys.LButton, 30) && !press(Keys.RButton, 300) && events() == "", "fora do jogo o mouse é normal: " + events());
        game = true; host.StopAll();
        Assert(!press(Keys.LButton, 30) && events() == "", "Parar tudo devolve o clique");
        host.Shutdown();
        Input.Replace = null;
    }

    // parar em qualquer programa, e clique repetido que roda sem segurar nada
    static void AlwaysStops(string file)
    {
        int clicks = 0;
        Runner.Send = (k, d) => { if (d) Interlocked.Increment(ref clicks); };
        var host = new MacroHost(file);
        bool own = false;
        host.OwnWindow = () => own;
        var m = host.Add(Config.Mouse);
        host.Set(m, "Ligar", "Num 5"); host.Set(m, "Gatilho", Config.None); host.Set(m, "Intervalo", 20); host.Aim.Settings.Panico = "F8";
        Func<int> run = () => { clicks = 0; for (int i = 0; i < 15; i++) { host.Poll(); Thread.Sleep(10); } return clicks; };
        host.Switch(m, true);
        Assert(run() > 0, "ligada, clica sozinha");
        own = true; run();
        Assert(run() == 0 && host.Enabled(m), "não clica nos próprios botões e continua ligada");
        own = false; host.Settings["Programa"] = "programa-que-nao-existe"; run();
        Assert(run() == 0 && host.Enabled(m), "fora do programa escolhido espera, sem desligar");
        host.Settings["Programa"] = "";
        Assert(run() > 0, "volta sozinha ao programa certo");
        host.StartRecording(m); Assert(!host.Enabled(m), "gravando passos, nada age"); host.StopRecording();
        Assert(host.Enabled(m), "gravar passos devolve o que estava ligado");
        Input.Set(Keys.F8, true); Input.Set(Keys.F8, false); run();
        Assert(run() == 0 && !host.Enabled(m), "Parar tudo age em qualquer programa");
        host.Switch(m, true); host.Set(m, "Gatilho", "Mouse direito"); host.Switch(m, true); host.Set(m, "Gatilho", Config.None);
        Assert(run() == 0 && !host.Enabled(m), "tirar a tecla de segurar não dispara a macro sozinha");
        host.Shutdown(); Input.Replace = null;
    }

    // como o Windows entrega ao gancho; devolve true se o aperto foi engolido
    static readonly IntPtr hookData = Marshal.AllocHGlobal(40);
    static bool Mouse(int msg, int data)
    {
        for (int i = 0; i < 40; i += 4) Marshal.WriteInt32(hookData, i, 0);
        Marshal.WriteInt32(hookData, 8, data << 16);
        return Input.OnMouse(0, (IntPtr)msg, hookData) == (IntPtr)1;
    }
    static void Key(Keys k, bool down)
    {
        for (int i = 0; i < 40; i += 4) Marshal.WriteInt32(hookData, i, 0);
        Marshal.WriteInt32(hookData, 0, (int)k); Marshal.WriteInt32(hookData, 8, down ? 0 : 0x80);
        Input.OnKey(0, (IntPtr)(down ? 0x100 : 0x101), hookData);
    }

    // todas as teclas que podem sair: código físico igual ao do Windows, com o bit estendido, e de volta para a mesma tecla. Nada é enviado.
    static void ScanCodes()
    {
        var pad = new[] { Keys.Insert, Keys.End, Keys.Down, Keys.PageDown, Keys.Left, Keys.Clear, Keys.Right, Keys.Home, Keys.Up, Keys.PageUp }; // o mesmo lugar do teclado numérico, sem Num Lock
        int seen = 0;
        foreach (var k in Config.KeyMap.Where(k => !Config.IsMouse(k.Value)))
        {
            uint ours = Native.Scan(k.Value), windows = Native.MapVirtualKey((uint)k.Value, 4); // 4 = MAPVK_VK_TO_VSC_EX
            if (k.Value >= Keys.PageUp && k.Value <= Keys.Down || k.Value == Keys.Insert || k.Value == Keys.Delete) windows |= 0xE000; // aqui o Windows responde com o lugar do teclado numérico; o do grupo das setas tem E0 (mesma tabela)
            Assert(ours == (k.Value == Keys.PrintScreen ? 0xE037u : windows), k.Key + ": código " + ours.ToString("X") + ", no Windows " + windows.ToString("X"));
            var back = (Keys)Native.MapVirtualKey(ours, 3); // 3 = MAPVK_VSC_TO_VK_EX
            if (back >= Keys.LShiftKey && back <= Keys.RMenu) back = (Keys)(16 + ((int)back - 160) / 2);
            Assert(back == k.Value || k.Value >= Keys.NumPad0 && k.Value <= Keys.NumPad9 && back == pad[k.Value - Keys.NumPad0], k.Key + " voltaria como " + back);
            seen++;
        }
        Assert(seen == Config.KeyMap.Count - 7 && Native.Scan(Keys.LWin) == 0xE05B && Native.Scan(Keys.MediaPlayPause) == 0xE022 && Native.Scan(Keys.A) == 0x1E, "todas as teclas conferidas: " + seen);
    }

    // macros novas pelo caminho inteiro: gancho, Poll e envio
    class Bench
    {
        public readonly MacroHost Host;
        readonly List<string> log = new List<string>();
        public Bench(string file)
        {
            Host = new MacroHost(file) { OwnWindow = () => false };
            Host.Aim.Settings.Panico = "F8";
            foreach (var m in Host.Rows.ToList()) Host.Remove(m);
            Runner.Send = (k, d) => { lock (log) log.Add(k + (d ? "+" : "-")); };
        }
        public string Took() { lock (log) { var s = string.Join(" ", log); log.Clear(); return s; } }
        public void Wait(int ms) { double end = Clock.Now + ms; do { Host.Poll(); Thread.Sleep(5); } while (Clock.Now < end); }
        // passos: "A", "+A" só apertar, "-A" só soltar; depois de "|" vêm os de segurar, e depois do outro "|" os de soltar
        public DataRow Make(string mode, string on, string trigger, string steps, int ms = 5)
        {
            var m = Host.Add(Config.Sequence); Host.RemoveStep(Config.StepRows(m).First());
            Host.Set(m, "Ligar", on); Host.Set(m, "Gatilho", trigger); Host.Set(m, "Modo", mode);
            int phase = 0;
            foreach (var part in steps.Split(' '))
            {
                if (part == "|") { phase++; continue; }
                var s = Host.AddStep(m);
                Host.SetStep(s, "Tecla", part.TrimStart('+', '-')); Host.SetStep(s, "Acao", part[0] == '+' ? Config.Down : part[0] == '-' ? Config.Up : Config.Click);
                Host.SetStep(s, "Segurar", ms); Host.SetStep(s, "Esperar", ms); Host.SetStep(s, "Fase", Config.Phases[phase]);
            }
            return m;
        }
        public void Tap(Keys k, int ms = 20) { Key(k, true); Wait(ms); Key(k, false); Wait(20); }
        public void End() { Host.Shutdown(); Input.Replace = null; Armed.Sources.Clear(); }
    }

    static int Count(string all, string part) { return all.Split(' ').Count(x => x == part); }

    static void Times(string file)
    {
        var b = new Bench(file); var h = b.Host;
        var m = b.Make(Config.Once, "Num 5", Config.None, "A B");
        h.Set(m, "Vezes", 3);
        b.Tap(Keys.NumPad5); b.Wait(250);
        Assert(b.Took() == "A+ A- B+ B- A+ A- B+ B- A+ A- B+ B-", "três vezes e para");
        h.Set(m, "Vezes", 5); foreach (var s in Config.StepRows(m)) h.SetStep(s, "Esperar", 40);
        b.Tap(Keys.NumPad5); b.Tap(Keys.NumPad5); b.Tap(Keys.NumPad5); b.Wait(900);
        Assert(Count(b.Took(), "A+") == 5, "apertar de novo no meio não reinicia, não soma e não para");
        h.Set(m, "Vezes", 1000); h.SetStep(Config.StepRows(m).First(), "Segurar", 3000);
        b.Tap(Keys.NumPad5); b.Wait(60); string why; Assert(h.StateOf(m, out why) == MacroState.Running, "rodando");
        b.Tap(Keys.F8); b.Wait(100);
        Assert(b.Took() == "A+ A-" && h.StateOf(m, out why) != MacroState.Running, "Parar tudo no meio para e solta a tecla");
        h.SetStep(Config.StepRows(m).First(), "Segurar", 5); h.Set(m, "Vezes", 2);
        // o primeiro clique é o da pessoa só na primeira volta
        h.Set(m, "Ligar", "Num 6"); h.Set(m, "Gatilho", "A"); h.Switch(m, true);
        b.Tap(Keys.A); b.Wait(400); var got = b.Took();
        Assert(got == "B+ B- A+ A- B+ B-", "o clique dado pela pessoa vale na primeira volta, e só nela: " + got);
        h.StopAll(); h.Set(m, "Gatilho", Config.None); h.Set(m, "Modo", Config.WhileHeld);
        Assert(!MacroHost.UsesTimes(m), "Vezes não conta em Enquanto segurar");
        Key(Keys.NumPad6, true); b.Wait(500); Key(Keys.NumPad6, false); b.Wait(50);
        Assert(Count(b.Took(), "A+") > 2, "segurando, repete além de Vezes");
        b.End();
    }

    static void Taps(string file)
    {
        var b = new Bench(file); var h = b.Host;
        var m = b.Make(Config.Once, "Num 5", Config.None, "A");
        h.Set(m, "Toque", Config.TapDouble);
        int gap = SystemInformation.DoubleClickTime + 150;
        b.Tap(Keys.NumPad5); Assert(b.Took() == "", "um aperto não basta"); b.Wait(gap);
        b.Tap(Keys.NumPad5); b.Wait(50); Assert(b.Took() == "", "dois apertos lentos não são toque duplo"); b.Wait(gap);
        b.Tap(Keys.NumPad5); b.Tap(Keys.NumPad5); b.Wait(50); Assert(b.Took() == "A+ A-", "toque duplo");
        b.Tap(Keys.NumPad5); b.Wait(50); Assert(b.Took() == "", "o terceiro aperto começa outra conta"); b.Wait(gap);
        h.Set(m, "Ligar", "Ctrl+Num 5"); Key(Keys.LControlKey, true); b.Tap(Keys.NumPad5); b.Tap(Keys.NumPad5); Key(Keys.LControlKey, false); b.Wait(50);
        Assert(b.Took() == "A+ A-", "toque duplo com Ctrl"); b.Wait(gap); h.Set(m, "Ligar", "Num 5");
        h.Set(m, "Toque", Config.TapLong);
        b.Tap(Keys.NumPad5, 200); b.Wait(500); Assert(b.Took() == "", "toque curto não é longo");
        Key(Keys.NumPad5, true); b.Wait(350); Assert(b.Took() == "", "ainda não"); b.Wait(900); Assert(b.Took() == "A+ A-", "toque longo: uma vez, com a tecla ainda apertada");
        Key(Keys.NumPad5, false); b.Wait(50); Assert(b.Took() == "", "soltar não dispara");
        h.Set(m, "Modo", Config.WhileHeld); Key(Keys.NumPad5, true); b.Wait(300); Assert(b.Took() == "", "segurar com toque longo espera"); b.Wait(500); Key(Keys.NumPad5, false); b.Wait(50); Assert(Count(b.Took(), "A+") > 2, "depois repete");
        h.Set(m, "Toque", Config.TapDouble); b.Tap(Keys.NumPad5, 200); Assert(b.Took() == "", "segurar no primeiro aperto não repete"); Key(Keys.NumPad5, true); b.Wait(200); Key(Keys.NumPad5, false); b.Wait(50); Assert(Count(b.Took(), "A+") > 2, "no segundo, sim");
        h.Set(m, "Toque", Config.TapLong); h.Set(m, "Modo", Config.Toggle);
        b.Tap(Keys.NumPad5, 700); b.Wait(100); Assert(h.Enabled(m) && b.Took() != "", "Liga/desliga por toque longo"); b.Tap(Keys.NumPad5); Assert(h.Enabled(m), "toque curto não desliga"); b.Tap(Keys.NumPad5, 700); Assert(!h.Enabled(m), "toque longo desliga");
        h.Set(m, "Modo", Config.Instead); Assert(!MacroHost.UsesTap(m) && MacroHost.TapOf(m) == Config.TapNormal, "No lugar do clique só tem toque normal");
        h.Set(m, "Ligar", Config.None); b.Took(); b.Tap(Keys.NumPad9); h.Set(m, "Ligar", "Ctrl+Num 5"); b.Tap(Keys.NumPad9); // antes, um modo do jogo sem Começar com derrubava o Poll
        b.End();
    }

    static void WheelKeys(string file)
    {
        var b = new Bench(file); var h = b.Host;
        var m = b.Make(Config.Once, "Roda para cima", Config.None, "A");
        Mouse(0x20A, 120); b.Wait(60); Assert(b.Took() == "A+ A-", "roda para cima dispara");
        Mouse(0x20A, -120); b.Wait(60); Assert(b.Took() == "", "roda para baixo é outra tecla");
        Mouse(0x20A, 40); Mouse(0x20A, 40); b.Wait(40); Assert(b.Took() == "", "roda fina: menos de um dente"); Mouse(0x20A, 40); b.Wait(60); Assert(b.Took() == "A+ A-", "roda fina: soma um dente");
        Assert(!Input.IsDown(Config.WheelUp), "a roda nunca fica apertada");
        h.Set(m, "Ligar", "Ctrl+Roda para baixo"); Mouse(0x20A, -120); b.Wait(40); Assert(b.Took() == "", "sem Ctrl não dispara"); Key(Keys.LControlKey, true); Mouse(0x20A, -120); b.Wait(60); Key(Keys.LControlKey, false); Assert(b.Took() == "A+ A-", "Ctrl com a roda");
        h.Set(m, "Ligar", "Num 5"); h.Set(m, "Gatilho", "Roda para baixo"); h.Switch(m, true); Mouse(0x20A, -120); b.Wait(60); Assert(b.Took() == "A+ A-", "roda como Começar com");
        string where;
        foreach (var mode in new[] { Config.WhileHeld, Config.Release, Config.ByPhase, Config.Instead }) { h.Set(m, "Modo", mode); Assert(MacroHost.Missing(m, out where) == (mode == Config.WhileHeld || mode == Config.ByPhase ? T.NeedsHold : T.NeedsMouseButton) && where == "Gatilho", "a roda não serve para " + mode); }
        h.Set(m, "Modo", Config.Once); h.Set(m, "Toque", Config.TapLong); Assert(MacroHost.Missing(m) == T.NeedsHold, "nem para toque longo"); h.Set(m, "Toque", Config.TapDouble); Assert(MacroHost.Missing(m) == null, "dois dentes são um toque duplo");
        var c = h.Add(Config.Mouse); h.Set(c, "Ligar", "Num 6"); h.Set(c, "Gatilho", "Roda para cima"); Assert(MacroHost.Missing(c) == T.NeedsHold, "nem para clique repetido"); h.Remove(c);
        h.StopAll(); h.Set(m, "Gatilho", Config.None); h.Set(m, "Toque", Config.TapNormal); h.SetStep(Config.StepRows(m).First(), "Tecla", "Roda para baixo");
        b.Tap(Keys.NumPad5); b.Wait(50); Assert(b.Took() == Config.WheelDown + "+ " + Config.WheelDown + "-", "roda como passo");
        h.StartRecording(m); Mouse(0x20A, 120); h.StopRecording(); var last = Config.StepRows(m).Last(); Assert((string)last["Tecla"] == "Roda para cima" && (string)last["Acao"] == Config.Click, "a roda entra na gravação"); 
        Key(Keys.RWin, true); Assert(Input.IsDown(Keys.LWin), "Win da direita também é Win"); Key(Keys.RWin, false);
        b.End();
    }

    static void Moments(string file)
    {
        var b = new Bench(file); var h = b.Host;
        var m = b.Make(Config.ByPhase, "Num 5", Config.None, "A +Shift | B | C");
        Key(Keys.NumPad5, true); b.Wait(250); var got = b.Took();
        Assert(got.StartsWith("A+ A- ShiftKey+ B+ B- B+ B-") && Count(got, "A+") == 1 && Count(got, "C+") == 0, "aperta uma vez e repete os de segurar: " + got);
        Key(Keys.NumPad5, false); b.Wait(120); got = b.Took();
        Assert(got.EndsWith("C+ C- ShiftKey-") && Count(got, "C+") == 1 && Count("B+ " + got, "B+") >= Count(got, "B-") - 1, "solta uma vez, e nada fica preso: " + got);
        h.SetStep(Config.StepRows(m).ElementAt(2), "Segurar", 60000);
        b.Tap(Keys.NumPad5, 200); b.Wait(150); got = b.Took(); Assert(got == "A+ A- ShiftKey+ B+ B- C+ C- ShiftKey-", "soltar no meio de um aperto longo: " + got);
        h.SetStep(Config.StepRows(m).ElementAt(2), "Segurar", 5); h.SetStep(Config.StepRows(m).ElementAt(2), "Esperar", 60000);
        b.Tap(Keys.NumPad5, 200); b.Wait(150); got = b.Took(); Assert(got == "A+ A- ShiftKey+ B+ B- C+ C- ShiftKey-", "a espera cortada não atrasa os de soltar: " + got);
        Key(Keys.NumPad5, true); Key(Keys.NumPad5, false); b.Wait(200); got = b.Took(); Assert(got == "A+ A- ShiftKey+ C+ C- ShiftKey-", "toque mais curto que uma volta faz apertar e soltar: " + got);
        Key(Keys.NumPad5, true); b.Wait(100); b.Took(); Key(Keys.NumPad5, false); Key(Keys.NumPad5, true); b.Wait(200); got = b.Took(); Assert(got.StartsWith("C+ C- ShiftKey- A+ A-"), "soltar e apertar entre duas voltas: solta e recomeça: " + got);
        b.Tap(Keys.F8); got = b.Took(); Assert(Count(got, "C+") == 0 && got.EndsWith("ShiftKey-"), "Parar tudo solta as teclas e não faz os de soltar: " + got); Key(Keys.NumPad5, false); b.Wait(60); Assert(b.Took() == "", "e o dedo depois não dispara nada");
        h.SetStep(Config.StepRows(m).ElementAt(2), "Esperar", 5); h.Set(m, "Toque", Config.TapLong); b.Tap(Keys.NumPad5, 200); Assert(b.Took() == "", "momentos com toque longo: curto não começa"); b.Tap(Keys.NumPad5, 750); b.Wait(100); got = b.Took(); Assert(got.StartsWith("A+ A-") && Count(got, "B+") > 1 && got.EndsWith("C+ C- ShiftKey-"), "longo: começa e termina ao soltar: " + got);
        h.Set(m, "Toque", Config.TapNormal); h.Set(m, "Ligar", "Ctrl+Num 5"); Assert(MacroHost.Missing(m) == T.NeedsSingleKey, "pede uma tecla que se segure"); h.Set(m, "Ligar", "Num 5"); Assert(MacroHost.Missing(m) == null, "qualquer tecla serve");
        h.Set(m, "Ligar", "Num 6"); h.Set(m, "Gatilho", "Mouse lateral 1"); h.Switch(m, true); Mouse(0x20B, 1); b.Wait(100); got = b.Took(); Mouse(0x20C, 1); b.Wait(100); Assert(got.StartsWith("A+ A-") && b.Took().EndsWith("C+ C- ShiftKey-"), "com botão do mouse, sai no aperto: " + got);
        h.Remove(m); m = b.Make(Config.ByPhase, "Num 5", Config.None, "| | C"); b.Tap(Keys.NumPad5, 80); b.Wait(50); Assert(b.Took() == "C+ C-", "só passos de soltar");
        b.End();
    }

    // com tudo parado o relógio quase não acorda; a tecla o acorda na hora
    static void Pace(string file)
    {
        var b = new Bench(file); var h = b.Host; bool isolated = Native.Isolated; Native.Isolated = true;
        Action<int> pump = ms => { double end = Clock.Now + ms; do { Application.DoEvents(); Thread.Sleep(2); } while (Clock.Now < end); };
        try
        {
            var m = b.Make(Config.Once, "Num 5", Config.None, "A"); h.Start(); pump(400);
            Assert(h.Pace == MacroHost.SlowMs, "parado, relógio lento"); 
            for (int i = 0; i < 8; i++) { Key(Keys.NumPad5, true); pump(110 + 13 * i); Key(Keys.NumPad5, false); Assert(b.Took() == "A+ A-", "a tecla acorda antes da volta lenta, aperto " + i); pump(60); }
            pump(100); Assert(h.Pace == MacroHost.SlowMs, "e ele volta a descansar");
            h.Set(m, "Gatilho", "Num 6"); h.Switch(m, true); Assert(h.Pace == MacroHost.FastMs, "macro ligada, relógio rápido"); pump(400); Assert(h.Pace == MacroHost.FastMs, "enquanto estiver ligada");
            h.Switch(m, false); pump(100); Assert(h.Pace == MacroHost.SlowMs, "desligada, descansa");
        }
        finally { Native.Isolated = isolated; }
        b.End(); Assert(Input.Woke == null, "ao fechar, o gancho não chama mais ninguém");
    }

    static void AutoSet(string file)
    {
        var b = new Bench(file); var h = b.Host; string name = "", title = "";
        Func<string, string, bool> fits = (p, t) => Foreground.Fits(name, title, p, t);
        Action<int, string, string> goes = (w, p, t) => { name = p; title = t; h.FrontIs((IntPtr)w, fits); };
        Func<string> set = () => (string)h.Settings["Camada"];
        h.Settings["Programa2"] = "photoshop.exe"; h.Settings["Titulo3"] = "planilha"; h.Settings["Programa4"] = "  ";
        goes(1, "notepad", "Nota"); Assert(set() == "1", "sem regra que case fica o de agora, e regra vazia nunca casa");
        goes(2, "Photoshop", "Foto"); Assert(set() == "2", "o programa traz o conjunto");
        goes(1, "notepad", "Nota"); Assert(set() == "1", "num programa sem regra volta o conjunto de antes"); goes(2, "Photoshop", "Foto"); goes(3, "chrome", "Planilha"); goes(1, "notepad", "Nota"); Assert(set() == "1", "mesmo depois de passar por dois conjuntos"); goes(2, "Photoshop", "Foto"); Assert(set() == "2", "e o programa traz o dele outra vez");
        h.Settings["Camada"] = "4"; goes(2, "Photoshop", "Foto 2"); Assert(set() == "4", "a troca à mão continua com a mesma janela na frente, mesmo com outro título");
        goes(9, "explorer", "Alternância de tarefas"); goes(0, "", ""); goes(2, "Photoshop", "Foto 2"); Assert(set() == "4", "Alt+Tab ou barra de tarefas não contam como outra janela");
        goes(1, "notepad", "Nota"); goes(2, "Photoshop", "Foto"); Assert(set() == "2", "a janela mudou: a regra volta a valer");
        goes(3, "chrome", "Busca"); goes(3, "chrome", "Minha Planilha"); Assert(set() == "3", "o título mudou e casou");
        h.Settings["Camada"] = "1"; h.Settings["Titulo3"] = "minha"; goes(3, "chrome", "Minha Planilha"); Assert(set() == "3", "regra nova vale na volta à mesma janela");

        // de verdade: só olha quando ligado, vê a mudança uma vez e ignora as janelas do próprio Mousero
        var front = new Front(); front.Moved(); Assert(!front.Moved(), "nada mudou, nada a fazer");
        using (var f = new Form { Text = "Teste do conjunto", StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-4000, 0), ShowInTaskbar = false })
        {
            f.Show(); f.Activate(); Application.DoEvents(); bool real = front.Moved();
            Console.WriteLine("janela da frente vista no teste: " + (real ? "sim" : "não"));
            if (real) { Assert(front.Own && !front.Moved(), "a janela é deste programa"); f.Text = "Outro título"; Assert(front.Moved() && !front.Moved(), "título novo é visto uma vez");
                h.Settings["Titulo2"] = ""; h.Settings["Titulo4"] = "outro título"; h.Settings["ConjuntoSozinho"] = true; b.Wait(50); Assert(set() == "3", "janela do próprio Mousero não conta"); }
        }
        b.End();
    }

    static void Editing(string file)
    {
        var b = new Bench(file); var h = b.Host;
        var m = b.Make(Config.ByPhase, "Num 5", Config.None, "A B | C D | E");
        Func<string> now = () => string.Join(" ", Config.StepRows(m).Select(s => s["Tecla"] + "" + Array.IndexOf(Config.Phases, s["Fase"])));
        Undo.Clear();
        const string start = "A0 B0 C1 D1 E2"; Assert(now() == start, "começo: " + now());
        int saves = 0; h.Changed += () => saves++;
        Assert(h.MoveSteps(m, new[] { 0, 3 }, 5) && now() == "B0 C1 E2 A0 D1" && saves == 1, "bloco para o fim, uma gravação: " + now()); Undo.Back(); Assert(now() == start && !Undo.Any, "um Desfazer: " + now());
        Assert(h.MoveSteps(m, new[] { 4, 3 }, 1) && now() == "A0 D1 E2 B0 C1", "bloco para cima, na ordem da lista: " + now()); Undo.Back();
        Assert(h.MoveSteps(m, new[] { 0 }, 3, Config.PhaseHold) && now() == "B0 C1 A1 D1 E2", "com o momento novo: " + now()); Undo.Back(); Assert(now() == start, "momento de volta: " + now());
        Assert(h.MoveSteps(m, new[] { 1 }, 2, Config.PhaseHold) && now() == "A0 B1 C1 D1 E2", "no mesmo lugar, só o momento muda"); Undo.Back(); Assert(now() == start, "de volta: " + now());
        saves = 0; Assert(!h.MoveSteps(m, new[] { 1 }, 1) && !h.MoveSteps(m, new[] { 1 }, 2) && !h.MoveSteps(m, new[] { 1 }, 1, Config.PhaseDown) && !h.MoveSteps(m, new[] { 9 }, 0) && !h.MoveSteps(m, new[] { 0 }, 6) && !h.MoveSteps(m, new int[0], 0) && saves == 0 && !Undo.Any, "nada muda, nada é gravado");
        Assert(h.MoveStep(m, 0, 1) && now().StartsWith("B0 A0") && h.MoveStep(m, 1, -1) && now() == start && !h.MoveStep(m, 0, -1), "um passo por vez"); Undo.Clear();
        var rows = Config.StepRows(m).ToList(); h.SetStep(rows[1], "Esperar", 77); saves = 0;
        h.SetSteps(rows.Take(3), "Esperar", 250); Assert(rows.Select(s => (int)s["Esperar"]).SequenceEqual(new[] { 250, 250, 250, 5, 5 }) && saves == 1, "vários de uma vez"); Undo.Back(); Assert((int)rows[0]["Esperar"] == 5 && (int)rows[1]["Esperar"] == 77, "cada um com o valor dele de volta");
        h.SetSteps(rows, "Esperar", 5); h.SetSteps(rows, "Esperar", 5); Undo.Back(); Assert(!Undo.Any, "sem mudança não há o que desfazer");
        saves = 0; h.RemoveSteps(new[] { rows[1], rows[3] }); Assert(now() == "A0 C1 E2" && saves == 1, "remover vários: " + now()); Undo.Back(); Assert(now() == start && !Undo.Any, "e desfazer de uma vez: " + now());

        // cópia, ida e volta pelo modelo e atalhos
        h.Set(m, "Vezes", 7); h.Set(m, "Toque", Config.TapLong); h.Set(m, "Gatilho", "F"); h.Set(m, "Camada", "2"); h.SetStep(Config.StepRows(m).First(), "Segurar", 12);
        Func<DataRow, string> all = x => string.Join("|", x.Table.Columns.Cast<DataColumn>().Where(c => c.ColumnName != "id" && c.ColumnName != "Nome" && c.ColumnName != "Ligar").Select(c => x[c])) + "/" + string.Join(",", Config.StepRows(x).Select(s => string.Join(" ", s.Table.Columns.Cast<DataColumn>().Where(c => c.ColumnName != "id" && c.ColumnName != "macro").Select(c => s[c]))));
        var copy = h.Duplicate(m); Assert(all(copy) == all(m) && (string)copy["Ligar"] == Config.None, "a cópia leva todos os campos: " + all(copy) + " x " + all(m));
        var click = h.Add(Config.Mouse); h.Set(click, "Intervalo", 55); h.Set(click, "Segurar", 9); h.Set(click, "Botao", "Q"); h.Set(click, "Toque", Config.TapDouble); Assert(all(h.Duplicate(click)) == all(click), "cópia de clique repetido");
        Assert(MacroModel.From(m).Problem() == null && MacroModel.From(click).Problem() == null, "o que o programa cria pode ser exportado");
        Func<Action<MacroModel>, bool> bad = change => { var x = MacroModel.From(m); change(x); return x.Problem() != null; };
        Assert(bad(x => x.Botao = "Esc") && bad(x => x.Nome = "a\uD83D") && bad(x => x.Nome = "a\uFFFF") && !bad(x => x.Nome = "Olá \uD83D\uDE00") && bad(x => x.Vezes = 0) && bad(x => x.Passos[0].Esperar = 600001) && bad(x => x.Passos[0].Tecla = null) && bad(x => x.Passos[0].Fase = "?"), "o que vem de fora é conferido");
        var hidden = MacroModel.From(m); hidden.Desligar = "F6"; Assert((string)h.Insert(hidden)["Desligar"] == Config.None, "sequência não entra com um atalho que a tela não mostra");
        foreach (var x in h.Rows.ToList()) h.Remove(x);

        DataRow one = b.Make(Config.Once, "Num 5", Config.None, "A"), two = b.Make(Config.Once, "Num 5", Config.None, "B");
        Func<bool> clash = () => KeyUses.Problem(KeyUses.All(h), one, "Ligar") != null;
        Assert(clash(), "mesmo atalho em duas"); h.Set(one, "Toque", Config.TapDouble); Assert(clash(), "o toque normal também sai no duplo"); h.Set(two, "Toque", Config.TapLong); Assert(!clash(), "duplo e longo convivem");
        h.Set(two, "Toque", Config.TapDouble); Assert(clash(), "dois duplos, não"); h.Set(one, "Ligar", "Roda para cima"); h.Set(two, "Ligar", "Roda para cima"); Assert(clash(), "a roda também entra nos conflitos");
        b.End(); Undo.Clear();
    }

    // config.xml da 1.7: sem nenhuma coluna nova, abre igual, com os padrões, e continua igual depois de gravar
    static void OldFile(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, "<MacroMouse><macro><id>3</id><Tipo>passos</Tipo><Camada>2</Camada><Nome>Antiga</Nome><Ligar>Num 5</Ligar><Desligar>(nenhuma)</Desligar><Gatilho>Mouse esquerdo</Gatilho><Botao>Mouse esquerdo</Botao><Intervalo>100</Intervalo><Segurar>20</Segurar><Modo>No lugar do clique</Modo></macro>"
            + "<passo><id>8</id><macro>3</macro><Tecla>3</Tecla><Acao>Clicar</Acao><Segurar>25</Segurar><Esperar>40</Esperar></passo>"
            + "<ajuste><Camada>2</Camada><Programa>brave</Programa><Titulo></Titulo><Minimizado>true</Minimizado><Atalho1>Ctrl+1</Atalho1><Atalho2>(nenhuma)</Atalho2><Atalho3>(nenhuma)</Atalho3><Atalho4>(nenhuma)</Atalho4></ajuste></MacroMouse>");
        for (int i = 0; i < 2; i++)
        {
            string warning; var ds = Config.Load(file, out warning);
            DataRow m = ds.Tables["macro"].Rows[0], s = ds.Tables["passo"].Rows[0], a = ds.Tables["ajuste"].Rows[0];
            Assert(warning == null && ds.Tables["macro"].Rows.Count == 1 && (int)m["id"] == 3 && (string)m["Modo"] == Config.Instead && (string)m["Ligar"] == "Num 5" && (string)m["Camada"] == "2" && (int)m["Vezes"] == 1 && (string)m["Toque"] == Config.TapNormal, "macro antiga");
            Assert((string)s["Tecla"] == "3" && (int)s["Segurar"] == 25 && (int)s["Esperar"] == 40 && (string)s["Fase"] == Config.PhaseDown, "passo antigo");
            Assert((string)a["Programa"] == "brave" && (string)a["Camada"] == "2" && (string)a["Atalho1"] == "Ctrl+1" && (bool)a["Minimizado"] && !(bool)a["ConjuntoSozinho"] && Config.Layers.All(l => (string)a["Programa" + l] == "" && (string)a["Titulo" + l] == ""), "ajustes antigos, com o conjunto automático desligado");
            Assert(MacroHost.Missing(m) == null, "continua pronta para ligar");
            Config.Save(ds, file);
        }
    }

    // microssegundos e bytes por volta do Poll e por evento do gancho, com 30 macros
    static void Cost(string file)
    {
        AppDomain.MonitoringIsEnabled = true;
        Runner.Send = (k, d) => { };
        var host = new MacroHost(file); host.OwnWindow = () => false;
        for (int i = 0; i < 30; i++) { var x = host.Add(i % 2 == 0 ? Config.Sequence : Config.Mouse); host.Set(x, "Ligar", "Ctrl+" + (char)('A' + i % 26)); if (i % 2 == 1) host.Set(x, "Gatilho", "Num " + i % 10); }
        Func<Action, double[]> measure = act =>
        {
            for (int i = 0; i < 500; i++) act();
            GC.Collect(); GC.WaitForPendingFinalizers();
            const int N = 5000; var best = double.MaxValue; long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            for (int r = 0; r < 5; r++) { double t = Clock.Now; for (int i = 0; i < N; i++) act(); best = Math.Min(best, (Clock.Now - t) * 1000 / N); }
            return new[] { best, (AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before) / (5.0 * N) };
        };
        Func<string, Action, double[]> show = (what, act) => { var r = measure(act); Console.WriteLine("custo: " + what + ": " + r[0].ToString("0.00") + " us, " + r[1].ToString("0") + " bytes"); return r; };
        var idle = show("Poll parado", host.Poll); Assert(idle[0] < 5 && idle[1] < 100, "o Poll parado não pode pesar");
        var hold = host.Rows.First(m => (string)m["Tipo"] == Config.Mouse && (string)m["Gatilho"] == "Num 3");
        host.Switch(hold, true); idle = show("Poll com uma ligada", host.Poll); Assert(idle[0] < 10 && idle[1] < 300, "nem com uma macro ligada");
        host.Set(hold, "Gatilho", Config.None); host.Switch(hold, true); host.Poll(); show("Poll com uma rodando", host.Poll);
        host.Settings["Titulo"] = "jogo"; show("Poll rodando, com filtro de titulo", host.Poll);
        host.Settings["Titulo"] = ""; host.StopAll();
        bool down = false;
        show("Poll com tecla apertada", () => { down = !down; Input.Set(Keys.B, down); host.Poll(); });
        show("gancho, mover o mouse", () => Input.OnMouse(0, (IntPtr)0x200, hookData));
        show("gancho, botao", () => { down = !down; Mouse(down ? 0x207 : 0x208, 0); });
        show("gancho, tecla", () => { down = !down; Key(Keys.C, down); });
        host.Shutdown(); Input.Replace = null;
    }

    static InputEvent Ev(Keys k, bool down, long ms) { return new InputEvent { Key = k, Down = down, Ms = ms }; }

    public static int Run(string part) // macros, motor, tela, catalogo ou cadencia; null = tudo
    {
        Native.PreciseTimer();
        var dir = Path.Combine(Path.GetTempPath(), "MacroMouseTest" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir);
            if (part == "percursos") { var more = Environment.GetCommandLineArgs().SkipWhile(x => x != "percursos").Skip(1).ToList(); Journeys.Run(dir, more.FirstOrDefault() ?? "-", more.Count > 1 ? more[1] : null); Console.WriteLine("OK"); return 0; }
            if (part == "interface") { var more = Environment.GetCommandLineArgs().SkipWhile(x => x != "interface").Skip(1).ToList(); InterfaceTest.Run(dir, more.FirstOrDefault(), more.Count > 1 ? int.Parse(more[1]) : 0); Console.WriteLine("OK"); return 0; }
            if (part == "custo") { Cost(Path.Combine(dir, "custo", "config.xml")); Console.WriteLine("OK"); return 0; }
            if (part != null && part != "macros") { AimTest.Run(dir, part); Console.WriteLine("OK"); return 0; }
            var file = Path.Combine(dir, "c.xml");
            string warning;
            var ds = Config.Load(file, out warning);
            var m = Config.AddMacro(ds, Config.Sequence, "seq");
            m["Ligar"] = "F9";
            Assert(MacroHost.Missing(m) == T.NeedsStep, "macro sem passos não inicia");
            Config.AddStep(ds, m["id"], "Mouse esquerdo", Config.Click, 5, 5);
            Config.AddStep(ds, m["id"], "A", Config.Down, 0, 5);
            Config.Save(ds, file); Config.Save(ds, file);
            ds = Config.Load(file, out warning);
            m = ds.Tables["macro"].Rows[1];
            Assert(warning == null && (string)m["Nome"] == "seq" && m.GetChildRows("passos").Length == 2, "salvar e carregar");
            var copy = Config.Duplicate(ds, m);
            Assert(copy.GetChildRows("passos").Length == 2 && m.GetChildRows("passos").Length == 2 && (string)copy["Ligar"] == Config.None, "duplicar");
            Assert(MacroHost.Missing(m) == null, "macro válida");

            var log = new List<string>();
            Func<string> events = () => { lock (log) return string.Join(" ", log); };
            Runner.Send = (k, d) => { lock (log) log.Add(k + (d ? "+" : "-")); };
            var r = new Runner(Config.Steps(m), 1, Keys.None);
            for (int i = 0; i < 200 && r.Alive; i++) Thread.Sleep(10);
            Assert(!r.Alive && events() == "LButton+ LButton- A+ A-", "uma vez: " + events());
            log.Clear();
            r = new Runner(Config.Steps(m), 0, Keys.LButton); Thread.Sleep(300); r.Stop();
            Assert(!r.Alive && events().StartsWith("LButton- LButton+ LButton- A+ LButton+ LButton- A+") && log.Contains("A-"), "repetindo: " + events());
            log.Clear();
            r = new Runner(new[] { new Step { Key = Keys.B, Action = Config.Click, Hold = 60000 } }, 0, Keys.None); Thread.Sleep(100); r.Stop();
            Assert(!r.Alive && events() == "B+ B-", "parar solta a tecla");

            var mouse = ds.Tables["macro"].Rows[0];
            mouse["Intervalo"] = 30;
            Assert(Config.Steps(mouse)[0].Hold == 15 && Config.Steps(mouse)[0].Wait == 15, "segurar limitado a metade do intervalo");
            mouse["Segurar"] = 0;
            Assert(Config.Steps(mouse)[0].Hold == 15 && Config.Steps(mouse)[0].Wait == 15, "segurar zero = automático");
            mouse["Segurar"] = 20;
            foreach (int ms in new[] { 40, 15 })
            {
                mouse["Intervalo"] = ms;
                int clicks = 0;
                Runner.Send = (k, d) => { if (d) Interlocked.Increment(ref clicks); };
                r = new Runner(Config.Steps(mouse), 0, Keys.None); Thread.Sleep(3000); r.Stop();
                Console.WriteLine("intervalo " + ms + " ms: " + clicks + " cliques em 3 s (ideal " + 3000 / ms + ")");
                Assert(Math.Abs(clicks - 3000 / ms) <= 300 / ms + 1, "intervalo da macro");
            }
            mouse["Desligar"] = "Mouse esquerdo";
            Assert(MacroHost.Missing(mouse) == T.SameKeyTwice, "gatilho igual ao bind");

            var rec = Config.FromRecording(new[] { Ev(Keys.LButton, false, 1), Ev(Keys.A, true, 10), Ev(Keys.A, false, 50),
                Ev(Keys.ShiftKey, true, 150), Ev(Keys.B, true, 170), Ev(Keys.B, false, 200), Ev(Keys.ShiftKey, false, 210) });
            Assert(string.Join(" ", rec.Select(s => s.Key + ":" + s.Action + ":" + s.Hold + ":" + s.Wait))
                == "A:Clicar:40:100 ShiftKey:Pressionar:0:20 B:Clicar:30:10 ShiftKey:Soltar:0:0", "gravação");

            File.WriteAllText(file, "<MacroMouse><macro><id>0</id><Nome>v1</Nome><Ligar>F6</Ligar><Desligar>F6</Desligar><Gatilho>Mouse esquerdo</Gatilho><Intervalo>30</Intervalo><Repeticoes>0</Repeticoes></macro>"
                + "<macro><id>1</id><Nome>v2</Nome><Intervalo>0</Intervalo></macro>"
                + "<passo><id>0</id><macro>0</macro><Tecla>Mouse direito</Tecla></passo><passo><id>1</id><macro>0</macro><Tecla>Num 3</Tecla></passo>"
                + "<passo><id>2</id><macro>1</macro><Tecla>B</Tecla><Segurar>20</Segurar><Esperar>60</Esperar></passo></MacroMouse>");
            ds = Config.Load(file, out warning);
            var rows = ds.Tables["macro"].Rows;
            Assert(warning == null && rows.Count == 3 && rows[0].GetChildRows("passos").Length == 0 && (int)rows[0]["Intervalo"] == 30
                && (string)rows[0]["Botao"] == "Mouse esquerdo" && (string)rows[1]["Botao"] == "B" && (int)rows[1]["Intervalo"] == 80
                && (string)rows[2]["Tipo"] == Config.Sequence && rows[2].GetChildRows("passos").Length == 2, "config da versão anterior");
            rows[1].Delete();
            Assert(rows.Count == 2 && rows.Cast<DataRow>().All(r2 => (string)r2["Nome"] != "v2"), "remover macro carregada do arquivo");
            var set = ds.Tables["ajuste"].Rows;
            Assert(set.Count == 1 && (string)set[0]["Camada"] == "1" && (string)rows[0]["Camada"] == Config.AllLayers, "ajustes padrão em config antiga");
            set[0]["Camada"] = "2"; set[0]["Atalho2"] = "Ctrl+2"; set[0]["Minimizado"] = true;
            Config.Save(ds, file); ds = Config.Load(file, out warning); set = ds.Tables["ajuste"].Rows;
            Assert(set.Count == 1 && (string)set[0]["Camada"] == "2" && (string)set[0]["Atalho2"] == "Ctrl+2" && (bool)set[0]["Minimizado"], "ajustes salvos");
            Assert(Config.Shortcuts.Contains("Ctrl+1") && !Config.Shortcuts.Contains("Ctrl+Shift"), "lista de atalhos");
            Assert(Foreground.Fits("notepad", "Nota - Bloco", "Notepad.exe", "bloco") && !Foreground.Fits("notepad", "x", "brave", "")
                && !Foreground.Fits("brave", "Outro site", "brave", "teste") && Foreground.Fits("a", "b", "", ""), "filtro de programa");
            File.WriteAllText(file, "lixo");
            Config.Load(file, out warning);
            Assert(warning != null && File.Exists(file + ".invalida"), "config corrompida vira cópia");
            ScanCodes();
            OldFile(Path.Combine(dir, "antigo", "config.xml"));
            Times(Path.Combine(dir, "vezes", "config.xml"));
            Taps(Path.Combine(dir, "toques", "config.xml"));
            WheelKeys(Path.Combine(dir, "roda", "config.xml"));
            Moments(Path.Combine(dir, "momentos", "config.xml"));
            Pace(Path.Combine(dir, "ritmo", "config.xml"));
            AutoSet(Path.Combine(dir, "conjunto", "config.xml"));
            Editing(Path.Combine(dir, "passos", "config.xml"));
            Cost(Path.Combine(dir, "custo", "config.xml"));
            InGameModes(Path.Combine(dir, "jogo", "config.xml"));
            AlwaysStops(Path.Combine(dir, "parar", "config.xml"));
            Assert(Journeys.Clicks(Path.Combine(dir, "cliques")) == 0, "cliques na janela");
            if (part == null) AimTest.Run(dir, null);
            Console.WriteLine("OK");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
