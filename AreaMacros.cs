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

// Passos: vários escolhidos com Ctrl e Shift, arrastar muda a ordem, e linhas de título separam os momentos.
class StepTable : Table
{
    public Func<int, string> Title = row => null; // null = a linha é um passo
    public Action<int> Dropped = before => { }, TitleClick = row => { };
    public Action<int, int, int> Clicked = (row, col, x) => { };
    public Action Settled = () => { };            // o dedo saiu do botão
    public bool WasOn;                            // a linha já estava escolhida quando o botão foi apertado
    readonly Timer creep = new Timer { Interval = 90 };
    int from = -1, gap = -1, anchor = -1; // anchor: de onde o Shift conta
    Point at, pressed; // pressed: coluna e linha
    public bool Dragging { get; private set; }

    public StepTable() : base(T.StepsTitle) { MultiSelect = true; EditMode = DataGridViewEditMode.EditOnF2; creep.Tick += (s, e) => Creep(); }

    public bool IsStep(int row) { return row >= 0 && row < RowCount && Title(row) == null; }
    public int[] Picked { get { return SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).Where(IsStep).OrderBy(i => i).ToArray(); } }
    public int Line_ { get { return RowTemplate.Height; } }
    int First { get { return Math.Max(0, FirstDisplayedScrollingRowIndex); } }
    public Rectangle CurrentLine { get { return new Rectangle(0, ColumnHeadersHeight + ((CurrentRow == null ? 0 : CurrentRow.Index) - First) * Line_, Width, Line_); } }

    // a primeira fica sendo a linha do teclado
    public void Pick(IEnumerable<int> rows, int col)
    {
        var all = rows.Where(IsStep).ToList();
        if (all.Count == 0) return;
        anchor = all[0];
        ClearSelection(); CurrentCell = this[col, all[0]];
        foreach (int r in all) Rows[r].Selected = true;
    }

    void Reach(int row, int col)
    {
        int start = IsStep(anchor) ? anchor : row;
        Pick(new[] { row }.Concat(Enumerable.Range(Math.Min(start, row), Math.Abs(start - row) + 1)), col);
        anchor = start;
    }

    void Flip(int row, int col)
    {
        var rest = Picked.Where(r => r != row).ToList();
        if (!Rows[row].Selected) rest.Insert(0, row);
        Pick(rest, col); // sempre sobra um
    }

    protected override void OnMouseDown(MouseEventArgs e) { from = -1; WasOn = false; var hit = HitTest(e.X, e.Y); pressed = new Point(hit.ColumnIndex, hit.RowIndex); base.OnMouseDown(e); }

    // O Windows escolheria as linhas por onde o ponteiro passa; aqui arrastar leva o passo.
    protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || e.RowIndex < 0) { base.OnCellMouseDown(e); return; }
        Focus(); // confirma antes o campo em edição
        if (!IsStep(e.RowIndex)) return;
        if ((ModifierKeys & Keys.Shift) != 0) { Reach(e.RowIndex, e.ColumnIndex); return; }
        if ((ModifierKeys & Keys.Control) != 0) { Flip(e.RowIndex, e.ColumnIndex); return; }
        from = e.RowIndex; WasOn = Rows[from].Selected;
        if (!WasOn || Picked.Length < 2) Pick(new[] { from }, e.ColumnIndex); // sobre vários escolhidos, só ao soltar se sabe se é arraste
    }

    // Apertou e soltou na mesma célula. O CellMouseClick do Windows falha quando a linha já estava escolhida junto com outras.
    protected override void OnMouseClick(MouseEventArgs e)
    {
        var hit = HitTest(e.X, e.Y);
        if (e.Button != MouseButtons.Left || Dragging || hit.RowIndex != pressed.Y || hit.ColumnIndex != pressed.X || hit.RowIndex < 0) return;
        if (!IsStep(hit.RowIndex)) { if (hit.ColumnIndex == 5) TitleClick(hit.RowIndex); return; }
        if (from < 0) return; // com Ctrl ou Shift só se escolhe
        if (hit.ColumnIndex != 5 && Picked.Length > 1) Pick(new[] { from }, hit.ColumnIndex);
        Clicked(hit.RowIndex, hit.ColumnIndex, e.X - hit.ColumnX);
    }

    // só vira arraste quando o ponteiro sai da linha: tremer o dedo continua sendo um clique
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (from < 0 || e.Button != MouseButtons.Left) return;
        int top = ColumnHeadersHeight + (from - First) * Line_;
        if (!Dragging && e.Y >= top && e.Y < top + Line_) return;
        if (!Dragging) { Dragging = true; Cursor = Cursors.SizeNS; creep.Start(); }
        at = PointToScreen(e.Location); Track();
    }

    void Track()
    {
        int lowest = RowCount > 0 && !IsStep(0) ? 1 : 0, now = Math.Max(lowest, Math.Min(RowCount, First + (int)Math.Round((PointToClient(at).Y - ColumnHeadersHeight) / (double)Line_)));
        var held = Picked;
        if (held.Length == 0 || held[held.Length - 1] - held[0] == held.Length - 1 && now >= held[0] && now <= held[held.Length - 1] + 1) now = -1; // cairia onde já está
        if (now == gap) return;
        Mark(); gap = now; Mark();
    }

    int GapY { get { return ColumnHeadersHeight + (gap - First) * Line_ - Theme.S(1); } }
    void Mark() { if (gap >= 0) Invalidate(new Rectangle(0, GapY - Theme.S(4), Width, Theme.S(9))); }

    // perto da borda a página anda sozinha
    void Creep()
    {
        var page = Parent as ScrollableControl;
        if (page == null) return;
        int y = page.PointToClient(at).Y, by = y < Theme.S(16) ? -1 : y > page.ClientSize.Height - Theme.S(16) ? 1 : 0;
        if (by == 0) return;
        Mark();
        if (DisplayedRowCount(false) < RowCount) FirstDisplayedScrollingRowIndex = Math.Max(0, Math.Min(RowCount - DisplayedRowCount(false), First + by));
        page.AutoScrollPosition = new Point(0, -page.AutoScrollPosition.Y + by * Line_);
        Mark(); Track();
    }

    void EndDrag() { if (!Dragging) return; creep.Stop(); Mark(); Dragging = false; gap = from = -1; Cursor = Cursors.Default; }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int to = Dragging ? gap : -1; // o DataGridView solta a captura em OnMouseUp, o que encerra o arraste
        base.OnMouseUp(e);
        EndDrag(); from = -1;
        if (!ClientRectangle.Contains(e.Location)) base.OnMouseLeave(EventArgs.Empty);
        if (to >= 0) Dropped(to);
        Settled();
    }

    protected override void OnMouseLeave(EventArgs e) { if (from < 0) base.OnMouseLeave(e); } // no DataGridView, sair solta a captura no meio do arraste
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) EndDrag(); }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if (!Dragging) return base.ProcessCmdKey(ref m, k); if (k == Keys.Escape) EndDrag(); return true; }
    protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e) { if (!IsStep(e.RowIndex)) e.Cancel = true; base.OnCellBeginEdit(e); }
    protected override void Dispose(bool disposing) { if (disposing) creep.Dispose(); base.Dispose(disposing); }

    // as setas pulam os títulos
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int by = e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Down ? 1 : 0;
        if (by != 0 && (e.Modifiers == Keys.None || e.Modifiers == Keys.Shift) && CurrentCell != null)
        {
            int to = CurrentCell.RowIndex + by;
            while (to >= 0 && to < RowCount && !IsStep(to)) to += by;
            if (!IsStep(to)) to = CurrentCell.RowIndex;
            e.Handled = true; if (e.Shift) Reach(to, CurrentCell.ColumnIndex); else Pick(new[] { to }, CurrentCell.ColumnIndex);
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnRowPrePaint(DataGridViewRowPrePaintEventArgs e)
    {
        var title = Title(e.RowIndex);
        if (title == null) { base.OnRowPrePaint(e); return; }
        var r = e.RowBounds; int add = r.Right - Columns[5].Width;
        Draw.Fill(e.Graphics, Theme.Raised, r);
        Draw.Line(e.Graphics, Theme.Edge, r.X, r.Bottom - 1, r.Right, r.Bottom - 1);
        Draw.Text(e.Graphics, title, Theme.Body, Theme.Text, new Rectangle(r.X + Theme.S(10), r.Y, add - r.X - Theme.S(20), r.Height - 1));
        Draw.Icon(e.Graphics, Icon_.Add, new Point(add + Theme.S(27), r.Y + r.Height / 2), Theme.Signal);
        e.Handled = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (gap < 0) return;
        int y = Math.Max(Theme.S(3), Math.Min(Height - Theme.S(4), GapY));
        Draw.Fill(e.Graphics, Theme.Signal, new Rectangle(0, y, Width, Theme.S(2)));
        Draw.Fill(e.Graphics, Theme.Signal, new Rectangle(0, y - Theme.S(3), Theme.S(8), Theme.S(8)));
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
    long pulse = -1;
    static object lastId;

    public MacrosArea(MainWindow window) : base(window, T.AreaName(Area.Macros))
    {
        setLabel = new Txt(T.Set, null, Theme.Dim) { Wrap = false };
        set = new Choice(T.Set, 56, Config.Layers.Concat(new[] { T.SetShortcuts }), PickSet) { DropDownWidth = Theme.S(210) };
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

    // o que a lista mostra e muda sem mudar os dados: estado de cada macro e quem disputa o botão
    long Pulse()
    {
        string why; long n = Host.Aim.CycleOn ? 1 : 0;
        n = n * 31 + (Host.Aim.Current.Ligado ? 1 : 0); n = n * 31 + (int)Host.Aim.PlayerState;
        foreach (var m in Host.Rows) n = n * 31 + (int)Host.StateOf(m, out why) * 2 + (Host.Enabled(m) ? 1 : 0);
        return n;
    }

    void FillList(List<DataRow> rows)
    {
        pulse = Pulse();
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
        if (editor != null && editor.Tools != null) editorFrame.Controls.Add(editor.Tools);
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
        if (pulse != Pulse()) { FillList(Host.Rows.OrderBy(m => (int)m["id"]).ToList()); if (editor != null) editor.Beat(); }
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
        int bar = 0;
        if (editor != null && editor.Tools != null)
        {
            if (editor.ToolsOn) bar = editor.Tools.HeightFor(editorFrame.Width - 2);
            editor.Tools.Visible = editor.ToolsOn;
            editor.Tools.SetBounds(1, editorFrame.Height - 1 - bar, editorFrame.Width - 2, bar);
        }
        if (editorFrame.Controls.Count > 0) editorFrame.Controls[0].SetBounds(1, 1, editorFrame.Width - 2, editorFrame.Height - 2 - bar);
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

    // "nome+" = com todos os passos escolhidos
    public override IEnumerable<string> Views { get { return Host.Rows.SelectMany(m => m.GetChildRows("passos").Length > 1 ? new[] { (string)m["Nome"], m["Nome"] + "+" } : new[] { (string)m["Nome"] }).ToList(); } }
    public override void View(string name)
    {
        bool all = name.EndsWith("+") && !Host.Rows.Any(m => (string)m["Nome"] == name);
        chosen = Host.Rows.First(m => (string)m["Nome"] == (all ? name.TrimEnd('+') : name)); Reload();
        if (editor.StepTable != null) editor.StepTable.Pick(all ? Enumerable.Range(0, editor.StepTable.RowCount) : Enumerable.Range(0, 2).Where(editor.StepTable.IsStep).Take(1), 1);
    }
}

// Os quatro conjuntos: atalho de cada um e, com a troca automática, o programa que o traz
class SetShortcuts : Dialog
{
    const int Short = 350, Tall = 564;
    readonly Action keep;

    // o que já estava escolhido continua na lista, mesmo com o programa fechado
    public static List<string> OpenPrograms(string now)
    {
        var open = new List<string>(); int me = System.Diagnostics.Process.GetCurrentProcess().Id;
        foreach (var p in System.Diagnostics.Process.GetProcesses())
            using (p)
                try { if (p.Id != me && p.MainWindowHandle != IntPtr.Zero && !open.Contains(p.ProcessName)) open.Add(p.ProcessName); }
                catch (InvalidOperationException) { } // fechou no meio
        if (now != "" && !open.Contains(now, StringComparer.OrdinalIgnoreCase)) open.Add(now);
        return open.OrderBy(x => x).ToList();
    }

    protected override void OnFormClosing(FormClosingEventArgs e) { keep(); base.OnFormClosing(e); }

    public SetShortcuts(MacroHost host) : base(T.SetShortcuts, 520, (bool)host.Settings["ConjuntoSozinho"] ? Tall : Short)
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
        var rows = new List<Control>(); var titles = new Dictionary<string, Field>(); bool on = (bool)host.Settings["ConjuntoSozinho"];
        Action<string, string> set = (field, value) => { if ((string)host.Settings[field] != value) host.Settings[field] = value; };
        keep = () => { foreach (var t in titles) set("Titulo" + t.Key, t.Value.Box.Text.Trim()); };
        Body.Add(new OptionLine(T.SwitchAlone, T.SwitchAloneHelp, new Toggle(T.SwitchAlone, yes =>
        {
            host.Settings["ConjuntoSozinho"] = yes; int height = Theme.S(yes ? Tall : Short);
            foreach (var c in rows) Body.Show(c, yes);
            Top = Math.Max(0, Top - (height - ClientSize.Height) / 2); ClientSize = new Size(ClientSize.Width, height);
        }) { Checked = on }), 16);
        rows.Add(Body.Add(new Txt(T.SwitchAloneHow, Theme.Small, Theme.Dim)));
        var open = OpenPrograms("");
        foreach (var layer in Config.Layers)
        {
            var l = layer; string now = (string)host.Settings["Programa" + l];
            var names = open.Contains(now, StringComparer.OrdinalIgnoreCase) || now == "" ? open : open.Concat(new[] { now }).OrderBy(x => x).ToList();
            var title = titles[l] = new Field(T.TitleOf(l), T.AnyTitle) { Width = Theme.S(180), Usable = now != "" }; title.Box.Text = (string)host.Settings["Titulo" + l];
            title.Box.Leave += (s, e) => keep();
            var pick = new Choice(T.ProgramOf(l), 180, new[] { T.NoProgram }.Concat(names), i =>
            {
                if (i == 0) title.Box.Text = ""; // sem programa, o título sozinho não traz o conjunto
                title.Usable = i > 0; set("Programa" + l, i == 0 ? "" : names[i - 1]); keep();
            });
            pick.Show(now == "" ? 0 : 1 + names.FindIndex(n => n.Equals(now, StringComparison.OrdinalIgnoreCase)));
            rows.Add(Body.Add(new Bar(8, new Txt(T.SetName(l), null, Theme.Dim), pick, title)));
        }
        foreach (var c in rows) Body.Show(c, on);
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
        var pick = new Choice(T.OpenPrograms, 270, SetShortcuts.OpenPrograms(""), null);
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
        readonly Line_[] all;
        Line_[] lines; // as que valem no modo escolhido
        public Columns(params Line_[] lines) { this.lines = all = lines; BackColor = Theme.Surface; Room = 4; Controls.AddRange(lines); }
        public void Show(Line_ line, bool on)
        {
            if (lines.Contains(line) == on) return;
            lines = all.Where(l => l == line ? on : lines.Contains(l)).ToArray(); line.Visible = on;
            PerformLayout(); if (Parent != null) Parent.PerformLayout();
        }
        int Place(int width, bool move)
        {
            int n = width >= Theme.S(600) ? 2 : 1, y = 0;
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

    // O que muda em todos os passos escolhidos. Fica no pé do editor: à vista com a lista rolada, sem empurrar as linhas.
    public class Picked_ : Pane, IMeasure
    {
        readonly List<Control[]> groups = new List<Control[]>();
        readonly HashSet<Control[]> off = new HashSet<Control[]>();
        public readonly Txt Count = new Txt("", Theme.Body) { Wrap = false };
        public Picked_() { BackColor = Theme.Raised; Add(Count); }

        public Control[] Add(params Control[] group) { groups.Add(group); Controls.AddRange(group); return group; }
        public void Show(Control[] group, bool on) { if (off.Contains(group) != on) return; if (on) off.Remove(group); else off.Add(group); foreach (var c in group) c.Visible = on; PerformLayout(); }

        static int WidthOf(Control c) { return c is Txt ? ((Txt)c).NeededWidth : c.Width; }
        int Place(int width, bool move)
        {
            int pad = Theme.S(12), x = pad, y = pad, h = Theme.S(Theme.Control);
            foreach (var g in groups.Where(g => !off.Contains(g)))
            {
                int w = g.Sum(c => WidthOf(c)) + Theme.S(8) * (g.Length - 1);
                if (x > pad && x + w > width - pad) { x = pad; y += h + Theme.S(8); }
                foreach (var c in g) { if (move) c.SetBounds(x, y, WidthOf(c), h); x += WidthOf(c) + Theme.S(8); }
                x += Theme.S(8);
            }
            return y + h + pad;
        }
        public int HeightFor(int width) { return Place(width, false); }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (groups != null) Place(Width, true); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); Draw.Line(e.Graphics, Theme.Edge, 0, 0, Width, 0); }
    }

    readonly MainWindow window;
    readonly MacroHost host;
    readonly MacrosArea area;
    public readonly DataRow Row;
    readonly Head head;
    readonly Dictionary<string, Line_> lines = new Dictionary<string, Line_>();
    readonly Columns columns;
    readonly StepTable steps;
    readonly Txt total, stepError, stepHelp;
    readonly Choice toPhase, toAction;
    readonly NumField toHold, toWait;
    readonly Control[] phases;
    readonly Control[][] manyOnly; // um passo só se muda na própria linha
    public readonly Picked_ Tools;
    public bool ToolsOn { get; private set; }
    const int MostLines = 60; // acima disso a própria tabela rola: uma folha de milhares de pixels pesaria a cada desenho
    List<DataRow> stepRows = new List<DataRow>(); // null = título de um momento
    string[] titles = new string[0];
    bool filling;
    string wrong; // número da barra que não vale

    static readonly string[] Binds = new[] { Config.None }.Concat(Config.KeyMap.Keys).ToArray();
    static readonly string[] Output = Config.KeyMap.Keys.Where(k => k != "Esc").ToArray(); // o navegador usa Esc para soltar o ponteiro: nunca é enviado
    static readonly string[] Modes = { Config.Once, Config.WhileHeld, Config.Toggle, Config.Instead, Config.Release, Config.ByPhase }, Sets = new[] { Config.AllLayers }.Concat(Config.Layers).ToArray(), Actions_ = { Config.Click, Config.Down, Config.Up };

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
            Add(lines["Toque"] = Pick("Toque", T.Tap, Config.Taps, i => T.Taps[i], 120, 152));
            Number("Segurar", T.KeepPressed, 0); Number("Intervalo", T.WaitBetween, 10, T.WaitBetweenHelp);
            Group(T.WhereItWorks);
            Add(lines["Camada"] = Pick("Camada", T.Set, Sets, i => i == 0 ? T.AllSets : Sets[i], 120, 152));
        }
        else
        {
            var start = Line("Ligar", T.TurnOn, Config.Shortcuts, 104, null); var fire = Line("Gatilho", T.StartWith, Binds, 104, null);
            lines["Modo"] = Pick("Modo", T.Repeat_, Modes, i => T.Modes[i], 200, 104); lines["Camada"] = Pick("Camada", T.Set, Sets, i => i == 0 ? T.AllSets : Sets[i], 100, 104);
            lines["Toque"] = Pick("Toque", T.Tap, Config.Taps, i => T.Taps[i], 100, 104);
            lines["Vezes"] = new Line_(T.HowMany, new NumField(T.HowMany, 1, MacroModel.MaxTimes, 0, () => (int)Row["Vezes"], v => Set("Vezes", (int)v)), 104);
            Add(columns = new Columns(start, fire, lines["Modo"], lines["Vezes"], lines["Toque"], lines["Camada"]), 14);
            var record = new Btn(T.Record, Look.Secondary, () => host.StartRecording(Row)) { Dot = true };
            record.Fit(); Tip.Set(record, T.RecordTip);
            Add(new GroupBar(T.StepsTitle, new Btn(T.Step, Look.Secondary, AddStep, Icon_.Add), record), Theme.GroupGap);
            steps = new StepTable();
            steps.Add(T.Number, 0, false, 34); steps.Add(T.KeyOrButton, 34); steps.Add(T.Action, 22, false, 0, Actions_.Select(T.ActionName).ToArray()); steps.Add(T.HoldMs, 18, true); steps.Add(T.WaitMs, 18, true); steps.Add("", 0, false, 54); steps.FitKeys(1, Output);
            foreach (int i in new[] { 0, 1, 2, 5 }) steps.Columns[i].ReadOnly = true;
            steps.Paint_ = StepCell; steps.After = StepArrows;
            steps.Title = i => i >= 0 && i < titles.Length ? titles[i] : null; steps.Dropped = MoveTo; steps.TitleClick = i => AddStep(PhaseAt(i));
            steps.Settled = () => ShowPicked(true); steps.SelectionChanged += (s, e) => { if (!filling && !steps.Capture) ShowPicked(true); };
            steps.CurrentCellChanged += (s, e) => { if (!filling && !steps.Capture && steps.Focused) ScrollControlIntoView(steps); };
            steps.Clicked = StepClick; steps.KeyDown += StepKey; steps.CellEndEdit += StepEdited;
            Add(steps, 8);
            stepError = Add(new Txt("", Theme.Small, Theme.Error), 4);
            total = Add(new Txt("", Theme.Small, Theme.Dim), 6);
            stepHelp = Add(new Txt(T.StepsHelp, Theme.Small, Theme.Dim), 4);

            Tools = new Picked_();
            toPhase = new Choice(T.PhaseField, 140, Config.Phases.Select(T.PhaseName), i => Change("Fase", Config.Phases[i]));
            toAction = new Choice(T.Action, 134, Actions_.Select(T.ActionName), i => Change("Acao", Actions_[i]));
            toHold = ToolNumber("Segurar", T.Keep); toWait = ToolNumber("Esperar", T.Wait);
            phases = Tools.Add(new Txt(T.PhaseField, null, Theme.Dim) { Wrap = false }, toPhase);
            manyOnly = new[] { Tools.Add(new Txt(T.Action, null, Theme.Dim) { Wrap = false }, toAction),
                Tools.Add(new Txt(T.HoldMs, null, Theme.Dim) { Wrap = false }, toHold), Tools.Add(new Txt(T.WaitMs, null, Theme.Dim) { Wrap = false }, toWait), Tools.Add(new Btn(T.Remove, Look.Secondary, RemoveStep)) };
            foreach (var n in new[] { toHold, toWait }) n.Problem = p => { wrong = p; ShowCount(); };
        }
        Reload();
    }

    public Control FirstKey { get { return lines["Ligar"].Input; } }
    public void FocusField(string field) { if (lines.ContainsKey(field)) lines[field].Input.Focus(); }
    public StepTable StepTable { get { return steps; } }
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
        if (columns != null)
        {
            columns.Show(lines["Vezes"], MacroHost.UsesTimes(Row)); columns.Show(lines["Toque"], MacroHost.UsesTap(Row));
            lines["Vezes"].Unit = (int)Row["Vezes"] == 1 ? T.TimeOne : T.Times;
            lines["Vezes"].Help = (int)Row["Vezes"] == 1 ? null : T.StopTimes(host.Aim.Settings.Panico);
            lines["Modo"].Help = T.ModeHelp((string)Row["Modo"]);
            lines["Gatilho"].Help = (string)Row["Gatilho"] == Config.None ? T.StartHelp : null;
        }
        else Show(lines["Toque"], MacroHost.UsesTap(Row));
        lines["Toque"].Help = T.TapHelp((string)Row["Toque"]);
        var uses = KeyUses.All(host);
        foreach (var f in new[] { "Ligar", "Desligar", "Gatilho" }) if (lines.ContainsKey(f)) lines[f].Error = KeyUses.Problem(uses, Row, f);
        string where, missing = MacroHost.Missing(Row, out where);
        if (missing != null && lines.ContainsKey(where)) { var l = lines[where]; if (l.Error == null || missing != T.NeedsShortcut && missing != T.NeedsSingleKey) l.Error = T.Sentence(missing); }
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
        head.Show((string)Row["Nome"], s == MacroState.Waiting ? T.Up(T.Waiting(why)) : s == MacroState.Broken ? T.Incomplete(why) : T.StateName(s), s == MacroState.Running ? Mark.Full : Mark.Empty,
            s == MacroState.Off ? Theme.Dim : s == MacroState.Waiting ? Theme.Wait : s == MacroState.Broken ? Theme.Error : Theme.Signal);
    }

    // ---- passos ----

    public bool StepsFocused { get { return steps != null && steps.Focused && steps.Picked.Length > 0; } }
    bool ByPhase { get { return (string)Row["Modo"] == Config.ByPhase; } }
    static string PhaseOf(DataRow s) { return Config.Phases.Contains((string)s["Fase"]) ? (string)s["Fase"] : Config.PhaseDown; }
    // momento a que a linha pertence, seja título ou passo
    string PhaseAt(int row) { return stepRows[row] != null ? PhaseOf(stepRows[row]) : Config.Phases[stepRows.Take(row).Count(s => s == null)]; }

    // sem repetir a página inteira: a linha do teclado, e nada com o dedo no botão
    protected override Point ScrollToControl(Control c)
    {
        if (steps == null || c != steps && !steps.Contains(c)) return base.ScrollToControl(c);
        var line = steps.CurrentLine; int y = DisplayRectangle.Y, top = steps.Top + line.Top, edge = Theme.S(8);
        if (steps.Capture) return DisplayRectangle.Location;
        if (top < edge) y += edge - top; else if (top + line.Height > ClientSize.Height - edge) y -= top + line.Height - ClientSize.Height + edge;
        return new Point(DisplayRectangle.X, y);
    }

    NumField ToolNumber(string field, string name)
    {
        return new NumField(T.ForPicked(name), 0, 600000, 0, () => { var v = PickedSteps.Select(s => (int)s[field]).Distinct().ToList(); return v.Count == 1 ? v[0] : double.NaN; }, v => Change(field, (int)v)) { Width = Theme.S(64) };
    }

    List<DataRow> PickedSteps { get { return steps == null ? new List<DataRow>() : steps.Picked.Where(i => i < stepRows.Count).Select(i => stepRows[i]).Where(s => s != null && s.RowState != DataRowState.Detached && s.RowState != DataRowState.Deleted).ToList(); } }
    void Change(string field, object value) { host.SetSteps(PickedSteps, field, value); Reload(); }

    void ShowCount()
    {
        var text = wrong ?? T.PickedSteps(PickedSteps.Count);
        Tools.Count.ForeColor = wrong != null ? Theme.Error : Theme.Text;
        if (Tools.Count.Text == text) return;
        Tools.Count.Text = text; Tools.PerformLayout();
        if (ToolsOn) area.PerformLayout(); // o texto pode pedir mais uma linha
    }

    // fresh: mudou a escolha; senão só os valores, sem apagar o que se digita
    void ShowPicked(bool fresh)
    {
        var picked = PickedSteps; bool on = picked.Count > 1 || ByPhase && picked.Count == 1;
        if (on)
        {
            Func<string[], string, int> same = (all, field) => { var v = picked.Select(s => (string)s[field]).Distinct().ToList(); return v.Count == 1 ? Array.IndexOf(all, v[0]) : -1; };
            ShowCount(); Tools.Show(phases, ByPhase); foreach (var g in manyOnly) Tools.Show(g, picked.Count > 1);
            toPhase.Show(same(Config.Phases, "Fase")); toAction.Show(same(Actions_, "Acao"));
            foreach (var n in new[] { toHold, toWait }) if (fresh) n.Reload(); else n.Sync();
        }
        if (on == ToolsOn) return;
        ToolsOn = on; area.PerformLayout();
    }

    void FillSteps()
    {
        if (steps.IsCurrentCellInEditMode || steps.Dragging) return;
        var real = Config.StepRows(Row).ToList();
        var next = !ByPhase ? real : Config.Phases.SelectMany(p => new DataRow[] { null }.Concat(real.Where(s => PhaseOf(s) == p))).ToList();
        var names = new string[next.Count];
        for (int i = 0, n = 0; i < next.Count; i++) if (next[i] == null) { names[i] = T.PhaseTitle(Config.Phases[n], real.Count(s => PhaseOf(s) == Config.Phases[n])); n++; }
        filling = true;
        bool moved = !next.SequenceEqual(stepRows), changed = moved || !names.SequenceEqual(titles);
        var held = PickedSteps; int keep = steps.Chosen, column = steps.CurrentCell == null ? 1 : steps.CurrentCell.ColumnIndex;
        stepRows = next; titles = names;
        while (steps.RowCount > next.Count) steps.Rows.RemoveAt(steps.RowCount - 1);
        if (steps.RowCount < next.Count) steps.Rows.Add(next.Count - steps.RowCount);
        for (int i = 0, number = 0; i < next.Count; i++)
        {
            var s = next[i];
            var now = s == null ? new object[] { names[i], "", "", "", "", "" } : new object[] { (++number).ToString(), s["Tecla"], T.ActionName((string)s["Acao"]), s["Segurar"].ToString(), s["Esperar"].ToString(), "" };
            for (int c = 0; c < now.Length; c++) if (!Equals(steps[c, i].Value, now[c])) { steps[c, i].Value = now[c]; changed = true; }
        }
        if (moved && real.Count > 0)
        {
            var again = held.Select(s => next.IndexOf(s)).Where(i => i >= 0).ToList();
            if (again.Count == 0) again.Add(Enumerable.Range(0, next.Count).Where(steps.IsStep).OrderBy(i => Math.Abs(i - Math.Max(0, keep))).First());
            steps.Pick(again, column);
        }
        int height = steps.ColumnHeadersHeight + Math.Min(MostLines, next.Count) * Theme.S(Theme.TableRow) + 1;
        if (steps.Height != height) { steps.Height = height; PerformLayout(); }
        int times = MacroHost.UsesTimes(Row) ? (int)Row["Vezes"] : 1;
        total.Text = real.Count == 0 ? T.NoSteps : T.Duration((int)Math.Min(int.MaxValue, times * Config.Steps(Row).Sum(s => (long)(s.Action == Config.Click ? s.Hold : 0) + s.Wait)));
        Show(total, real.Count == 0 || !ByPhase); // em três momentos não há uma duração só
        Show(stepHelp, real.Count > 1);
        if (changed) steps.Invalidate();
        filling = false;
        ShowPicked(moved);
    }

    Table.Cell StepCell(int row, int col)
    {
        if (row >= stepRows.Count || stepRows[row] == null) return null;
        if (col == 0) return new Table.Cell { Text = Convert.ToString(steps[0, row].Value), Font = Theme.Small, Color = Theme.Dim };
        if (col == 1) return new Table.Cell { Keys = (string)stepRows[row]["Tecla"] };
        if (col == 3 || col == 4) return new Table.Cell { Text = Convert.ToString(steps[col, row].Value), Font = Theme.Mono, Color = col == 3 && (string)stepRows[row]["Acao"] != Config.Click ? Theme.Off : Theme.Text };
        return null;
    }

    // mover aparece só nas linhas escolhidas, e leva todas elas
    void StepArrows(Graphics g, int row, int col, Rectangle r, bool on)
    {
        if (col != 5 || !on) return;
        Draw.Icon(g, Icon_.Up, new Point(r.X + Theme.S(17), r.Y + r.Height / 2), row == (ByPhase ? 1 : 0) ? Theme.Off : Theme.Text);
        Draw.Icon(g, Icon_.Down, new Point(r.X + Theme.S(37), r.Y + r.Height / 2), row == stepRows.Count - 1 ? Theme.Off : Theme.Text);
    }

    void StepClick(int row, int col, int x)
    {
        if (col == 5) { if (steps.WasOn && x < Theme.S(50)) MoveStep(x < Theme.S(27) ? -1 : 1); }
        else if (col > 0) BeginInvoke((Action)(() => { if (!IsDisposed) EditCell(row, col); }));
    }

    void StepKey(object s, KeyEventArgs e)
    {
        if (steps.CurrentCell == null || e.Modifiers != Keys.None) return;
        if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) return;
        e.Handled = e.SuppressKeyPress = true;
        EditCell(steps.CurrentCell.RowIndex, steps.CurrentCell.ColumnIndex);
    }

    // com vários escolhidos, mudar um pelo teclado muda todos; um só continua sem encher o Desfazer
    void Put(DataRow step, string field, object value)
    {
        var picked = PickedSteps;
        if (picked.Count > 1 && picked.Contains(step)) host.SetSteps(picked, field, value); else host.SetStep(step, field, value);
    }

    void EditCell(int row, int col)
    {
        if (row >= stepRows.Count || stepRows[row] == null) return;
        var step = stepRows[row];
        if (col == 1) { var key = KeyDialog.Ask(window, T.KeyOrButton, Output, (string)step["Tecla"]); if (key != null) Put(step, "Tecla", key); Reload(); }
        else if (col == 2)
        {
            var m = Menus.Last = Menus.Make(Actions_.Select(a => Menus.Item(T.ActionName(a), () => { Put(step, "Acao", a); Reload(); }, null, true, T.ActionHelp(a))).ToArray());
            var r = steps.GetCellDisplayRectangle(col, row, false);
            m.Show(steps, new Point(r.X, r.Bottom)); m.Items[0].Select();
        }
        else if (col == 3 || col == 4) steps.BeginEdit(true);
    }

    void StepEdited(object s, DataGridViewCellEventArgs e)
    {
        if (filling || e.RowIndex >= stepRows.Count || stepRows[e.RowIndex] == null) return;
        int v; var step = stepRows[e.RowIndex]; string field = e.ColumnIndex == 3 ? "Segurar" : "Esperar";
        var text = Convert.ToString(steps[e.ColumnIndex, e.RowIndex].Value).Trim();
        bool ok = int.TryParse(text, out v) && v >= 0 && v <= 600000;
        stepError.Text = ok ? "" : T.StepWrong(Convert.ToInt32(steps[0, e.RowIndex].Value), text);
        if (ok && v != (int)step[field]) Put(step, field, v);
        BeginInvoke((Action)(() => { if (!IsDisposed) { Reload(); PerformLayout(); } }));
    }

    void AddStep() { var at = PickedSteps; AddStep(ByPhase && at.Count > 0 ? PhaseOf(at[0]) : Config.PhaseDown); }
    void AddStep(string phase)
    {
        var s = host.AddStep(Row); if (phase != Config.PhaseDown) host.SetStep(s, "Fase", phase);
        Reload(); steps.Focus(); steps.Pick(new[] { stepRows.IndexOf(s) }, 1); ScrollControlIntoView(steps);
    }
    public void RemoveStep() { host.RemoveSteps(PickedSteps); Reload(); steps.Focus(); }

    public bool MoveStep(int delta)
    {
        if (steps == null || steps.Picked.Length == 0) return false;
        var held = steps.Picked;
        MoveTo(delta < 0 ? held[0] - 1 : held[held.Length - 1] + 2);
        return true;
    }

    // os escolhidos entram antes da linha "before"; passar por um título muda o momento
    void MoveTo(int before)
    {
        if (before < (ByPhase ? 1 : 0) || before > stepRows.Count) return;
        var real = Config.StepRows(Row).ToList();
        var held = PickedSteps; string phase = ByPhase ? PhaseAt(before - 1) : null;
        int to = before < stepRows.Count && stepRows[before] != null ? real.IndexOf(stepRows[before]) : before > 0 && stepRows[before - 1] != null ? real.IndexOf(stepRows[before - 1]) + 1 : real.Count;
        var from = held.Select(s => real.IndexOf(s)).OrderBy(i => i).ToArray(); int column = steps.CurrentCell.ColumnIndex;
        if (!host.MoveSteps(Row, from, to, phase)) return;
        int first = to - from.Count(i => i < to);
        Reload(); // o conteúdo troca de linha: a escolha vai para onde o bloco foi
        real = Config.StepRows(Row).ToList();
        steps.Pick(real.Skip(first).Take(from.Length).Select(s => stepRows.IndexOf(s)).OrderBy(i => i), column);
    }
}
