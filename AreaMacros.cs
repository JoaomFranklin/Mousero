using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Lista de macros: ListBox do Windows com o desenho da casa. O interruptor não muda a seleção.
class MacroList : ListBox
{
    public class Entry { public DataRow Row; public string Name, Info, Key; public Color InfoColor; public bool On; public string State; public override string ToString() { return Name + ", " + State + ", " + Info; } }
    public Action<DataRow> Flip = m => { };
    int hot = -1;
    bool hotSwitch, filling;

    public MacroList()
    {
        AccessibleName = T.MacroListName; DrawMode = DrawMode.OwnerDrawFixed; BorderStyle = BorderStyle.None; IntegralHeight = false; BackColor = Theme.Surface; ForeColor = Theme.Text; Font = Theme.Body;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        ItemHeight = Theme.S(Theme.MacroRow);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkScroll(Handle); }

    public void Fill(List<Entry> now)
    {
        bool same = now.Count == Items.Count;
        if (same && now.Zip(Items.Cast<Entry>(), (a, b) => a.Row == b.Row && a.ToString() == b.ToString() && a.Key == b.Key && a.On == b.On && a.InfoColor == b.InfoColor).All(x => x)) return;
        // trocar um item mexe na seleção e na rolagem do Windows: nada disso é escolha da pessoa
        int keep = SelectedIndex, top = TopIndex;
        filling = true; BeginUpdate();
        if (same) { for (int i = 0; i < now.Count; i++) Items[i] = now[i]; if (SelectedIndex != keep) SelectedIndex = keep; }
        else { Items.Clear(); Items.AddRange(now.ToArray()); }
        if (TopIndex != top) TopIndex = top;
        EndUpdate(); filling = false;
        Invalidate();
    }

    Rectangle Switch(Rectangle r) { return new Rectangle(r.X + Theme.S(14), r.Y + (r.Height - Theme.S(16)) / 2, Theme.S(32), Theme.S(16)); }
    bool OnSwitch(int i, Point p) { if (i < 0) return false; var r = Switch(GetItemRectangle(i)); r.Inflate(Theme.S(8), Theme.S(8)); return r.Contains(p); }
    int At(Point p) { int i = IndexFromPoint(p); return i >= 0 && i < Items.Count && GetItemRectangle(i).Contains(p) ? i : -1; }

    protected override void WndProc(ref Message m)
    {
        // O ListBox só avisa da escolha ao soltar o botão, e até lá uma atualização da tela a desfazia: aqui a linha vale ao apertar.
        if (m.Msg == 0x201 || m.Msg == 0x203)
        {
            var p = new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)(m.LParam.ToInt64() >> 16 & 0xFFFF));
            int i = At(p);
            if (i >= 0)
            {
                Focus(); // confirma antes o campo em edição
                if (!OnSwitch(i, p)) SelectedIndex = i;
                else if (Native.GetMessageExtraInfo() != new IntPtr((long)Native.Mine.ToUInt64())) Flip(((Entry)Items[i]).Row); // o clique da própria macro não a desliga
                return;
            }
        }
        base.WndProc(ref m);
        if (m.Msg == 0x115 || m.Msg == 0x20A) Invalidate();
    }

    protected override void OnSelectedIndexChanged(EventArgs e) { if (filling) return; Invalidate(); base.OnSelectedIndexChanged(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && e.Modifiers == Keys.None && SelectedItem != null) { e.Handled = e.SuppressKeyPress = true; Flip(((Entry)SelectedItem).Row); }
        base.OnKeyDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.Location); bool s = OnSwitch(i, e.Location); if (i != hot || s != hotSwitch) { hot = i; hotSwitch = s; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Right && At(e.Location) >= 0) SelectedIndex = At(e.Location); base.OnMouseDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        for (int i = Math.Max(0, TopIndex); i < Items.Count; i++)
        {
            var r = GetItemRectangle(i);
            if (r.Bottom > Height && i > TopIndex) break; // a última linha aparece inteira ou não aparece
            var m = (Entry)Items[i];
            bool on = i == SelectedIndex;
            Draw.Fill(g, on ? Theme.Pick : i == hot ? Theme.Raised : Theme.Surface, r);
            if (on) Draw.Fill(g, Theme.Signal, new Rectangle(r.X, r.Y, Theme.S(2), r.Height));
            Draw.Line(g, Theme.Line, r.X, r.Bottom - 1, r.Right, r.Bottom - 1);
            if (on && Focused && FocusKeys.Active) using (var p = new Pen(Theme.Signal)) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
            Toggle.Paint_(g, Switch(r), m.On, true, i == hot && hotSwitch);
            int right = r.Right - Theme.S(12), x = r.X + Theme.S(58);
            if (m.Key != Config.None) { int w = Draw.KeysWidth(m.Key); right -= w; Draw.Keys(g, m.Key, right, r.Y + r.Height / 2); right -= Theme.S(10); }
            Draw.Text(g, m.Name, Theme.Body, Theme.Text, new Rectangle(x, r.Y + Theme.S(8), right - x, Theme.S(18)));
            Draw.Text(g, m.Info, Theme.Small, m.InfoColor, new Rectangle(x, r.Y + Theme.S(26), right - x, Theme.S(16)));
        }
    }
}

class MacrosArea : AreaPane
{
    readonly Choice set;
    readonly Txt setLabel;
    readonly Btn where, add;
    readonly MacroList list = new MacroList();
    readonly Pane listFrame = new Pane { Frame = true, BackColor = Theme.Surface }, editorFrame = new Pane { Frame = true, BackColor = Theme.Surface };
    readonly Banner recording = new Banner(false) { Visible = false };
    MacroEditor editor;
    DataRow chosen;
    static object lastId;

    public MacrosArea(MainWindow window) : base(window, T.AreaName(Area.Macros))
    {
        setLabel = new Txt(T.Set, null, Theme.Dim) { Wrap = false };
        set = new Choice(T.Set, 56, Config.Layers.Concat(new[] { T.SetShortcuts }), PickSet) { DropDownWidth = Theme.S(190) };
        where = new Btn("", Look.Quiet, AskWhere, Icon_.None, true);
        add = new Btn(T.NewMacro, Look.Primary, AskNew, Icon_.Add);
        Controls.Add(setLabel); Controls.Add(set); Controls.Add(where); Controls.Add(add); Controls.Add(recording); Controls.Add(listFrame); Controls.Add(editorFrame);
        listFrame.Controls.Add(list);
        list.SelectedIndexChanged += (s, e) => { if (list.SelectedItem != null) Choose(((MacroList.Entry)list.SelectedItem).Row); };
        list.Flip = m => { Host.Switch(m, !Host.Enabled(m)); Reload(); };
        list.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right && chosen != null) { var m = Menus.Last = Menus.Make(Actions()); m.Show(list, e.Location); } };
        chosen = Host.Rows.FirstOrDefault(m => Equals(m["id"], lastId)) ?? Host.Rows.FirstOrDefault();
    }

    public override Control Focus_ { get { return list; } }
    public DataRow Chosen { get { return chosen; } }
    public MacroEditor Editor { get { return editor; } }

    // ---- lista ----

    public override void Reload()
    {
        var rows = Host.Rows.OrderBy(m => (int)m["id"]).ToList();
        if (!rows.Contains(chosen)) { chosen = null; if (rows.Count > 0) chosen = rows[Math.Min(Math.Max(0, list.SelectedIndex), rows.Count - 1)]; }
        FillList(rows);
        set.Show(Array.IndexOf(Config.Layers, (string)Host.Settings["Camada"]));
        where.Text = T.WorksIn((string)Host.Settings["Programa"], (string)Host.Settings["Titulo"]);
        where.Fit();
        if (editor == null || editor.Row != chosen) Edit(); else editor.Reload();
        PerformLayout();
    }

    void FillList(List<DataRow> rows)
    {
        var uses = KeyUses.All(Host);
        list.Fill(rows.Select(m =>
        {
            string why;
            var state = Host.StateOf(m, out why);
            string missing = MacroHost.Missing(m) ?? KeyUses.Short(uses, m), info = missing;
            var color = Theme.Error;
            if (info == null && state == MacroState.Waiting) { info = T.Waiting(why); color = Theme.Wait; }
            else if (info == null) { info = Summary(m); color = Theme.Dim; }
            return new MacroList.Entry { Row = m, Name = (string)m["Nome"], Key = (string)m["Ligar"], On = Host.Enabled(m), Info = T.Up(info), InfoColor = color, State = T.StateName(state) };
        }).ToList());
        int at = rows.IndexOf(chosen);
        if (list.SelectedIndex != at) list.SelectedIndex = at;
    }

    string Summary(DataRow m)
    {
        string set = (string)m["Camada"], end = set == Config.AllLayers || set == (string)Host.Settings["Camada"] ? null : T.SetName(set);
        return (string)m["Tipo"] == Config.Mouse ? T.RepeatInfo(end, (int)m["Segurar"], (int)m["Intervalo"]) : T.SequenceInfo(end, m.GetChildRows("passos").Length);
    }

    void Choose(DataRow m) { if (m == chosen) return; chosen = m; lastId = m["id"]; Edit(); }

    void Edit()
    {
        if (chosen != null) lastId = chosen["id"];
        editorFrame.SuspendLayout();
        var old = editorFrame.Controls.Cast<Control>().ToList();
        editorFrame.Controls.Clear();
        editor = chosen == null ? null : new MacroEditor(Window, chosen, this);
        editorFrame.Controls.Add(editor != null ? (Control)editor : Empty());
        foreach (var c in old) c.Dispose();
        editorFrame.ResumeLayout();
        PerformLayout();
    }

    Control Empty()
    {
        var s = new Stack(17);
        s.Add(new Txt(T.NoMacros, Theme.Group));
        s.Add(new Txt(T.NoMacrosHelp, null, Theme.Dim), 4);
        s.Add(new Bar(8, new Btn(T.Repeat, Look.Secondary, () => Create(Config.Mouse)), new Btn(T.Sequence, Look.Secondary, () => Create(Config.Sequence))), 12);
        return s;
    }

    public override void Beat()
    {
        FillList(Host.Rows.OrderBy(m => (int)m["id"]).ToList());
        if (editor != null) editor.Beat();
        bool on = Host.RecordingTo != null;
        if (on != recording.Visible) { if (on) recording.Say(Tone.Error, T.Recording_, T.Stop, Host.StopRecording, "F12"); recording.Visible = on; PerformLayout(); }
        if (on) recording.Recording(T.Recording_, T.Clock(Host.RecordingMs), T.Steps(Host.RecordedSteps));
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (add == null || Width < 50) return;
        int y = Theme.S(16), h = Theme.S(Theme.Control), x = PlaceTitle();
        setLabel.SetBounds(x, y, setLabel.NeededWidth, h); x = setLabel.Right + Theme.S(8);
        set.Location = new Point(x, y); x = set.Right + Theme.S(9);
        add.Location = new Point(Width - Theme.S(Theme.Margin) - add.Width, y);
        where.SetBounds(x, y, Math.Min(where.NeededWidth, add.Left - x - Theme.S(12)), h);
        var c = Content;
        if (recording.Visible) { recording.SetBounds(c.X, c.Y, c.Width, Theme.S(46)); c = new Rectangle(c.X, c.Y + Theme.S(54), c.Width, c.Height - Theme.S(54)); }
        int w = Theme.S(Narrow ? Theme.ListNarrow : Theme.List);
        listFrame.SetBounds(c.X, c.Y, w, c.Height);
        list.SetBounds(1, 1, w - 2, c.Height - 2);
        editorFrame.SetBounds(c.X + w + Theme.S(12), c.Y, c.Width - w - Theme.S(12), c.Height);
        if (editorFrame.Controls.Count > 0) editorFrame.Controls[0].SetBounds(1, 1, editorFrame.Width - 2, editorFrame.Height - 2);
        foreach (var f in new Pane[] { listFrame, editorFrame }) f.Invalidate();
    }

    // ---- ações ----

    void AskNew() { Menus.Under(add, Menus.Item(T.Repeat, () => Create(Config.Mouse), null, true, T.RepeatHelp), Menus.Item(T.Sequence, () => Create(Config.Sequence), null, true, T.SequenceHelp), new ToolStripSeparator(), Menus.Item(T.ImportFile, () => Transfer.Import(Window), null, true, T.ImportFileHelp)); }

    public void Create(string type)
    {
        chosen = Host.Add(type);
        Reload();
        list.SelectedIndex = list.Items.Count - 1;
        editor.FirstKey.Focus();
    }

    public ToolStripItem[] Actions()
    {
        return new[] { Menus.Item(T.Rename, () => Rename(), "F2"), Menus.Item(T.Duplicate, () => Copy(), "Ctrl+D"), Menus.Item(T.ExportMacro, () => Transfer.Export(Window, chosen)), new ToolStripSeparator(), Menus.Item(T.Remove, RemoveMacro, "Delete") };
    }

    public override bool New() { AskNew(); if (Menus.Last != null) Menus.Last.Items[0].Select(); return true; }
    public override bool Copy() { if (chosen == null) return false; chosen = Host.Duplicate(chosen); Reload(); return true; }
    public override bool Rename()
    {
        if (chosen == null) return false;
        var name = Dialog.Prompt(Window, T.RenameTitle, T.Name, (string)chosen["Nome"], T.Rename);
        if (name != null) { Host.Set(chosen, "Nome", name); Reload(); }
        return true;
    }
    void RemoveMacro() { if (chosen != null) { Host.Remove(chosen); Reload(); } }
    public override bool Remove() { if (chosen == null) return false; if (editor.StepsFocused) editor.RemoveStep(); else if (list.Focused) RemoveMacro(); else return false; return true; }
    public override bool Move_(int delta) { return editor != null && editor.MoveStep(delta); }
    public override void GoTo(KeyUse use)
    {
        if (use.Owner == null) { AskSetShortcuts(); return; }
        chosen = (DataRow)use.Owner; Reload();
        editor.FocusField(use.Field);
    }

    void PickSet(int i)
    {
        if (i < Config.Layers.Length) { Host.Settings["Camada"] = Config.Layers[i]; return; }
        set.Show(Array.IndexOf(Config.Layers, (string)Host.Settings["Camada"]));
        BeginInvoke((Action)AskSetShortcuts);
    }

    void AskSetShortcuts() { using (var d = new SetShortcuts(Host)) d.ShowDialog(Window); Reload(); }
    void AskWhere() { using (var d = new WhereDialog(Host)) d.ShowDialog(Window); Reload(); }

    // ---- teste ----

    public override IEnumerable<string> Views { get { return Host.Rows.Select(m => (string)m["Nome"]).ToList(); } }
    public override void View(string name) { chosen = Host.Rows.First(m => (string)m["Nome"] == name); Reload(); }
}

// Os quatro atalhos juntos
class SetShortcuts : Dialog
{
    public SetShortcuts(MacroHost host) : base(T.SetShortcuts, 420, 290)
    {
        Body.Add(new Txt(T.SetShortcutsHelp, Theme.Small, Theme.Dim));
        var lines = new Dictionary<string, Line_>();
        Action check = () => { var uses = KeyUses.All(host); foreach (var l in lines) l.Value.Error = KeyUses.Problem(uses, null, "Atalho" + l.Key); };
        foreach (var layer in Config.Layers)
        {
            var l = layer;
            lines[l] = Body.Add(new Line_(T.SetName(l), new KeyField(T.SetName(l), Config.Shortcuts, () => (string)host.Settings["Atalho" + l], v => { host.Settings["Atalho" + l] = v; check(); }), 110));
        }
        check();
        Button(T.Close, Look.Primary, () => End(DialogResult.OK));
    }
}

// Programa e título em que as macros funcionam
class WhereDialog : Dialog
{
    public WhereDialog(MacroHost host) : base(T.WorksInTitle, 460, 270)
    {
        var program = new Field(T.Program, T.AnyProgram) { Width = Theme.S(270) }; program.Box.Text = (string)host.Settings["Programa"];
        var title = new Field(T.WindowTitle, T.AnyTitle) { Width = Theme.S(270) }; title.Box.Text = (string)host.Settings["Titulo"];
        var open = new List<string>();
        foreach (var p in System.Diagnostics.Process.GetProcesses()) using (p) if (p.MainWindowHandle != IntPtr.Zero && !open.Contains(p.ProcessName)) open.Add(p.ProcessName);
        var pick = new Choice(T.OpenPrograms, 270, open.OrderBy(x => x), null);
        pick.SelectedIndexChanged += (s, e) => program.Box.Text = (string)pick.SelectedItem;
        Body.Add(new Txt(T.WorksInHelp, Theme.Small, Theme.Dim));
        Body.Add(new Line_(T.OpenPrograms, pick, 140), 12);
        Body.Add(new Line_(T.Program, program, 140));
        Body.Add(new Line_(T.WindowTitle, title, 140));
        AcceptButton = Button(T.Save, Look.Primary, () => { host.Settings["Programa"] = program.Box.Text.Trim(); host.Settings["Titulo"] = title.Box.Text.Trim(); End(DialogResult.OK); });
        Button(T.Cancel, Look.Secondary, () => End(DialogResult.Cancel));
    }
}

// Editor de uma macro, dos dois tipos
class MacroEditor : Stack
{
    // nome, estado e menu na mesma linha
    class Head : Pane, IMeasure
    {
        readonly Txt name;
        public readonly Btn More;
        string state = ""; Mark mark; Color color;
        public Head(Action<Btn> menu) { BackColor = Theme.Surface; Room = 4; Controls.Add(name = new Txt("", Theme.Item) { Wrap = false }); Controls.Add(More = Btn.Small(T.MoreActions, Icon_.More, () => menu(More))); }
        public void Show(string text, string state, Mark mark, Color color) { if (name.Text == text && this.state == state && this.color == color && this.mark == mark) return; name.Text = text; this.state = state; this.mark = mark; this.color = color; AccessibleName = text + ", " + state; PerformLayout(); Invalidate(); }
        public int HeightFor(int width) { return Theme.S(Theme.Control); }
        int StateWidth { get { return Draw.Width(state, Theme.Body) + Theme.S(16); } }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (More == null) return; More.Location = new Point(Inner.Right - More.Width, Inner.Y); name.SetBounds(Inner.X, Inner.Y, Math.Max(0, More.Left - StateWidth - Theme.S(20)), Inner.Height); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int x = More.Left - StateWidth - Theme.S(8);
            Draw.State(e.Graphics, mark, color, x, Height / 2);
            Draw.Text(e.Graphics, state, Theme.Body, color, new Rectangle(x + Theme.S(16), 0, StateWidth, Height));
        }
    }

    // duas colunas quando cabe
    class Columns : Pane, IMeasure, ICut
    {
        readonly Line_[] lines;
        public Columns(params Line_[] lines) { this.lines = lines; BackColor = Theme.Surface; Room = 4; Controls.AddRange(lines); }
        int Place(int width, bool move)
        {
            int n = width >= Theme.S(560) ? 2 : 1, y = 0;
            for (int i = 0; i < lines.Length; i += n)
            {
                int w = n == 1 ? width : Math.Min(width / 2, Theme.S(387)), h = lines.Skip(i).Take(n).Max(l => l.HeightFor(n == 1 ? w : w - Theme.S(8)));
                for (int k = 0; k < n && i + k < lines.Length; k++) if (move) lines[i + k].SetBounds(k * w, y, (n == 1 ? w : k == 0 ? w - Theme.S(8) : width - w) + 2 * Theme.S(4), h + 2 * Theme.S(4));
                y += h + Theme.S(8);
            }
            return y - Theme.S(8);
        }
        public int HeightFor(int width) { return Place(width, false); }
        public IEnumerable<int> Cuts { get { return new[] { 0 }.Concat(lines.Select(l => l.Bottom)).Distinct().OrderBy(y => y); } }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (lines != null) Place(Inner.Width, true); }
    }

    // título à esquerda, botões à direita
    class GroupBar : Pane, IMeasure
    {
        readonly Txt title; readonly Btn[] buttons;
        public GroupBar(string text, params Btn[] buttons) { this.buttons = buttons; BackColor = Theme.Surface; Room = 4; Controls.Add(title = new Txt(text, Theme.Group) { Wrap = false }); Controls.AddRange(buttons); }
        public int HeightFor(int width) { return Theme.S(Theme.Control); }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (buttons == null) return; int x = Inner.Right; foreach (var b in buttons.Reverse()) { x -= b.Width; b.Location = new Point(x, Inner.Y); x -= Theme.S(8); } title.SetBounds(Inner.X, Inner.Y, Math.Max(0, x - Inner.X), Inner.Height); }
    }

    readonly MainWindow window;
    readonly MacroHost host;
    readonly MacrosArea area;
    public readonly DataRow Row;
    readonly Head head;
    readonly Dictionary<string, Line_> lines = new Dictionary<string, Line_>();
    readonly Table steps;
    readonly Txt total, stepError;
    List<DataRow> stepRows = new List<DataRow>();
    bool filling, arrows; // arrows: as setas já apareciam na linha quando o botão foi apertado

    static readonly string[] Binds = new[] { Config.None }.Concat(Config.KeyMap.Keys).ToArray();
    static readonly string[] Output = Config.KeyMap.Keys.Where(k => k != "Esc").ToArray(); // o navegador usa Esc para soltar o ponteiro: nunca é enviado
    static readonly string[] Modes = { Config.Once, Config.WhileHeld, Config.Toggle, Config.Instead, Config.Release }, Sets = new[] { Config.AllLayers }.Concat(Config.Layers).ToArray(), Actions_ = { Config.Click, Config.Down, Config.Up };

    public MacroEditor(MainWindow window, DataRow row, MacrosArea area) : base(20)
    {
        this.window = window; host = window.Host; this.area = area; Row = row;
        head = Add(new Head(b => Menus.Under(b, area.Actions())));
        if ((string)row["Tipo"] == Config.Mouse)
        {
            Add(new Txt(T.RepeatHelp, null, Theme.Dim), 4);
            Group(T.ShortcutsGroup);
            Key("Ligar", T.TurnOn, Config.Shortcuts, 152); Key("Desligar", T.TurnOff, Config.Shortcuts, 152);
            Group(T.WhatItDoes);
            Key("Gatilho", T.WhileHolding, Binds, 152, T.WhileHoldingHelp); Key("Botao", T.Press, Output, 152);
            Number("Segurar", T.KeepPressed, 0); Number("Intervalo", T.WaitBetween, 10, T.WaitBetweenHelp);
            Group(T.WhereItWorks);
            Add(lines["Camada"] = Pick("Camada", T.Set, Sets, i => i == 0 ? T.AllSets : Sets[i], 120, 152));
        }
        else
        {
            var start = Line("Ligar", T.TurnOn, Config.Shortcuts, 104, null); var fire = Line("Gatilho", T.StartWith, Binds, 104, null);
            lines["Modo"] = Pick("Modo", T.Repeat_, Modes, i => T.Modes[i], Theme.KeyWidth, 104); lines["Camada"] = Pick("Camada", T.Set, Sets, i => i == 0 ? T.AllSets : Sets[i], 100, 104);
            Add(new Columns(start, fire, lines["Modo"], lines["Camada"]), 14);
            var record = new Btn(T.Record, Look.Secondary, () => host.StartRecording(Row)) { Dot = true };
            record.Fit(); Tip.Set(record, T.RecordTip);
            Add(new GroupBar(T.StepsTitle, new Btn(T.Step, Look.Secondary, AddStep, Icon_.Add), record), Theme.GroupGap);
            steps = new Table(T.StepsTitle) { EditMode = DataGridViewEditMode.EditOnF2 };
            steps.Add(T.Number, 0, false, 34); steps.Add(T.KeyOrButton, 34); steps.Add(T.Action, 22, false, 0, Actions_.Select(T.ActionName).ToArray()); steps.Add(T.HoldMs, 18, true); steps.Add(T.WaitMs, 18, true); steps.Add("", 0, false, 54); steps.FitKeys(1, Output);
            foreach (int i in new[] { 0, 1, 2, 5 }) steps.Columns[i].ReadOnly = true;
            steps.Paint_ = StepCell; steps.After = StepArrows;
            steps.CellMouseDown += (s, e) => arrows = e.RowIndex >= 0 && e.RowIndex == steps.Chosen; steps.CellMouseClick += StepClick; steps.KeyDown += StepKey; steps.CellEndEdit += StepEdited; steps.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && (e.ColumnIndex == 3 || e.ColumnIndex == 4)) steps.BeginEdit(true); };
            Add(steps, 8);
            stepError = Add(new Txt("", Theme.Small, Theme.Error), 4);
            total = Add(new Txt("", Theme.Small, Theme.Dim), 6);
        }
        Reload();
    }

    public Control FirstKey { get { return lines["Ligar"].Input; } }
    public void FocusField(string field) { if (lines.ContainsKey(field)) lines[field].Input.Focus(); }
    public Table StepTable { get { return steps; } }
    public Line_ LineOf(string field) { return lines[field]; }

    Line_ Line(string field, string text, string[] allowed, int label, string help) { return lines[field] = new Line_(text, new KeyField(text, allowed, () => (string)Row[field], v => Set(field, v)), label, "", help); }
    void Key(string field, string text, string[] allowed, int label, string help = null) { Add(Line(field, text, allowed, label, help)); }
    void Number(string field, string text, int min, string help = null) { Add(lines[field] = new Line_(text, new NumField(text, min, 600000, 0, () => (int)Row[field], v => Set(field, (int)v)), 152, "ms", help)); }

    Line_ Pick(string field, string text, string[] values, Func<int, string> show, int width, int label)
    {
        var c = new Choice(text, width, values.Select((v, i) => show(i)), i => Set(field, values[i]));
        return new Line_(text, c, label) { Reload = () => c.Show(Array.IndexOf(values, (string)Row[field])) };
    }

    void Set(string field, object value) { host.Set(Row, field, value); Reload(); area.Beat(); }

    public void Reload()
    {
        if (Row.RowState == DataRowState.Detached || Row.RowState == DataRowState.Deleted) return;
        foreach (var l in lines.Values) l.Reload();
        var uses = KeyUses.All(host);
        foreach (var f in new[] { "Ligar", "Desligar", "Gatilho" }) if (lines.ContainsKey(f)) lines[f].Error = KeyUses.Problem(uses, Row, f);
        var missing = MacroHost.Missing(Row);
        if (missing != null && missing != T.NeedsStep) { var l = lines[missing == T.SameKeyTwice || missing == T.NeedsMouseButton ? "Gatilho" : "Ligar"]; if (l.Error == null || missing != T.NeedsShortcut && missing != T.NeedsSingleKey) l.Error = T.Sentence(missing); }
        if (steps == null)
        {
            var real = Config.Steps(Row)[0]; // o motor limita os tempos: a conta usa o que ele faz
            int period = real.Hold + real.Wait;
            lines["Intervalo"].Unit = "ms    " + T.Rate(1000.0 / period);
            lines["Segurar"].Help = (int)Row["Segurar"] == 0 ? T.HoldAuto(real.Hold) : real.Hold != (int)Row["Segurar"] ? T.HoldLimited(real.Hold) : null;
        }
        else FillSteps();
        Beat();
    }

    public void Beat()
    {
        if (Row.RowState == DataRowState.Detached || Row.RowState == DataRowState.Deleted) return;
        string why;
        var s = host.StateOf(Row, out why);
        head.Show((string)Row["Nome"], s == MacroState.Waiting ? T.Up(T.Waiting(why)) : T.StateName(s), s == MacroState.Running ? Mark.Full : Mark.Empty,
            s == MacroState.Off ? Theme.Dim : s == MacroState.Waiting ? Theme.Wait : s == MacroState.Broken ? Theme.Error : Theme.Signal);
    }

    // ---- passos ----

    public bool StepsFocused { get { return steps != null && steps.Focused && steps.Chosen >= 0; } }

    void FillSteps()
    {
        if (steps.IsCurrentCellInEditMode) return;
        filling = true;
        stepRows = Config.StepRows(Row).ToList();
        int keep = steps.Chosen, column = steps.CurrentCell == null ? 1 : steps.CurrentCell.ColumnIndex;
        while (steps.RowCount > stepRows.Count) steps.Rows.RemoveAt(steps.RowCount - 1);
        while (steps.RowCount < stepRows.Count) steps.Rows.Add();
        for (int i = 0; i < stepRows.Count; i++)
        {
            var s = stepRows[i];
            var now = new object[] { i + 1, s["Tecla"], T.ActionName((string)s["Acao"]), s["Segurar"].ToString(), s["Esperar"].ToString(), "" };
            for (int c = 0; c < now.Length; c++) if (!Equals(steps[c, i].Value, now[c])) steps[c, i].Value = now[c];
        }
        if (keep >= 0 && stepRows.Count > 0) steps.CurrentCell = steps[column, Math.Min(keep, stepRows.Count - 1)];
        int height = steps.ColumnHeadersHeight + stepRows.Count * Theme.S(Theme.TableRow) + 1;
        if (steps.Height != height) { steps.Height = height; PerformLayout(); }
        total.Text = stepRows.Count == 0 ? T.NoSteps : T.Duration(Config.Steps(Row).Sum(s => (s.Action == Config.Click ? s.Hold : 0) + s.Wait));
        steps.Invalidate();
        filling = false;
    }

    Table.Cell StepCell(int row, int col)
    {
        if (row >= stepRows.Count) return null;
        if (col == 0) return new Table.Cell { Text = (row + 1).ToString(), Font = Theme.Small, Color = Theme.Dim };
        if (col == 1) return new Table.Cell { Keys = (string)stepRows[row]["Tecla"] };
        if (col == 3 || col == 4) return new Table.Cell { Text = Convert.ToString(steps[col, row].Value), Font = Theme.Mono, Color = col == 3 && (string)stepRows[row]["Acao"] != Config.Click ? Theme.Off : Theme.Text };
        return null;
    }

    // mover aparece só na linha escolhida
    void StepArrows(Graphics g, int row, int col, Rectangle r, bool on)
    {
        if (col != 5 || !on) return;
        Draw.Icon(g, Icon_.Up, new Point(r.X + Theme.S(17), r.Y + r.Height / 2), row == 0 ? Theme.Off : Theme.Text);
        Draw.Icon(g, Icon_.Down, new Point(r.X + Theme.S(37), r.Y + r.Height / 2), row == stepRows.Count - 1 ? Theme.Off : Theme.Text);
    }

    void StepClick(object s, DataGridViewCellMouseEventArgs e)
    {
        if (e.RowIndex < 0 || e.Button != MouseButtons.Left) return;
        if (e.ColumnIndex == 5) { if (arrows && e.X < Theme.S(50)) MoveStep(e.X < Theme.S(27) ? -1 : 1); }
        else if (e.ColumnIndex == 1 || e.ColumnIndex == 2) BeginInvoke((Action)(() => EditCell(e.RowIndex, e.ColumnIndex)));
    }

    void StepKey(object s, KeyEventArgs e)
    {
        if (steps.CurrentCell == null || e.Modifiers != Keys.None) return;
        if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) return;
        e.Handled = e.SuppressKeyPress = true;
        EditCell(steps.CurrentCell.RowIndex, steps.CurrentCell.ColumnIndex);
    }

    void EditCell(int row, int col)
    {
        if (row >= stepRows.Count) return;
        var step = stepRows[row];
        if (col == 1) { var key = KeyDialog.Ask(window, T.KeyOrButton, Output, (string)step["Tecla"]); if (key != null) host.SetStep(step, "Tecla", key); Reload(); }
        else if (col == 2)
        {
            var m = Menus.Last = Menus.Make(Actions_.Select(a => Menus.Item(T.ActionName(a), () => { host.SetStep(step, "Acao", a); Reload(); }, null, true, T.ActionHelp(a))).ToArray());
            var r = steps.GetCellDisplayRectangle(col, row, false);
            m.Show(steps, new Point(r.X, r.Bottom)); m.Items[0].Select();
        }
        else if (col == 3 || col == 4) steps.BeginEdit(true);
    }

    void StepEdited(object s, DataGridViewCellEventArgs e)
    {
        if (filling || e.RowIndex >= stepRows.Count) return;
        int v;
        var text = Convert.ToString(steps[e.ColumnIndex, e.RowIndex].Value).Trim();
        bool ok = int.TryParse(text, out v) && v >= 0 && v <= 600000;
        stepError.Text = ok ? "" : T.StepWrong(e.RowIndex + 1, text);
        if (ok) host.SetStep(stepRows[e.RowIndex], e.ColumnIndex == 3 ? "Segurar" : "Esperar", v);
        BeginInvoke((Action)(() => { if (!IsDisposed) { Reload(); PerformLayout(); } }));
    }

    void AddStep() { host.AddStep(Row); Reload(); steps.CurrentCell = steps[1, steps.RowCount - 1]; steps.Focus(); ScrollControlIntoView(total); }
    public void RemoveStep() { host.RemoveStep(stepRows[steps.Chosen]); Reload(); }

    public bool MoveStep(int delta)
    {
        if (steps == null || steps.Chosen < 0) return false;
        int to = steps.Chosen + delta;
        if (!host.MoveStep(Row, steps.Chosen, delta)) return true;
        int col = steps.CurrentCell.ColumnIndex;
        Reload();
        steps.CurrentCell = steps[col, to];
        return true;
    }
}
