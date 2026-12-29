using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Aberta por qualquer campo de tecla: aperta-se a tecla, ou escolhe-se numa lista com busca.
class KeyDialog : Dialog
{
    public static volatile bool Active; // enquanto aberta, macros e atalhos não reagem

    static bool needFocus = true; // o teste roda com outra janela em uso
    readonly ICollection<string> allowed;
    readonly Timer timer = new Timer { Interval = 15 };
    readonly Pad pad;
    readonly Field search;
    readonly Table list;
    readonly Btn use, other;
    readonly string[] names;
    bool listing;
    readonly System.Diagnostics.Stopwatch opened = System.Diagnostics.Stopwatch.StartNew();
    string heldModifier, result, refused = "";

    // onde se aperta: mostra a tecla atual e, se for o caso, por que a outra não serve
    class Pad : Control
    {
        public string Current, Problem = "";
        public bool Mouse, Wheel;
        public Pad() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); TabStop = false; AccessibleName = T.PressKey; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Surface);
            Draw.Box(g, ClientRectangle, Theme.Back, Problem != "" ? Theme.Error : Theme.Edge);
            var center = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
            int y = Theme.S(16);
            Draw.Text(g, T.PressKey, Theme.Item, Theme.Text, new Rectangle(0, y, Width, Theme.S(28)), center);
            if (Mouse) Draw.Text(g, Wheel ? T.OrWheel : T.OrMouse, Theme.Body, Theme.Dim, new Rectangle(0, y + Theme.S(28), Width, Theme.S(22)), center);
            if (Problem != "") { Draw.Text(g, Problem, Theme.Small, Theme.Error, new Rectangle(Theme.S(8), y + Theme.S(62), Width - Theme.S(16), Theme.S(36)), center); return; }
            int label = Draw.Width(T.Now, Theme.Body), keys = Current == Config.None ? Draw.Width(T.NoKey, Theme.Body) : Draw.KeysWidth(Current), x = (Width - label - keys - Theme.S(8)) / 2, middle = y + Theme.S(72);
            Draw.Text(g, T.Now, Theme.Body, Theme.Dim, new Rectangle(x, middle - Theme.S(12), label + 2, Theme.S(24)));
            x += label + Theme.S(8);
            if (Current == Config.None) Draw.Text(g, T.NoKey, Theme.Body, Theme.Dim, new Rectangle(x, middle - Theme.S(12), keys + 2, Theme.S(24))); else Draw.Keys(g, Current, x, middle);
        }
    }

    public KeyDialog(string field, ICollection<string> allowed, string current) : base(field, 440, 200)
    {
        this.allowed = allowed;
        names = allowed.Where(k => k != Config.None && k != "Esc").ToArray();
        pad = new Pad { Current = current, Mouse = allowed.Contains("Mouse esquerdo"), Wheel = allowed.Contains("Roda para cima") };
        pad.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) Finish("Mouse esquerdo"); }; // os outros botões chegam pelo Input
        Controls.Add(pad);
        search = new Field(T.FindKey, T.FindKey, Icon_.Search) { Visible = false };
        list = new Table(T.FromList) { Visible = false };
        list.Add(T.Key, 1); list.ColumnHeadersVisible = false;
        list.Paint_ = (row, col) => new Table.Cell { Keys = (string)list[0, row].Value };
        list.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Take(); };
        search.Box.TextChanged += (s, e) => Fill();
        Controls.Add(search); Controls.Add(list);
        Body.Visible = false;
        use = Button(T.UseKey, Look.Primary, Take); use.Visible = false; Gone.Add(use);
        Button(T.Cancel, Look.Secondary, Close);
        if (allowed.Contains(Config.None)) Button(T.NoShortcut, Look.Secondary, () => Finish(Config.None));
        other = Button(T.FromList, Look.Quiet, Switch);
        timer.Tick += (s, e) => Look_();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (list == null) return;
        int m = Theme.S(16), w = ClientSize.Width - 2 * m, bottom = Foot.Top;
        pad.SetBounds(m, m, w, bottom - m);
        search.SetBounds(m, m, w, Theme.S(Theme.Control));
        list.SetBounds(m, search.Bottom + Theme.S(8), w, bottom - search.Bottom - Theme.S(8));
    }

    void Switch()
    {
        listing = !listing;
        pad.Visible = !listing; search.Visible = list.Visible = use.Visible = listing;
        if (listing) Gone.Remove(use); else Gone.Add(use);
        other.Text = listing ? T.ByPressing : T.FromList;
        int height = Theme.S(listing ? 420 : 200);
        Top -= (height - ClientSize.Height) / 2; ClientSize = new Size(ClientSize.Width, height);
        AcceptButton = listing ? use : null;
        if (listing) { Fill(); search.Box.Focus(); }
        PerformLayout();
    }

    void Fill()
    {
        var text = search.Box.Text.Trim();
        var found = names.Where(n => n.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(n => n.StartsWith(text, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1).ToArray();
        list.Rows.Clear();
        foreach (var n in found) list.Rows.Add(n);
        use.Enabled = found.Length > 0;
        int at = Array.IndexOf(found, pad.Current);
        if (found.Length > 0) list.Chosen = text == "" && at >= 0 ? at : 0;
    }

    void Take() { if (list.Chosen >= 0) Finish((string)list[0, list.Chosen].Value); }

    // null = cancelou
    public static string Ask(IWin32Window owner, string field, ICollection<string> allowed, string current)
    {
        if (Active) return null;
        Active = true;
        try
        {
            foreach (var k in Config.KeyMap.Values) Input.TakePress(k); // o que foi apertado antes não é a resposta
            using (var d = new KeyDialog(field, allowed, current)) { d.timer.Start(); d.ShowDialog(owner); return d.result; }
        }
        finally
        {
            foreach (var k in Config.KeyMap.Values) Input.TakePress(k); // nem a resposta vira comando
            Active = false;
        }
    }

    void Finish(string key)
    {
        if (!allowed.Contains(key)) { Refuse(T.KeyRefused(key)); return; }
        result = key; Close();
    }

    void Finish(string modifier, string key) { Finish(allowed.Contains(modifier + "+" + key) ? modifier + "+" + key : key); }

    // Girar a roda escolhe. Logo que a janela abre ainda chega o resto do giro que rolava a página.
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (listing || !pad.Wheel || e.Delta == 0 || opened.ElapsedMilliseconds < 400) return;
        Finish(ModifierKeys == Keys.Control ? "Ctrl" : ModifierKeys == Keys.Shift ? "Shift" : ModifierKeys == Keys.Alt ? "Alt" : null, e.Delta > 0 ? "Roda para cima" : "Roda para baixo");
    }

    void Refuse(string why) { refused = why; pad.Problem = pad.AccessibleDescription = why; pad.Invalidate(); }

    void Look_()
    {
        if (listing) { foreach (var k in Config.KeyMap.Values) Input.TakePress(k); return; }
        if (needFocus && ActiveForm != this) return; // tecla apertada em outro programa não conta
        var pressed = Config.KeyMap.Where(k => Input.TakePress(k.Value)).Select(k => k.Key).ToList();
        if (opened.ElapsedMilliseconds < 400) pressed.RemoveAll(k => k.StartsWith("Roda"));
        pressed.Remove("Mouse esquerdo"); // só vale dentro da área
        if (pressed.Contains("Esc")) { Close(); return; }
        var modifier = Config.Modifiers.FirstOrDefault(m => pressed.Contains(m) || Input.IsDown(Config.KeyMap[m]));
        var key = pressed.FirstOrDefault(k => !Config.Modifiers.Contains(k));
        if (key != null) Finish(modifier, key);
        else if (modifier != null) heldModifier = modifier;
        else if (heldModifier != null) { var m = heldModifier; heldModifier = null; Finish(m); } // apertou e soltou só o Ctrl/Shift/Alt
    }

    // capturando, nenhuma tecla mexe na janela: Enter, Tab e Alt+F4 também podem ser a escolha
    protected override bool ProcessCmdKey(ref Message msg, Keys data)
    {
        if (listing)
        {
            if (search.Box.Focused && (data == Keys.Up || data == Keys.Down) && list.RowCount > 0) { list.Chosen = Math.Max(0, Math.Min(list.RowCount - 1, list.Chosen + (data == Keys.Up ? -1 : 1))); return true; }
            return base.ProcessCmdKey(ref msg, data);
        }
        if (!Config.KeyMap.ContainsValue(data & Keys.KeyCode)) Refuse(T.KeyUnknown);
        return true;
    }

    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
}
