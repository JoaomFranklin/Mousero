using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

enum ScriptState { Ready, Usual, Applied, Chosen, Update, Altered, TooNew }

// Pedidos do catálogo: ligar, duplicar, atualizar, remover. Sem tela; com o jogo em uso, espera.
class CatalogDesk : IDisposable
{
    readonly Catalog catalog;
    readonly AimHost aim;
    readonly System.Windows.Forms.Timer idle = new System.Windows.Forms.Timer { Interval = 3000 };
    List<Profile> applied = new List<Profile>();
    Action queued;
    string queuedName;
    public Func<bool> InGame;
    public Func<string, bool> Ask = text => Dialog.Ask(Form.ActiveForm, T.ReplaceTitle, text, T.ReplaceVerb);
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
        applied = aim.Marked();
        aim.Changed += () => applied = aim.Marked();
        idle.Tick += (s, e) => Idle();
        idle.Start();
        if (catalog.State.Url != "" && !catalog.Fresh) aim.BeginInvoke((Action)(() => StartSync(catalog.State.Url, false))); // sem endereço, nenhuma requisição
    }

    public void Dispose() { idle.Dispose(); }

    public string Url { get { return catalog.State.Url; } }
    public List<Script> Items() { return catalog.Items(); }
    public ItemState Of(Script s) { return catalog.Of(s.Id); }

    // ligado vale mais que só guardado; o perfil em uso vale mais que os outros
    IEnumerable<Profile> With(string id) { return applied.Where(p => p.Fonte != null && p.Fonte.Split('@')[0] == id); }
    public Profile ProfileOf(string id) { return With(id).OrderByDescending(p => p.Ligado).ThenByDescending(p => p.Nome == aim.Current.Nome).FirstOrDefault(); }
    public Profile OnOf(string id) { var p = ProfileOf(id); return p != null && p.Ligado ? p : null; }
    public bool IsOn(string profile) { return applied.Any(p => p.Ligado && p.Nome == profile); }
    public int OnCount { get { return applied.Count(p => p.Ligado); } }
    public bool Installed(Script s) { return !s.Remote || Of(s).Instalado != null; }
    // o perfil como era antes do item
    static Profile Base(Profile p) { return p.Antes == null ? p : Files.FromJson<Profile>(p.Antes); }
    public static Version VersionOf(Profile p) { Version v; var part = p.Fonte.Split('@'); return part.Length == 2 && Version.TryParse(part[1], out v) ? v : new Version(0, 0, 0); }
    public bool CanUpdate(Script s) { var p = OnOf(s.Id); return p != null && s.Compatible && s.Version > VersionOf(p); }
    public bool HasOld(Script s) { var p = OnOf(s.Id); return p != null && catalog.Previous(s.Id, VersionOf(p)) != null; }

    public ScriptState StateOf(Script s)
    {
        var p = OnOf(s.Id);
        if (!s.Compatible && p == null) return ScriptState.TooNew;
        if (p == null) return s.NeedsCalibration ? ScriptState.Usual : ScriptState.Ready;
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

    public void Apply(Script s) { if (s.Compatible) When(T.Doing(T.TurnOn, T.ScriptName(s)), () => ApplyNow(s)); }

    // um clique: guarda o retrato do perfil, põe o item nele e liga
    void ApplyNow(Script s)
    {
        applied = aim.Marked();
        var p = OnOf(s.Id);
        if (p != null && !Catalog.Broken(p)) { JustApplied = s.Id; aim.SelectProfile(p.Nome); aim.Claim(); Changed(); return; } // já ligado em outro perfil: passa para ele
        var target = p ?? aim.Current;
        bool taken = p == null && target.Fonte != null && target.Ligado;
        if (taken && !Ask(T.Replace(target.Item ?? target.Nome, T.ScriptName(s)))) return;
        string name = target.Nome, before = aim.TextOf(name);
        bool item = target.Fonte != null && target.Ligado && target.Antes != null;
        var next = Catalog.Build(s, Base(target));
        next.Antes = item ? target.Antes : before; // desligar volta ao perfil da pessoa, não ao item anterior; esse volta com Ctrl+Z
        next.Ligado = true;
        JustApplied = s.Id;
        aim.UseCatalog(next, name, true);
        var state = Of(s);
        state.Usos++; state.UsadoEm = DateTime.UtcNow.ToString("o");
        catalog.Remember(s); // guardado aqui porque o catálogo remoto pode trazer só a versão nova
        catalog.SaveState();
        Keep(T.WasApplied(T.ScriptName(s)), new Dictionary<string, string> { { name, before } });
        aim.Claim();
        Changed();
    }

    void Keep(string what, Dictionary<string, string> texts) { Undo.Push(what, () => Guarded(() => { JustApplied = null; aim.PutBack(texts); Changed(); })); }

    // Desligar age na hora, sem pergunta: o retrato volta letra por letra.
    void Off(List<Profile> which, string what)
    {
        queued = null;
        JustApplied = null;
        if (which.Count == 0) return;
        Guarded(() =>
        {
            var before = which.ToDictionary(p => p.Nome, p => aim.TextOf(p.Nome));
            aim.PutBack(which.ToDictionary(p => p.Nome, p => { if (p.Antes != null) return p.Antes; p.Ligado = false; return Files.ToJson(p); }));
            Keep(what, before);
        });
        Changed();
    }

    public void TurnOff(Script s) { applied = aim.Marked(); Off(With(s.Id).Where(p => p.Ligado).ToList(), T.WasTurnedOff(T.ScriptName(s))); }
    public void TurnAllOff() { applied = aim.Marked(); Off(applied.Where(p => p.Ligado).ToList(), T.AllTurnedOff); }
    public void Flip(Script s) { if (OnOf(s.Id) != null) TurnOff(s); else Apply(s); }
    public void Flip(Profile p) { applied = aim.Marked(); if (p.Ligado) Off(applied.Where(x => x.Nome == p.Nome).ToList(), T.WasTurnedOff(p.Label)); else aim.SetOn(true); Changed(); }

    // Modelo vira perfil da pessoa: sem vínculo, desligado e sem trocar o perfil em uso. Por isso não espera o jogo. Devolve o nome, ou null.
    public string Duplicate(Script s)
    {
        if (!s.Compatible) return null;
        string made = null;
        Guarded(() =>
        {
            var p = Catalog.Build(s, s.Kind == "crosshair" ? null : Base(aim.Current)).Own(); // mira na tela: a que a pessoa já usa
            p.Nome = T.ScriptName(s) + T.CopySuffix;
            aim.UseCatalog(p, null, false);
            made = p.Nome;
        });
        return made;
    }

    public void Update(Script s)
    {
        if (!CanUpdate(s)) return;
        When(T.Doing(T.Update, T.ScriptName(s)), () => { var p = OnOf(s.Id); if (p == null) return; Of(s).Fixado = false; Upgrade(s, p); });
    }

    // outra versão no mesmo lugar: continua ligado e com o retrato de antes
    void Renew(Script s, Profile p)
    {
        var next = Catalog.Build(s, s.Kind == "crosshair" ? Base(p) : p);
        next.Antes = p.Antes; next.Ligado = p.Ligado;
        aim.UseCatalog(next, p.Nome, false);
    }

    void Upgrade(Script s, Profile p)
    {
        Renew(s, p);
        catalog.Remember(s);
        catalog.SaveState();
        Said(Tone.Info, T.Updated(T.ScriptName(s), s.Version.ToString(), s.Changelog.Count > 0 ? T.ScriptChange(s.Changelog[0]) : null));
        Changed();
    }

    public void Rollback(Script s)
    {
        When(T.Doing(T.OldVersion, T.ScriptName(s)), () =>
        {
            var p = OnOf(s.Id);
            var old = p == null ? null : catalog.Previous(s.Id, VersionOf(p));
            if (old == null) return;
            Renew(old, p);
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
            TurnOff(s);
            applied = aim.Marked();
            foreach (var p in With(s.Id).ToList()) aim.DropCatalog(p.Nome); // guardado por uma versão anterior do programa
            Of(s).Fixado = false; Of(s).Instalado = null;
            catalog.SaveState();
            catalog.Load();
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
        foreach (var s in catalog.Items().Where(s => s.Remote && CanUpdate(s) && !Of(s).Fixado && !Catalog.Broken(OnOf(s.Id))).ToList())
        {
            var item = s;
            Guarded(() => Upgrade(item, OnOf(item.Id)));
        }
    }

    public string[] HowTo(Script s, out string key)
    {
        var p = Catalog.Build(s, null);
        key = aim.KeyFor(p);
        if (s.Kind == "crosshair") return T.UseLook(key);
        if (Catalog.UsesCycle(p)) return T.UseCycle(key, !p.CicloSemMira);
        if (p.Modo == PlayMode.Segurar) return T.UseHold(key, p.Gatilho);
        return key == Config.None ? T.UseNoKey(false) : p.Modo == PlayMode.Automatico ? T.UseAuto(key) : T.UseOnce(key);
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
            int here = Plain(T.ScriptName(s) + " " + s.Name).Contains(w) ? 3 : s.Weapons.Any(a => Plain(a).Contains(w)) ? 2 : Plain(string.Join(" ", new[] { s.Id.Replace('-', ' '), T.ScriptShort(s), T.ScriptWhen(s), T.ScriptCare(s), T.Kinds[s.Kind], T.WeaponKinds[s.Class], s.Game }.Concat(T.ScriptSteps(s)))).Contains(w) ? 1 : 0;
            if (here == 0) return 0;
            total += here;
        }
        return Math.Max(1, total);
    }
}

// Passos numerados, com as teclas desenhadas no meio da frase
class StepList : Control, IMeasure, ICut
{
    readonly string[] steps;
    public StepList(string[] steps)
    {
        this.steps = steps; TabStop = false; AccessibleRole = AccessibleRole.List; AccessibleName = string.Join(" ", steps.Select((s, i) => (i + 1) + ". " + s.Replace("{", "").Replace("}", "")));
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Surface;
    }

    // linhas do mesmo passo ficam mais juntas que um passo do outro
    int Walk(Graphics g, int width, List<int> tops = null)
    {
        int y = 0, line = Theme.S(24), left = Theme.S(20), gap = Theme.S(6);
        Action<int> top = at => { if (tops != null) tops.Add(at); };
        for (int i = 0; i < steps.Length; i++)
        {
            int x = left;
            top(y);
            if (g != null) Draw.Text(g, (i + 1).ToString(), Theme.Small, Theme.Dim, new Rectangle(0, y, left, line));
            foreach (var part in steps[i].Split('{', '}').Select((t, n) => new { Text = t, Key = n % 2 == 1 }))
            {
                if (part.Key)
                {
                    int k = Draw.KeysWidth(part.Text);
                    if (x > left && x + k + gap > width) { x = left; y += line; top(y); }
                    if (g != null) Draw.Keys(g, part.Text, x, y + line / 2);
                    x += k + gap;
                    continue;
                }
                if (x > left && ".,;:".IndexOf((part.Text + " ")[0]) >= 0) x -= gap - Theme.S(1); // pontuação encosta na tecla
                string run = "";
                foreach (var word in part.Text.Split(' ').Where(w => w != ""))
                {
                    if (x + Draw.Width(run + " " + word, Theme.Body) > width) { Write(g, run, x, y); run = ""; x = left; y += line; top(y); }
                    run += (run == "" ? "" : " ") + word;
                }
                Write(g, run, x, y);
                if (run != "") x += Draw.Width(run, Theme.Body) + gap;
            }
            y += line + Theme.S(8);
        }
        return y - Theme.S(8);
    }

    static void Write(Graphics g, string text, int x, int y) { if (g != null && text != "") Draw.Text(g, text, Theme.Body, Theme.Text, new Rectangle(x, y, Draw.Width(text, Theme.Body) + 2, Theme.S(24))); }

    public int HeightFor(int width) { return Walk(null, width); }
    public IEnumerable<int> Cuts { get { var tops = new List<int>(); Walk(null, Width, tops); return tops.Concat(new[] { Height }); } }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); Walk(e.Graphics, Width); }
}

// Nome à esquerda, valor à direita, uma linha por par
class SpecList : Control, IMeasure, ICut
{
    readonly string[][] rows;
    public SpecList(IEnumerable<string[]> rows)
    {
        this.rows = rows.ToArray(); TabStop = false; AccessibleRole = AccessibleRole.List; AccessibleName = string.Join(". ", this.rows.Select(r => r[0] + ": " + r[1]));
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Surface;
    }
    public int HeightFor(int width) { return rows.Length * Theme.S(24); }
    public IEnumerable<int> Cuts { get { return Enumerable.Range(0, rows.Length + 1).Select(i => i * Theme.S(24)); } }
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
    readonly Choice game, kind;
    readonly string[] games, kinds;
    readonly Btn filters, clear, off;
    readonly Txt count, nothing;
    readonly Pane listFrame = new Pane { Frame = true, BackColor = Theme.Surface }, detail = new Pane { Frame = true, BackColor = Theme.Surface }, empty = new Pane { BackColor = Theme.Surface, Visible = false };
    readonly Table table;
    List<Script> rows = new List<Script>();
    Stack page;
    Pane foot;
    Table timeline;
    string drawn, chosenId;
    bool loading;
    int hotSwitch = -1;
    static int show, order, weapon;
    static string lastId, lastGame; // lastGame: null = todos, "" = só os de qualquer jogo

    public CatalogArea(MainWindow window) : base(window, T.AreaName(Area.Catalog))
    {
        desk = window.Desk; chosenId = lastId;
        search = new Field(T.FindScript, T.FindScript, Icon_.Search) { Width = Theme.S(210) };
        games = new[] { (string)null }.Concat(desk.Items().Select(s => s.Game).Where(g => g != "").Distinct().OrderBy(g => g)).Concat(new[] { "" }).ToArray();
        game = new Choice(T.GameTitle, 170, games.Select(g => g == null ? T.AllGames : g == "" ? T.OnlyAnyGame : g), i => { lastGame = games[i]; Fill(); }); game.Show(Math.Max(0, Array.IndexOf(games, lastGame)));
        kinds = T.Kinds.Keys.Where(k => desk.Items().Any(s => s.Kind == k)).ToArray(); // só os tipos que existem aqui; um tipo novo da internet entra ao reabrir
        kind = new Choice(T.KindTitle, 152, new[] { T.AllKinds }.Concat(kinds.Select(k => T.Kinds[k])), i => Fill()); kind.Show(0);
        filters = new Btn(T.Filters_, Look.Quiet, AskFilters, Icon_.None, true);
        off = new Btn(T.TurnAllOff, Look.Secondary, () => desk.TurnAllOff()) { Visible = false };
        count = new Txt("", null, Theme.Dim) { Wrap = false, TextAlign = ContentAlignment.MiddleRight };
        Controls.AddRange(new Control[] { search, game, kind, filters, count, off, listFrame, detail });
        table = new Table(T.AreaName(Area.Catalog));
        table.RowTemplate.Height = Theme.S(Theme.MacroRow);
        table.Add(T.Name, 100).HeaderCell.Style.Padding = new Padding(Theme.S(NameLeft - 10), 0, 0, 0); table.Add(T.GameTitle, 0, false, 116);
        table.Paint_ = Cell;
        // a chave é a mesma da lista de macros: um clique liga ou desliga, Espaço também
        table.CellMouseDown += (s, e) => { if (e.Button == MouseButtons.Left && OnSwitch(e) && Native.GetMessageExtraInfo() != new IntPtr((long)Native.Mine.ToUInt64())) { var s_ = rows[e.RowIndex]; BeginInvoke((Action)(() => desk.Flip(s_))); } };
        table.CellMouseMove += (s, e) => { int at = OnSwitch(e) ? e.RowIndex : -1; if (at != hotSwitch) { hotSwitch = at; table.Invalidate(); } };
        table.CellMouseLeave += (s, e) => { if (hotSwitch >= 0) { hotSwitch = -1; table.Invalidate(); } };
        table.After = (g, row, col, r, on) => { if (col == 0 && row >= 0 && row < rows.Count) Row(g, rows[row], r, row == hotSwitch); };
        table.SelectionChanged += (s, e) => { if (!loading && table.Chosen >= 0 && table.Chosen < rows.Count) { if (chosenId != rows[table.Chosen].Id) desk.JustApplied = null; chosenId = lastId = rows[table.Chosen].Id; ShowDetail(); } };
        table.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && Selected != null) { e.Handled = true; if (desk.OnOf(Selected.Id) != null) Main(Selected); } else if (e.KeyCode == Keys.Space && Selected != null) { e.Handled = true; desk.Flip(Selected); } };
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
        items.Add(new ToolStripSeparator()); items.Add(Menus.Item(T.WeaponTitle, () => { }, null, false));
        var arms = new[] { T.AllWeapons }.Concat(T.WeaponKinds.Values).ToArray();
        for (int i = 0; i < arms.Length; i++) { int n = i; items.Add(Picked(arms[i], weapon == i, () => { weapon = n; Fill(); })); }
        items.Add(new ToolStripSeparator()); items.Add(Menus.Item(T.SortBy, () => { }, null, false));
        for (int i = 0; i < T.Orders.Length; i++) { int n = i; items.Add(Picked(T.Orders[i], order == i, () => { order = n; Fill(); })); }
        Menus.Under(filters, items.ToArray());
    }

    static ToolStripItem Picked(string text, bool on, Action act) { var i = Menus.Item(text, act); if (on) { i.ForeColor = Theme.Signal; i.AccessibleDescription = T.ChosenTab; } return i; }

    void Clear() { loading = true; search.Box.Text = ""; game.Show(0); lastGame = null; kind.Show(0); show = weapon = 0; loading = false; Fill(); search.Box.Focus(); }

    public override void Reload() { Fill(); }

    void Fill()
    {
        if (loading) return;
        string k = kind.SelectedIndex <= 0 ? null : kinds[kind.SelectedIndex - 1], w = weapon == 0 ? null : T.WeaponKinds.Keys.ElementAt(weapon - 1), g = games[game.SelectedIndex];
        var found = desk.Items().Select(s => new { S = s, Rank = CatalogDesk.Score(s, search.Box.Text), Item = desk.Of(s) })
            .Where(x => x.Rank > 0 && (k == null || x.S.Kind == k) && (w == null || x.S.Class == w) && (g == null || x.S.Game == g || x.S.Game == ""))
            .Where(x => show == 0 || show == 1 && x.S.NeedsCalibration || show == 2 && x.S.Compatible || show == 3 && desk.OnOf(x.S.Id) != null || show == 4 && x.Item.Favorito);
        rows = (order == 1 ? found.OrderByDescending(x => x.Item.UsadoEm ?? "") : order == 2 ? found.OrderByDescending(x => x.S.VerifiedAt, StringComparer.Ordinal)
            : order == 3 ? found.OrderByDescending(x => x.Item.Usos) : found.OrderByDescending(x => x.Rank).ThenByDescending(x => x.Item.Favorito).ThenBy(x => !string.IsNullOrEmpty(g) && x.S.Game != g))
            .ThenBy(x => T.ScriptName(x.S).Split('·')[0].Trim(), StringComparer.CurrentCulture).ThenBy(x => x.S.Game != "").ThenBy(x => T.ScriptName(x.S), StringComparer.CurrentCulture).Select(x => x.S).ToList();
        loading = true;
        while (table.RowCount > rows.Count) table.Rows.RemoveAt(table.RowCount - 1);
        while (table.RowCount < rows.Count) table.Rows.Add();
        for (int i = 0; i < rows.Count; i++) { var s = rows[i]; table[0, i].Value = T.ScriptName(s); table[1, i].Value = GameOf(s) + ", " + T.States[(int)desk.StateOf(s)]; } // o estado, para leitor de tela
        if (Selected == null && rows.Count > 0) chosenId = rows[0].Id;
        int at = rows.FindIndex(s => s.Id == chosenId);
        if (at >= 0 && table.Chosen != at) table.Chosen = at;
        loading = false;
        off.Visible = desk.OnCount > 0;
        filters.Text = T.Filters((show == 0 ? 0 : 1) + (weapon == 0 ? 0 : 1) + (order == 0 ? 0 : 1));
        table.Visible = rows.Count > 0; empty.Visible = rows.Count == 0; detail.Visible = rows.Count > 0;
        table.Invalidate();
        ShowDetail();
        PerformLayout();
    }

    Table.Cell Cell(int row, int col)
    {
        if (row >= rows.Count) return null;
        return col == 0 ? new Table.Cell() : new Table.Cell { Text = GameOf(rows[row]), Font = Theme.Small, Color = Theme.Dim }; // a primeira coluna é desenhada em Row
    }

    const int NameLeft = 52; // depois da chave

    static Rectangle Switch(Rectangle r) { int h = Theme.S(16); return new Rectangle(r.X + Theme.S(12), r.Y + (r.Height - h) / 2, Theme.S(32), h); }

    // a chave desenhada e 8 px em volta, como na lista de macros; o resto da linha só escolhe
    bool OnSwitch(DataGridViewCellMouseEventArgs e)
    {
        if (e.ColumnIndex != 0 || e.RowIndex < 0 || e.RowIndex >= rows.Count) return false;
        var r = Switch(new Rectangle(0, 0, table.Columns[0].Width, table.Rows[e.RowIndex].Height)); r.Inflate(Theme.S(8), Theme.S(8));
        return r.Contains(e.Location);
    }

    static string GameOf(Script s) { return s.Game == "" ? T.AnyGame : s.Game; }

    // chave, nome e, embaixo, o que faz; o estado só aparece quando diz algo que a chave desligada não diz
    void Row(Graphics g, Script s, Rectangle r, bool hot)
    {
        int x = r.X + Theme.S(NameLeft), y = r.Y + Theme.S(6), line = (r.Height - Theme.S(12)) / 2, end = r.Right - Theme.S(8);
        Toggle.Paint_(g, Switch(r), desk.OnOf(s.Id) != null, s.Compatible, hot);
        if (desk.Of(s).Favorito) { Draw.Icon(g, Icon_.Star, new Point(r.Right - Theme.S(12), r.Y + r.Height / 2), Theme.Dim); end -= Theme.S(16); }
        Draw.Text(g, T.ScriptName(s), Theme.Body, s.Compatible ? Theme.Text : Theme.Off, new Rectangle(x, y, end - x, line));
        var state = desk.StateOf(s);
        if (state != ScriptState.Ready && state != ScriptState.Usual)
        {
            string text = T.States[(int)state] + " · ";
            Draw.Text(g, text, Theme.Small, state == ScriptState.Altered ? Theme.Error : state == ScriptState.TooNew ? Theme.Off : Theme.Signal, new Rectangle(x, y + line, end - x, line));
            x = Math.Min(end, x + Draw.Width(text, Theme.Small));
        }
        Draw.Text(g, T.ScriptShort(s), Theme.Small, Theme.Dim, new Rectangle(x, y + line, end - x, line));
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
        string now = string.Join("|", s.Source, state, item.Fixado, item.Voto, item.Usos, p == null ? "" : p.Nome + p.Fonte, string.Join("", how), just, desk.HasOld(s), desk.Installed(s));
        if (now == drawn) return;
        bool sameItem = drawn != null && drawn.StartsWith(s.Source + "|");
        int scroll = sameItem && page != null ? -page.AutoScrollPosition.Y : 0;
        drawn = now;
        Drop();

        page = new Stack();
        if (just)
        {
            var b = new Banner(false) { Height = Theme.S(46) };
            b.Say(Tone.Info, T.AppliedBanner(how[0].Replace("{", "").Replace("}", "")), T.UndoAction, Undo.Back);
            page.Add(b);
        }
        page.Add(new Txt(T.ScriptName(s), Theme.Item), 12);
        page.Add(new Txt(GameOf(s) + " · " + (s.Weapons[0] == "*" ? T.AnyWeapon : string.Join(", ", s.Weapons)), Theme.Small, Theme.Dim), 4);
        page.Add(new Txt(T.GameRules(s.Game), Theme.Small, Theme.Wait));
        page.Group(T.WhatHappens);
        page.Add(new StepList(T.ScriptSteps(s)), 4);
        foreach (var x in new[] { new[] { T.WhenToUse, T.ScriptWhen(s) }, new[] { T.WhatNot, T.ScriptNot(s) } }) if (x[1] != "") { page.Group(x[0]); page.Add(new Txt(x[1]), 4); }
        page.Group(T.HowToUse);
        page.Add(new StepList(desk.OnOf(s.Id) == null && s.Compatible ? new[] { T.FlipFirst }.Concat(how).ToArray() : how), 4);
        Action<string, Color> care = (text, ink) => { if (!string.IsNullOrEmpty(text)) page.Add(new Txt(text, null, ink)); };
        if (state == ScriptState.TooNew) care(T.NeedsVersion(s.MinEngine.ToString()), Theme.Error);
        if (state == ScriptState.Altered) care(T.AlteredHelp, Theme.Error);
        if (s.Yes("rescore")) care(T.AimOnToo, Theme.Dim);
        care(T.ScriptCare(s), Theme.Dim);
        if (s.NeedsCalibration) care(s.Kind == "cadence" ? T.ClassInterval : T.UsualTimes, Theme.Dim);

        page.Begin(new Fold("tempos-catalogo", T.TimesOf));
        var specs = T.Params.Where(x => s.Has(x.Key) && !(x.Key == "t5" && !s.Yes("rescore")) && !(x.Key == "trimDy" && s.N("trimDy") == 0)).Select(x => { var t = x.Value.Split('|'); var v = s.Params[x.Key]; return new[] { T.ParamName(s, x.Key, t[0]), v is bool ? (bool)v ? T.Yes : T.No : Convert.ToString(v, System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + (t[1] == "" ? "" : " " + t[1]) }; }).ToList();
        if (s.Has("keys")) foreach (Dictionary<string, object> k in (System.Collections.IList)s.Params["keys"]) specs.Add(new[] { T.TheKey(k["k"] as string == "Space" ? "Espaço" : k["k"] as string), T.KeyAt(Convert.ToString(k["atMs"]), Convert.ToString(k["holdMs"])) });
        page.Add(new SpecList(specs), 4);
        if (s.Confidence != null) page.Add(new Txt(T.Sure[s.Confidence], Theme.Small, Theme.Dim));
        page.End();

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
            var twin = new Btn(T.Duplicate, Look.Primary, () => Duplicate(s)) { Location = new Point(left, y), AccessibleDescription = T.DuplicateHelp };
            var info = Btn.Small(T.DuplicateWhat, Icon_.Info, null); info.Location = new Point(twin.Right + Theme.S(8), y);
            info.AccessibleDescription = T.DuplicateHelp; Tip.Set(info, T.DuplicateHelp); info.Click += (o, e) => Tip.Pop(info);
            foot.Controls.Add(twin); foot.Controls.Add(info);
            string text = MainText(s, state);
            if (text != null) foot.Controls.Add(new Btn(text, Look.Secondary, () => Main(s)) { Location = new Point(info.Right + Theme.S(6), y) });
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

    // o que dá para fazer com o modelo além de duplicar; null = nada, a chave da lista liga
    string MainText(Script s, ScriptState state)
    {
        return state == ScriptState.Applied ? T.Select : state == ScriptState.Chosen ? s.Kind == "crosshair" ? T.OpenInLook : T.OpenInMoves : state == ScriptState.Update ? T.Update : state == ScriptState.Altered ? T.Redo : desk.Installed(s) ? null : T.Download;
    }

    void Main(Script s)
    {
        var state = desk.StateOf(s);
        if (state == ScriptState.TooNew) return;
        if (state == ScriptState.Chosen) OpenProfile(s);
        else if (state == ScriptState.Update) desk.Update(s);
        else desk.Apply(s);
    }

    void Duplicate(Script s)
    {
        string name = desk.Duplicate(s);
        if (name != null) Window.Show(Tone.Info, T.CopyMade(name), T.OpenCopy, () => { Window.Host.Aim.SelectProfile(name); OpenProfile(s); });
    }

    void OpenProfile(Script s) { Window.Go(s.Kind == "crosshair" ? Area.Look : Area.Moves); if (s.Kind != "crosshair") ((MovesArea)Window.AreaOf(Area.Moves)).FocusTimes(); }

    ToolStripItem[] More(Script s)
    {
        var item = desk.Of(s);
        bool here = desk.ProfileOf(s.Id) != null || s.Remote && desk.Installed(s);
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
        foreach (var c_ in new Control[] { search, game, kind, filters }) { c_.Location = new Point(x, y); x = c_.Right + Theme.S(8); }
        int right = Width - Theme.S(16);
        if (off.Visible) { off.Location = new Point(right - off.Width, y); right = off.Left - Theme.S(12); }
        // sem lugar para tudo, primeiro sai o que o botão Desligar tudo já diz, depois a contagem
        int lit = desk.OnCount;
        count.Text = T.Scripts(rows.Count) + (lit == 0 ? "" : " · " + T.OnNow(lit));
        if (count.NeededWidth > right - x) count.Text = T.Scripts(rows.Count);
        if (count.NeededWidth > right - x) count.Text = "";
        count.SetBounds(right - count.NeededWidth, y, count.NeededWidth, h);
        var c = Content;
        int side = Theme.S(Narrow ? 340 : 404);
        listFrame.SetBounds(c.X, c.Y, detail.Visible || rows.Count > 0 ? c.Width - side - Theme.S(12) : c.Width, c.Height);
        table.SetBounds(1, 1, listFrame.Width - 2, listFrame.Height - 2); empty.Bounds = table.Bounds;
        nothing.SetBounds((empty.Width - nothing.NeededWidth) / 2, empty.Height / 2 - Theme.S(40), nothing.NeededWidth, Theme.S(24)); clear.Location = new Point((empty.Width - clear.Width) / 2, nothing.Bottom + Theme.S(12));
        detail.SetBounds(c.Right - side, c.Y, side, c.Height);
        LayDetail();
        listFrame.Invalidate(); detail.Invalidate();
    }

    public override bool Remove() { var s = Selected; if (!table.Focused || s == null || desk.ProfileOf(s.Id) == null && !(s.Remote && desk.Installed(s))) return false; desk.Remove(s); return true; }
    public override bool Copy() { if (Selected == null) return false; Duplicate(Selected); return true; }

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
