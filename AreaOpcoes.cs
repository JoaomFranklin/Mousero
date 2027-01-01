using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

class OptionsArea : AreaPane
{
    readonly Pane left = new Pane { Frame = true, BackColor = Theme.Surface }, right = new Pane { Frame = true, BackColor = Theme.Surface };
    readonly Stack form = new Stack(20);
    readonly Table table;
    readonly Txt all, repeated, syncNote;
    readonly Toggle hidden, rain, notice, resume;
    readonly KeyField stopKey, noticeKey;
    readonly Field page, program, url;
    readonly Btn fetch;
    List<KeyUse> uses = new List<KeyUse>();
    HashSet<KeyUse> clashes = new HashSet<KeyUse>();

    public OptionsArea(MainWindow window) : base(window, T.AreaName(Area.Options))
    {
        Controls.Add(left); Controls.Add(right); left.Controls.Add(form);
        hidden = new Toggle(T.StartHidden, v => Host.Settings["Minimizado"] = v);
        rain = new Toggle(T.RainName, v => { Prefs.Now.Chuva = v; Prefs.Save(); Window.Invalidate(true); });
        notice = new Toggle(T.Notice, v => { Aim.Settings.HudVisivel = v; Aim.SettingsChanged(); });
        resume = new Toggle(T.Resume, v => { Aim.Settings.RetomarSozinho = v; Aim.SettingsChanged(); });
        stopKey = KeyOf("Panico", T.StopAll); noticeKey = KeyOf("AlternarHud", T.NoticeKey);
        page = new Field(T.GamePage, T.AnyTab) { Width = Theme.S(150) };
        program = new Field(T.GameProgram, T.NoGame) { Width = Theme.S(150) };
        Commit(program, () => { if (program.Box.Text.Trim() != Aim.Settings.ProgramaDoJogo) { Aim.Settings.ProgramaDoJogo = program.Box.Text; Aim.SettingsChanged(); } });
        Commit(page, () => { if (page.Box.Text.Trim() != Aim.Settings.Titulo) { Aim.Settings.Titulo = page.Box.Text; Aim.SettingsChanged(); } });
        url = new Field(T.OnlineAddress) { Width = Theme.S(380) }; url.Box.Text = Window.Desk.Url;
        fetch = new Btn(T.FetchScripts, Look.Secondary, () => Window.Desk.StartSync(url.Box.Text.Trim(), true));

        form.Group(T.ProgramGroup);
        form.Add(new OptionLine(T.StartHidden, T.StartHiddenHelp, hidden)); form.Add(new OptionLine(T.RainName, T.RainHelp, rain));
        form.Add(new OptionLine(T.StopAll, T.StopAllHelp, stopKey));
        form.Group(T.InGame);
        form.Add(new OptionLine(T.Notice, T.NoticeHelp, notice)); form.Add(new OptionLine(T.NoticeKey, T.NoticeKeyHelp, noticeKey));
        form.Add(new OptionLine(T.Resume, T.ResumeHelp, resume)); form.Add(new OptionLine(T.GamePage, T.GamePageHelp, page)); form.Add(new OptionLine(T.GameProgram, T.GameProgramHelp, program));
        form.Add(new OptionLine(T.SensTitle, T.SensOptionHelp, new Btn(T.SensOpen, Look.Secondary, () => Aim.OpenSens(Window.Icon))));
        form.Add(new OptionLine(T.SendTitle, T.SendOptionHelp, new Btn(T.OpenIt, Look.Secondary, () => SendDialog.Open(Window, Aim)) { AccessibleName = T.SendTitle }));
        form.Group(T.YourData);
        form.Add(new OptionLine(T.ExportAll, T.ExportAllHelp, new Btn(T.Export, Look.Secondary, () => Transfer.Export(Window, null)) { AccessibleName = T.ExportAll }));
        form.Add(new OptionLine(T.ImportFile, T.ImportFileHelp, new Btn(T.Import, Look.Secondary, () => Transfer.Import(Window)) { AccessibleName = T.ImportFile }));
        form.Group(T.OnlineCatalog);
        form.Add(new Txt(T.OnlineHelp, Theme.Small, Theme.Dim), 4);
        form.Add(new Bar(8, url, fetch));
        syncNote = form.Add(new Txt("", Theme.Small, Theme.Dim), 4);
        form.Group(T.About);
        var v_ = typeof(OptionsArea).Assembly.GetName().Version;
        var about = new Bar(16, new Txt("Mousero " + v_.ToString(3)), Window.CanDonate ? new Btn(T.Donate, Look.Secondary, () => Window.ShowSupport(false)) : (Control)new Txt(""));
        form.Add(about);

        right.Controls.Add(all = new Txt(T.AllShortcuts, Theme.Group) { Wrap = false });
        right.Controls.Add(repeated = new Txt("", Theme.Small, Theme.Error) { Wrap = false, TextAlign = ContentAlignment.MiddleRight });
        right.Controls.Add(table = new Table(T.AllShortcuts));
        table.Add(T.Function, 60); table.Add(T.Key, 24); table.Add(T.AreaTitle, 16, false, 0, Enum.GetValues(typeof(Area)).Cast<Area>().Select(T.AreaName).Concat(new[] { T.General }).ToArray());
        table.Paint_ = (row, col) =>
        {
            if (row >= uses.Count) return null;
            var u = uses[row];
            if (col == 1) return new Table.Cell { Keys = u.Key };
            return new Table.Cell { Text = Convert.ToString(table[col, row].Value), Color = col == 0 ? clashes.Contains(u) ? Theme.Error : Theme.Text : Theme.Dim };
        };
        table.CellClick += (s, e) => { if (e.RowIndex >= 0) Follow(e.RowIndex); };
        table.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && table.Chosen >= 0) { e.Handled = true; Follow(table.Chosen); } };
    }

    void Follow(int row) { var u = uses[row]; BeginInvoke((Action)(() => Window.GoTo(u))); }

    static void Commit(Field f, Action save)
    {
        f.Box.LostFocus += (s, e) => save();
        f.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { save(); e.Handled = e.SuppressKeyPress = true; } };
    }

    KeyField KeyOf(string field, string name)
    {
        var p = typeof(AimSettings).GetProperty(field);
        return new KeyField(name, Config.Shortcuts, () => (string)p.GetValue(Aim.Settings, null), v => { p.SetValue(Aim.Settings, v, null); Aim.SettingsChanged(); });
    }

    public override Control Focus_ { get { return hidden; } }

    public override void Reload()
    {
        hidden.Show((bool)Host.Settings["Minimizado"]); rain.Show(Prefs.Now.Chuva); notice.Show(Aim.Settings.HudVisivel); resume.Show(Aim.Settings.RetomarSozinho);
        stopKey.Reload(); noticeKey.Reload();
        if (!page.Box.Focused) page.Box.Text = Aim.Settings.Titulo;
        if (!program.Box.Focused) program.Box.Text = Aim.Settings.ProgramaDoJogo;
        fetch.Enabled = !Window.Desk.Syncing;
        if (syncNote.Text != Window.Desk.SyncNote) { syncNote.Text = Window.Desk.SyncNote; form.PerformLayout(); }

        var now = KeyUses.All(Host);
        clashes = new HashSet<KeyUse>(now.Where(u => KeyUses.Rival(now, u) != null));
        // o gatilho sem tecla não é um atalho que falta: só ocuparia a lista
        uses = now.Where(u => u.Field != null && !(u.Trigger && u.Key == Config.None)).OrderBy(u => clashes.Contains(u) ? 0 : 1).ToList();
        while (table.RowCount > uses.Count) table.Rows.RemoveAt(table.RowCount - 1);
        while (table.RowCount < uses.Count) table.Rows.Add();
        for (int i = 0; i < uses.Count; i++)
        {
            var u = uses[i];
            table[0, i].Value = u.Function; table[1, i].Value = u.Key; table[2, i].Value = u.Area == Area.Options ? T.General : T.AreaName(u.Area);
        }
        table.FitKeys(1, uses.Select(u => u.Key));
        repeated.Text = T.RepeatedCount(clashes.Select(u => u.Key).Distinct().Count());
        table.Invalidate();
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (table == null || Width < 50) return;
        PlaceTitle();
        var c = Content;
        int w = (c.Width - Theme.S(12)) * (Narrow ? 46 : 49) / 100;
        left.SetBounds(c.X, c.Y, w, c.Height); form.SetBounds(1, 1, w - 2, c.Height - 2);
        right.SetBounds(c.X + w + Theme.S(12), c.Y, c.Width - w - Theme.S(12), c.Height);
        int head = Theme.S(44), note = repeated.NeededWidth;
        all.SetBounds(Theme.S(12), 1, Math.Max(0, right.Width - note - Theme.S(36)), head - 1); repeated.SetBounds(right.Width - note - Theme.S(12), 1, note, head - 1);
        table.SetBounds(1, head, right.Width - 2, right.Height - head - 1);
        left.Invalidate(); right.Invalidate();
    }

    public override void GoTo(KeyUse use) { var k = use.Field == "Panico" ? stopKey : noticeKey; form.ScrollControlIntoView(k.Parent); k.Focus(); }
}
