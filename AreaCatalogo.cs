using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

enum ScriptState { Ready, Adjust, Applied, Chosen, Update, Altered, TooNew }

// Pedidos do catálogo: aplicar, atualizar, remover. Sem tela; com o jogo em uso, espera.
class CatalogDesk : IDisposable
{
    readonly Catalog catalog;
    readonly AimHost aim;
    readonly System.Windows.Forms.Timer idle = new System.Windows.Forms.Timer { Interval = 3000 };
    List<Profile> applied = new List<Profile>();
    Action queued;
    string queuedName;
    public Func<bool> InGame;
    public event Action Changed = () => { };
    public event Action<Tone, string> Said = (t, s) => { };
    public bool Syncing { get; private set; }
    public string SyncNote = "";
    public string JustApplied; // id do último aplicado; a tela mostra como ligar

    public CatalogDesk(string folder, AimHost aim)
    {
        this.aim = aim;
        InGame = () => aim.InGame;
        catalog = new Catalog(folder, Catalog.EmbeddedSeed());
        applied = aim.FromCatalog();
        aim.Changed += () => applied = aim.FromCatalog();
        idle.Tick += (s, e) => Idle();
        idle.Start();
        if (catalog.State.Url != "" && !catalog.Fresh) aim.BeginInvoke((Action)(() => StartSync(catalog.State.Url, false))); // sem endereço, nenhuma requisição
    }

    public void Dispose() { idle.Dispose(); }

    public string Url { get { return catalog.State.Url; } }
    public List<Script> Items() { return catalog.Items(); }
    public ItemState Of(Script s) { return catalog.Of(s.Id); }
    public Profile ProfileOf(string id) { return applied.FirstOrDefault(p => p.Fonte.Split('@')[0] == id && p.Nome == aim.Current.Nome) ?? applied.FirstOrDefault(p => p.Fonte.Split('@')[0] == id); }
    public static Version VersionOf(Profile p) { Version v; var part = p.Fonte.Split('@'); return part.Length == 2 && Version.TryParse(part[1], out v) ? v : new Version(0, 0, 0); }
    public bool CanUpdate(Script s) { var p = ProfileOf(s.Id); return p != null && s.Compatible && s.Version > VersionOf(p); }
    public bool HasOld(Script s) { var p = ProfileOf(s.Id); return p != null && catalog.Previous(s.Id, VersionOf(p)) != null; }

    public ScriptState StateOf(Script s)
    {
        var p = ProfileOf(s.Id);
        if (!s.Compatible) return ScriptState.TooNew;
        if (p == null) return s.NeedsCalibration ? ScriptState.Adjust : ScriptState.Ready;
        return Catalog.Broken(p) ? ScriptState.Altered : CanUpdate(s) ? ScriptState.Update : p.Nome == aim.Current.Nome ? ScriptState.Chosen : ScriptState.Applied;
    }

    void Guarded(Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Write("catálogo: " + e); Said(Tone.Error, T.Failed(T.CatalogFailed, e.Message)); }
    }

    // nunca mexe no perfil no meio da partida; um pedido novo substitui o que esperava, e diz qual
    void When(string what, Action action)
    {
        if (!InGame()) { queued = null; Guarded(action); return; }
        Said(Tone.Warn, queued != null && queuedName != what ? T.QueuedInstead(what, queuedName) : T.QueuedFor(what));
        queued = action; queuedName = what;
    }

    public void Mark(Script s, Action<ItemState> change) { change(Of(s)); catalog.SaveState(); Changed(); }

    public void Apply(Script s) { if (s.Compatible) When(T.Doing(T.Apply, T.ScriptName(s)), () => ApplyNow(s)); }

    void ApplyNow(Script s)
    {
        applied = aim.FromCatalog();
        var p = ProfileOf(s.Id);
        var state = Of(s);
        JustApplied = s.Id;
        if (p == null || Catalog.Broken(p)) aim.UseCatalog(Catalog.Build(s, p ?? aim.Current), p == null ? null : p.Nome, true);
        else aim.SelectProfile(p.Nome); // já aplicado: só passa a ser o escolhido, na versão em que está
        state.Usos++; state.UsadoEm = DateTime.UtcNow.ToString("o");
        catalog.Remember(s); // guardado aqui porque o catálogo remoto pode trazer só a versão nova
        catalog.SaveState();
        Changed();
    }

    public void Fork(Script s, Action done)
    {
        if (!s.Compatible) return;
        When(T.Doing(T.MakeCopy, T.ScriptName(s)), () =>
        {
            var p = Catalog.Build(s, aim.Current);
            p.Nome += T.MySuffix; p.Fonte = p.Selo = null;
            aim.UseCatalog(p, null, true);
            Said(Tone.Info, T.CopyMade(aim.Current.Nome));
            Changed();
            if (done != null) done();
        });
    }

    public void Update(Script s)
    {
        if (!CanUpdate(s)) return;
        When(T.Doing(T.Update, T.ScriptName(s)), () => { var p = ProfileOf(s.Id); if (p == null) return; Of(s).Fixado = false; Upgrade(s, p); });
    }

    void Upgrade(Script s, Profile p)
    {
        aim.UseCatalog(Catalog.Build(s, p), p.Nome, false);
        catalog.Remember(s);
        catalog.SaveState();
        Said(Tone.Info, T.Updated(T.ScriptName(s), s.Version.ToString(), s.Changelog.Count > 0 ? T.ScriptChange(s.Changelog[0]) : null));
        Changed();
    }

    public void Rollback(Script s)
    {
        When(T.Doing(T.OldVersion, T.ScriptName(s)), () =>
        {
            var p = ProfileOf(s.Id);
            var old = p == null ? null : catalog.Previous(s.Id, VersionOf(p));
            if (old == null) return;
            aim.UseCatalog(Catalog.Build(old, p), p.Nome, false);
            Of(s).Fixado = true; // senão a atualização automática desfaria
            catalog.SaveState();
            Said(Tone.Info, T.WentBack(T.ScriptName(s), old.Version.ToString()));
            Changed();
        });
    }

    public void Remove(Script s)
    {
        When(T.Doing(T.Remove, T.ScriptName(s)), () =>
        {
            foreach (var p in aim.FromCatalog().Where(p => p.Fonte.Split('@')[0] == s.Id)) aim.DropCatalog(p.Nome);
            Of(s).Fixado = false;
            catalog.SaveState();
            Changed();
        });
    }

    public void Diagnose(Script s, string path)
    {
        Guarded(() =>
        {
            string log = Log.Folder == null ? null : Path.Combine(Log.Folder, "mousero.log");
            using (var file = File.Create(path))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Action<string, string> add = (name, text) => { using (var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(text); };
                add("entry.json", Files.ToJson(s.Raw));
                add("estado.json", Files.ToJson(Of(s)));
                add("linha-do-tempo.txt", Catalog.DryRun(s));
                add("versoes.txt", "Mousero " + typeof(Catalog).Assembly.GetName().Version + "\r\nMotor " + Catalog.Engine + "\r\n" + Environment.OSVersion);
                if (log != null && File.Exists(log)) add("mousero.log", File.ReadAllText(log));
            }
            Said(Tone.Info, T.DiagnosisSaved);
        });
    }

    public void StartSync(string url, bool asked)
    {
        if (Syncing) return;
        if (asked)
        {
            string problem = Catalog.UrlProblem(url);
            if (problem != null) { SyncNote = problem; Changed(); return; }
            catalog.State.Url = url;
            catalog.SaveState();
            catalog.Load();
            if (url == "") { SyncNote = T.OnlineOff; Changed(); return; }
        }
        Syncing = true; SyncNote = T.Fetching; Changed();
        new Thread(() =>
        {
            string result;
            try { result = catalog.Sync(); } catch (Exception e) { Log.Write("catálogo: " + e); result = T.Failed(T.CatalogFailed, e.Message); }
            try { aim.BeginInvoke((Action)(() => { Syncing = false; SyncNote = result; catalog.SaveState(); Changed(); })); }
            catch (InvalidOperationException) { } // o programa fechou no meio
        }) { IsBackground = true }.Start();
    }

    void Idle()
    {
        if (InGame()) return;
        var action = queued;
        queued = null;
        if (action != null) Guarded(action);
        if (Syncing || catalog.State.Url == "") return; // sem catálogo remoto não há versão nova
        foreach (var s in catalog.Items().Where(s => s.Remote && CanUpdate(s) && !Of(s).Fixado && !Catalog.Broken(ProfileOf(s.Id))).ToList())
        {
            var item = s;
            Guarded(() => Upgrade(item, ProfileOf(item.Id)));
        }
    }

    public string[] HowTo(Script s, out string key)
    {
        var p = Catalog.Build(s, null);
        key = aim.KeyFor(p);
        if (key == Config.None) return T.UseNoKey(s.Kind == "crosshair");
        if (Catalog.UsesCycle(p)) return T.UseCycle(key, !p.CicloSemMira);
        if (s.Kind == "crosshair") return T.UseLook(key);
        return p.Modo == PlayMode.Segurar ? T.UseHold(key, p.Gatilho) : p.Modo == PlayMode.Automatico ? T.UseAuto(key) : T.UseOnce(key);
    }

    static string Plain(string s)
    {
        return new string(s.Normalize(NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
    }

    // 3 no nome, 2 na arma, 1 no resto; 0 = não combina. Cada palavra precisa aparecer.
    public static int Score(Script s, string text)
    {
        int total = 0;
        foreach (var w in Plain(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int here = Plain(T.ScriptName(s) + " " + s.Name).Contains(w) ? 3 : s.Weapons.Any(a => Plain(a).Contains(w)) ? 2 : Plain(T.ScriptText(s) + " " + T.ScriptCare(s) + " " + T.Kinds[s.Kind] + " " + T.WeaponKinds[s.Class]).Contains(w) ? 1 : 0;
            if (here == 0) return 0;
            total += here;
        }
        return Math.Max(1, total);
    }
}

// Passos numerados, com as teclas desenhadas no meio da frase
class StepList : Control, IMeasure
{
    readonly string[] steps;
    public StepList(string[] steps)
    {
        this.steps = steps; TabStop = false; AccessibleRole = AccessibleRole.List; AccessibleName = string.Join(" ", steps.Select((s, i) => (i + 1) + ". " + s.Replace("{", "").Replace("}", "")));
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Surface;
    }

    int Walk(Graphics g, int width)
    {
        int y = 0, line = Theme.S(31), left = Theme.S(20);
        for (int i = 0; i < steps.Length; i++)
        {
            int x = left;
            if (g != null) Draw.Text(g, (i + 1).ToString(), Theme.Small, Theme.Dim, new Rectangle(0, y, left, line));
            foreach (var part in steps[i].Split('{', '}').Select((t, n) => new { Text = t, Key = n % 2 == 1 }))
            {
                if (part.Key)
                {
                    int k = Draw.KeysWidth(part.Text);
                    if (x > left && x + k > width) { x = left; y += line; }
                    if (g != null) Draw.Keys(g, part.Text, x, y + line / 2);
                    x += k + Theme.S(6);
                    continue;
                }
                string run = "";
                foreach (var word in part.Text.Split(' ').Where(w => w != ""))
                {
                    if (x + Draw.Width(run + " " + word, Theme.Body) > width) { Write(g, run, x, y); run = ""; x = left; y += line; }
                    run += (run == "" ? "" : " ") + word;
                }
                Write(g, run, x, y);
                if (run != "") x += Draw.Width(run, Theme.Body) + Theme.S(run == "." ? 0 : 6);
            }
            y += line;
        }
        return y;
    }

    static void Write(Graphics g, string text, int x, int y) { if (g != null && text != "") Draw.Text(g, text, Theme.Body, Theme.Text, new Rectangle(x, y, Draw.Width(text, Theme.Body) + 2, Theme.S(31))); }

    public int HeightFor(int width) { return Walk(null, width); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); Walk(e.Graphics, Width); }
}

// Nome à esquerda, valor à direita, uma linha por par
class SpecList : Control, IMeasure
{
    readonly string[][] rows;
    public SpecList(IEnumerable<string[]> rows)
    {
        this.rows = rows.ToArray(); TabStop = false; AccessibleRole = AccessibleRole.List; AccessibleName = string.Join(". ", this.rows.Select(r => r[0] + ": " + r[1]));
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Surface;
    }
    public int HeightFor(int width) { return rows.Length * Theme.S(24); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        int h = Theme.S(24);
        for (int i = 0; i < rows.Length; i++)
        {
            int w = Math.Min(Draw.Width(rows[i][1], Theme.Mono) + 1, Width * 7 / 10);
            Draw.Text(e.Graphics, rows[i][0], Theme.Body, Theme.Dim, new Rectangle(0, i * h, Width - w - Theme.S(8), h));
            Draw.Text(e.Graphics, rows[i][1], Theme.Mono, Theme.Text, new Rectangle(Width - w, i * h, w, h), true);
            Draw.Line(e.Graphics, Theme.Line, 0, (i + 1) * h - 1, Width, (i + 1) * h - 1);
        }
    }
}

class CatalogArea : AreaPane
{
    readonly CatalogDesk desk;
    readonly Field search;
    readonly Choice kind, weapon;
    readonly Btn filters, clear;
    readonly Txt count, nothing;
    readonly Pane listFrame = new Pane { Frame = true, BackColor = Theme.Surface }, detail = new Pane { Frame = true, BackColor = Theme.Surface }, empty = new Pane { BackColor = Theme.Surface, Visible = false };
    readonly Table table;
    List<Script> rows = new List<Script>();
    Stack page;
    Pane foot;
    Table timeline;
    string drawn, chosenId;
    bool loading;
    static int show, order;
    static string lastId;

    public CatalogArea(MainWindow window) : base(window, T.AreaName(Area.Catalog))
    {
        desk = window.Desk; chosenId = lastId;
        search = new Field(T.FindScript, T.FindScript, Icon_.Search) { Width = Theme.S(210) };
        kind = new Choice(T.KindTitle, 142, new[] { T.AllKinds }.Concat(T.Kinds.Values), i => Fill()); kind.Show(0);
        weapon = new Choice(T.WeaponTitle, 146, new[] { T.AllWeapons }.Concat(T.WeaponKinds.Values), i => Fill()); weapon.Show(0);
        filters = new Btn(T.Filters_, Look.Quiet, AskFilters, Icon_.None, true);
        count = new Txt("", null, Theme.Dim) { Wrap = false, TextAlign = ContentAlignment.MiddleRight };
        Controls.AddRange(new Control[] { search, kind, weapon, filters, count, listFrame, detail });
        table = new Table(T.AreaName(Area.Catalog));
        table.Add(T.Name, 38); table.Add(T.KindTitle, 14); table.Add(T.WeaponTitle, 20); table.Add(T.StateTitle, 30);
        table.Paint_ = Cell;
        table.After = (g, row, col, r, on) => { if (col == 0 && row < rows.Count && desk.Of(rows[row]).Favorito) Draw.Icon(g, Icon_.Star, new Point(r.Right - Theme.S(12), r.Y + r.Height / 2), Theme.Dim); };
        table.SelectionChanged += (s, e) => { if (!loading && table.Chosen >= 0 && table.Chosen < rows.Count) { if (chosenId != rows[table.Chosen].Id) desk.JustApplied = null; chosenId = lastId = rows[table.Chosen].Id; ShowDetail(); } };
        table.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && Selected != null) { e.Handled = true; Main(Selected); } };
        nothing = new Txt(T.NoScripts, Theme.Group) { Wrap = false }; clear = new Btn(T.ClearFilters, Look.Secondary, Clear);
        empty.Controls.Add(nothing); empty.Controls.Add(clear);
        listFrame.Controls.Add(table); listFrame.Controls.Add(empty);
        search.Box.TextChanged += (s, e) => Fill();
    }

    public override Control Focus_ { get { return search.Box; } }
    public override bool Find() { search.Box.Focus(); search.Box.SelectAll(); return true; }
    Script Selected { get { return rows.FirstOrDefault(s => s.Id == chosenId); } }

    void AskFilters()
    {
        var items = new List<ToolStripItem> { Menus.Item(T.ShowOnly, () => { }, null, false) };
        for (int i = 0; i < T.Shows.Length; i++) { int n = i; items.Add(Picked(T.Shows[i], show == i, () => { show = n; Fill(); })); }
        items.Add(new ToolStripSeparator()); items.Add(Menus.Item(T.SortBy, () => { }, null, false));
        for (int i = 0; i < T.Orders.Length; i++) { int n = i; items.Add(Picked(T.Orders[i], order == i, () => { order = n; Fill(); })); }
        Menus.Under(filters, items.ToArray());
    }

    static ToolStripItem Picked(string text, bool on, Action act) { var i = Menus.Item(text, act); if (on) { i.ForeColor = Theme.Signal; i.AccessibleDescription = T.ChosenTab; } return i; }

    void Clear() { loading = true; search.Box.Text = ""; kind.Show(0); weapon.Show(0); show = 0; loading = false; Fill(); search.Box.Focus(); }

    public override void Reload() { Fill(); }

    void Fill()
    {
        if (loading) return;
        string k = kind.SelectedIndex <= 0 ? null : T.Kinds.Keys.ElementAt(kind.SelectedIndex - 1), w = weapon.SelectedIndex <= 0 ? null : T.WeaponKinds.Keys.ElementAt(weapon.SelectedIndex - 1);
        var found = desk.Items().Select(s => new { S = s, Rank = CatalogDesk.Score(s, search.Box.Text), Item = desk.Of(s) })
            .Where(x => x.Rank > 0 && (k == null || x.S.Kind == k) && (w == null || x.S.Class == w))
            .Where(x => show == 0 || show == 1 && x.S.NeedsCalibration || show == 2 && x.S.Compatible || show == 3 && desk.ProfileOf(x.S.Id) != null || show == 4 && x.Item.Favorito);
        rows = (order == 1 ? found.OrderByDescending(x => x.Item.UsadoEm ?? "") : order == 2 ? found.OrderByDescending(x => x.S.VerifiedAt, StringComparer.Ordinal)
            : order == 3 ? found.OrderByDescending(x => x.Item.Usos) : found.OrderByDescending(x => x.Rank).ThenByDescending(x => x.Item.Favorito)).ThenBy(x => T.ScriptName(x.S), StringComparer.CurrentCulture).Select(x => x.S).ToList();
        loading = true;
        while (table.RowCount > rows.Count) table.Rows.RemoveAt(table.RowCount - 1);
        while (table.RowCount < rows.Count) table.Rows.Add();
        for (int i = 0; i < rows.Count; i++) { var s = rows[i]; table[0, i].Value = T.ScriptName(s); table[1, i].Value = T.Kinds[s.Kind]; table[2, i].Value = T.WeaponKinds[s.Class]; table[3, i].Value = T.States[(int)desk.StateOf(s)]; }
        if (Selected == null && rows.Count > 0) chosenId = rows[0].Id;
        int at = rows.FindIndex(s => s.Id == chosenId);
        if (at >= 0 && table.Chosen != at) table.Chosen = at;
        loading = false;
        count.Text = T.Scripts(rows.Count);
        filters.Text = T.Filters((show == 0 ? 0 : 1) + (order == 0 ? 0 : 1));
        table.Visible = rows.Count > 0; empty.Visible = rows.Count == 0; detail.Visible = rows.Count > 0;
        table.Invalidate();
        ShowDetail();
        PerformLayout();
    }

    Table.Cell Cell(int row, int col)
    {
        if (row >= rows.Count) return null;
        if (col == 1 || col == 2) return new Table.Cell { Text = Convert.ToString(table[col, row].Value), Color = Theme.Dim };
        if (col != 3) return null;
        var s = desk.StateOf(rows[row]);
        var ink = s == ScriptState.Chosen || s == ScriptState.Update ? Theme.Signal : s == ScriptState.Altered ? Theme.Error : s == ScriptState.Applied ? Theme.Text : s == ScriptState.TooNew ? Theme.Off : Theme.Dim;
        return new Table.Cell { Text = T.States[(int)s], Color = ink, Mark = s == ScriptState.Chosen ? Mark.Full : s == ScriptState.Adjust || s == ScriptState.Altered || s == ScriptState.Update ? Mark.Empty : Mark.None,
            MarkColor = s == ScriptState.Adjust ? Theme.Wait : ink };
    }

    // ---- detalhe ----

    void ShowDetail()
    {
        var s = Selected;
        if (s == null) return;
        var state = desk.StateOf(s);
        var item = desk.Of(s);
        var p = desk.ProfileOf(s.Id);
        string key;
        var how = desk.HowTo(s, out key);
        bool just = desk.JustApplied == s.Id && state == ScriptState.Chosen;
        // nada mudou: não refaz, para não perder a rolagem nem o foco
        string now = string.Join("|", s.Source, state, item.Fixado, item.Voto, item.Usos, p == null ? "" : p.Nome + p.Fonte, string.Join("", how), just, desk.HasOld(s));
        if (now == drawn) return;
        bool sameItem = drawn != null && drawn.StartsWith(s.Source + "|");
        int scroll = sameItem && page != null ? -page.AutoScrollPosition.Y : 0;
        drawn = now;
        Drop();

        page = new Stack();
        if (just)
        {
            var b = new Banner(false) { Height = Theme.S(46) };
            b.Say(Tone.Info, T.AppliedBanner(how[0].Replace("{", "").Replace("}", "")));
            page.Add(b);
            if (s.NeedsCalibration) page.Add(new Btn(T.AdjustTimes, Look.Secondary, () => Adjust(s)));
        }
        page.Add(new Txt(T.ScriptName(s), Theme.Item), 12);
        page.Add(new Txt(T.ScriptText(s)), 4);
        page.Add(new Txt(s.Weapons[0] == "*" ? T.AnyWeapon : string.Join(", ", s.Weapons), Theme.Small, Theme.Dim));
        page.Group(T.HowToUse);
        page.Add(new StepList(how), 4);
        Action<string, Color> care = (text, ink) => { if (!string.IsNullOrEmpty(text)) page.Add(new Txt(text, null, ink)); };
        if (state == ScriptState.TooNew) care(T.NeedsVersion(s.MinEngine.ToString()), Theme.Error);
        if (state == ScriptState.Altered) care(T.AlteredHelp, Theme.Error);
        if (s.Yes("rescore")) care(T.AimOnToo, Theme.Dim);
        care(T.ScriptCare(s), Theme.Dim);
        if (s.NeedsCalibration) care(s.Kind == "cadence" ? T.MeasureFirst : T.AdjustFirst, Theme.Dim);

        page.Group(T.TimesOf);
        var specs = T.Params.Where(x => s.Has(x.Key) && !(x.Key == "t5" && !s.Yes("rescore"))).Select(x => { var t = x.Value.Split('|'); var v = s.Params[x.Key]; return new[] { T.ParamName(s, x.Key, t[0]), v is bool ? (bool)v ? T.Yes : T.No : Convert.ToString(v, System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + (t[1] == "" ? "" : " " + t[1]) }; }).ToList();
        if (s.Has("keys")) foreach (Dictionary<string, object> k in (System.Collections.IList)s.Params["keys"]) specs.Add(new[] { T.TheKey(k["k"] as string == "Space" ? "Espaço" : k["k"] as string), T.KeyAt(Convert.ToString(k["atMs"]), Convert.ToString(k["holdMs"])) });
        page.Add(new SpecList(specs), 4);

        page.Begin(new Fold("autor", T.AuthorAndVersion));
        var about = new List<string[]> { new[] { T.Author, s.Author }, new[] { T.License, s.License }, new[] { T.Version, s.Version.ToString() }, new[] { T.TestedAt, T.DateOf(s.VerifiedAt) }, new[] { T.Uses, item.Usos.ToString() } };
        if (p != null) about.Add(new[] { T.InProfileRow, p.Nome + ", " + CatalogDesk.VersionOf(p) });
        if (item.Fixado) about.Add(new[] { T.Kept, T.Yes });
        if (item.Voto != 0) about.Add(new[] { T.YourMark, item.Voto > 0 ? T.YourWorked : T.YourFailed });
        page.Add(new SpecList(about), 4);
        page.Add(new Txt(T.Changes, null, Theme.Dim), 12);
        foreach (var c in s.Changelog) page.Add(new Txt(T.ScriptChange(c), Theme.Small), 4);
        page.End();

        foot = new Pane { BackColor = Theme.Surface };
        foot.Paint += (o, e) => Draw.Line(e.Graphics, Theme.Line, 0, 0, foot.Width, 0);
        int left = Theme.S(16), y = Theme.S(12);
        if (state != ScriptState.TooNew)
        {
            var main = new Btn(MainText(s, state), Look.Primary, () => Main(s)) { Location = new Point(left, y) };
            var copy = new Btn(T.MakeCopy, Look.Secondary, () => desk.Fork(s, null)) { Location = new Point(main.Right + Theme.S(8), y) };
            foot.Controls.Add(main); foot.Controls.Add(copy);
        }
        var more = Btn.Small(T.MoreActions, Icon_.More, null);
        more.Click += (o, e) => Menus.Under(more, More(s));
        foot.Controls.Add(more);
        foot.Layout += (o, e) => more.Location = new Point(foot.Width - more.Width - Theme.S(12), y);
        detail.Controls.Add(page); detail.Controls.Add(foot);
        PerformLayout(); LayDetail();
        if (scroll > 0) page.AutoScrollPosition = new Point(0, scroll);
    }

    void Drop()
    {
        foreach (var c in detail.Controls.Cast<Control>().ToList()) { detail.Controls.Remove(c); c.Dispose(); }
        page = null; foot = null; timeline = null;
    }

    static string MainText(Script s, ScriptState state)
    {
        return state == ScriptState.Applied ? T.Select : state == ScriptState.Chosen ? s.Kind == "crosshair" ? T.OpenInLook : T.OpenInMoves : state == ScriptState.Update ? T.Update : state == ScriptState.Altered ? T.Redo : T.Apply;
    }

    void Main(Script s)
    {
        var state = desk.StateOf(s);
        if (state == ScriptState.TooNew) return;
        if (state == ScriptState.Chosen) { Window.Go(s.Kind == "crosshair" ? Area.Look : Area.Moves); if (s.Kind != "crosshair") ((MovesArea)Window.AreaOf(Area.Moves)).FocusTimes(); }
        else if (state == ScriptState.Update) desk.Update(s);
        else desk.Apply(s);
    }

    void Adjust(Script s) { desk.Fork(s, () => { Window.Go(Area.Moves); ((MovesArea)Window.AreaOf(Area.Moves)).FocusTimes(); }); }

    ToolStripItem[] More(Script s)
    {
        var item = desk.Of(s);
        bool here = desk.ProfileOf(s.Id) != null;
        return new[] {
            Menus.Item(T.SeeSequence, () => ShowTimeline(s), null, s.Compatible),
            Menus.Item(item.Favorito ? T.Unfavorite : T.Favorite, () => desk.Mark(s, i => i.Favorito = !i.Favorito)), new ToolStripSeparator(),
            Menus.Item(T.Worked, () => desk.Mark(s, i => i.Voto = i.Voto == 1 ? 0 : 1)), Menus.Item(T.DidNotWork, () => desk.Mark(s, i => i.Voto = i.Voto == -1 ? 0 : -1)), new ToolStripSeparator(),
            Menus.Item(item.Fixado ? T.FollowAgain : T.StayHere, () => desk.Mark(s, i => i.Fixado = !i.Fixado), null, here), Menus.Item(T.OldVersion, () => desk.Rollback(s), null, desk.HasOld(s)), Menus.Item(T.MakeDiagnosis, () => AskDiagnosis(s)), new ToolStripSeparator(),
            Menus.Item(T.Remove, () => desk.Remove(s), "Delete", here) };
    }

    void AskDiagnosis(Script s) { using (var d = new SaveFileDialog { Filter = T.DiagnosisFilter, FileName = "mousero-" + s.Id + ".zip" }) if (d.ShowDialog(Window) == DialogResult.OK) desk.Diagnose(s, d.FileName); }

    void ShowTimeline(Script s)
    {
        Drop();
        page = new Stack { AutoScroll = false };
        page.Add(new Txt(T.ScriptName(s), Theme.Item));
        var data = Catalog.Timeline(s);
        if (data.Count == 0) page.Add(new Txt(T.LooksOnly, null, Theme.Dim));
        else
        {
            timeline = new Table(T.SeeSequence);
            timeline.Add(T.Time, 0, true, 76); timeline.Add(T.What, 100); timeline.Add(T.Place, 0, false, 78);
            timeline.Columns[2].Visible = data.Any(r => r[2] != "");
            foreach (var r in data) timeline.Rows.Add(r);
            timeline.Paint_ = (row, col) => new Table.Cell { Text = data[row][col], Font = col == 1 ? null : Theme.Mono, Color = col == 2 ? Theme.Dim : Theme.Text };
        }
        foot = new Pane { BackColor = Theme.Surface };
        foot.Paint += (o, e) => Draw.Line(e.Graphics, Theme.Line, 0, 0, foot.Width, 0);
        var back = new Btn(T.Back, Look.Secondary, () => { drawn = null; ShowDetail(); table.Focus(); }) { Location = new Point(Theme.S(16), Theme.S(12)) };
        foot.Controls.Add(back);
        detail.Controls.Add(page); detail.Controls.Add(foot); if (timeline != null) detail.Controls.Add(timeline);
        LayDetail();
        back.Focus();
    }

    void LayDetail()
    {
        if (page == null) return;
        int h = Theme.S(55), w = detail.Width - 2;
        foot.SetBounds(1, detail.Height - h - 1, w, h);
        if (timeline == null) { page.SetBounds(1, 1, w, detail.Height - h - 2); return; }
        int head = Theme.S(56);
        page.SetBounds(1, 1, w, head); timeline.SetBounds(1, head + 1, w, detail.Height - h - head - 2);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (clear == null || Width < 50) return;
        int y = Theme.S(16), h = Theme.S(Theme.Control), x = PlaceTitle();
        search.Width = Theme.S(Narrow ? 170 : 210);
        foreach (var c_ in new Control[] { search, kind, weapon, filters }) { c_.Location = new Point(x, y); x = c_.Right + Theme.S(8); }
        int w = Math.Min(count.NeededWidth, Math.Max(0, Width - Theme.S(16) - x));
        count.SetBounds(Width - Theme.S(16) - w, y, w, h);
        var c = Content;
        int side = Theme.S(Narrow ? 340 : 404);
        listFrame.SetBounds(c.X, c.Y, detail.Visible || rows.Count > 0 ? c.Width - side - Theme.S(12) : c.Width, c.Height);
        table.SetBounds(1, 1, listFrame.Width - 2, listFrame.Height - 2); empty.Bounds = table.Bounds;
        table.Columns[1].Visible = table.Columns[2].Visible = !Narrow;
        nothing.SetBounds((empty.Width - nothing.NeededWidth) / 2, empty.Height / 2 - Theme.S(40), nothing.NeededWidth, Theme.S(24)); clear.Location = new Point((empty.Width - clear.Width) / 2, nothing.Bottom + Theme.S(12));
        detail.SetBounds(c.Right - side, c.Y, side, c.Height);
        LayDetail();
        listFrame.Invalidate(); detail.Invalidate();
    }

    public override bool Remove() { var s = Selected; if (!table.Focused || s == null || desk.ProfileOf(s.Id) == null) return false; desk.Remove(s); return true; }
    public override bool Copy() { if (Selected == null) return false; desk.Fork(Selected, null); return true; }

    // ---- teste ----

    public override IEnumerable<string> Views { get { return desk.Items().Select(s => s.Id).Concat(new[] { "?", "~" }).ToList(); } }
    public override void View(string name)
    {
        search.Box.Text = name == "?" ? "nada disso existe" : "";
        if (name == "?") return;
        if (name == "~") { ShowTimeline(Selected); return; }
        chosenId = name; Fill();
    }
}
