using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Aba de texto com traço embaixo: áreas da janela e divisões de um painel
class TabBtn : Button, IRing
{
    bool on, hot;
    public int Pad = 12;
    public TabBtn(string text, Action click)
    {
        Text = text; Font = Theme.Body; UseMnemonic = false; AccessibleRole = AccessibleRole.PageTab; Margin = Padding.Empty;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Click += (s, e) => click();
    }
    public bool On { get { return on; } set { on = value; AccessibleDescription = value ? T.ChosenTab : ""; Invalidate(); } }
    public int NeededWidth { get { return Draw.Width(Text, Font) + 2 * Theme.S(Pad); } }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor);
        Draw.Text(e.Graphics, Text, Font, on || hot ? Theme.Text : Theme.Dim, new Rectangle(Theme.S(Pad), 0, Width - Theme.S(Pad), Height));
        if (on) Draw.Fill(e.Graphics, Theme.Signal, new Rectangle(0, Height - Theme.S(2), Width, Theme.S(2)));
        if (Focused && FocusKeys.Active) Draw.Box(e.Graphics, new Rectangle(Theme.S(4), Theme.S(6), Width - Theme.S(8), Height - Theme.S(12)), Color.Transparent, Theme.Signal); // na borda da faixa, o contorno vai por dentro
    }
}

// Chuva discreta da faixa: menos de 4 quadros por segundo, só com a janela em uso
class Rain : Control
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, out bool value, uint flags);
    readonly Random random = new Random();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 270 };
    static readonly Color[] fade = { Color.FromArgb(46, 110, 66), Color.FromArgb(38, 88, 54), Color.FromArgb(30, 68, 42), Color.FromArgb(24, 52, 33), Color.FromArgb(18, 38, 25) };
    int[] heads = new int[0];
    char[,] chars = new char[0, 0];
    Crosshair.Surface sheet; // cada letra já desenhada em cada tom: escrever de novo a cada quadro custava quase todo o processador da janela parada
    const string Letters = "0123456789";
    const int Kana = 0xFF66, KanaEnd = 0xFF9E;

    public Rain()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.Graphic; AccessibleName = T.RainName; TabStop = false;
        timer.Tick += (s, e) => { if (!Running) { timer.Stop(); return; } Step(); Invalidate(); };
    }

    // com a janela fechada ou fora de uso o relógio fica parado; quem o religa é o Slow da janela
    public void Wake() { if (!timer.Enabled && Running) timer.Start(); }

    static bool WindowsAnimates { get { bool on; return !SystemParametersInfo(0x1042, 0, out on, 0) || on; } } // GETCLIENTAREAANIMATION
    bool Running { get { var f = FindForm(); return Prefs.Now.Chuva && Visible && f != null && Form.ActiveForm == f && f.WindowState != FormWindowState.Minimized && WindowsAnimates; } }

    char Glyph() { return random.Next(4) == 0 ? (char)random.Next('0', '9' + 1) : (char)random.Next(Kana, KanaEnd); }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        int cols = Math.Max(0, Width / Theme.S(16)), rows = Height / Theme.S(13) + 1;
        heads = Enumerable.Range(0, cols).Select(i => random.Next(-3 * rows, rows + fade.Length)).ToArray();
        chars = new char[cols, rows];
        for (int c = 0; c < cols; c++) for (int r = 0; r < rows; r++) chars[c, r] = Glyph();
    }

    void Step()
    {
        int rows = chars.GetLength(1);
        for (int c = 0; c < heads.Length; c++)
        {
            if (++heads[c] > rows + fade.Length) heads[c] = -random.Next(0, 4 * rows);
            chars[c, random.Next(rows)] = Glyph();
        }
    }

    static Size Cell { get { return new Size(Theme.S(16), Theme.S(13)); } }

    static Crosshair.Surface Sheet()
    {
        var all = Letters + new string(Enumerable.Range(Kana, KanaEnd - Kana).Select(k => (char)k).ToArray());
        var s = new Crosshair.Surface(all.Length * Cell.Width, fade.Length * Cell.Height);
        using (var g = Graphics.FromHdc(s.Dc))
        {
            g.Clear(Theme.Back);
            for (int i = 0; i < all.Length; i++) for (int f = 0; f < fade.Length; f++) TextRenderer.DrawText(g, all[i].ToString(), Theme.Rain, new Point(i * Cell.Width, f * Cell.Height), fade[f], TextFormatFlags.NoPadding);
        }
        return s;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Back);
        if (!Prefs.Now.Chuva) return;
        if (sheet == null) sheet = Sheet();
        var cell = Cell;
        var dc = e.Graphics.GetHdc();
        for (int c = 0; c < heads.Length; c++)
            for (int i = 0; i < fade.Length; i++)
            {
                int r = heads[c] - i;
                if (r < 0 || r >= chars.GetLength(1)) continue;
                char k = chars[c, r];
                sheet.CopyTo(dc, new Rectangle(c * cell.Width, r * cell.Height + Theme.S(2), cell.Width, cell.Height), (k < Kana ? k - '0' : k - Kana + Letters.Length) * cell.Width, i * cell.Height);
            }
        e.Graphics.ReleaseHdc(dc);
    }

    protected override void Dispose(bool disposing) { if (disposing) { timer.Dispose(); if (sheet != null) sheet.Dispose(); } base.Dispose(disposing); }
}

// Uma das cinco áreas. Título e ações em cima, conteúdo embaixo.
abstract class AreaPane : Pane
{
    protected readonly MainWindow Window;
    protected readonly MacroHost Host;
    protected readonly AimHost Aim;
    protected readonly Txt Title;
    protected const int Top_ = 58; // onde o conteúdo começa

    protected AreaPane(MainWindow window, string title)
    {
        Window = window; Host = window.Host; Aim = Host.Aim; Dock = DockStyle.Fill; Visible = false; AccessibleName = title;
        Controls.Add(Title = new Txt(title, Theme.Title) { Wrap = false });
    }

    protected bool Narrow { get { return Width < Theme.S(Theme.Narrow - 16); } }
    protected Rectangle Content { get { int m = Theme.S(Theme.Margin), top = Theme.S(Top_); return new Rectangle(m, top, Math.Max(1, Width - 2 * m), Math.Max(1, Height - top - m)); } }

    // linha do título; devolve o x livre depois dela
    protected int PlaceTitle() { Title.SetBounds(Theme.S(Theme.Margin), Theme.S(16), Title.NeededWidth, Theme.S(Theme.Control)); return Title.Right + Theme.S(20); }

    public abstract void Reload();        // os dados mudaram
    public virtual void Beat() { }        // 10 vezes por segundo, só com a janela à vista
    public virtual void Opened() { }
    public virtual bool New() { return false; }
    public virtual bool Copy() { return false; }
    public virtual bool Rename() { return false; }
    public virtual bool Remove() { return false; }
    public virtual bool Find() { return false; }
    public virtual bool Move_(int delta) { return false; }
    public virtual void GoTo(KeyUse use) { }
    public virtual Control Focus_ { get { return null; } } // primeiro foco ao abrir

    // para o teste e para reabrir igual depois de trocar de escala
    public virtual IEnumerable<string> Views { get { yield return ""; } }
    public virtual void View(string name) { }
}

class StatusBar : Pane
{
    public class Part { public string Text; public Mark Mark; public Color Color; }
    readonly Btn stop;
    Part[] parts = new Part[0];
    string shown = "";

    public StatusBar(Action stopAll) { Controls.Add(stop = new Btn(T.StopAll, Look.Secondary, stopAll)); stop.Height = Theme.S(26); AccessibleRole = AccessibleRole.StatusBar; }

    public void Show(string key, params Part[] now)
    {
        stop.KeyText = key == Config.None ? "" : key;
        stop.Height = Theme.S(26);
        var text = string.Join("|", now.Select(p => p.Text + p.Mark + p.Color.ToArgb()));
        if (text == shown) return;
        shown = text; parts = now; AccessibleName = string.Join(". ", now.Select(p => p.Text)); Invalidate(); PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (stop != null) stop.Location = new Point(Width - stop.Width - Theme.S(Theme.Margin), (Height - stop.Height) / 2 + 1); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Draw.Line(e.Graphics, Theme.Line, 0, 0, Width, 0);
        int x = Theme.S(Theme.Margin), end = stop.Left - Theme.S(16);
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            if (p.Mark != Mark.None) { Draw.State(e.Graphics, p.Mark, p.Color, x, Height / 2); x += Theme.S(15); }
            int w = Math.Min(Draw.Width(p.Text, Theme.Small) + 1, end - x);
            if (w < Theme.S(40)) break;
            Draw.Text(e.Graphics, p.Text, Theme.Small, i == 0 ? Theme.Text : Theme.Dim, new Rectangle(x, 0, w, Height));
            x += w + Theme.S(20);
        }
    }
}

class MainWindow : Form
{
    public static float TestScale; // --escala; 0 = a do monitor
    public static float SystemScale() { if (TestScale > 0) return TestScale; using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96; }

    public readonly MacroHost Host;
    public CatalogDesk Desk;           // pedidos do catálogo: continuam com qualquer área aberta
    readonly Support support;
    readonly Bitmap supportQr = Support.Qr();
    readonly string supportCode = Support.Code();
    readonly NotifyIcon tray;
    readonly Icon logo = LoadIcon("mousero.ico"), idle = new Icon(LoadIcon("mousero-parado.ico"), SystemInformation.SmallIconSize), active = new Icon(LoadIcon("mousero.ico"), SystemInformation.SmallIconSize);
    readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer { Interval = 100 }, slow = new System.Windows.Forms.Timer { Interval = 250 };
    readonly EventWaitHandle quitSignal = Elevation.Signal("Mousero.Sair"); // o instalador pede para sair antes de atualizar
    Pane strip, page;
    TabBtn[] tabs;
    Rain rain;
    // marca com letras espaçadas
    class Brand_ : Control
    {
        public Brand_() { AccessibleName = "Mousero"; AccessibleRole = AccessibleRole.StaticText; TabStop = false; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        static int Step { get { return Draw.Width("M", Theme.Brand) + Theme.S(3); } }
        public int NeededWidth { get { return 7 * Step; } }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); for (int i = 0; i < 7; i++) Draw.Text(e.Graphics, "MOUSERO".Substring(i, 1), Theme.Brand, Theme.Signal, new Rectangle(i * Step, 0, Step + 2, Height)); }
    }
    Brand_ brand;
    Banner banner;
    StatusBar status;
    AreaPane[] areas;
    int area;
    DateTime bannerUntil;
    readonly HashSet<string> warned = new HashSet<string>();
    bool startHidden, clickedX, quitting, dirty, building;

    public MainWindow(string configPath)
    {
        string folder = Path.GetDirectoryName(configPath);
        Prefs.Load(folder);
        Application.AddMessageFilter(new FocusKeys());
        Host = new MacroHost(configPath);
        Desk = new CatalogDesk(Path.Combine(folder, "catalog"), Host.Aim);
        support = new Support(folder);
        startHidden = (bool)Host.Settings["Minimizado"];
        area = Math.Max(0, Math.Min(4, Prefs.Now.Area));

        Text = "Mousero"; Icon = logo; AutoScaleMode = AutoScaleMode.None; BackColor = Theme.Back; ForeColor = Theme.Text; KeyPreview = true;
        Theme.Use(SystemScale());
        Place();
        Build();

        Host.Changed += () => dirty = true; Host.Aim.Changed += () => dirty = true; Desk.Changed += () => dirty = true;
        Host.Said += Say; Host.Aim.Said += (t, s) => { if (Form.ActiveForm == this) Say(t, s); else if (Visible) Show(t, s); }; Desk.Said += Say;
        Host.Editing = () => Typing;
        Host.Aim.OwnArea = () => Form.ActiveForm == this && (area == (int)Area.Moves || area == (int)Area.Look) && !Typing;
        Undo.Pushed = text => { dirty = true; Show(Tone.Info, text, T.UndoAction, Undo.Back); bannerUntil = DateTime.Now.AddSeconds(10); };
        Undo.Done = text => { dirty = true; Show(Tone.Info, T.Undone(text)); };

        var menu = Menus.Make(Menus.Item(T.OpenApp, Open), new ToolStripSeparator(),
            TrayArea(Area.Macros), TrayArea(Area.Moves), TrayArea(Area.Look), TrayArea(Area.Catalog), new ToolStripSeparator(),
            Menus.Item(T.StopAll, Host.StopAll), CanDonate ? new ToolStripSeparator() : null, CanDonate ? Menus.Item(T.Donate, () => ShowSupport(false)) : null, new ToolStripSeparator(),
            Menus.Item(T.Quit, () => { quitting = true; Close(); }));
        tray = new NotifyIcon { Icon = idle, Text = T.TrayIdle, ContextMenuStrip = menu, Visible = !Native.Isolated };
        tray.DoubleClick += (s, e) => Open();

        beat.Tick += (s, e) => Beat();
        slow.Tick += (s, e) => Slow();
        slow.Start();
        Transfer.Accept(this);
        if (!Native.Isolated) Host.Start();
        if (Host.StartWarning != null) Say(Tone.Error, Host.StartWarning); else if (Host.Aim.StartNote != null) Say(Tone.Warn, Host.Aim.StartNote);
    }

    static Icon LoadIcon(string name) { using (var stream = typeof(Program).Assembly.GetManifestResourceStream(name)) return new Icon(stream); }
    ToolStripItem TrayArea(Area a) { return Menus.Item(T.AreaName(a), () => { Open(); Go(a); }); }

    // ---- montagem ----

    // Refeita inteira quando a escala muda: o que importa está nos serviços, não nos controles.
    void Build()
    {
        building = true;
        SuspendLayout();
        var old = Controls.Cast<Control>().ToList();
        Controls.Clear();
        foreach (var c in old) c.Dispose();
        Font = Theme.Body;
        MinimumSize = new Size(Theme.S(900), Theme.S(600));

        strip = new Pane { Dock = DockStyle.Top, Height = Theme.S(Theme.Strip) };
        strip.Paint += (s, e) => Draw.Line(e.Graphics, Theme.Line, 0, strip.Height - 1, strip.Width, strip.Height - 1);
        brand = new Brand_();
        strip.Controls.Add(brand);
        tabs = Enumerable.Range(0, 5).Select(i => new TabBtn(T.AreaName((Area)i), () => Go((Area)i))).ToArray();
        strip.Controls.AddRange(tabs);
        strip.Controls.Add(rain = new Rain());
        strip.Layout += (s, e) => LayStrip();

        page = new Pane { Dock = DockStyle.Fill };
        areas = new AreaPane[] { new MacrosArea(this), new MovesArea(this), new LookArea(this), new CatalogArea(this), new OptionsArea(this) };
        page.Controls.AddRange(areas);
        banner = new Banner { Dock = DockStyle.Bottom, Height = Theme.S(38), Visible = false };
        banner.Closed = () => banner.Visible = false;
        status = new StatusBar(StopAll) { Dock = DockStyle.Bottom, Height = Theme.S(Theme.Status) };
        Controls.Add(page); Controls.Add(banner); Controls.Add(status); Controls.Add(strip);
        foreach (var a in areas) a.Reload();
        ShowStatus();
        building = false;
        Go((Area)area);
        ResumeLayout(true);
    }

    void LayStrip()
    {
        int pad = strip.Width < Theme.S(Theme.Narrow) ? 9 : 12, x = Theme.S(16) + brand.NeededWidth + Theme.S(pad == 9 ? 16 : 27);
        brand.SetBounds(Theme.S(16), 0, brand.NeededWidth, strip.Height - 1);
        foreach (var t in tabs) { t.Pad = pad; t.SetBounds(x, 0, t.NeededWidth, strip.Height - 1); x = t.Right; }
        x += Theme.S(48);
        rain.SetBounds(x, 0, Math.Max(0, strip.Width - x), strip.Height - 1);
    }

    void Place()
    {
        var p = Prefs.Now;
        Size = new Size(Theme.S(p.Largura > 0 ? p.Largura : 1180), Theme.S(p.Altura > 0 ? p.Altura : 760));
        StartPosition = p.Largura > 0 ? FormStartPosition.Manual : FormStartPosition.CenterScreen;
        if (p.Largura <= 0) { Theme.Fit(this, Screen.PrimaryScreen.WorkingArea); var w = Screen.PrimaryScreen.WorkingArea; Location = new Point(w.X + (w.Width - Width) / 2, w.Y + (w.Height - Height) / 2); return; }
        Location = new Point(p.X, p.Y);
        var home = Screen.FromRectangle(Bounds).WorkingArea; // a tela mais próxima, se a antiga não existe mais
        Theme.Fit(this, home);
        if (p.Maximizada) WindowState = FormWindowState.Maximized;
    }

    void Remember()
    {
        var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        var p = Prefs.Now;
        p.X = b.X; p.Y = b.Y; p.Largura = (int)Math.Round(b.Width / Theme.Scale); p.Altura = (int)Math.Round(b.Height / Theme.Scale); p.Maximizada = WindowState == FormWindowState.Maximized; p.Area = area;
        Prefs.Save();
    }

    public void Go(Area a)
    {
        area = (int)a;
        page.SuspendLayout();
        for (int i = 0; i < 5; i++) { tabs[i].On = i == area; areas[i].Visible = i == area; }
        page.ResumeLayout(true);
        areas[area].Opened();
        if (areas[area].Focus_ != null) ActiveControl = areas[area].Focus_;
    }

    public AreaPane AreaOf(Area a) { return areas[(int)a]; }
    public void GoTo(KeyUse use) { Go(use.Area); areas[area].GoTo(use); }

    // ---- mensagens ----

    void Say(Tone tone, string text)
    {
        if (Visible && WindowState != FormWindowState.Minimized) Show(tone, text);
        else if (tone != Tone.Info && tray != null) tray.ShowBalloonTip(5000, "Mousero", text, ToolTipIcon.Warning);
    }

    public void Show(Tone tone, string text, string label = null, Action act = null)
    {
        banner.Say(tone, text, label, act == null ? null : (Action)(() => { banner.Visible = false; act(); }));
        banner.Visible = true;
        bannerUntil = tone == Tone.Error ? DateTime.MaxValue : DateTime.Now.AddSeconds(tone == Tone.Warn ? 12 : 6);
    }

    // ---- leitura do estado ----

    void Beat()
    {
        if (GetCapture() != IntPtr.Zero) return; // botão apertado ou lista aberta: nada muda debaixo do ponteiro até soltar
        if (dirty) { dirty = false; foreach (var a in areas) a.Reload(); }
        areas[area].Beat();
        if (banner.Visible && DateTime.Now > bannerUntil) banner.Visible = false;
        ShowStatus();
    }

    void ShowStatus()
    {
        Mark mark; Color color;
        string state = Host.Aim.StateText(out mark, out color);
        int on = Host.OnCount;
        status.Show(Host.Aim.Settings.Panico,
            new StatusBar.Part { Text = T.MacrosOn(on), Mark = Host.Any && Host.Rows.Any(Alive_) ? Mark.Full : Mark.Empty, Color = on > 0 ? Theme.Signal : Theme.Dim },
            new StatusBar.Part { Text = T.SetName((string)Host.Settings["Camada"]) },
            new StatusBar.Part { Text = T.ProfileState(Host.Aim.Current.Label, state) },
            new StatusBar.Part { Text = Host.Aim.Current.MiraLigada ? T.LookOn : T.LookOff });
    }
    bool Alive_(System.Data.DataRow m) { string why; return Host.StateOf(m, out why) == MacroState.Running; }

    void Slow()
    {
        if (quitSignal.WaitOne(0)) { quitting = true; foreach (var d in Application.OpenForms.Cast<Form>().Where(d => d.Modal).ToList()) d.Close(); BeginInvoke((Action)Close); return; }
        bool any = Host.Any || Host.Aim.Playing || Host.Aim.CycleOn || Host.Aim.Player.Busy || Host.Aim.Current.Ligado;
        string tip = !any ? T.TrayIdle : Host.Aim.Current.Ligado ? T.TrayWith(Host.Aim.Current.Label) : T.TrayOn;
        if (Host.Any || Host.Aim.Playing) support.MacroWorking();
        if (any != (tray.Icon == active)) tray.Icon = any ? active : idle;
        if (tray.Text != tip) tray.Text = tip;
        bool shown = Visible && WindowState != FormWindowState.Minimized;
        if (shown != beat.Enabled) beat.Enabled = shown;
        rain.Wake();
        if (!Native.Isolated) WarnElevated();
        if (Native.Refused > 0) WarnRefused();
    }

    // uma vez por programa; fica na janela até ser fechado, porque quem lê está no outro programa
    void WarnElevated()
    {
        string name = Elevation.Blocking();
        if (name == null || !warned.Add(name)) return;
        Show(Tone.Warn, T.Elevated(name), T.ReopenElevated, () => { if (Elevation.Reopen()) Finish(); });
        bannerUntil = DateTime.MaxValue;
        if (!Visible || WindowState == FormWindowState.Minimized) tray.ShowBalloonTip(5000, "Mousero", T.Elevated(name), ToolTipIcon.Warning);
    }

    bool toldRefused; // uma vez por vez que o programa é aberto; a macro segue
    void WarnRefused()
    {
        if (toldRefused) return;
        toldRefused = true;
        string text = T.SendRefused(Native.RefusedError);
        Show(Tone.Warn, text, T.SeeSending, () => SendDialog.Open(this, Host.Aim));
        bannerUntil = DateTime.MaxValue;
        if (!Visible || WindowState == FormWindowState.Minimized) tray.ShowBalloonTip(5000, "Mousero", text, ToolTipIcon.Warning);
    }

    // ir para o jogo com Alt+Tab não tira o foco do campo: o que foi digitado passa a valer aqui
    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        var cell = ActiveControl as DataGridViewTextBoxEditingControl;
        var number = ActiveControl == null ? null : ActiveControl.Parent as NumField;
        if (cell != null) cell.EditingControlDataGridView.EndEdit(); else if (number != null) number.Commit();
    }

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (beat != null) beat.Enabled = Visible; }

    void StopAll() { Host.StopRecording(); Host.StopAll(); Show(Tone.Info, T.AllStopped); }

    // ---- teclado ----

    static Control Focused_ { get { return FromHandle(GetFocus()); } }
    [DllImport("user32.dll")] static extern IntPtr GetFocus();
    [DllImport("user32.dll")] static extern IntPtr GetCapture();
    static bool Typing { get { var c = Focused_; return c is TextBoxBase && !((TextBoxBase)c).ReadOnly || c is ComboBox; } }

    static string NameOf(Keys data)
    {
        var key = Config.KeyMap.FirstOrDefault(k => k.Value == (data & Keys.KeyCode)).Key;
        string mod = (data & Keys.Control) != 0 ? "Ctrl+" : (data & Keys.Shift) != 0 ? "Shift+" : (data & Keys.Alt) != 0 ? "Alt+" : "";
        return key == null ? "" : mod + key;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys data)
    {
        if (Host.RecordingTo != null) return true; // gravando, as teclas não podem mexer na janela
        bool text = Focused_ is TextBoxBase && !((TextBoxBase)Focused_).ReadOnly;
        if (Host.MacroKeys().Contains(NameOf(data)) || (area == (int)Area.Moves || area == (int)Area.Look) && Host.Aim.UsedKeys().Contains(NameOf(data)) && !Host.Aim.Settings.OnlyInGame(NameOf(data))) return base.ProcessCmdKey(ref msg, data); // o atalho da pessoa vence, onde ele age
        var a = areas[area];
        switch (data)
        {
            case Keys.Control | Keys.Tab: Go((Area)((area + 1) % 5)); return true;
            case Keys.Control | Keys.Shift | Keys.Tab: Go((Area)((area + 4) % 5)); return true;
            case Keys.Control | Keys.N: if (a.New()) return true; break;
            case Keys.Control | Keys.D: if (a.Copy()) return true; break;
            case Keys.F2: if (!(Focused_ is Table) && a.Rename()) return true; break;
            case Keys.Control | Keys.F: if (a.Find()) return true; break;
            case Keys.Alt | Keys.Up: if (a.Move_(-1)) return true; break;
            case Keys.Alt | Keys.Down: if (a.Move_(1)) return true; break;
            case Keys.Delete: if (!text && !(Focused_ is KeyField) && a.Remove()) return true; break;
            case Keys.Control | Keys.Z: if (!text && Undo.Any) { banner.Visible = false; Undo.Back(); return true; } break;
        }
        return base.ProcessCmdKey(ref msg, data);
    }

    // ---- janela ----

    protected override bool ShowWithoutActivation { get { return Native.Isolated; } }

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

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitle(Handle);
        Rescale(Theme.ScaleOf(Handle)); // abriu num monitor com outra escala
    }

    void Rescale(float scale)
    {
        if (TestScale > 0 || building || Math.Abs(scale - Theme.Scale) < 0.01) return;
        Theme.Use(scale);
        Build();
    }

    public ContextMenuStrip TrayMenu { get { return tray.ContextMenuStrip; } }
    public void Finish() { quitting = true; Close(); }
    public void Open() { Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); }

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }

    protected override void WndProc(ref Message m)
    {
        // só o clique no X convida; Alt+F4, bandeja e desligar o Windows fecham direto
        bool onX = m.Msg == 0xA1 && (int)m.WParam == 20;
        if (onX) clickedX = true;
        if (m.Msg == 0x2E0 && TestScale == 0) // DPICHANGED: outro monitor
        {
            var r = (Rect)Marshal.PtrToStructure(m.LParam, typeof(Rect));
            Rescale(((int)m.WParam.ToInt64() & 0xFFFF) / 96f);
            var home = Screen.FromRectangle(Rectangle.FromLTRB(r.L, r.T, r.R, r.B)).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, home.Width), Math.Min(MinimumSize.Height, home.Height));
            Bounds = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
            return;
        }
        base.WndProc(ref m);
        if (onX) clickedX = false;
    }

    // ---- doação ----

    public bool CanDonate { get { return supportQr != null && supportCode != null; } } // sem o QR na compilação, não há doação

    public DialogResult ShowSupport(bool closing)
    {
        using (var f = new SupportForm(supportQr, supportCode, support, closing) { Icon = logo }) return f.ShowDialog(Visible ? this : null);
    }

    // true = continuar fechando; no máximo um convite por vez que o programa é aberto
    bool InviteBeforeClosing()
    {
        try
        {
            if (!clickedX || !CanDonate || !support.ShouldInvite()) return true;
            support.Invited();
            var until = support.Data.SilencioAte;
            bool leave = ShowSupport(true) == DialogResult.OK;
            if (leave && support.Data.SilencioAte == until && !support.CopiedNow) support.Refused();
            return leave;
        }
        catch (Exception e) { Log.Write("apoio: " + e); return true; } // o convite nunca prende a janela
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ActiveControl = null; // confirma o campo em edição
        Host.StopRecording();
        Remember();
        if (e.CloseReason == CloseReason.UserClosing && !quitting)
        {
            e.Cancel = true;
            if (!InviteBeforeClosing()) return;
            Hide();
            if (Prefs.Now.AvisouBandeja) return;
            Prefs.Now.AvisouBandeja = true; Prefs.Save();
            tray.ShowBalloonTip(6000, "Mousero", T.StillHere, ToolTipIcon.Info);
            return;
        }
        support.Exit();
        beat.Stop(); slow.Stop();
        Host.Shutdown();
        Desk.Dispose();
        tray.Visible = false;
        base.OnFormClosing(e);
    }
}
