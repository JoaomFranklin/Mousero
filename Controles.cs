using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Controles no tema. Os nativos são vestidos, não recriados: teclado, área de transferência e leitor de tela continuam valendo.

interface IRing { }                                    // recebe o contorno de foco
interface IMeasure { int HeightFor(int width); }       // altura depende da largura
interface ICut { IEnumerable<int> Cuts { get; } }       // alturas em que a rolagem pode parar sem fatiar uma linha
interface IField { bool Usable { set; } bool Invalid { set; } }

// O contorno de foco fica 2 px para fora do controle, então quem desenha é o painel em volta.
class FocusKeys : IMessageFilter
{
    public static bool Active; // a última ação foi pelo teclado
    public bool PreFilterMessage(ref Message m)
    {
        bool now = m.Msg == 0x100 || m.Msg == 0x104 ? true : m.Msg == 0x201 || m.Msg == 0x204 ? false : Active;
        if (now != Active) { Active = now; var f = Form.ActiveForm; if (f != null) f.Invalidate(true); }
        return false;
    }
}

class Pane : Panel
{
    public bool Frame;
    public int Room; // folga em volta do conteúdo, para o contorno de foco caber
    protected Rectangle Inner { get { int r = Theme.S(Room); return new Rectangle(r, r, Math.Max(0, Width - 2 * r), Math.Max(0, Height - 2 * r)); } }
    public Pane() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Theme.Back; ForeColor = Theme.Text; Font = Theme.Body; Margin = Padding.Empty; }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        if (!(e.Control is IRing)) return;
        e.Control.Enter += Around; e.Control.Leave += Around;
    }

    void Around(object c, EventArgs e) { var r = ((Control)c).Bounds; r.Inflate(Theme.S(4), Theme.S(4)); Invalidate(r); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Frame) using (var p = new Pen(Theme.Line)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        foreach (Control c in Controls)
        {
            if (!(c is IRing) || !c.ContainsFocus || !(FocusKeys.Active || c is Field)) continue;
            var r = c is Toggle ? ((Toggle)c).Track : c.ClientRectangle;
            r.Offset(c.Location); r.Inflate(Theme.S(3), Theme.S(3));
            Draw.Box(e.Graphics, r, BackColor, Theme.Signal);
        }
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (AutoScroll) Theme.DarkScroll(Handle); }
}

// Texto parado. Quebra linha quando HeightFor é usado; senão encurta com reticências.
class Txt : Label, IMeasure, ICut
{
    public Txt(string text, Font font = null, Color? color = null)
    {
        UseMnemonic = false; AutoSize = false; Font = font ?? Theme.Body; ForeColor = color ?? Theme.Text; BackColor = Color.Transparent; Margin = Padding.Empty; Text = text;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public bool Wrap = true;
    public int HeightFor(int width) { return Draw.Height(Text, Font, width); }
    public int NeededWidth { get { return Draw.Width(Text, Font) + 1; } }
    public IEnumerable<int> Cuts { get { int line = Wrap ? Math.Max(1, Draw.Height("A", Font, Width)) : Math.Max(1, Height); for (int y = 0; y < Height; y += line) yield return y; yield return Height; } }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!Wrap) { Draw.Text(e.Graphics, Text, Font, ForeColor, ClientRectangle, TextAlign == ContentAlignment.MiddleRight); return; }
        Draw.Text(e.Graphics, Text, Font, ForeColor, ClientRectangle, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }
}

enum Look { Primary, Secondary, Quiet }

class Btn : Button, IRing
{
    readonly Look look;
    readonly Icon_ icon;
    string key = "";
    bool hot, down;
    public bool Arrow, Dot; // seta de menu; ponto de gravação
    public Color? Ink;

    public Btn(string text, Look look, Action click, Icon_ icon = Icon_.None, bool arrow = false)
    {
        this.look = look; this.icon = icon; Arrow = arrow; Text = text; Font = look == Look.Primary ? new Font("Segoe UI Semibold", Theme.S(13), GraphicsUnit.Pixel) : Theme.Body; UseMnemonic = false; Margin = Padding.Empty;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        if (click != null) Click += (s, e) => click();
        Fit();
    }

    // só ícone: dica e nome acessível
    public static Btn Small(string name, Icon_ icon, Action click) { var b = new Btn("", Look.Quiet, click, icon) { AccessibleName = name }; Tip.Set(b, name); return b; }

    public string KeyText { get { return key; } set { if (value == key) return; key = value; Fit(); Invalidate(); } }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (look == Look.Primary || Font != null) Fit(); }

    public int NeededWidth
    {
        get
        {
            if (Text == "") return Theme.S(Theme.Control);
            return Theme.S(24) + Draw.Width(Text, Font) + 1 + (icon != Icon_.None || Dot ? Theme.S(20) : 0) + (key != "" ? Theme.S(8) + Draw.Width(key, Theme.Mono) : 0) + (Arrow ? Theme.S(20) : 0);
        }
    }
    public void Fit() { Size = new Size(NeededWidth, Theme.S(Theme.Control)); }

    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
        bool primary = look == Look.Primary && Enabled;
        Color ink = !Enabled ? Theme.Off : primary ? Theme.OnSignal : Ink ?? (look == Look.Quiet && !hot ? Theme.Dim : Theme.Text);
        if (primary) Draw.Box(g, ClientRectangle, down ? Theme.Edge : Theme.Signal, hot ? Theme.Text : Theme.Signal);
        else if (look != Look.Quiet) Draw.Box(g, ClientRectangle, down ? Theme.Pick : hot ? Theme.Raised : Theme.Back, !Enabled ? Theme.Line : hot ? Theme.EdgeHot : Theme.Edge);
        else if (hot || down) Draw.Box(g, ClientRectangle, down ? Theme.Pick : Theme.Raised, down ? Theme.Pick : Theme.Raised);
        if (Text == "") { Draw.Icon(g, icon, new Point(Width / 2, Height / 2), ink); return; }
        int x = Theme.S(12) + Math.Max(0, (Width - NeededWidth) / 2);
        if (Dot || icon != Icon_.None) { Draw.Icon(g, Dot ? Icon_.Record : icon, new Point(x + Theme.S(6), Height / 2), Dot ? Theme.Error : ink); x += Theme.S(20); }
        int w = Draw.Width(Text, Font) + 1;
        Draw.Text(g, Text, Font, ink, new Rectangle(x, 0, Math.Min(w, Width - x), Height));
        if (key != "") Draw.Text(g, key, Theme.Mono, primary ? ink : Theme.Dim, new Rectangle(x + w + Theme.S(8), 0, Width, Height));
        if (Arrow) Draw.Icon(g, Icon_.Down, new Point(Width - Theme.S(15), Height / 2), ink);
    }
}

// Interruptor. O texto ao lado, quando existe, é da linha.
class Toggle : CheckBox, IRing, IField
{
    bool hot, loading;

    public Toggle(string name, Action<bool> changed)
    {
        AccessibleName = name; AutoSize = false; Size = new Size(Theme.S(32), Theme.S(Theme.Control)); Margin = Padding.Empty;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        if (changed != null) CheckedChanged += (s, e) => { if (!loading) changed(Checked); };
    }

    public void Show(bool on) { loading = true; Checked = on; loading = false; }
    public bool Usable { set { Enabled = value; Invalidate(); } }
    public bool Invalid { set { } }
    public Rectangle Track { get { int h = Theme.S(16); return new Rectangle(0, (Height - h) / 2, Theme.S(32), h); } }

    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Parent == null ? Theme.Back : Parent.BackColor); Paint_(e.Graphics, Track, Checked, Enabled, hot); }

    public static void Paint_(Graphics g, Rectangle r, bool on, bool enabled, bool hot)
    {
        Draw.Note(r, false);
        var c = !enabled ? Theme.Off : on ? Theme.Signal : hot ? Theme.Text : Theme.Dim;
        using (var p = new Pen(c)) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
        int pad = Theme.S(3), side = r.Height - 2 * pad;
        Draw.Fill(g, c, new Rectangle(on ? r.Right - pad - side : r.X + pad, r.Y + pad, side, side));
    }
}

// Campo de texto: o TextBox do Windows, sem borda, dentro do contorno do tema
class Field : Pane, IRing, IField
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, string text);
    public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None };
    public readonly string Hint;
    readonly Icon_ icon;
    bool invalid, usable = true, hot;

    public Field(string name, string hint = "", Icon_ icon = Icon_.None)
    {
        Hint = hint; this.icon = icon;
        BackColor = Theme.Back; Height = Theme.S(Theme.Control); Cursor = Cursors.IBeam;
        Box.BackColor = Theme.Back; Box.ForeColor = Theme.Text; Box.Font = Theme.Body; Box.AccessibleName = name;
        Controls.Add(Box);
        Box.HandleCreated += (s, e) => { if (hint != "") SendMessage(Box.Handle, 0x1501, new IntPtr(1), hint); }; // EM_SETCUEBANNER
        Box.MouseEnter += (s, e) => Hot(true); Box.MouseLeave += (s, e) => Hot(false);
        Click += (s, e) => Box.Focus();
    }

    void Hot(bool on) { hot = on; Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { Hot(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hot(false); base.OnMouseLeave(e); }

    public bool Invalid { set { if (invalid == value) return; invalid = value; Invalidate(); } }
    public bool Usable // desligado pelo Windows, o texto sairia numa cor fora do tema
    {
        get { return usable; }
        set { usable = value; Box.ReadOnly = !value; Box.TabStop = value; Box.ForeColor = value ? Theme.Text : Theme.Off; Invalidate(); }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int pad = Theme.S(8), left = icon == Icon_.None ? pad : Theme.S(30);
        Box.SetBounds(left, (Height - Box.PreferredHeight) / 2, Math.Max(1, Width - left - pad), Box.PreferredHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? Theme.Back : Parent.BackColor);
        Draw.Box(e.Graphics, ClientRectangle, Theme.Back, invalid ? Theme.Error : !usable ? Theme.Line : hot ? Theme.EdgeHot : Theme.Edge);
        Draw.Icon(e.Graphics, icon, new Point(Theme.S(16), Height / 2), Theme.Dim);
    }
}

// Número: setas mudam 1, com Shift 10; Enter confirma, Esc desfaz; a roda só vale com foco.
class NumField : Field
{
    readonly double min, max;
    readonly int decimals;
    readonly Func<double> get;
    readonly Action<double> set;
    public Action<string> Problem = p => { };
    string shown;

    public NumField(string name, double min, double max, int decimals, Func<double> get, Action<double> set) : base(name)
    {
        this.min = min; this.max = max; this.decimals = decimals; this.get = get; this.set = set;
        Width = Theme.S(Theme.NumberWidth); Box.Font = Theme.Mono; Box.TextAlign = HorizontalAlignment.Right; Box.MaxLength = 12;
        Box.KeyDown += Keys_;
        Box.Leave += (s, e) => Commit();
        Box.MouseWheel += (s, e) => { if (Box.Focused && Usable) { ((HandledMouseEventArgs)e).Handled = true; Step(Math.Sign(e.Delta)); } };
        Reload();
    }

    static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    public static string Format(double v, int decimals) { return double.IsNaN(v) ? "" : v.ToString(decimals == 0 ? "0" : decimals == 1 ? "0.0" : "0.0" + new string('#', decimals - 1), Br); }
    public void Reload() { shown = Format(get(), decimals); Box.Text = shown; Invalid = false; Problem(null); }

    // o que está sendo digitado, ou espera correção, não é apagado por uma atualização da tela
    public void Sync() { if (Box.Text == shown) Reload(); }

    bool Read(out double v)
    {
        return double.TryParse(Box.Text.Trim().Replace('.', ','), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Br, out v) && (decimals > 0 || v == Math.Floor(v));
    }

    // null = vale
    string Wrong(out double v)
    {
        if (!Read(out v)) return decimals == 0 ? T.UseWhole : T.UseNumber;
        return v < min || v > max ? T.UseBetween(Format(min, decimals), Format(max, decimals)) : null;
    }

    public void Commit()
    {
        if (!Usable || Box.Text == shown) return;
        double v;
        var wrong = Wrong(out v);
        Invalid = wrong != null; Problem(wrong);
        if (wrong != null) return;
        set(v);
        shown = Format(get(), decimals); Box.Text = shown;
    }

    void Step(int by)
    {
        double v;
        if (!Read(out v)) v = get();
        if (double.IsNaN(v)) v = min; // vazio: os escolhidos têm valores diferentes
        Box.Text = Format(Math.Max(min, Math.Min(max, Math.Round(v + by, 6))), decimals);
        Commit();
        Box.SelectAll();
    }

    void Keys_(object s, KeyEventArgs e)
    {
        if (!Usable || e.Alt || e.Control) return;
        if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) Step((e.KeyCode == Keys.Up ? 1 : -1) * (e.Shift ? 10 : 1));
        else if (e.KeyCode == Keys.Enter) { Commit(); Box.SelectAll(); }
        else if (e.KeyCode == Keys.Escape) { Reload(); Box.SelectAll(); }
        else return;
        e.Handled = e.SuppressKeyPress = true;
    }
}

// Lista de escolha: ComboBox do Windows com moldura e itens desenhados
class Choice : ComboBox, IRing, IField
{
    [StructLayout(LayoutKind.Sequential)] struct Info { public int Size; public int A, B, C, D, E, F, G, H, State; public IntPtr Combo, Edit, List; }
    [DllImport("user32.dll")] static extern bool GetComboBoxInfo(IntPtr w, ref Info i);
    bool hot, loading;
    public Func<string, bool> On; // itens ligados levam a marca de ligado

    public Choice(string name, int width, IEnumerable<string> items, Action<int> changed)
    {
        AccessibleName = name; ItemHeight = Theme.S(Theme.Control) - 6; DropDownStyle = ComboBoxStyle.DropDownList; DrawMode = DrawMode.OwnerDrawFixed; FlatStyle = FlatStyle.Flat; Font = Theme.Body; Margin = Padding.Empty;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Raised; ForeColor = Theme.Text; Width = Theme.S(width); MaxDropDownItems = 12; IntegralHeight = false;
        Items.AddRange(items.ToArray());
        SelectedIndexChanged += (s, e) => { if (!loading && changed != null && SelectedIndex >= 0) changed(SelectedIndex); };
    }

    public void Show(int index) { loading = true; SelectedIndex = index < Items.Count ? index : -1; loading = false; }
    public void Show(IEnumerable<string> items, string chosen) { loading = true; Items.Clear(); Items.AddRange(items.ToArray()); SelectedItem = chosen; loading = false; Invalidate(); }
    public bool Usable { set { Enabled = value; Invalidate(); } }
    public bool Invalid { set { } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var i = new Info { Size = Marshal.SizeOf(typeof(Info)) };
        if (GetComboBoxInfo(Handle, ref i)) Theme.DarkScroll(i.List);
        DropDownHeight = Math.Min(12, Math.Max(1, Items.Count)) * ItemHeight + 2;
    }
    protected override void OnDropDown(EventArgs e) { DropDownHeight = Math.Min(12, Math.Max(1, Items.Count)) * ItemHeight + 2; base.OnDropDown(e); }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

    // sem foco, a roda rola a página em vez de mudar o valor
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x20A && !Focused && Parent != null) { Wheel.Up(this, ref m); return; }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
        Draw.Box(g, ClientRectangle, Theme.Back, !Enabled ? Theme.Line : hot || DroppedDown ? Theme.EdgeHot : Theme.Edge);
        var ink = Enabled ? Theme.Text : Theme.Off;
        Item(g, Convert.ToString(SelectedItem), ink, new Rectangle(Theme.S(9), 0, Width - Theme.S(33), Height));
        Draw.Icon(g, Icon_.Down, new Point(Width - Theme.S(15), Height / 2), ink);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool on = (e.State & DrawItemState.Selected) != 0;
        Draw.Fill(e.Graphics, on ? Theme.Pick : Theme.Raised, e.Bounds);
        Item(e.Graphics, Convert.ToString(Items[e.Index]), Theme.Text, new Rectangle(e.Bounds.X + Theme.S(9), e.Bounds.Y, e.Bounds.Width - Theme.S(12), e.Bounds.Height));
    }

    void Item(Graphics g, string text, Color ink, Rectangle r)
    {
        if (On != null && On(text)) { Draw.State(g, Mark.Full, Theme.Signal, r.X, r.Y + r.Height / 2); r.X += Theme.S(15); r.Width -= Theme.S(15); }
        Draw.Text(g, text, Font, ink, r);
    }
}

static class Wheel
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, IntPtr b);
    public static void Up(Control c, ref Message m) { m.Result = SendMessage(c.Parent.Handle, m.Msg, m.WParam, m.LParam); }
}

// Campo de tecla: cada tecla numa moldura, clique abre a captura, X limpa
class KeyField : Control, IRing, IField
{
    readonly ICollection<string> allowed;
    readonly Func<string> get;
    readonly Action<string> set;
    bool hot, hotX, invalid;

    public KeyField(string name, ICollection<string> allowed, Func<string> get, Action<string> set)
    {
        this.allowed = allowed; this.get = get; this.set = set; AccessibleName = name; AccessibleRole = AccessibleRole.HotkeyField; TabStop = true; Cursor = Cursors.Hand; Margin = Padding.Empty;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = new Size(Theme.S(Theme.KeyWidth), Theme.S(Theme.Control));
        Reload();
    }

    public void Reload() { AccessibleDescription = Text = get(); Invalidate(); }
    public bool Usable { set { Enabled = value; Invalidate(); } }
    public bool Invalid { set { if (invalid == value) return; invalid = value; Invalidate(); } }
    bool Clearable { get { return Enabled && allowed.Contains(Config.None) && get() != Config.None; } }
    Rectangle X_ { get { return new Rectangle(Width - Theme.S(24), 0, Theme.S(24), Height); } }

    public void Ask()
    {
        var key = KeyDialog.Ask(FindForm(), AccessibleName, allowed, get());
        if (key != null) Take(key);
    }
    void Take(string key) { if (key != get()) set(key); Reload(); }

    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Modifiers == Keys.None && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) { e.Handled = true; Ask(); }
        else if (e.Modifiers == Keys.None && (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back) && Clearable) { e.Handled = true; Take(Config.None); }
        base.OnKeyDown(e);
    }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.Button != MouseButtons.Left || !ClientRectangle.Contains(e.Location)) return; if (Clearable && X_.Contains(e.Location)) Take(Config.None); else BeginInvoke((Action)Ask); }
    protected override void OnMouseMove(MouseEventArgs e) { bool x = X_.Contains(e.Location); if (x != hotX || !hot) { hotX = x; hot = true; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = hotX = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
        Draw.Box(g, ClientRectangle, Theme.Back, invalid ? Theme.Error : !Enabled ? Theme.Line : hot ? Theme.EdgeHot : Theme.Edge);
        var key = get();
        g.SetClip(new Rectangle(0, 0, Width - (Clearable ? Theme.S(22) : 2), Height));
        if (key == Config.None) Draw.Text(g, T.NoKey, Theme.Body, Enabled ? Theme.Dim : Theme.Off, new Rectangle(Theme.S(9), 0, Width - Theme.S(12), Height));
        else Draw.Keys(g, key, Theme.S(5), Height / 2, !Enabled);
        g.ResetClip();
        if (Clearable) Draw.Icon(g, Icon_.Close, new Point(Width - Theme.S(12), Height / 2), hotX ? Theme.Text : Theme.Dim);
    }
}

// Barra e número juntos; typed amplia o que pode ser digitado além da barra
class SliderField : Pane, IField
{
    readonly Slider bar;
    readonly NumField box;
    bool linking;
    public NumField Box { get { return box; } }

    public SliderField(string name, int min, int max, Func<int> get, Action<int> set, int typed = 0)
    {
        BackColor = Theme.Surface; Room = 4; Size = new Size(Theme.S(251), Theme.S(Theme.Control));
        bar = new Slider(min, max) { AccessibleName = name };
        box = new NumField(name, typed > 0 ? -typed : min, typed > 0 ? typed : max, 0, () => get(), v => { set((int)v); Link((int)v); });
        bar.Changed += () => { if (linking) return; set(bar.Value); box.Reload(); };
        Controls.Add(bar); Controls.Add(box);
        Link(get());
    }

    void Link(int v) { linking = true; bar.Value = v; linking = false; }
    public void Sync(int v) { Link(v); box.Sync(); }
    public bool Usable { set { bar.Enabled = value; box.Usable = value; } }
    public bool Invalid { set { box.Invalid = value; } }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (box == null) return; var at = Inner; int w = Theme.S(60); box.SetBounds(at.Right - w, at.Y, w, at.Height); bar.SetBounds(at.X, at.Y, box.Left - Theme.S(20) - at.X, at.Height); }
}

// Barra de ajuste
class Slider : Control
{
    readonly int min, max;
    int value;
    public event Action Changed;

    public Slider(int min, int max)
    {
        this.min = min; this.max = max; value = Math.Max(min, Math.Min(max, 0)); Height = Theme.S(Theme.Control); TabStop = true; AccessibleRole = AccessibleRole.Slider;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    public int Value
    {
        get { return value; }
        set { value = Math.Max(min, Math.Min(max, value)); if (value == this.value) return; this.value = value; Invalidate(); if (Changed != null) Changed(); }
    }

    int Knob { get { return Theme.S(4); } }
    void At(int x) { Value = min + (int)Math.Round((double)(x - Knob) * (max - min) / Math.Max(1, Width - 2 * Knob)); }

    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) At(e.X); base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) At(e.X); base.OnMouseMove(e); }
    protected override bool IsInputKey(Keys k) { k &= Keys.KeyCode; return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int by = e.Shift ? 10 : 1;
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value -= by; else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value += by;
        else if (e.KeyCode == Keys.Home) Value = min; else if (e.KeyCode == Keys.End) Value = max;
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
        int h = Theme.S(3), y = (Height - h) / 2, x = Knob + (int)((long)(value - min) * (Width - 2 * Knob) / (max - min)), knob = Theme.S(16);
        Draw.Fill(g, Theme.Line, new Rectangle(0, y, Width, h));
        Draw.Fill(g, Theme.Edge, new Rectangle(0, y, x, h));
        Draw.Fill(g, Focused && FocusKeys.Active ? Theme.Signal : Theme.Text, new Rectangle(x - Knob, (Height - knob) / 2, 2 * Knob, knob));
    }
}

// Tabela no tema. O que cada célula mostra vem de Paint_; o valor da célula serve à edição e ao leitor de tela.
class Table : DataGridView, ICut
{
    public class Cell { public string Text = ""; public Font Font; public Color? Color; public string Keys; }
    public Func<int, int, Cell> Paint_ = (row, col) => null; // null = texto da célula
    public Action<Graphics, int, int, Rectangle, bool> After = (g, row, col, r, on) => { };
    int hotRow = -1;

    public Table(string name)
    {
        AccessibleName = name; DoubleBuffered = true; AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = AllowUserToResizeColumns = false; RowHeadersVisible = false; MultiSelect = false;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect; AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; AutoGenerateColumns = false; EnableHeadersVisualStyles = false; BorderStyle = BorderStyle.None;
        BackgroundColor = Theme.Surface; GridColor = Theme.Line; CellBorderStyle = DataGridViewCellBorderStyle.None; ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None; Font = Theme.Body;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; ColumnHeadersHeight = Theme.S(Theme.TableHead); RowTemplate.Height = Theme.S(Theme.TableRow); EditMode = DataGridViewEditMode.EditProgrammatically; StandardTab = true;
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Theme.Raised, ForeColor = Theme.Dim, SelectionBackColor = Theme.Raised, SelectionForeColor = Theme.Dim, Font = Theme.Small };
        DefaultCellStyle = new DataGridViewCellStyle { BackColor = Theme.Surface, ForeColor = Theme.Text, SelectionBackColor = Theme.Pick, SelectionForeColor = Theme.Text, Font = Theme.Body };
        ShowCellToolTips = false; ScrollBars = ScrollBars.Vertical;
        foreach (ScrollBar b in Controls.OfType<ScrollBar>()) { var bar = b; b.HandleCreated += (s, e) => Theme.DarkScroll(bar.Handle); }
    }

    public IEnumerable<int> Cuts { get { int y = 0; while (y < Height) { yield return y; y += y == 0 && ColumnHeadersVisible ? ColumnHeadersHeight : RowTemplate.Height; } yield return Height; } }

    // own: textos nossos que a coluna mostra; eles e o cabeçalho sempre cabem
    public DataGridViewTextBoxColumn Add(string title, int weight, bool right = false, int fixedWidth = 0, params string[] own)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = title, SortMode = DataGridViewColumnSortMode.NotSortable, MinimumWidth = 5 };
        if (fixedWidth > 0) { c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None; c.Width = Theme.S(fixedWidth); } else { c.FillWeight = weight; c.MinimumWidth = Room(Math.Max(Draw.Width(title, Theme.Small), own.Select(t => Draw.Width(t, Theme.Body)).DefaultIfEmpty(0).Max()), right); }
        c.HeaderCell.Style.Alignment = c.DefaultCellStyle.Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
        Columns.Add(c);
        return c;
    }

    static int Room(int text, bool right) { return text + Theme.S(right ? 20 : 14) + 1; }
    public void FitKeys(int col, IEnumerable<string> keys) { Columns[col].MinimumWidth = keys.Where(k => k != Config.None).Select(k => Room(Draw.KeysWidth(k), false)).Concat(new[] { Room(Draw.Width(Columns[col].HeaderText, Theme.Small), false) }).Max(); }

    public int Chosen
    {
        get { return CurrentRow == null || SelectedRows.Count == 0 ? -1 : SelectedRows[0].Index; }
        set { if (value < 0 || value >= RowCount) return; CurrentCell = Rows[value].Cells[Columns.GetFirstColumn(DataGridViewElementStates.Visible).Index]; Rows[value].Selected = true; }
    }

    protected override void OnCellMouseEnter(DataGridViewCellEventArgs e) { Hot(e.RowIndex); base.OnCellMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hot(-1); base.OnMouseLeave(e); }
    void Hot(int row) { int old = hotRow; hotRow = row; if (old == row) return; foreach (int r in new[] { old, row }) if (r >= 0 && r < RowCount) InvalidateRow(r); }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        var g = e.Graphics;
        var r = e.CellBounds;
        bool head = e.RowIndex < 0, on = !head && Rows[e.RowIndex].Selected, right = Columns[e.ColumnIndex].DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight;
        if (!head && r.Bottom > ClientSize.Height && e.RowIndex > FirstDisplayedScrollingRowIndex) { Draw.Fill(g, BackgroundColor, r); e.Handled = true; return; } // a última linha aparece inteira ou não aparece
        Draw.Fill(g, head ? Theme.Raised : on ? Theme.Pick : e.RowIndex == hotRow ? Theme.Raised : Theme.Surface, r);
        Draw.Line(g, Theme.Line, r.X, r.Bottom - 1, r.Right, r.Bottom - 1);
        var inside = new Rectangle(r.X + Theme.S(10), r.Y, r.Width - Theme.S(right ? 20 : 12), r.Height - 1);
        if (head)
        {
            int lead = Columns[e.ColumnIndex].HeaderCell.Style.Padding.Left; // quando a célula começa com um desenho
            inside.X += lead; inside.Width -= lead;
            Draw.Text(g, Columns[e.ColumnIndex].HeaderText, Theme.Small, Theme.Dim, inside, right);
            e.Handled = true; return;
        }
        if (on && e.ColumnIndex == Columns.GetFirstColumn(DataGridViewElementStates.Visible).Index) Draw.Fill(g, Theme.Signal, new Rectangle(r.X, r.Y, Theme.S(2), r.Height));
        var c = Paint_(e.RowIndex, e.ColumnIndex) ?? new Cell { Text = Convert.ToString(e.Value) };
        if (c.Keys != null && c.Keys != Config.None) Draw.Keys(g, c.Keys, inside.X, r.Y + r.Height / 2);
        else Draw.Text(g, c.Keys != null ? T.NoKey : c.Text, c.Font ?? Theme.Body, c.Keys != null ? Theme.Dim : c.Color ?? Theme.Text, inside, right);
        After(g, e.RowIndex, e.ColumnIndex, r, on);
        if (on && Focused && FocusKeys.Active && CurrentCell != null && CurrentCell.ColumnIndex == e.ColumnIndex && EditMode != DataGridViewEditMode.EditProgrammatically)
            using (var p = new Pen(Theme.Signal)) g.DrawRectangle(p, r.X + 1, r.Y + 1, r.Width - 3, r.Height - 4);
        else if (on && Focused && FocusKeys.Active) { Draw.Line(g, Theme.Signal, r.X, r.Y, r.Right, r.Y); Draw.Line(g, Theme.Signal, r.X, r.Bottom - 1, r.Right, r.Bottom - 1); }
        e.Handled = true;
    }

    protected override void OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs e)
    {
        e.CellStyle.BackColor = Theme.Back; e.CellStyle.ForeColor = Theme.Text; e.CellStyle.Font = Theme.Mono;
        e.Control.AccessibleName = Columns[CurrentCell.ColumnIndex].HeaderText;
        base.OnEditingControlShowing(e);
    }
}

// ---- menu, dica ----

static class Menus
{
    class Colors : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Raised); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (var p = new Pen(Theme.Edge)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (e.Item.Selected && e.Item.Enabled) Draw.Fill(e.Graphics, Theme.Pick, new Rectangle(1, 0, e.Item.Width - 2, e.Item.Height)); }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { Draw.Line(e.Graphics, Theme.Line, 1, e.Item.Height / 2, e.Item.Width - 2, e.Item.Height / 2); }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = !e.Item.Enabled ? Theme.Off : e.Text == e.Item.Text ? e.Item.ForeColor : Theme.Dim; Draw.Note(e.Text, e.TextFont, e.TextRectangle, e.TextFormat); base.OnRenderItemText(e); }
    }

    public static ToolStripItem Item(string text, Action click, string key = null, bool enabled = true, string help = null)
    {
        var i = new ToolStripMenuItem(help == null ? text : text + "\n" + help, null, (s, e) => click()) { Enabled = enabled, ForeColor = Theme.Text, ShortcutKeyDisplayString = key ?? "", AccessibleName = text, AutoSize = true };
        i.Padding = new Padding(Theme.S(4), Theme.S(4), Theme.S(4), Theme.S(4)); i.TextAlign = ContentAlignment.MiddleLeft;
        return i;
    }

    public static ContextMenuStrip Make(params ToolStripItem[] items)
    {
        var m = new ContextMenuStrip { Renderer = new Colors(), ShowImageMargin = false, BackColor = Theme.Raised, ForeColor = Theme.Text, Font = Theme.Body };
        m.Items.AddRange(items.Where(i => i != null).ToArray());
        return m;
    }

    public static ContextMenuStrip Last; // o teste lê e escolhe por aqui

    public static void Under(Control c, params ToolStripItem[] items)
    {
        var m = Last = Make(items);
        m.Closed += (s, e) => c.BeginInvoke((Action)m.Dispose);
        int width = m.GetPreferredSize(Size.Empty).Width;
        m.Show(c, new Point(c.Right > c.Parent.ClientSize.Width / 2 ? c.Width - width : 0, c.Height + Theme.S(4)));
    }
}

static class Tip
{
    static readonly ToolTip tip = Make();

    static ToolTip Make()
    {
        var t = new ToolTip { OwnerDraw = true, InitialDelay = 500, AutoPopDelay = 12000 };
        t.Popup += (s, e) => { var size = TextRenderer.MeasureText(t.GetToolTip(e.AssociatedControl), Theme.Small); e.ToolTipSize = new Size(size.Width + Theme.S(16), size.Height + Theme.S(10)); };
        t.Draw += (s, e) =>
        {
            Draw.Fill(e.Graphics, Theme.Raised, e.Bounds);
            using (var p = new Pen(Theme.Edge)) e.Graphics.DrawRectangle(p, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, Theme.Small, e.Bounds, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        return t;
    }

    // o ToolTip guarda cada controle até o fim do programa: descartado, ele precisa sair da lista, ou leva junto a tela inteira em que estava
    static readonly EventHandler forget = (s, e) => tip.SetToolTip((Control)s, null);
    public static void Set(Control c, string text) { c.Disposed -= forget; c.Disposed += forget; tip.SetToolTip(c, text); }
    // o botão pode sumir antes dos 12 s; sem o Hide, o relógio da dica quebra ao achar um botão descartado
    public static void Pop(Control c) { c.HandleDestroyed += (s, e) => tip.Hide(c); tip.Show(tip.GetToolTip(c), c, 0, c.Height + Theme.S(4), 12000); } // na hora, para quem clica ou usa o teclado
}

// ---- formulário ----

// Rótulo, campo, unidade, e embaixo a ajuda ou o erro
class Line_ : Pane, IMeasure
{
    readonly Txt name, unit, note;
    readonly Control field;
    readonly int label, want; // want: largura pedida; o campo encolhe só enquanto falta espaço
    string help, error, why;
    public Action Reload = () => { };  // relê o valor, sem apagar o que está sendo digitado
    public Control Input { get { return field; } }

    public Line_(string text, Control field, int label, string unit = "", string help = null)
    {
        this.field = field; this.label = label; this.help = help; want = field.Width; BackColor = Theme.Surface; if (field is Bar) field.BackColor = BackColor; Room = 4;
        name = new Txt(text, null, Theme.Dim) { Wrap = false }; this.unit = new Txt(unit, null, Theme.Dim) { Wrap = false }; note = new Txt("", Theme.Small, Theme.Dim);
        Controls.Add(name); Controls.Add(field); Controls.Add(this.unit); Controls.Add(note);
        if (Draw.Width(text, Theme.Body) > Theme.S(label - 8)) Tip.Set(name, text);
        var number = field as NumField;
        if (number != null) { number.Problem = p => Error = p; Reload = number.Sync; }
        var key = field as KeyField;
        if (key != null) Reload = key.Reload;
        var slide = field as SliderField;
        if (slide != null) slide.Box.Problem = p => Error = p;
        Show_();
    }

    public string Error { get { return error; } set { if (error == value) return; error = value; var f = field as IField; if (f != null) f.Invalid = value != null; Show_(); } }
    public string Help { set { if (help == value) return; help = value; Show_(); } }
    public string Unit { set { if (unit.Text != value) { unit.Text = value; PerformLayout(); } } }

    // null = vale; senão o motivo de não valer neste modo (vazio = desligado sem repetir o motivo)
    public string Useless { set { if (why == value) return; why = value; var f = field as IField; if (f != null) f.Usable = value == null; else field.Enabled = value == null; Show_(); } }

    void Show_()
    {
        var text = error ?? why ?? help ?? "";
        note.ForeColor = error != null ? Theme.Error : Theme.Dim;
        if (note.Text == text) return;
        note.Text = AccessibleDescription = text; note.Visible = text != "";
        var s = Parent as Stack;
        if (s != null) s.PerformLayout();
        PerformLayout();
    }

    int NoteWidth(int width) { return width - Theme.S(label); }
    public int HeightFor(int width) { return Theme.S(Theme.Control) + (note.Text == "" ? 0 : note.HeightFor(NoteWidth(width)) + Theme.S(4)); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (name == null) return;
        var at = Inner;
        int h = Theme.S(Theme.Control), x = at.X + Theme.S(label);
        name.SetBounds(at.X, at.Y, Theme.S(label - 8), h);
        var form = FindForm();
        int w = want;
        if (field is KeyField) w = Theme.S(form != null && form.ClientSize.Width < Theme.S(Theme.Narrow) ? Theme.KeyNarrow : Theme.KeyWidth);
        w = Math.Min(w, at.Right - x - (unit.Text == "" ? 0 : Math.Min(Theme.S(60), unit.NeededWidth) + Theme.S(9)));
        int room = field is Pane ? Theme.S(((Pane)field).Room) : 0, after = x + w + Theme.S(8);
        field.SetBounds(x - room, at.Y - room, w + 2 * room, h + 2 * room); // a folga do campo cabe na folga da linha
        unit.SetBounds(after, at.Y, Math.Max(0, at.Right - after), h);
        note.SetBounds(x, at.Y + h + Theme.S(4), NoteWidth(at.Width), note.HeightFor(NoteWidth(at.Width)));
    }
}

// Título e ajuda à esquerda, controle à direita, divisória embaixo
class OptionLine : Pane, IMeasure
{
    readonly Txt name, help;
    readonly Control field;
    public OptionLine(string text, string help, Control field) { this.field = field; BackColor = Theme.Surface; Room = 4; name = new Txt(text) { Wrap = false }; this.help = new Txt(help, Theme.Small, Theme.Dim); Controls.Add(name); Controls.Add(this.help); Controls.Add(field); }
    int Left_(int width) { return width - field.Width - Theme.S(24); }
    public int HeightFor(int width) { return Theme.S(18) + help.HeightFor(Left_(width)) + Theme.S(20); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (name == null) return;
        var at = Inner;
        name.SetBounds(at.X, at.Y + Theme.S(4), Left_(at.Width), Theme.S(18)); help.SetBounds(at.X, at.Y + Theme.S(22), Left_(at.Width), help.HeightFor(Left_(at.Width)));
        field.Location = new Point(at.Right - field.Width, at.Y + (at.Height - field.Height) / 2 - 1);
    }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); Draw.Line(e.Graphics, Theme.Line, Inner.X, Inner.Bottom - 1, Inner.Right, Inner.Bottom - 1); }
}

// Controles lado a lado
class Bar : Pane, IMeasure
{
    readonly int gap;
    readonly Dictionary<Control, int> want = new Dictionary<Control, int>();
    public Bar(int gap, params Control[] items) { this.gap = gap; Room = 4; foreach (var c in items) want[c] = c.Width; Controls.AddRange(items); }

    int Place(int width, bool move)
    {
        int x = 0, y = 0, h = 0;
        foreach (Control c in Controls)
        {
            var t = c as Txt;
            var s = c is Btn ? new Size(((Btn)c).NeededWidth, c.Height) : t == null ? new Size(want[c], c.Height) : new Size(Math.Min(width, t.NeededWidth), Theme.S(Theme.Control));
            if (x > 0 && x + s.Width > width) { x = 0; y += h + Theme.S(8); h = 0; }
            if (move) { if (t != null) { t.Wrap = false; } c.SetBounds(Inner.X + x, Inner.Y + y, Math.Min(s.Width, width), s.Height); }
            x += s.Width + Theme.S(gap); h = Math.Max(h, s.Height);
        }
        return y + h;
    }
    public int HeightFor(int width) { return Place(width, false); }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); Place(Inner.Width, true); }
}

// Cabeçalho que recolhe um bloco e diz quantos ajustes diferem do padrão
class Fold : Control, IRing
{
    readonly string id;
    bool hot;
    string count = "";
    public bool Open { get; private set; }
    public Action Toggled = () => { };

    public Fold(string id, string text)
    {
        this.id = id; Text = AccessibleName = text; Open = Prefs.IsOpen(id); TabStop = true; Height = Theme.S(41); Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.OutlineButton; Font = Theme.Body;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    public int Changed { set { var t = value == 0 ? "" : T.Changed(value); if (t == count) return; count = t; AccessibleDescription = t; Invalidate(); } }
    public void Set(bool open) { if (open == Open) return; Open = open; Prefs.SetOpen(id, open); Toggled(); Invalidate(); }

    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Modifiers == Keys.None && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) { e.Handled = true; Set(!Open); } base.OnKeyDown(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) Set(!Open); base.OnMouseDown(e); }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent == null ? Theme.Surface : Parent.BackColor);
        Draw.Line(g, Theme.Line, 0, 0, Width, 0);
        int y = Theme.S(6), h = Height - y;
        if (hot) Draw.Fill(g, Theme.Raised, new Rectangle(0, y, Width, h));
        Draw.Icon(g, Open ? Icon_.Down : Icon_.Right, new Point(Theme.S(6), y + h / 2), Theme.Text);
        int w = Draw.Width(Text, Theme.Body);
        Draw.Text(g, Text, Theme.Body, Theme.Text, new Rectangle(Theme.S(19), y, Width, h));
        Draw.Text(g, count, Theme.Small, Theme.Dim, new Rectangle(Theme.S(27) + w, y, Width - w - Theme.S(27), h));
    }
}

// Página de linhas empilhadas, com rolagem
class Stack : Pane
{
    class Slot { public Control C; public int Gap; public Fold Fold; public bool Hide; }
    readonly List<Slot> slots = new List<Slot>();
    readonly Dictionary<Control, Rectangle> cut = new Dictionary<Control, Rectangle>(); // parte à mostra de quem está na borda
    readonly int pad;
    Fold current; // o que vier depois entra neste bloco
    bool busy;

    public Stack(int pad = Theme.Margin) { this.pad = pad; AutoScroll = true; BackColor = Theme.Surface; }

    public T_ Add<T_>(T_ c, int gap = 8) where T_ : Control
    {
        slots.Add(new Slot { C = c, Gap = slots.Count == 0 ? 0 : gap, Fold = current });
        if (c is Pane && !(c is Field || c is Banner)) c.BackColor = BackColor;
        Controls.Add(c);
        c.LocationChanged += (s, e) => Trim(c);
        return c;
    }

    // Na borda da rolagem, a linha que não cabe inteira some em vez de aparecer fatiada.
    void Trim(Control c)
    {
        if (!AutoScroll || c.Bottom <= 0 || c.Top >= Height) return;
        int edge = Theme.S(8), room = c is Pane ? Theme.S(((Pane)c).Room) : 0, from = edge - c.Top - room, to = Height - edge - c.Top + room;
        var now = Rectangle.Empty; // vazio = inteiro
        if ((from > 0 || to < c.Height) && (c is ICut || c.Height <= Height - 2 * edge))
        {
            var cuts = (c is ICut ? ((ICut)c).Cuts : new[] { 0, c.Height }).Where(y => y >= from && y <= to).ToList();
            now = cuts.Count < 2 ? new Rectangle(0, 0, 1, 0) : Rectangle.FromLTRB(0, cuts[0], c.Width, cuts[cuts.Count - 1]);
        }
        Rectangle old;
        cut.TryGetValue(c, out old);
        if (now == old) return;
        cut[c] = now;
        c.Region = now == Rectangle.Empty ? null : new Region(now);
    }

    // Focar não dá pulos numa página que já mostra o controle; senão mostra a linha toda, longe da borda.
    protected override Point ScrollToControl(Control c)
    {
        if (!AutoScroll) return base.ScrollToControl(c);
        while (c.Parent != null && c.Parent != this && !(c.Parent is ICut)) c = c.Parent;
        if (c.Parent == null) return DisplayRectangle.Location;
        var r = RectangleToClient(c.Parent.RectangleToScreen(c.Bounds));
        int edge = Theme.S(8), y = DisplayRectangle.Y;
        if (r.Top < edge) y += edge - r.Top; else if (r.Bottom > Height - edge) y -= Math.Min(r.Bottom - Height + edge, r.Top - edge);
        return new Point(DisplayRectangle.X, y);
    }

    public Txt Group(string text) { return Add(new Txt(text, Theme.Group), Theme.GroupGap); }
    public Fold Begin(Fold f) { current = null; Add(f, Theme.GroupGap); current = f; f.Toggled = () => { PerformLayout(); if (f.Open) Reveal(f); }; return f; }
    public void End() { current = null; }

    // bloco recém-aberto: rola para mostrar o que surgiu
    void Reveal(Fold f) { var last = slots.Where(s => s.Fold == f && !s.Hide).Select(s => s.C).LastOrDefault(); if (last != null) { ScrollControlIntoView(last); ScrollControlIntoView(f); } }

    public void Show(Control c, bool show) { foreach (var s in slots) if (s.C == c && s.Hide == show) { s.Hide = !show; PerformLayout(); } }
    public Fold Folded(Control c) { return slots.Where(s => s.C == c).Select(s => s.Fold).FirstOrDefault(); }
    public bool Shows(Control c) { return slots.Any(s => s.C == c && !s.Hide && (s.Fold == null || s.Fold.Open)); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (busy || slots == null || Width < 20) { base.OnLayout(e); return; }
        busy = true;
        int side = Theme.S(pad), width = Width - side - Math.Max(side, SystemInformation.VerticalScrollBarWidth + Theme.S(4)), y = side; // espaço da barra sempre reservado: ela não empurra nada
        int off = AutoScrollPosition.Y;
        foreach (var s in slots)
        {
            bool on = !s.Hide && (s.Fold == null || s.Fold.Open);
            s.C.Visible = on;
            if (!on) continue;
            if (y > side) y += Theme.S(s.Gap);
            var m = s.C as IMeasure;
            int h = m == null ? s.C.Height : m.HeightFor(width); // sem a folga
            int room = s.C is Pane ? Theme.S(((Pane)s.C).Room) : 0;
            s.C.SetBounds(side - room, y + off - room, s.C is Btn || s.C is Choice || s.C is Toggle ? s.C.Width : width + 2 * room, h + 2 * room);
            y += h;
        }
        if (AutoScroll) AutoScrollMinSize = new Size(0, y + side); // definir o tamanho liga a rolagem
        if (off < 0 && y + side + off < Height) { AutoScrollPosition = new Point(0, Math.Max(0, y + side - Height)); if (AutoScrollPosition.Y != off) { busy = false; OnLayout(e); } } // encolheu: não sobra vazio embaixo
        base.OnLayout(e); // só agora: com as larguras antigas ele abriria uma barra horizontal em cima da última linha
        busy = false;
        foreach (var s in slots) Trim(s.C);
    }
}

// Faixa de mensagem: verde informa, amarelo avisa, vermelho é erro ou gravação
enum Tone { Info, Warn, Error }
class Banner : Pane, IMeasure
{
    readonly Txt text = new Txt("") { Wrap = false }, extra = new Txt("", null, Theme.Dim) { Wrap = false }, time = new Txt("", Theme.Mono) { Wrap = false };
    readonly Btn close, action, inline;
    Tone tone;
    Action act;
    public Action Closed = () => { };

    public Banner(bool canClose = true)
    {
        BackColor = Theme.Raised;
        action = new Btn("", Look.Secondary, () => { if (act != null) act(); });
        inline = new Btn("", Look.Quiet, () => { if (act != null) act(); }) { Ink = Theme.Signal };
        Controls.Add(inline);
        close = Btn.Small(T.CloseMessage, Icon_.Close, () => Closed());
        close.Visible = canClose;
        Controls.Add(text); Controls.Add(time); Controls.Add(extra); Controls.Add(action); Controls.Add(close);
        AccessibleRole = AccessibleRole.Alert;
    }

    public Tone Tone { get { return tone; } }
    public string Message { get { return text.Text; } }
    public Btn Button { get { return tone == Tone.Info ? inline : action; } }

    public void Say(Tone tone, string message, string label = null, Action act = null, string key = "")
    {
        this.tone = tone; this.act = act;
        text.Text = AccessibleName = message; text.ForeColor = Theme.Text;
        time.Text = extra.Text = ""; action.Visible = label != null && tone != Tone.Info; inline.Visible = label != null && tone == Tone.Info;
        if (label != null) { inline.Text = label; action.Text = label; action.KeyText = key; action.Fit(); }
        PerformLayout(); Invalidate();
    }

    // "Gravando 00:04,2  7 passos"
    public void Recording(string what, string clock, string count) { text.Text = AccessibleName = what; text.ForeColor = Theme.Error; time.Text = clock; extra.Text = count; PerformLayout(); }

    // o texto quebra em duas linhas antes de encurtar
    int TextLeft { get { return Theme.S(14) + (tone == Tone.Warn ? Theme.S(24) : 0); } }
    public int HeightFor(int width) { return Math.Max(Theme.S(46), text.HeightFor(width - TextLeft - Theme.S(12) - (Button.Text == "" ? 0 : Button.Width + Theme.S(4)) - (close.Visible ? close.Width + Theme.S(12) : 0)) + Theme.S(12)); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (close == null) return;
        int x = TextLeft, right = Width - Theme.S(4);
        if (close.Visible) { close.SetBounds(right - close.Width, (Height - close.Height) / 2, close.Width, close.Height); right = close.Left - Theme.S(8); } else right -= Theme.S(8);
        if (action.Visible) { action.Location = new Point(right - action.Width, (Height - action.Height) / 2); right = action.Left - Theme.S(12); }
        if (inline.Visible) right -= inline.Width + Theme.S(4);
        foreach (var t in new[] { text, time, extra }) { int w = Math.Max(0, Math.Min(t.NeededWidth, right - x)); t.Wrap = t == text && t.NeededWidth > w; int h = t.Wrap ? Math.Min(Height, t.HeightFor(w)) : Height; t.SetBounds(x, (Height - h) / 2, t.Text == "" ? 0 : w, h); if (t.Text != "") x += w + Theme.S(12); }
        if (inline.Visible) inline.Location = new Point(Math.Min(x - Theme.S(8), right + Theme.S(4)), (Height - inline.Height) / 2);
        Tip.Set(text, text.NeededWidth > text.Width ? text.Text : null);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Draw.Fill(e.Graphics, tone == Tone.Info ? Theme.Signal : tone == Tone.Warn ? Theme.Wait : Theme.Error, new Rectangle(0, 0, Theme.S(2), Height));
        if (tone == Tone.Warn) Draw.Icon(e.Graphics, Icon_.Alert, new Point(Theme.S(20), Height / 2), Theme.Wait);
    }
}

// ---- diálogo ----

class Dialog : Form
{
    protected readonly Stack Body = new Stack(Theme.Margin);
    protected readonly Pane Foot = new Pane();
    readonly List<Btn> buttons = new List<Btn>();

    public Dialog(string title, int width, int height)
    {
        Text = title; AutoScaleMode = AutoScaleMode.None; BackColor = Theme.Surface; ForeColor = Theme.Text; Font = Theme.Body; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ClientSize = new Size(Theme.S(width), Theme.S(height)); KeyPreview = true;
        Controls.Add(Body); Controls.Add(Foot);
        Foot.BackColor = Theme.Surface;
    }

    protected Btn Button(string text, Look look, Action click) { var b = new Btn(text, look, click); buttons.Add(b); Foot.Controls.Add(b); return b; }
    protected void End(DialogResult r) { if (Modal) DialogResult = r; else Close(); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Foot == null) return;
        int h = Theme.S(Theme.Control + 2 * 12), x = ClientSize.Width - Theme.S(Theme.Margin);
        Body.SetBounds(0, 0, ClientSize.Width, ClientSize.Height - h); Foot.SetBounds(0, ClientSize.Height - h, ClientSize.Width, h);
        foreach (var b in buttons.Where(b => !Gone.Contains(b))) { x -= b.Width; b.Location = new Point(x, Theme.S(12)); x -= Theme.S(8); }
    }
    protected readonly HashSet<Btn> Gone = new HashSet<Btn>();

    protected override bool ShowWithoutActivation { get { return Native.Isolated; } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(Handle); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape && !e.Handled) { e.Handled = true; End(DialogResult.Cancel); } base.OnKeyDown(e); }

    // um texto só, como renomear; null = cancelou
    public static string Prompt(IWin32Window owner, string title, string label, string value, string verb)
    {
        Field box;
        using (var d = ForName(title, label, value, verb, out box)) return d.ShowDialog(owner) == DialogResult.OK ? box.Box.Text.Trim() : null;
    }

    public static Dialog ForName(string title, string label, string value, string verb, out Field field)
    {
        var d = new Dialog(title, 420, 128);
        var box = field = new Field(label); box.Box.Text = value; box.Box.MaxLength = 60; box.Width = Theme.S(280);
        d.Body.Add(new Line_(label, box, 72));
        var yes = d.Button(verb, Look.Primary, () => { if (box.Box.Text.Trim() == "") box.Invalid = true; else d.DialogResult = DialogResult.OK; });
        d.Button(T.Cancel, Look.Secondary, () => d.DialogResult = DialogResult.Cancel);
        d.AcceptButton = yes; d.ActiveControl = box.Box; box.Box.SelectAll();
        return d;
    }

    // true = a pessoa escolheu o verbo
    public static bool Ask(IWin32Window owner, string title, string text, string verb, string cancel = null)
    {
        using (var d = ForQuestion(title, text, verb, cancel)) return d.ShowDialog(owner) == DialogResult.Yes;
    }

    public static Dialog ForQuestion(string title, string text, string verb, string cancel = null)
    {
        int width = 440, room = Theme.S(width - 2 * Theme.Margin - 8);
        var d = new Dialog(title, width, 60) { TopMost = true };
        d.ClientSize = new Size(d.ClientSize.Width, Draw.Height(text, Theme.Body, room) + Theme.S(2 * Theme.Margin + Theme.Control + 24));
        d.Body.Add(new Txt(text));
        var yes = d.Button(verb, Look.Primary, () => d.DialogResult = DialogResult.Yes);
        if (cancel != "") d.Button(cancel ?? T.Cancel, Look.Secondary, () => d.DialogResult = DialogResult.Cancel);
        d.ActiveControl = yes; d.AcceptButton = yes;
        return d;
    }
}
