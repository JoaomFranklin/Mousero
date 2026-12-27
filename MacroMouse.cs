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
        if (args.Contains("--test")) return SelfTest.Run(args.SkipWhile(a => a != "--test").Skip(1).FirstOrDefault());
        if (args.Length == 2 && (args[0] == "--catalogo-selar" || args[0] == "--catalogo-validar")) { AttachConsole(-1); return Catalog.Command(args[0], args[1]); }
        bool first;
        using (new Mutex(true, "MacroMouse.SingleInstance", out first))
        {
            if (!first) { MessageBox.Show("O Mousero já está aberto: procure o ícone perto do relógio (seta ^).", "Mousero"); return 0; }
            Native.DpiAware();
            Application.EnableVisualStyles();
            Native.PreciseTimer();
            try { Application.Run(new MainForm(Config.DefaultPath)); }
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

    static void Set(Keys k, bool isDown)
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

    static IntPtr OnMouse(int code, IntPtr msg, IntPtr data)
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

    static IntPtr OnKey(int code, IntPtr msg, IntPtr data)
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
    public const string Once = "Uma vez", WhileHeld = "Enquanto segurar", Toggle = "Liga/desliga";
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
        Col(m, "Modo", Once); // só passos
        p.Columns.Add("macro", typeof(int));
        Col(p, "Tecla", "Mouse esquerdo"); Col(p, "Acao", Click); Col(p, "Segurar", 30); Col(p, "Esperar", 100);
        var a = ds.Tables.Add("ajuste"); // uma linha só
        Col(a, "Camada", "1"); Col(a, "Programa", ""); Col(a, "Titulo", ""); Col(a, "Minimizado", false);
        foreach (var layer in Layers) Col(a, "Atalho" + layer, None);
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
            int interval = Math.Max(10, (int)m["Intervalo"]), hold = Math.Max(0, Math.Min((int)m["Segurar"], interval / 2));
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

static class Matrix
{
    public static readonly Color Back = Color.FromArgb(0, 8, 2), Panel = Color.Black, Line = Color.FromArgb(0, 90, 30),
        Bright = Color.FromArgb(0, 255, 65), Text = Color.FromArgb(0, 205, 60), Pick = Color.FromArgb(0, 60, 20), Alert = Color.FromArgb(255, 70, 70);

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    // Windows antigo devolve erro e fica com a barra normal
    public static void DarkTitle(IntPtr window)
    {
        int on = 1, black = 0, green = ColorTranslator.ToWin32(Bright);
        DwmSetWindowAttribute(window, 20, ref on, 4);
        DwmSetWindowAttribute(window, 35, ref black, 4);
        DwmSetWindowAttribute(window, 36, ref green, 4);
    }

    // cabe na área livre da tela, seja qual for o tamanho pedido
    public static void Fit(Form f, Rectangle area)
    {
        f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, area.Width), Math.Min(f.MinimumSize.Height, area.Height));
        f.Size = new Size(Math.Min(f.Width, area.Width), Math.Min(f.Height, area.Height));
        f.StartPosition = FormStartPosition.Manual;
        if (!area.Contains(f.Bounds)) f.Location = new Point(area.X + (area.Width - f.Width) / 2, area.Y + (area.Height - f.Height) / 2);
    }

    public static void Apply(Control c)
    {
        c.BackColor = Panel;
        c.ForeColor = Text;
        var b = c as Button;
        if (b != null)
        {
            b.FlatStyle = FlatStyle.Flat; b.ForeColor = Bright; b.BackColor = Back;
            b.FlatAppearance.BorderColor = Line; b.FlatAppearance.MouseOverBackColor = Pick; b.FlatAppearance.MouseDownBackColor = Line;
        }
        var g = c as DataGridView;
        if (g != null)
        {
            g.BackgroundColor = Back; g.GridColor = Line; g.BorderStyle = BorderStyle.FixedSingle;
            g.EnableHeadersVisualStyles = false; g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle(g.ColumnHeadersDefaultCellStyle) {
                BackColor = Pick, ForeColor = Bright, SelectionBackColor = Pick, SelectionForeColor = Bright };
            g.DefaultCellStyle = new DataGridViewCellStyle(g.DefaultCellStyle) {
                BackColor = Back, ForeColor = Text, SelectionBackColor = Pick, SelectionForeColor = Bright };
        }
        foreach (Control child in c.Controls) Apply(child);
    }
}

class MatrixBox : GroupBox
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var title = "[ " + Text + " ]";
        var size = TextRenderer.MeasureText(title, Font);
        using (var pen = new Pen(Matrix.Line)) e.Graphics.DrawRectangle(pen, 0, size.Height / 2, Width - 1, Height - size.Height / 2 - 1);
        TextRenderer.DrawText(e.Graphics, title, Font, new Point(10, 0), Matrix.Bright, Matrix.Panel);
    }
}

class MatrixRain : Control
{
    const int Cell = 14, Tail = 9;
    readonly Random random = new Random();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 70 };
    readonly Font glyphs = new Font("MS Gothic", 10f), title = new Font("Consolas", 34f, FontStyle.Bold);
    readonly SolidBrush[] fade = Enumerable.Range(0, Tail).Select(i => new SolidBrush(
        i == 0 ? Color.FromArgb(200, 255, 210) : Color.FromArgb(0, 230 - i * 24, 60 - i * 6))).ToArray();
    int[] heads = new int[0];
    char[,] chars = new char[0, 0];

    public MatrixRain()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        // só anima com a janela em foco: não gasta nada enquanto a macro roda em outro programa
        timer.Tick += (s, e) => { if (Form.ActiveForm != null && Visible) { Step(); Invalidate(); } };
        timer.Start();
    }

    char Glyph() { return random.Next(4) == 0 ? (char)random.Next('0', '9' + 1) : (char)random.Next(0xFF66, 0xFF9E); }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        int cols = Width / Cell + 1, rows = Height / Cell + 1;
        heads = Enumerable.Range(0, cols).Select(i => random.Next(-rows, rows + Tail)).ToArray();
        chars = new char[cols, rows];
        for (int c = 0; c < cols; c++) for (int r = 0; r < rows; r++) chars[c, r] = Glyph();
    }

    void Step()
    {
        int rows = chars.GetLength(1);
        for (int c = 0; c < heads.Length; c++)
        {
            if (++heads[c] > rows + Tail) heads[c] = random.Next(-rows, 0);
            chars[c, random.Next(rows)] = Glyph();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.Black);
        for (int c = 0; c < heads.Length; c++)
            for (int i = 0; i < Tail; i++)
            {
                int r = heads[c] - i;
                if (r >= 0 && r < chars.GetLength(1)) g.DrawString(chars[c, r].ToString(), glyphs, fade[i], c * Cell, r * Cell);
            }
        const string name = "M O U S E R O";
        var size = g.MeasureString(name, title);
        float x = (Width - size.Width) / 2, y = (Height - size.Height) / 2;
        using (var plate = new SolidBrush(Color.FromArgb(215, 0, 0, 0))) g.FillRectangle(plate, x - 12, y, size.Width + 24, size.Height);
        using (var glow = new SolidBrush(Color.FromArgb(45, Matrix.Bright)))
            foreach (var d in new[] { -3, -2, 2, 3 }) { g.DrawString(name, title, glow, x + d, y); g.DrawString(name, title, glow, x, y + d); }
        using (var front = new SolidBrush(Matrix.Bright)) g.DrawString(name, title, front, x, y);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); glyphs.Dispose(); title.Dispose(); foreach (var b in fade) b.Dispose(); }
        base.Dispose(disposing);
    }
}

class MainForm : Form
{
    const int TapMs = 200; // aperto do mouse mais curto que isto é um clique normal, a macro não interfere
    readonly string path;
    readonly DataSet ds;
    readonly BindingSource mice, seqs, steps;
    readonly DataGridView mouseGrid, seqGrid, stepGrid;
    readonly GroupBox stepBox;
    readonly Button recordButton, layerShortcutButton;
    readonly ComboBox layerBox;
    readonly DataRow settings;
    readonly Label mouseWarn = Warning(), seqWarn = Warning();
    readonly AimForm aim;
    readonly CatalogPanel catalog;
    readonly Support support;
    readonly Bitmap supportQr = Support.Qr();
    readonly string supportCode = Support.Code();
    bool clickedX;
    readonly NotifyIcon tray;
    readonly Icon logo = LoadIcon("mousero.ico"), idle = new Icon(LoadIcon("mousero-parado.ico"), SystemInformation.SmallIconSize),
        active = new Icon(LoadIcon("mousero.ico"), SystemInformation.SmallIconSize);
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 10 };
    readonly Dictionary<int, Runner> running = new Dictionary<int, Runner>();
    readonly HashSet<int> armed = new HashSet<int>(); // ligadas: de mouse com gatilho, ou de passos em Liga/desliga
    readonly Dictionary<int, System.Diagnostics.Stopwatch> pressing = new Dictionary<int, System.Diagnostics.Stopwatch>();
    readonly List<InputEvent> recorded = new List<InputEvent>();
    DataRow recordingTo;
    bool programOk = true, startHidden;
    string lastState = "";
    bool quitting;

    public MainForm(string configPath)
    {
        path = configPath;
        string warning;
        ds = Config.Load(path, out warning);
        settings = ds.Tables["ajuste"].Rows[0];
        startHidden = (bool)settings["Minimizado"];
        var table = ds.Tables["macro"];
        mice = new BindingSource { DataSource = new DataView(table, "Tipo = 'mouse'", "id", DataViewRowState.CurrentRows) };
        seqs = new BindingSource { DataSource = new DataView(table, "Tipo = 'passos'", "id", DataViewRowState.CurrentRows) };
        steps = new BindingSource(seqs, "passos") { Sort = "id" };

        SuspendLayout(); // a escala do Windows só é aplicada ao retomar
        Text = "Mousero"; Icon = logo; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(1220, 800); MinimumSize = new Size(1160, 660);
        StartPosition = FormStartPosition.CenterScreen; Font = new Font("Consolas", 9f);

        var keys = Config.KeyMap.Keys.ToArray();
        var output = keys.Where(k => k != "Esc").ToArray(); // o navegador usa Esc para soltar o ponteiro: nunca é enviado
        var binds = new[] { Config.None }.Concat(keys).ToArray();
        var layers = new[] { Config.AllLayers }.Concat(Config.Layers).ToArray();
        mouseGrid = Grid(mice, StatusCol(), TextCol("Nome", "Macro"), KeyCol("Ligar", "Ligar com", Config.Shortcuts),
            KeyCol("Desligar", "Desligar com", Config.Shortcuts), KeyCol("Gatilho", "Enquanto segura", binds),
            KeyCol("Botao", "Clicar com", output), TextCol("Segurar", "Segurar (ms)"), TextCol("Intervalo", "Intervalo (ms)"), Narrow(Combo("Camada", "Camada", layers)));
        seqGrid = Grid(seqs, StatusCol(), TextCol("Nome", "Macro"), KeyCol("Ligar", "Ligar com", Config.Shortcuts), KeyCol("Gatilho", "Disparar com", binds),
            Combo("Modo", "Repetir", new[] { Config.Once, Config.WhileHeld, Config.Toggle }), Narrow(Combo("Camada", "Camada", layers)));
        stepGrid = Grid(steps, KeyCol("Tecla", "Tecla / botão", output),
            Combo("Acao", "Ação", new[] { Config.Click, Config.Down, Config.Up }),
            TextCol("Segurar", "Segurar (ms)"), TextCol("Esperar", "Esperar (ms)"));
        SetupStatus(mouseGrid, mice);
        SetupStatus(seqGrid, seqs);

        layerShortcutButton = Btn("", () =>
        {
            var layer = (string)settings["Camada"];
            var key = KeyDialog.Ask(this, "Atalho da camada " + layer, Config.Shortcuts);
            if (key != null) { settings["Atalho" + layer] = key; UpdateTexts(); }
        });
        layerBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 50, Margin = new Padding(3, 6, 3, 3) };
        layerBox.Items.AddRange(Config.Layers);
        layerBox.SelectedItem = settings["Camada"];
        layerBox.SelectedIndexChanged += (s, e) => SetLayer((string)layerBox.SelectedItem);
        var programBox = new ComboBox { FlatStyle = FlatStyle.Flat, Width = 125, Margin = new Padding(3, 6, 3, 3), Text = (string)settings["Programa"] };
        programBox.DropDown += (s, e) =>
        {
            programBox.Items.Clear();
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p) if (p.MainWindowHandle != IntPtr.Zero && !programBox.Items.Contains(p.ProcessName)) programBox.Items.Add(p.ProcessName);
        };
        programBox.TextChanged += (s, e) => settings["Programa"] = programBox.Text.Trim();
        var titleBox = new TextBox { BorderStyle = BorderStyle.FixedSingle, Width = 125, Margin = new Padding(3, 6, 3, 3), Text = (string)settings["Titulo"] };
        titleBox.TextChanged += (s, e) => settings["Titulo"] = titleBox.Text.Trim();
        var hiddenBox = new CheckBox { Text = "Abrir minimizado", AutoSize = true, FlatStyle = FlatStyle.Flat, Margin = new Padding(14, 8, 3, 3), Checked = startHidden };
        hiddenBox.CheckedChanged += (s, e) => settings["Minimizado"] = hiddenBox.Checked;
        var general = Bar(Caption("Camada ativa"), layerBox, layerShortcutButton, Caption("  Só no programa"), programBox,
            Caption("Título contém"), titleBox, hiddenBox, Btn("Mira", () => aim.Open()), Btn("Mira na tela", () => aim.OpenCrosshair()));
        recordButton = new Button { AutoSize = true };
        recordButton.Click += (s, e) => { if (recordingTo != null) StopRecording(); else StartRecording(); };

        var mouseBox = Box("Macro de mouse", mouseGrid,
            Btn("+ Nova", () => { Config.AddMacro(ds, Config.Mouse, "Nova macro"); mice.MoveLast(); }),
            Btn("Remover", () => RemoveMacro(mice)), mouseWarn);
        var seqBox = Box("Macros de passos", seqGrid,
            Btn("+ Nova", () => { Config.AddMacro(ds, Config.Sequence, "Nova macro"); seqs.MoveLast(); }),
            Btn("Duplicar", () => { if (Row(seqs) != null) { Config.Duplicate(ds, Row(seqs)); seqs.MoveLast(); } }),
            Btn("Remover", () => RemoveMacro(seqs)), seqWarn);
        stepBox = Box("Passos", stepGrid, recordButton, Btn("+ Passo", AddStep),
            Btn("Remover", () => { if (steps.Current != null) steps.RemoveCurrent(); }),
            Btn("▲", () => MoveStep(-1)), Btn("▼", () => MoveStep(1)));

        var bottom = Table(2, 1);
        bottom.Margin = Padding.Empty;
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bottom.Controls.Add(seqBox, 0, 0); bottom.Controls.Add(stepBox, 1, 0);
        var footer = Bar(Btn("Parar tudo", StopAll), new Label { AutoSize = true, Padding = new Padding(4, 7, 0, 0), Text =
            "Clique na situação para ligar ou desligar. As macros rodam com outra janela em foco. Salva sozinho; o X deixa o programa perto do relógio." });
        var layout = Table(1, 4);
        layout.Padding = new Padding(8);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(general); layout.Controls.Add(mouseBox); layout.Controls.Add(bottom); layout.Controls.Add(footer);
        aim = new AimForm(Path.GetDirectoryName(path), MacroKeys, StopAll) { Icon = logo };
        Armed.Sources.Add(Arms);
        catalog = new CatalogPanel(Path.Combine(Path.GetDirectoryName(path), "catalog"), aim) { Dock = DockStyle.Fill, Visible = false };
        var tabs = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 4, 0, 0) };
        Button macrosTab = null, catalogTab = null;
        Action<bool> show = on =>
        {
            layout.Visible = !on; catalog.Visible = on;
            macrosTab.BackColor = on ? Matrix.Back : Matrix.Line; catalogTab.BackColor = on ? Matrix.Line : Matrix.Back;
            if (on) catalog.Open();
        };
        tabs.Controls.Add(macrosTab = Btn("Macros", () => show(false))); tabs.Controls.Add(catalogTab = Btn("Catálogo", () => show(true)));
        Controls.Add(layout);
        Controls.Add(catalog);
        Controls.Add(tabs);
        Controls.Add(new MatrixRain { Dock = DockStyle.Top, Height = 96 });
        Matrix.Apply(this);
        mouseWarn.ForeColor = seqWarn.ForeColor = Color.Gold;
        macrosTab.BackColor = Matrix.Line;
        ResumeLayout(true);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Configurar", null, (s, e) => Open());
        menu.Items.Add("Mira", null, (s, e) => aim.Open());
        menu.Items.Add("Mira na tela", null, (s, e) => aim.OpenCrosshair());
        menu.Items.Add("Parar tudo", null, (s, e) => StopAll());
        menu.Items.Add("Sair", null, (s, e) => { quitting = true; Close(); });
        menu.BackColor = Matrix.Back; menu.ForeColor = Matrix.Bright; menu.ShowImageMargin = false;
        tray = new NotifyIcon { Icon = idle, Text = "Mousero: parado", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (s, e) => Open();
        if (warning != null) Notify(warning);

        foreach (DataTable t in ds.Tables)
        {
            t.RowChanged += (s, e) => Save();
            t.RowDeleted += (s, e) => Save();
        }
        seqs.CurrentChanged += (s, e) => UpdateTexts();
        seqs.CurrentItemChanged += (s, e) => UpdateTexts();
        UpdateTexts();
        Input.Start();
        support = new Support(Path.GetDirectoryName(path));
        if (supportQr != null && supportCode != null) new SupportButton(this, () => ShowSupport(false)); // sem o QR na compilação, não há doação
        timer.Tick += (s, e) => Poll();
        timer.Start();
    }

    // "Abrir minimizado": a primeira exibição é pulada, mas a janela já fica criada para o ícone e o fechamento funcionarem
    protected override void SetVisibleCore(bool value)
    {
        if (startHidden)
        {
            startHidden = false;
            if (!IsHandleCreated) CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    // ---- montagem da janela ----

    static Label Caption(string text) { return new Label { Text = text, AutoSize = true, Margin = new Padding(6, 10, 0, 0) }; }
    static Label Warning() { return new Label { AutoSize = true, Margin = new Padding(6, 10, 0, 0), Visible = false }; }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Matrix.DarkTitle(Handle);
    }

    static Icon LoadIcon(string name)
    {
        using (var stream = typeof(Program).Assembly.GetManifestResourceStream(name)) return new Icon(stream);
    }

    DataGridView Grid(BindingSource source, params DataGridViewColumn[] cols)
    {
        var g = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, RowHeadersVisible = false, MultiSelect = false, BackgroundColor = SystemColors.Window,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, AllowUserToResizeRows = false };
        g.Columns.AddRange(cols);
        g.DataSource = source;
        g.DataError += (s, e) => { e.ThrowException = false; Notify("Valor inválido: use um número inteiro ou uma opção da lista."); };
        // a seta padrão é sempre clara; esta segue o tema, e um clique já abre a lista
        g.CellPainting += (s, e) =>
        {
            if (e.RowIndex < 0 || !(g.Columns[e.ColumnIndex] is DataGridViewComboBoxColumn)) return;
            bool key = g.Columns[e.ColumnIndex].Tag != null;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            var box = e.CellBounds;
            int dots = key ? KeyButton(g) : 0, arrow = TextRenderer.MeasureText("▾", g.Font).Width;
            TextRenderer.DrawText(e.Graphics, g.Rows[e.RowIndex].Cells[e.ColumnIndex].Tag + Convert.ToString(e.FormattedValue), g.Font, new Rectangle(box.Left, box.Top, box.Width - dots - arrow, box.Height),
                e.State.HasFlag(DataGridViewElementStates.Selected) ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, "▾", g.Font, new Rectangle(box.Right - dots - arrow, box.Top, arrow, box.Height),
                Matrix.Bright, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (key)
            {
                var button = new Rectangle(box.Right - dots, box.Top + 2, dots - 3, box.Height - 5);
                using (var pen = new Pen(Matrix.Line)) e.Graphics.DrawRectangle(pen, button);
                TextRenderer.DrawText(e.Graphics, "...", g.Font, button, Matrix.Bright, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            e.Handled = true;
        };
        g.CellMouseClick += (s, e) =>
        {
            if (e.RowIndex < 0 || e.Button != MouseButtons.Left || !(g.Columns[e.ColumnIndex] is DataGridViewComboBoxColumn)) return;
            var column = g.Columns[e.ColumnIndex];
            if (column.Tag != null && e.X >= column.Width - KeyButton(g)) { AskKey(((DataRowView)source[e.RowIndex]).Row, column); return; }
            if (!g.BeginEdit(true)) return;
            var list = g.EditingControl as ComboBox;
            if (list != null) list.DroppedDown = true;
        };
        g.CellEndEdit += (s, e) => BeginInvoke((Action)source.EndEdit);
        return g;
    }

    static DataGridViewColumn StatusCol()
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = "Situação", ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None };
        c.DefaultCellStyle.Font = new Font("Consolas", 10f);
        c.Width = TextRenderer.MeasureText("● Inativo ", c.DefaultCellStyle.Font).Width;
        c.DefaultCellStyle.SelectionBackColor = Matrix.Back;
        return c;
    }

    static DataGridViewColumn TextCol(string field, string title)
    {
        return new DataGridViewTextBoxColumn { DataPropertyName = field, HeaderText = title, SortMode = DataGridViewColumnSortMode.NotSortable };
    }

    static DataGridViewColumn Combo(string field, string title, string[] items)
    {
        return new DataGridViewComboBoxColumn { DataPropertyName = field, HeaderText = title, DataSource = items, FlatStyle = FlatStyle.Flat,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing };
    }

    // campo de tecla: além da lista, um "..." que pede para apertar
    static DataGridViewColumn KeyCol(string field, string title, string[] items)
    {
        var c = Combo(field, title, items);
        c.Tag = items; c.FillWeight = 135;
        return c;
    }

    static DataGridViewColumn Narrow(DataGridViewColumn c) { c.FillWeight = 65; return c; }
    static int KeyButton(DataGridView g) { return TextRenderer.MeasureText("...", g.Font).Width + 4; }

    void AskKey(DataRow m, DataGridViewColumn column)
    {
        Commit();
        var key = KeyDialog.Ask(this, column.HeaderText, (string[])column.Tag);
        if (key == null || m.RowState == DataRowState.Detached || m.RowState == DataRowState.Deleted) return;
        // mesma tecla para ligar e desligar continua assim
        if (column.DataPropertyName == "Ligar" && Equals(m["Desligar"], m["Ligar"])) m["Desligar"] = key;
        m[column.DataPropertyName] = key;
        UpdateTexts();
    }

    static TableLayoutPanel Table(int cols, int rows)
    {
        return new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = cols, RowCount = rows };
    }

    static FlowLayoutPanel Bar(params Control[] items)
    {
        var p = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
        p.Controls.AddRange(items);
        return p;
    }

    static GroupBox Box(string title, DataGridView grid, params Control[] buttons)
    {
        var t = Table(1, 2);
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.Controls.Add(Bar(buttons)); t.Controls.Add(grid);
        var box = new MatrixBox { Text = title, Dock = DockStyle.Fill };
        box.Controls.Add(t);
        return box;
    }

    Button Btn(string text, Action click)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2) };
        b.Click += (s, e) => { Commit(); click(); };
        return b;
    }

    void SetupStatus(DataGridView g, BindingSource source)
    {
        g.CellFormatting += (s, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= source.Count) return;
            var m = ((DataRowView)source[e.RowIndex]).Row;
            var cell = g.Rows[e.RowIndex].Cells[e.ColumnIndex];
            if (e.ColumnIndex == 0)
            {
                bool on = IsOn(m);
                bool paused = on && !InLayer(m);
                e.Value = paused ? "● Pausado" : on ? "● Ativo" : "● Inativo";
                e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = paused ? Color.Gold : on ? Matrix.Bright : Matrix.Alert;
                cell.ToolTipText = paused ? "Ligada, mas é de outra camada" : on ? "Ativo: clique para desligar" : "Inativo: clique para ligar";
                e.FormattingApplied = true;
            }
            else if (g.Columns[e.ColumnIndex].DataPropertyName == "Ligar")
            {
                var problem = ShortcutProblem(m);
                if (problem != null) e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = Matrix.Alert;
                cell.ToolTipText = problem ?? "";
            }
            else if (g.Columns[e.ColumnIndex].DataPropertyName == "Gatilho")
            {
                var problem = TriggerProblem(m);
                if (problem != null) e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = Color.Gold;
                cell.ToolTipText = problem ?? "";
                cell.Tag = problem != null ? "▲ " : null; // desenhado junto do texto
            }
        };
        g.CellMouseDown += (s, e) =>
        {
            // ignora os cliques da própria macro, senão ela se desligaria com o mouse em cima da situação
            if (e.ColumnIndex != 0 || e.RowIndex < 0 || e.Button != MouseButtons.Left
                || Native.GetMessageExtraInfo() == new IntPtr((long)Native.Mine.ToUInt64())) return;
            var m = ((DataRowView)source[e.RowIndex]).Row;
            Switch(m, !IsOn(m));
        };
    }

    string ShortcutProblem(DataRow m)
    {
        var key = (string)m["Ligar"];
        if (key == Config.None) return "Atalho não configurado: escolha uma tecla";
        var layer = Config.Layers.FirstOrDefault(l => (string)settings["Atalho" + l] == key);
        if (layer != null) return "Mesmo atalho da camada " + layer;
        if (aim != null && aim.UsedKeys().Contains(key)) return "Mesmo atalho da janela Mira";
        string mine = (string)m["Camada"];
        var other = ds.Tables["macro"].Rows.Cast<DataRow>().FirstOrDefault(r => r != m
            && (mine == Config.AllLayers || (string)r["Camada"] == Config.AllLayers || (string)r["Camada"] == mine) && ((string)r["Ligar"] == key || (string)r["Desligar"] == key));
        return other == null ? null : "Mesmo atalho da macro \"" + other["Nome"] + "\"";
    }

    // tecla que dispara a macro; None = roda sozinha depois de ligada
    static Keys TriggerOf(DataRow m)
    {
        var fire = (string)m["Gatilho"];
        if (fire == Config.None && (string)m["Tipo"] == Config.Sequence && (string)m["Modo"] != Config.Toggle) fire = (string)m["Ligar"];
        Keys k;
        return Config.KeyMap.TryGetValue(fire, out k) ? k : Keys.None;
    }

    IEnumerable<Arm> Arms()
    {
        return ds.Tables["macro"].Rows.Cast<DataRow>().Where(m => armed.Contains((int)m["id"]))
            .Select(m => new Arm { Group = Armed.Macros, Name = "a macro \"" + m["Nome"] + "\"", Trigger = TriggerOf(m), Off = () => Switch(m, false) });
    }

    string TriggerProblem(DataRow m)
    {
        if (aim == null) return null;
        var fire = (string)m["Gatilho"];
        if (fire != Config.None && aim.UsedKeys().Contains(fire)) return "Mesma tecla de um atalho da janela Mira";
        var k = TriggerOf(m);
        return aim.Fires(k) ?? (k == Keys.LButton ? "O ciclo de disparo usa o mesmo botão: só um dos dois liga por vez" : null);
    }

    void ShowWarning(Label label, BindingSource source)
    {
        var names = source.Cast<DataRowView>().Where(v => aim.Fires(TriggerOf(v.Row)) != null).Select(v => (string)v["Nome"]).ToList();
        label.Visible = names.Count > 0;
        if (names.Count > 0) label.Text = "▲ " + string.Join(", ", names) + ": " + aim.Fires(TriggerOf(source.Cast<DataRowView>().First(v => (string)v["Nome"] == names[0]).Row));
    }

    void UpdateTexts()
    {
        var m = Row(seqs);
        stepBox.Text = m == null ? "Passos (crie ou selecione uma macro ao lado)" : "Passos de: " + m["Nome"];
        recordButton.Text = recordingTo != null ? "■ Parar gravação (F12)" : "● Gravar";
        recordButton.ForeColor = recordingTo != null ? Matrix.Alert : Matrix.Bright;
        layerShortcutButton.Text = "Atalho da camada: " + settings["Atalho" + settings["Camada"]];
        mouseGrid.Invalidate(); seqGrid.Invalidate();
    }

    // ---- edição ----

    static DataRow Row(BindingSource source) { var v = source.Current as DataRowView; return v == null ? null : v.Row; }

    void Commit()
    {
        foreach (var g in new[] { mouseGrid, seqGrid, stepGrid }) g.EndEdit();
        foreach (var b in new[] { mice, seqs, steps }) b.EndEdit();
    }

    void AddStep()
    {
        if (Row(seqs) == null) { Notify("Crie uma macro de passos primeiro."); return; }
        Config.AddStep(ds, Row(seqs)["id"], "Mouse esquerdo", Config.Click, 30, 100);
        steps.MoveLast();
    }

    void RemoveMacro(BindingSource source)
    {
        var m = Row(source);
        if (m == null) return;
        if (recordingTo == m) StopRecording();
        int id = (int)m["id"];
        armed.Remove(id);
        StopRunner(id);
        source.RemoveCurrent();
        UpdateTexts();
    }

    void MoveStep(int delta)
    {
        int from = steps.Position, to = from + delta;
        if (from < 0 || to < 0 || to >= steps.Count) return;
        DataRow a = ((DataRowView)steps[from]).Row, b = ((DataRowView)steps[to]).Row;
        foreach (var c in new[] { "Tecla", "Acao", "Segurar", "Esperar" })
        {
            var tmp = a[c]; a[c] = b[c]; b[c] = tmp;
        }
        steps.Position = to;
    }

    void StartRecording()
    {
        Commit();
        if (Row(seqs) == null) { Notify("Crie uma macro de passos primeiro."); return; }
        StopAll();
        recordingTo = Row(seqs);
        recorded.Clear();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Input.Listener = (k, down) => { if (k != Keys.F12) lock (recorded) recorded.Add(new InputEvent { Key = k, Down = down, Ms = clock.ElapsedMilliseconds }); };
        UpdateTexts();
    }

    // acrescenta no fim: gravar de novo não apaga o que já existe
    void StopRecording()
    {
        Input.Listener = null;
        List<Step> result;
        lock (recorded) result = Config.FromRecording(recorded);
        foreach (var s in result)
            Config.AddStep(ds, recordingTo["id"], Config.KeyMap.First(k => k.Value == s.Key).Key, s.Action, s.Hold, s.Wait);
        recordingTo = null;
        steps.MoveLast();
        UpdateTexts();
    }

    // gravando, as teclas não podem mexer na janela
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        return recordingTo != null || base.ProcessCmdKey(ref msg, keyData);
    }

    void Save()
    {
        try { Config.Save(ds, path); }
        catch (Exception e) { Notify("Não consegui salvar a configuração: " + e.Message); }
    }

    void Notify(string text) { tray.ShowBalloonTip(5000, "Mousero", text, ToolTipIcon.Warning); }
    void Open() { Show(); WindowState = FormWindowState.Normal; Activate(); }

    // ---- execução ----

    DialogResult ShowSupport(bool closing)
    {
        using (var f = new SupportForm(supportQr, supportCode, support, closing) { Icon = logo }) return f.ShowDialog(this);
    }

    // true = continuar fechando; no máximo um convite por vez que o programa é aberto
    bool InviteBeforeClosing()
    {
        try
        {
            if (!clickedX || supportQr == null || supportCode == null || !support.ShouldInvite()) return true;
            support.Invited();
            var until = support.Data.SilencioAte;
            bool leave = ShowSupport(true) == DialogResult.OK;
            if (leave && support.Data.SilencioAte == until && !support.CopiedNow) support.Refused();
            return leave;
        }
        catch (Exception e) { Log.Write("apoio: " + e); return true; } // o convite nunca prende a janela
    }

    protected override void WndProc(ref Message m)
    {
        // só o clique no X convida; Alt+F4, bandeja e desligar o Windows fecham direto
        bool onX = m.Msg == 0xA1 && (int)m.WParam == 20;
        if (onX) clickedX = true;
        base.WndProc(ref m);
        if (onX) clickedX = false;
    }

    readonly EventWaitHandle quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "Mousero.Sair"); // o instalador pede para sair antes de atualizar

    void Poll()
    {
        if (quitSignal.WaitOne(0)) { quitting = true; foreach (var d in Application.OpenForms.Cast<Form>().Where(d => d.Modal).ToList()) d.Close(); BeginInvoke((Action)Close); return; }
        if (KeyDialog.Active) return; // a tecla apertada é a resposta da janela, não um comando
        bool editing = recordingTo == null && ContainsFocus && (ActiveControl is TextBoxBase || ActiveControl is ComboBox || mouseGrid.IsCurrentCellInEditMode || seqGrid.IsCurrentCellInEditMode || stepGrid.IsCurrentCellInEditMode);
        var pressed = new HashSet<string>();
        foreach (var k in Config.KeyMap)
            // digitando na tabela, só F1..F12 valem como atalho
            if (Input.TakePress(k.Value) && (!editing || (k.Value >= Keys.F1 && k.Value <= Keys.F12)))
                pressed.Add(k.Key);

        programOk = Foreground.Matches((string)settings["Programa"], (string)settings["Titulo"]);
        if (recordingTo != null) { if (pressed.Contains("F12")) StopRecording(); }
        else
        {
            ApplyModifiers(pressed);
            aim.Pressed(pressed);
            foreach (var layer in Config.Layers) if (pressed.Contains((string)settings["Atalho" + layer])) layerBox.SelectedItem = layer;
            foreach (var m in ds.Tables["macro"].Rows.Cast<DataRow>().ToList())
                if (!InLayer(m)) { pressing.Remove((int)m["id"]); StopRunner((int)m["id"]); }
                else if ((string)m["Tipo"] == Config.Mouse) PollMouse(m, pressed); else PollSequence(m, pressed);
            if (!programOk) foreach (var r in running.Values.Where(r => r.Alive)) r.Stop();
        }

        var state = string.Join(",", ds.Tables["macro"].Rows.Cast<DataRow>().Select(m => IsOn(m) + " " + m["Nome"] + aim.Fires(TriggerOf(m)))) + settings["Camada"];
        if (state != lastState) { lastState = state; mouseGrid.Invalidate(); seqGrid.Invalidate(); ShowWarning(mouseWarn, mice); ShowWarning(seqWarn, seqs); }
        bool any = armed.Count > 0 || running.Values.Any(r => r.Alive);
        if (any || aim.Playing) support.MacroWorking();
        if (any != (tray.Icon == active))
        {
            tray.Icon = any ? active : idle;
            tray.Text = any ? "Mousero: ligado" : "Mousero: parado";
        }
    }

    ICollection<string> MacroKeys()
    {
        return new HashSet<string>(ds.Tables["macro"].Rows.Cast<DataRow>().SelectMany(m => new[] { (string)m["Ligar"], (string)m["Desligar"], (string)m["Gatilho"] })
            .Concat(Config.Layers.Select(l => (string)settings["Atalho" + l])).Where(k => k != Config.None));
    }

    // Ctrl+1 em uso vale só como Ctrl+1; sem ninguém usando a combinação, a tecla vale sozinha mesmo com Ctrl apertado
    void ApplyModifiers(HashSet<string> pressed)
    {
        if (pressed.Count == 0) return;
        var used = new HashSet<string>(MacroKeys().Concat(aim.UsedKeys()));
        foreach (var mod in Config.Modifiers.Where(m => Input.IsDown(Config.KeyMap[m])))
            foreach (var key in pressed.ToList())
                if (used.Contains(mod + "+" + key)) { pressed.Remove(key); pressed.Add(mod + "+" + key); }
    }

    bool InLayer(DataRow m) { return (string)m["Camada"] == Config.AllLayers || Equals(m["Camada"], settings["Camada"]); }

    void SetLayer(string layer)
    {
        settings["Camada"] = layer;
        UpdateTexts();
    }

    // não dispara com esta janela em uso, nem fora do programa escolhido
    bool Blocked() { return !programOk || Input.OverOwnWindow(); }

    void PollMouse(DataRow m, HashSet<string> pressed)
    {
        int id = (int)m["id"];
        string on = (string)m["Ligar"], off = (string)m["Desligar"], hold = (string)m["Gatilho"];
        if (off == Config.None) off = on;
        if (hold == Config.None) armed.Remove(id);
        bool isOn = IsOn(m);
        if (pressed.Contains(isOn ? off : on)) Switch(m, !isOn);
        else if (hold != Config.None) PollHold(m, hold, isOn, pressed);
    }

    void PollSequence(DataRow m, HashSet<string> pressed)
    {
        int id = (int)m["id"];
        string key = (string)m["Ligar"], mode = (string)m["Modo"];
        string fire = (string)m["Gatilho"];
        if (fire != Config.None) // "Ligar com" só arma; quem dispara os passos é a outra tecla
        {
            if (pressed.Contains(key)) Switch(m, !armed.Contains(id));
            if (!armed.Contains(id)) { StopRunner(id); return; }
            key = fire;
        }
        else if (mode != Config.Toggle) armed.Remove(id);

        bool fired = pressed.Contains(key) && !Blocked();
        if (mode == Config.WhileHeld) PollHold(m, key, key != Config.None, pressed);
        else if (mode == Config.Once) { if (fired && !IsAlive(id)) StartRunner(m, Config.KeyMap[key]); }
        else if (fire != Config.None)
        {
            if (fired && IsAlive(id)) StopRunner(id);
            else if (fired) StartRunner(m, Keys.None);
        }
        else
        {
            if (pressed.Contains(key)) Switch(m, !armed.Contains(id));
            // ligada, faz pausa enquanto esta janela está em uso, para não clicar nos próprios botões
            bool run = armed.Contains(id) && !Blocked();
            if (!run) StopRunner(id);
            else if (!IsAlive(id) && !StartRunner(m, Keys.None)) armed.Remove(id);
        }
    }

    void PollHold(DataRow m, string holdName, bool on, HashSet<string> pressed)
    {
        int id = (int)m["id"];
        Keys key;
        bool down = Config.KeyMap.TryGetValue(holdName, out key) && Input.IsDown(key);
        if (!on || !down) { pressing.Remove(id); StopRunner(id); return; }
        if (pressed.Contains(holdName) && !Blocked()) pressing[id] = System.Diagnostics.Stopwatch.StartNew();
        bool isMouse = key <= Keys.XButton2;
        if (!IsAlive(id) && pressing.ContainsKey(id) && pressing[id].ElapsedMilliseconds >= (isMouse ? TapMs : 0))
        {
            pressing.Remove(id);
            StartRunner(m, key);
        }
    }

    bool IsAlive(int id) { Runner r; return running.TryGetValue(id, out r) && r.Alive; }
    void StopRunner(int id) { if (IsAlive(id)) running[id].Stop(); }

    // ligada (mesmo esperando segurar, ou em pausa) ou rodando
    bool IsOn(DataRow m)
    {
        int id = (int)m["id"];
        return armed.Contains(id) || (string)m["Gatilho"] == Config.None && IsAlive(id);
    }

    void Switch(DataRow m, bool on)
    {
        int id = (int)m["id"];
        Commit();
        if ((string)m["Tipo"] == Config.Sequence && (string)m["Gatilho"] == Config.None && (string)m["Modo"] != Config.Toggle)
            Notify((string)m["Ligar"] == Config.None ? m["Nome"] + ": falta definir o atalho."
                : m["Nome"] + ": pronta. Use " + m["Ligar"] + " com outra janela em foco.");
        else if (!on) { armed.Remove(id); StopRunner(id); }
        else if ((string)m["Tipo"] == Config.Mouse && (string)m["Gatilho"] == Config.None) StartRunner(m, Keys.None);
        else if (Ready(m)) Armed.Start(new Arm { Group = Armed.Macros, Name = "A macro \"" + m["Nome"] + "\"", Trigger = TriggerOf(m) }, aim.Toast, () => { if (m.RowState != DataRowState.Detached && m.RowState != DataRowState.Deleted) armed.Add(id); });
    }

    bool Ready(DataRow m)
    {
        Commit();
        var error = Config.Check(m);
        if (error != null) Notify(m["Nome"] + ": " + error);
        return error == null;
    }

    bool StartRunner(DataRow m, Keys trigger)
    {
        if (!Ready(m)) return false;
        var rival = Armed.Against(Armed.Macros, TriggerOf(m)).FirstOrDefault(); // o gatilho mudou depois de ligar, ou a macro não tem liga/desliga
        if (rival != null) { aim.Toast(m["Nome"] + " não disparou: " + rival.Name + " já usa " + Armed.KeyName(rival.Trigger) + "."); return false; }
        bool once = (string)m["Tipo"] == Config.Sequence && (string)m["Modo"] == Config.Once;
        var steps = Config.Steps(m);
        if (once && steps[0].Key == trigger && steps[0].Action == Config.Click)
        {
            // o primeiro passo é o clique que o usuário acabou de dar: não clica de novo, só espera o tempo dele
            steps[0] = new Step { Action = Config.Pause, Wait = steps[0].Hold + steps[0].Wait };
        }
        running[(int)m["id"]] = new Runner(steps, once, once ? Keys.None : trigger);
        return true;
    }

    void StopAll()
    {
        armed.Clear(); pressing.Clear();
        foreach (var r in running.Values) r.Stop();
        aim.StopPlaying();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (recordingTo != null) StopRecording();
        Commit();
        Save();
        if (e.CloseReason == CloseReason.UserClosing && !quitting) { e.Cancel = true; if (InviteBeforeClosing()) Hide(); return; }
        support.Exit();
        timer.Stop();
        StopAll();
        aim.Shutdown();
        tray.Visible = false;
        base.OnFormClosing(e);
    }
}

static class SelfTest
{
    static void Assert(bool ok, string what) { if (!ok) throw new Exception("FALHOU: " + what); }

    static InputEvent Ev(Keys k, bool down, long ms) { return new InputEvent { Key = k, Down = down, Ms = ms }; }

    public static int Run(string part) // macros, motor, tela, catalogo ou cadencia; null = tudo
    {
        Native.PreciseTimer();
        var dir = Path.Combine(Path.GetTempPath(), "MacroMouseTest" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir);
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
            Assert(Config.Steps(mouse)[0].Hold == 0 && Config.Steps(mouse)[0].Wait == 30, "segurar zero");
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
            if (part == null) AimTest.Run(dir, null);
            Console.WriteLine("OK");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
