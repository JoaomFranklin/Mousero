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
        bool first;
        using (new Mutex(true, "MacroMouse.SingleInstance", out first))
        {
            if (!first) { Native.DpiAware(); Theme.Use(MainWindow.SystemScale()); Dialog.Ask(null, "Mousero", T.AlreadyOpen, T.Understood, ""); return 0; }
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

    [StructLayout(LayoutKind.Sequential)] struct MouseData { public Point Pt; public uint Data, Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct KeyData { public uint Vk, Scan, Flags, Time; public UIntPtr Extra; }

    static readonly HookProc mouseProc = OnMouse, keyProc = OnKey; // campos: o GC não pode recolher os callbacks
    static readonly bool[] down = new bool[256], tapped = new bool[256];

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

    public static bool OverOwnWindow()
    {
        return Form.ActiveForm != null || Control.FromHandle(WindowFromPoint(Cursor.Position)) != null;
    }

    public static void Set(Keys k, bool isDown)
    {
        lock (down)
        {
            if (down[(int)k] == isDown) return; // repetição automática do teclado
            if (isDown) tapped[(int)k] = true;
            down[(int)k] = isDown;
        }
        var listener = Listener;
        // clicar nos botões deste programa não entra na gravação
        if (listener != null && !(isDown && k <= Keys.XButton2 && Control.FromHandle(WindowFromPoint(Cursor.Position)) != null)) listener(k, isDown);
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
        if (code >= 0 && m >= 0x201 && m <= 0x20C) // só botões; mover o mouse sai rápido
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
                    case 0x20B: case 0x20C: Set((d.Data >> 16) == 1 ? Keys.XButton1 : Keys.XButton2, m == 0x20B); break;
                }
            var up = m == 0x202 ? Keys.LButton : m == 0x205 ? Keys.RButton : m == 0x208 ? Keys.MButton : m != 0x20C ? Keys.None : (d.Data >> 16) == 1 ? Keys.XButton1 : Keys.XButton2;
            swallow = d.Extra != Native.Mine && up != Keys.None && up == Shield;
            var press = m == 0x201 ? Keys.LButton : m == 0x204 ? Keys.RButton : m == 0x207 ? Keys.MButton : m != 0x20B ? Keys.None : (d.Data >> 16) == 1 ? Keys.XButton1 : Keys.XButton2;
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
            uint vk = d.Vk >= 160 && d.Vk <= 165 ? 16 + (d.Vk - 160) / 2 : d.Vk; // Shift/Ctrl/Alt esquerdo e direito viram um só
            if (d.Extra != Native.Mine && vk < 256)
            {
                if (Eat((Keys)vk, (d.Flags & 0x80) == 0)) return new IntPtr(1);
                Set((Keys)vk, (d.Flags & 0x80) == 0);
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, msg, data);
    }
}

struct Step { public Keys Key; public string Action; public int Hold, Wait; }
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
        Col(m, "Modo", Once); Col(m, "Vezes", 1); // só passos; Vezes vale em Uma vez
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
        var copy = AddMacro(ds, Sequence, macro["Nome"] + " (cópia)"); // sem atalho, para não disparar junto com a original
        copy["Modo"] = macro["Modo"]; copy["Camada"] = macro["Camada"];
        foreach (var s in StepRows(macro).ToList())
            AddStep(ds, copy["id"], (string)s["Tecla"], (string)s["Acao"], (int)s["Segurar"], (int)s["Esperar"]);
        return copy;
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
        return StepRows(m).Select(s => new Step { Key = KeyMap[(string)s["Tecla"]], Action = (string)s["Acao"],
            Hold = (int)s["Segurar"], Wait = (int)s["Esperar"] }).ToArray();
    }

    // null = pode iniciar
    public static string Check(DataRow m)
    {
        var hold = (string)m["Gatilho"];
        if (hold != None && (hold == (string)m["Ligar"] || hold == (string)m["Desligar"]))
            return "a tecla que dispara precisa ser diferente das teclas de ligar e desligar.";
        if ((string)m["Tipo"] == Sequence && m.GetChildRows("passos").Length == 0) return "a macro não tem nenhum passo.";
        return null;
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
    readonly ManualResetEvent stop = new ManualResetEvent(false);
    readonly Thread thread;
    double next = Clock.Now;
    public bool Alive { get { return thread.IsAlive; } }

    // trigger: tecla que o dedo está segurando (Keys.None se não houver)
    public Runner(Step[] steps, bool once, Keys trigger)
    {
        thread = new Thread(() => Run(steps, once, trigger)) { IsBackground = true };
        thread.Start();
    }

    // conta a partir do horário previsto, para o atraso de uma espera não se somar à próxima
    bool Stopped(int ms)
    {
        next = Math.Max(next + ms, Clock.Now + 1);
        return Clock.WaitUntil(next, stop);
    }

    void Run(Step[] steps, bool once, Keys trigger)
    {
        var held = new HashSet<Keys>();
        try
        {
            if (trigger != Keys.None && steps.Any(s => s.Key == trigger))
            {
                Send(trigger, false); // o dedo já segura o botão: solta antes de começar
                if (Stopped(steps[steps.Length - 1].Wait)) return;
            }
            do
                foreach (var s in steps)
                {
                    if (s.Action == Config.Pause) { if (Stopped(s.Wait)) return; continue; }
                    if (s.Action != Config.Up) { held.Add(s.Key); Send(s.Key, true); }
                    if (s.Action == Config.Click && s.Hold > 0 && Stopped(s.Hold)) return;
                    if (s.Action != Config.Down) { Send(s.Key, false); held.Remove(s.Key); }
                    if (Stopped(s.Wait)) return;
                }
            while (!once);
        }
        finally { foreach (var k in held) Send(k, false); } // nunca deixa tecla presa
    }

    public void Stop() { stop.Set(); thread.Join(1000); }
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
        show("Poll parado", host.Poll);
        var hold = host.Rows.First(m => (string)m["Tipo"] == Config.Mouse && (string)m["Gatilho"] == "Num 3");
        host.Switch(hold, true); show("Poll com uma ligada", host.Poll);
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
            Assert(Config.Check(m) != null, "macro sem passos não inicia");
            Config.AddStep(ds, m["id"], "Mouse esquerdo", Config.Click, 5, 5);
            Config.AddStep(ds, m["id"], "A", Config.Down, 0, 5);
            Config.Save(ds, file); Config.Save(ds, file);
            ds = Config.Load(file, out warning);
            m = ds.Tables["macro"].Rows[1];
            Assert(warning == null && (string)m["Nome"] == "seq" && m.GetChildRows("passos").Length == 2, "salvar e carregar");
            var copy = Config.Duplicate(ds, m);
            Assert(copy.GetChildRows("passos").Length == 2 && m.GetChildRows("passos").Length == 2 && (string)copy["Ligar"] == Config.None, "duplicar");
            Assert(Config.Check(m) == null, "macro válida");

            var log = new List<string>();
            Func<string> events = () => { lock (log) return string.Join(" ", log); };
            Runner.Send = (k, d) => { lock (log) log.Add(k + (d ? "+" : "-")); };
            var r = new Runner(Config.Steps(m), true, Keys.None);
            for (int i = 0; i < 200 && r.Alive; i++) Thread.Sleep(10);
            Assert(!r.Alive && events() == "LButton+ LButton- A+ A-", "uma vez: " + events());
            log.Clear();
            r = new Runner(Config.Steps(m), false, Keys.LButton); Thread.Sleep(300); r.Stop();
            Assert(!r.Alive && events().StartsWith("LButton- LButton+ LButton- A+ LButton+ LButton- A+") && log.Contains("A-"), "repetindo: " + events());
            log.Clear();
            r = new Runner(new[] { new Step { Key = Keys.B, Action = Config.Click, Hold = 60000 } }, false, Keys.None); Thread.Sleep(100); r.Stop();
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
                r = new Runner(Config.Steps(mouse), false, Keys.None); Thread.Sleep(3000); r.Stop();
                Console.WriteLine("intervalo " + ms + " ms: " + clicks + " cliques em 3 s (ideal " + 3000 / ms + ")");
                Assert(Math.Abs(clicks - 3000 / ms) <= 300 / ms + 1, "intervalo da macro");
            }
            mouse["Desligar"] = "Mouse esquerdo";
            Assert(Config.Check(mouse) != null, "gatilho igual ao bind");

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
