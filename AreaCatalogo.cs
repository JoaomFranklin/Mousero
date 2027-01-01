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
    public Func<string, bool> Ask;
    bool replaces; // a pergunta aberta fala em trocar algo do perfil: só essa pode ser calada
    public event Action Changed = () => { };
    public event Action<Tone, string> Said = (t, s) => { };
    public bool Syncing { get; private set; }
    public string SyncNote = "";
    public string JustApplied; // id do último aplicado; a tela mostra como ligar

    public CatalogDesk(string folder, AimHost aim)
    {
        this.aim = aim;
        InGame = () => aim.InGame;
        catalog = new Catalog(folder);
        Ask = text =>
        {
            using (var d = new ReplaceDialog(text, replaces))
            {
                if (d.ShowDialog(Form.ActiveForm) != DialogResult.Yes) return false;
                if (d.Silent) { State.SemPergunta = true; catalog.SaveState(); }
                return true;
            }
        };
        applied = aim.Marked();
        aim.Changed += () => applied = aim.Marked();
        idle.Tick += (s, e) => Idle();
        idle.Start();
        if (catalog.State.Url != "" && !catalog.Fresh) aim.BeginInvoke((Action)(() => StartSync(catalog.State.Url, false))); // sem endereço, nenhuma requisição
    }

    public void Dispose() { idle.Dispose(); }

    public string Url { get { return catalog.State.Url; } }
    public CatalogState State { get { return catalog.State; } }
    public void SaveState() { catalog.SaveState(); }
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

    // o que é da pessoa e sai de cena enquanto o modelo estiver ligado: a mira dela, ou qualquer ajuste do perfil
    static bool HasOwn(Profile p, bool look)
    {
        if (look) return p.MiraLigada;
        var plain = new Profile { Nome = p.Nome, Ligado = p.Ligado, MiraLigada = p.MiraLigada, MiraDx = p.MiraDx, MiraDy = p.MiraDy, MiraAutoOcultar = p.MiraAutoOcultar };
        plain.UseCrosshair(p.MiraCodigo);
        return Files.ToJson(plain.Normalize()) != Files.ToJson(p);
    }

    // o que ligar este modelo faz com o perfil em uso, para dizer antes; null = nada muda
    public string Effect(Script s)
    {
        var p = aim.Current;
        if (s.Macro != null || !s.Compatible || OnOf(s.Id) != null) return null;
        return p.Fonte != null && p.Ligado ? T.TurningOver(p.Nome, p.Item ?? p.Nome) : T.TurningOn(p.Nome, s.Kind == "crosshair");
    }

    public void Apply(Script s) { if (s.Compatible && s.Macro == null) When(T.Doing(T.TurnOn, T.ScriptName(s)), () => ApplyNow(s)); }

    // um clique: guarda o retrato do perfil, põe o item nele e liga
    void ApplyNow(Script s)
    {
        applied = aim.Marked();
        var p = OnOf(s.Id);
        if (p != null && !Catalog.Broken(p)) { JustApplied = s.Id; aim.SelectProfile(p.Nome); aim.Claim(); Changed(); return; } // já ligado em outro perfil: passa para ele
        var target = p ?? aim.Current;
        bool taken = p == null && target.Fonte != null && target.Ligado;
        bool look = s.Kind == "crosshair";
        string question = taken ? T.Replace(target.Item ?? target.Nome, T.ScriptName(s)) : p == null && target.Fonte == null && HasOwn(target, look) ? T.ReplaceMine(target.Nome, T.ScriptName(s), look) : null;
        if (State.SemPergunta) question = null;
        // a regra do jogo vai na mesma janela, uma vez por jogo
        bool rule = p == null && T.RulePage(s.Game) != null && !State.RegrasVistas.Contains(s.Game);
        replaces = question != null;
        if (rule) question = T.GameRules(s.Game) + (replaces ? "\n\n" + question : "");
        if (question != null && !Ask(question)) return;
        if (rule) State.RegrasVistas.Add(s.Game); // gravado com o resto, abaixo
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
        if (!s.Compatible || s.Macro != null) return null;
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
        if (s.Macro != null) return T.MacroUse(s.Macro, key = s.Macro.Ligar).ToArray();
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

    // 3 no nome, 2 na arma ou no programa, 1 no resto; 0 = não combina. Cada palavra precisa aparecer.
    public static int Score(Script s, string text)
    {
        int total = 0;
        var f = s.Find;
        if (f == null) s.Find = f = new[] { T.ScriptName(s) + " " + s.Name, string.Join(" ", s.Weapons) + " " + s.Game,
            string.Join(" ", new[] { s.Id.Replace('-', ' '), T.ScriptShort(s), T.ScriptWhen(s), T.ScriptCare(s), T.Kinds[s.Kind], T.WeaponKinds[s.Class], s.About == null ? "" : s.About.Process }.Concat(T.ScriptSteps(s))) }.Select(Plain).ToArray();
        foreach (var w in Plain(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int here = f[0].Contains(w) ? 3 : f[1].Contains(w) ? 2 : f[2].Contains(w) ? 1 : 0;
            if (here == 0) return 0;
            total += here;
        }
        return Math.Max(1, total);
    }
}

// Pergunta antes de o modelo tomar o lugar de algo da pessoa
class ReplaceDialog : Dialog
{
    readonly Toggle silent = new Toggle(T.SilentAsk, null);
    public bool Silent { get { return silent.Checked; } }

    public ReplaceDialog(string text, bool canSilence = true) : base(T.ReplaceTitle, 460, 60)
    {
        TopMost = true;
        var option = new OptionLine(T.SilentAsk, T.SilentAskHelp, silent);
        int room = Theme.S(460 - 2 * Theme.Margin - 8);
        ClientSize = new Size(ClientSize.Width, Draw.Height(text, Theme.Body, room) + (canSilence ? option.HeightFor(room) + Theme.S(16) : 0) + Theme.S(2 * Theme.Margin + Theme.Control + 24));
        Body.Add(new Txt(text)); if (canSilence) Body.Add(option, 16);
        var yes = Button(T.TurnOn, Look.Primary, () => DialogResult = DialogResult.Yes);
        Button(T.Cancel, Look.Secondary, () => DialogResult = DialogResult.Cancel);
        ActiveControl = yes; AcceptButton = yes;
    }
}

// Lista de jogos e programas: os nomes ficam recuados sob "Todos os jogos" e "Programas e sites"
class TargetChoice : Choice
{
    public Func<int, bool> Head = i => true;
    public TargetChoice(Action<int> changed) : base(T.TargetTitle, 170, new string[0], changed) { DropDownWidth = Theme.S(290); }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        base.OnDrawItem(e);
        if (e.Index < 0 || Head(e.Index)) return;
        int by = Theme.S(14); var r = e.Bounds;
        base.OnDrawItem(new DrawItemEventArgs(e.Graphics, e.Font, new Rectangle(r.X + by, r.Y, r.Width - by, r.Height), e.Index, e.State));
        Draw.Fill(e.Graphics, (e.State & DrawItemState.Selected) != 0 ? Theme.Pick : Theme.Raised, new Rectangle(r.X, r.Y, by + Theme.S(9), r.Height));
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
    // uma linha: o macro, com a arma escolhida
    class Row
    {
        public string Key; public Script Shown;
        public List<Script> All, Arms; // da mesma macro: todas; e as que passam nos filtros, sem contar a busca
    }

    const string Games = "*jogos", Programs = "*programas", Access = "*acesso", AnyGame = "*qualquer";
    readonly CatalogDesk desk;
    readonly Field search;
    readonly TargetChoice target;
    readonly Choice kind;
    List<Script> known; // a lista do catálogo para a qual os seletores foram montados
    string[] targets = { "" }, kinds = new string[0];
    readonly Btn filters, clear, off;
    readonly Txt count, nothing;
    readonly Pane listFrame = new Pane { Frame = true, BackColor = Theme.Surface }, detail = new Pane { Frame = true, BackColor = Theme.Surface }, empty = new Pane { BackColor = Theme.Surface, Visible = false };
    readonly Table table;
    List<Row> rows = new List<Row>();
    Stack page;
    Pane foot;
    Table timeline;
    string drawn, chosenKey, held; // held: macro cuja arma a pessoa acabou de escolher; vale mais que a busca
    string planned, plannedSet = Config.AllLayers; bool withKey; // escolhas de "Ao adicionar": para qual item, conjunto e se leva o atalho
    bool loading, elsewhere;
    int hotSwitch = -1;
    static int show, order, weapon;
    static string lastKey;
    public static Action<string> OpenUrl = url => System.Diagnostics.Process.Start(url); // o teste troca

    public CatalogArea(MainWindow window) : base(window, T.AreaName(Area.Catalog))
    {
        desk = window.Desk; chosenKey = lastKey;
        search = new Field(T.FindScript, T.FindScript, Icon_.Search) { Width = Theme.S(210) };
        target = new TargetChoice(i => { desk.State.Para = targets[i]; desk.SaveState(); Fill(); });
        kind = new Choice(T.KindTitle, 152, new[] { T.AllKinds }, i => Fill());
        filters = new Btn(T.Filters_, Look.Quiet, AskFilters, Icon_.None, true);
        off = new Btn(T.TurnAllOff, Look.Secondary, () => desk.TurnAllOff()) { Visible = false };
        count = new Txt("", null, Theme.Dim) { Wrap = false, TextAlign = ContentAlignment.MiddleRight };
        Controls.AddRange(new Control[] { search, target, kind, filters, count, off, listFrame, detail });
        table = new Table(T.AreaName(Area.Catalog));
        table.RowTemplate.Height = Theme.S(Theme.MacroRow);
        table.Add(T.Name, 100).HeaderCell.Style.Padding = new Padding(Theme.S(NameLeft - 10), 0, 0, 0); table.Add(T.TargetTitle, 0, false, 116);
        table.Paint_ = Cell;
        // a chave é a mesma da lista de macros: um clique liga ou desliga, Espaço também
        table.CellMouseDown += (s, e) => { if (e.Button == MouseButtons.Left && OnSwitch(e) && Native.GetMessageExtraInfo() != new IntPtr((long)Native.Mine.ToUInt64())) { var r = rows[e.RowIndex]; BeginInvoke((Action)(() => Flip(r))); } };
        table.CellMouseMove += (s, e) => { int at = OnSwitch(e) ? e.RowIndex : -1; if (at != hotSwitch) { hotSwitch = at; table.Invalidate(); } };
        table.CellMouseLeave += (s, e) => { if (hotSwitch >= 0) { hotSwitch = -1; table.Invalidate(); } };
        table.After = (g, row, col, r, on) => { if (col == 0 && row >= 0 && row < rows.Count) PaintRow(g, rows[row], r, row == hotSwitch); };
        table.SelectionChanged += (s, e) => { if (!loading && table.Chosen >= 0 && table.Chosen < rows.Count) { if (chosenKey != rows[table.Chosen].Key) desk.JustApplied = null; chosenKey = lastKey = rows[table.Chosen].Key; ShowDetail(); } };
        table.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && Selected != null) { e.Handled = true; if (desk.OnOf(Selected.Id) != null) Main(Selected); else if (Selected.Macro != null) AddMacro(Selected); } else if (e.KeyCode == Keys.Space && Selected != null) { e.Handled = true; Flip(Chosen); } };
        nothing = new Txt(T.NoScripts, Theme.Group) { Wrap = false }; clear = new Btn(T.ClearFilters, Look.Secondary, () => { if (elsewhere) { Every(); Fill(); } else Clear(); });
        empty.Controls.Add(nothing); empty.Controls.Add(clear);
        listFrame.Controls.Add(table); listFrame.Controls.Add(empty);
        search.Box.TextChanged += (s, e) => { held = null; Fill(); };
    }

    public override Control Focus_ { get { return search.Box; } }
    public override bool Find() { search.Box.Focus(); search.Box.SelectAll(); return true; }
    Row Chosen { get { return rows.FirstOrDefault(r => r.Key == chosenKey); } }
    Script Selected { get { var r = Chosen; return r == null ? null : r.Shown; } }

    // desligada a arma à mostra, a chave da linha ainda desliga a que estiver ligada
    void Flip(Row r)
    {
        if (r == null || r.Shown.Macro != null) return;
        var on = desk.OnOf(r.Shown.Id) != null ? new List<Script> { r.Shown } : r.All.Where(s => desk.OnOf(s.Id) != null).ToList();
        if (on.Count == 0) desk.Apply(r.Shown); else foreach (var s in on) desk.TurnOff(s);
    }

    void Pick(Row r, Script s) { held = r.Key; desk.State.Armas[r.Key] = s.Id; desk.SaveState(); desk.JustApplied = null; Fill(); }

    // mesma arma em nomes diferentes não existe; item sem arma no nome é uma linha só dele
    static string KeyOf(Script s) { return T.ScriptArm(s) == "" ? s.Id : s.Kind + "|" + T.ScriptFamily(s); }

    static bool ForProgram(Script s) { return s.About != null && s.About.For != "game"; }

    static bool Fits(Script s, string t)
    {
        return t == "" || (t == Games ? !ForProgram(s) : t == Programs ? ForProgram(s) : t == Access ? s.About != null && s.About.For == "access" : t == AnyGame ? s.Game == "" : s.Game == t);
    }

    // jogos e programas que existem no catálogo; refeito só quando a lista muda
    void Setup()
    {
        var all = desk.Items();
        if (known == all) return;
        known = all;
        Func<bool, IEnumerable<string>> names = program => all.Where(s => s.Game != "" && ForProgram(s) == program).Select(s => s.Game).Distinct().OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase);
        var games = names(false).ToList(); var programs = names(true).Except(games).ToList();
        targets = new[] { "", Games }.Concat(games).Concat(new[] { AnyGame }).Concat(programs.Count == 0 ? new string[0] : new[] { Programs }).Concat(programs).Concat(all.Any(s => Fits(s, Access)) ? new[] { Access } : new string[0]).ToArray();
        string kept = kind.SelectedIndex > 0 ? kinds[kind.SelectedIndex - 1] : null;
        kinds = T.Kinds.Keys.Where(k => all.Any(s => s.Kind == k)).ToArray();
        kind.Show(new[] { T.AllKinds }.Concat(kinds.Select(k => T.Kinds[k])), kept == null || !kinds.Contains(kept) ? T.AllKinds : T.Kinds[kept]);
        target.Head = i => targets[i] == "" || targets[i][0] == '*' && targets[i] != AnyGame;
        target.Show(targets.Select(t => t == "" ? T.AllTargets : t == Games ? T.AllGames : t == Programs ? T.AllPrograms : t == Access ? T.Access : t == AnyGame ? T.OnlyAnyGame : t), null);
        target.Show(Math.Max(0, Array.IndexOf(targets, desk.State.Para)));
        table.Columns[1].Width = Math.Min(Theme.S(260), all.Select(Label).Distinct().Max(n => Draw.Width(n, Theme.Small)) + Theme.S(24));
    }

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

    void Every() { target.Show(0); desk.State.Para = ""; desk.SaveState(); }
    void Clear() { loading = true; search.Box.Text = ""; held = null; Every(); kind.Show(0); show = weapon = 0; loading = false; Fill(); search.Box.Focus(); }

    // escondida, não trabalha: Opened põe em dia
    public override void Reload() { if (Visible) Fill(); }
    public override void Opened() { Fill(); }

    void Fill()
    {
        if (loading) return;
        Setup();
        string k = kind.SelectedIndex <= 0 ? null : kinds[kind.SelectedIndex - 1], w = weapon == 0 ? null : T.WeaponKinds.Keys.ElementAt(weapon - 1), t = targets[Math.Max(0, target.SelectedIndex)], text = search.Box.Text;
        bool oneGame = t != "" && t[0] != '*' && known.Any(s => s.Game == t && !ForProgram(s)); // o que serve em qualquer jogo serve neste
        Func<Script, bool> passes = s => (k == null || s.Kind == k) && (w == null || s.Class == w)
            && (show == 0 || show == 1 && s.NeedsCalibration || show == 2 && s.Compatible || show == 3 && desk.OnOf(s.Id) != null || show == 4 && desk.Of(s).Favorito);
        elsewhere = false;
        var made = new List<Tuple<Row, int>>();
        foreach (var g in known.GroupBy(KeyOf))
        {
            var fits = g.Where(passes).ToList();
            var arms = fits.Where(s => Fits(s, t) || oneGame && s.Game == "" && !ForProgram(s)).OrderBy(s => s.Game != "").ThenBy(s => T.ScriptName(s), StringComparer.CurrentCulture).ToList();
            var ranks = arms.Select(s => CatalogDesk.Score(s, text)).ToList();
            int best = ranks.DefaultIfEmpty(0).Max();
            if (best == 0) { elsewhere |= text != "" && fits.Any(s => CatalogDesk.Score(s, text) > 0); continue; }
            string last; desk.State.Armas.TryGetValue(g.Key, out last);
            var near = arms.Where((s, i) => ranks[i] == best).ToList();
            var shown = held == g.Key ? arms.FirstOrDefault(s => s.Id == last) : null;
            shown = shown ?? near.FirstOrDefault(s => desk.OnOf(s.Id) != null) ?? near.FirstOrDefault(s => s.Id == last) ?? near[0];
            made.Add(Tuple.Create(new Row { Key = g.Key, Shown = shown, All = g.ToList(), Arms = arms }, best));
        }
        Func<Row, Func<Script, string>, string> top = (r, f) => r.Arms.Max(f);
        rows = (order == 1 ? made.OrderByDescending(x => top(x.Item1, s => desk.Of(s).UsadoEm ?? ""), StringComparer.Ordinal) : order == 2 ? made.OrderByDescending(x => top(x.Item1, s => s.VerifiedAt), StringComparer.Ordinal)
            : order == 3 ? made.OrderByDescending(x => x.Item1.Arms.Sum(s => desk.Of(s).Usos)) : made.OrderByDescending(x => x.Item2).ThenByDescending(x => x.Item1.Arms.Any(s => desk.Of(s).Favorito)).ThenBy(x => oneGame && x.Item1.Shown.Game != t))
            .ThenBy(x => T.ScriptFamily(x.Item1.Shown), StringComparer.CurrentCulture).Select(x => x.Item1).ToList();
        loading = true;
        while (table.RowCount > rows.Count) table.Rows.RemoveAt(table.RowCount - 1);
        if (table.RowCount < rows.Count) table.Rows.Add(rows.Count - table.RowCount);
        for (int i = 0; i < rows.Count; i++) { var s = rows[i].Shown; Tell(0, i, T.ScriptName(s)); Tell(1, i, Label(s) + (s.Macro != null ? "" : ", " + T.States[(int)desk.StateOf(s)])); } // o estado, para leitor de tela
        if (Chosen == null && rows.Count > 0) chosenKey = rows[0].Key;
        int at = rows.FindIndex(r => r.Key == chosenKey);
        if (at >= 0 && table.Chosen != at) table.Chosen = at;
        loading = false;
        off.Visible = desk.OnCount > 0;
        clear.Text = elsewhere ? T.SearchAll : T.ClearFilters;
        filters.Text = T.Filters((show == 0 ? 0 : 1) + (weapon == 0 ? 0 : 1) + (order == 0 ? 0 : 1));
        table.Visible = rows.Count > 0; empty.Visible = rows.Count == 0; detail.Visible = rows.Count > 0;
        table.Invalidate();
        ShowDetail();
        PerformLayout();
    }

    void Tell(int col, int row, string text) { if (!Equals(table[col, row].Value, text)) table[col, row].Value = text; }

    Table.Cell Cell(int row, int col)
    {
        if (row >= rows.Count) return null;
        return col == 0 ? new Table.Cell() : new Table.Cell { Text = Fit(Label(rows[row].Shown), Theme.Small, table.Columns[1].Width - Theme.S(14)), Font = Theme.Small, Color = Theme.Dim }; // a primeira coluna é desenhada em PaintRow
    }

    // encurta na palavra inteira
    static string Fit(string text, Font font, int width)
    {
        if (Draw.Width(text, font) <= width) return text;
        var words = text.Split(' '); int n = words.Length - 1;
        while (n > 1 && Draw.Width(string.Join(" ", words.Take(n)) + "…", font) > width) n--;
        return string.Join(" ", words.Take(n)).TrimEnd(',', '.', ':') + "…";
    }

    const int NameLeft = 52; // depois da chave

    static Rectangle Switch(Rectangle r) { int h = Theme.S(16); return new Rectangle(r.X + Theme.S(12), r.Y + (r.Height - h) / 2, Theme.S(32), h); }

    // a chave desenhada e 8 px em volta, como na lista de macros; o resto da linha só escolhe
    bool OnSwitch(DataGridViewCellMouseEventArgs e)
    {
        if (e.ColumnIndex != 0 || e.RowIndex < 0 || e.RowIndex >= rows.Count || rows[e.RowIndex].Shown.Macro != null) return false;
        var r = Switch(new Rectangle(0, 0, table.Columns[0].Width, table.Rows[e.RowIndex].Height)); r.Inflate(Theme.S(8), Theme.S(8));
        return r.Contains(e.Location);
    }

    static string GameOf(Script s) { return s.Game == "" ? T.AnyGame : s.Game; }
    static string Label(Script s) { return T.ScriptArm(s) == "" ? GameOf(s) : T.ScriptName(s); } // com arma: "Rapid fire · AUG A3"

    // chave, nome e, embaixo, o que faz; o estado só aparece quando diz algo que a chave desligada não diz
    void PaintRow(Graphics g, Row row, Rectangle r, bool hot)
    {
        var s = row.Shown;
        int x = r.X + Theme.S(NameLeft), y = r.Y + Theme.S(6), line = (r.Height - Theme.S(12)) / 2, end = r.Right - Theme.S(8);
        var lit = row.All.FirstOrDefault(o => desk.OnOf(o.Id) != null);
        if (desk.OnOf(s.Id) != null) lit = s;
        if (s.Macro == null) Toggle.Paint_(g, Switch(r), lit != null, s.Compatible, hot);
        if (row.Arms.Any(o => desk.Of(o).Favorito)) { Draw.Icon(g, Icon_.Star, new Point(r.Right - Theme.S(12), r.Y + r.Height / 2), Theme.Dim); end -= Theme.S(16); }
        string name = T.ScriptFamily(s), arm = T.ScriptArm(s);
        Draw.Text(g, name = Fit(name, Theme.Body, end - x), Theme.Body, s.Compatible ? Theme.Text : Theme.Off, new Rectangle(x, y, end - x, line));
        int after = x + Draw.Width(name, Theme.Body) + Theme.S(8);
        if (arm != "" && Draw.Width(arm, Theme.Body) <= end - after) Draw.Text(g, arm, Theme.Body, Theme.Dim, new Rectangle(after, y, end - after, line));
        var state = desk.StateOf(s);
        string text = lit != null && lit != s ? T.OnWith(T.ScriptArm(lit)) : state != ScriptState.Ready && state != ScriptState.Usual ? T.States[(int)state] : null;
        if (text != null)
        {
            text += " · ";
            Draw.Text(g, text, Theme.Small, lit != null && lit != s ? Theme.Signal : state == ScriptState.Altered ? Theme.Error : state == ScriptState.TooNew ? Theme.Off : Theme.Signal, new Rectangle(x, y + line, end - x, line));
            x = Math.Min(end, x + Draw.Width(text, Theme.Small));
        }
        Draw.Text(g, Fit(T.ScriptShort(s), Theme.Small, end - x), Theme.Small, Theme.Dim, new Rectangle(x, y + line, end - x, line));
    }

    // ---- detalhe ----

    void ShowDetail()
    {
        var s = Selected;
        if (s == null) return;
        var state = desk.StateOf(s);
        var item = desk.Of(s);
        var p = desk.ProfileOf(s.Id);
        string key, effect = desk.Effect(s);
        var row = Chosen;
        var how = desk.HowTo(s, out key);
        var sets = s.Macro == null ? new List<string>() : SetsFor(s);
        if (s.Macro != null && planned != s.Id) { planned = s.Id; plannedSet = Config.AllLayers; withKey = key != Config.None && Rival(key) == null; }
        if (plannedSet != Config.AllLayers && !sets.Contains(plannedSet)) plannedSet = Config.AllLayers;
        var rival = s.Macro == null || key == Config.None ? null : Rival(key);
        bool just = desk.JustApplied == s.Id && state == ScriptState.Chosen;
        // nada mudou: não refaz, para não perder a rolagem nem o foco
        string now = string.Join("|", s.Source, state, item.Fixado, item.Voto, item.Usos, p == null ? "" : p.Nome + p.Fonte, string.Join("", how), just, desk.HasOld(s), desk.Installed(s), effect, rival == null ? "" : rival.For + rival.Area, desk.State.SemPergunta, string.Join(",", row.Arms.Select(a => a.Id)), Sibling(row) != null, withKey, plannedSet, string.Join(",", sets));
        if (now == drawn) return;
        bool sameItem = drawn != null && drawn.StartsWith(s.Source + "|");
        int scroll = sameItem && page != null ? -page.AutoScrollPosition.Y : 0;
        drawn = now;
        var typing = Choices(detail).FirstOrDefault(c => c.Focused); string typed = typing == null ? null : typing.AccessibleName; // escolher pelas setas continua no seletor
        Drop();

        page = new Stack();
        if (just)
        {
            var b = new Banner(false) { Height = Theme.S(46) };
            b.Say(Tone.Info, T.AppliedBanner(how[0].Replace("{", "").Replace("}", "")), T.UndoAction, Undo.Back);
            page.Add(b);
        }
        page.Add(new Txt(row.Arms.Count > 1 ? T.ScriptFamily(s) : T.ScriptName(s), Theme.Item), 12);
        if (row.Arms.Count > 1)
        {
            var arm = new Choice(T.WeaponTitle, 290, row.Arms.Select(T.ScriptName), i => BeginInvoke((Action)(() => Pick(row, row.Arms[i])))) { On = name => row.Arms.Any(o => desk.OnOf(o.Id) != null && T.ScriptName(o) == name) };
            arm.Show(row.Arms.IndexOf(s));
            page.Add(new Bar(8, new Txt(T.WeaponTitle, null, Theme.Dim) { Wrap = false }, arm), 8);
        }
        if (s.Macro != null) MacroPage(s, key, rival, sets);
        else ModelPage(s, state, how, effect);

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
        if (s.Macro != null) { if (s.Compatible) foot.Controls.Add(new Btn(T.AddMine, Look.Primary, () => AddMacro(s)) { Location = new Point(left, y) }); }
        else if (state != ScriptState.TooNew)
        {
            var twin = new Btn(T.Duplicate, Look.Primary, () => Duplicate(s)) { Location = new Point(left, y), AccessibleDescription = T.DuplicateHelp };
            var info = Btn.Small(T.DuplicateWhat, Icon_.Info, null); info.Location = new Point(twin.Right + Theme.S(8), y);
            info.AccessibleDescription = T.DuplicateHelp; Tip.Set(info, T.DuplicateHelp); info.Click += (o, e) => Tip.Pop(info);
            foot.Controls.Add(twin); foot.Controls.Add(info);
            string text = Sibling(row) != null ? T.UseWeapon : MainText(s, state);
            if (text != null) foot.Controls.Add(new Btn(text, Look.Secondary, () => Main(s)) { Location = new Point(info.Right + Theme.S(6), y) });
        }
        var more = Btn.Small(T.MoreActions, Icon_.More, null);
        more.Click += (o, e) => Menus.Under(more, More(s));
        foot.Controls.Add(more);
        foot.Layout += (o, e) => more.Location = new Point(foot.Width - more.Width - Theme.S(12), y);
        detail.Controls.Add(page); detail.Controls.Add(foot);
        PerformLayout(); LayDetail();
        var again = Choices(page).FirstOrDefault(c => c.AccessibleName == typed); if (again != null) again.Focus();
        if (scroll > 0) page.AutoScrollPosition = new Point(0, scroll);
    }

    // item da pessoa que está ligado com outra arma da mesma macro
    Script Sibling(Row r) { return desk.OnOf(r.Shown.Id) != null ? null : r.All.FirstOrDefault(o => desk.OnOf(o.Id) != null); }

    void ModelPage(Script s, ScriptState state, string[] how, string effect)
    {
        page.Add(new Txt(GameOf(s) + " · " + (s.Weapons[0] == "*" ? T.AnyWeapon : string.Join(", ", s.Weapons)), Theme.Small, Theme.Dim), 4);
        if (effect != null) page.Add(new Txt(effect));
        page.Add(new Txt(T.GameRules(s.Game), Theme.Small, Theme.Wait));
        var rule = T.RulePage(s.Game);
        if (rule != null) Link(rule[0], rule[1]);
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
    }

    static IEnumerable<Choice> Choices(Control c) { return c.Controls.Cast<Control>().SelectMany(x => x is Choice ? new[] { (Choice)x } : Choices(x)); }

    // conjuntos que a pessoa já ligou ao programa deste item
    List<string> SetsFor(Script s)
    {
        string program = s.About.Process;
        return program == "" || !(bool)Host.Settings["ConjuntoSozinho"] ? new List<string>() : Config.Layers.Where(l => (string)Host.Settings["Programa" + l] != "" && Foreground.Fits(program, "", (string)Host.Settings["Programa" + l], "")).ToList();
    }

    KeyUse Rival(string key) { return KeyUses.All(Host).FirstOrDefault(u => u.Key == key && (u.Set == Config.AllLayers || plannedSet == Config.AllLayers || u.Set == plannedSet)); }

    void MacroPage(Script s, string key, KeyUse rival, List<string> sets)
    {
        var a = s.About; var m = s.Macro;
        page.Add(new Txt(s.GameBuild, Theme.Small, Theme.Dim), 4);
        page.Add(new Txt(s.Mechanism));
        Action<string, string> part = (title, text) => { if (!string.IsNullOrEmpty(text)) { page.Group(title); page.Add(new Txt(text), 4); } };
        part(T.WhenToUse, a.When); part(T.WhatNot, a.Not); part(T.Needs, a.Needs);
        page.Group(T.StepsTitle);
        var steps = T.ScriptSteps(s);
        page.Add(new StepList(steps.Take(40).ToArray()), 4);
        if (steps.Length > 40) page.Add(new Txt(T.MoreSteps(steps.Length - 40), Theme.Small, Theme.Dim));
        page.Group(T.WhenAdding);
        string used = withKey ? key : Config.None;
        if (key != Config.None)
        {
            var pick = new Choice(T.ShortcutField, 200, new[] { T.UseThis(key), T.WithoutShortcut }, i => BeginInvoke((Action)(() => { withKey = i == 0; ShowDetail(); }))); pick.Show(withKey ? 0 : 1);
            page.Add(new Line_(T.ShortcutField, pick, 76, "", rival == null ? null : T.AlreadyUsed(key, T.AreaName(rival.Area), rival.For)), 4);
        }
        if (sets.Count > 0)
        {
            var pick = new Choice(T.Set, 200, new[] { T.AllSets }.Concat(sets.Select(l => T.SetOf(l, (string)Host.Settings["Programa" + l]))), i => BeginInvoke((Action)(() => { plannedSet = i == 0 ? Config.AllLayers : sets[i - 1]; ShowDetail(); }))); pick.Show(sets.IndexOf(plannedSet) + 1);
            page.Add(new Line_(T.Set, pick, 76));
        }
        bool live = m.Tipo == Config.Sequence && m.Gatilho == Config.None && m.Modo != Config.Toggle;
        page.Add(new StepList(new[] { T.MacroEnters(used, live, plannedSet == Config.AllLayers ? null : plannedSet) }.Concat(T.MacroUse(m, used)).ToArray()));
        if (Catalog.Types(m)) page.Add(new Txt(a.For == "game" ? T.TypesGame : T.TypesProgram, null, Theme.Wait));
        string notes = (plannedSet == Config.AllLayers ? T.EverywhereNote : "") + (key.StartsWith("Mouse lateral") ? " " + T.SideNote : "") + (a.Process == "" ? "" : " " + T.InProgram(a.Process));
        if (notes != "") page.Add(new Txt(notes.Trim(), Theme.Small, Theme.Dim));
        page.Group(T.NotTested);
        page.Add(new Txt(((s.Confidence == null ? "" : T.SureMacro[s.Confidence] + " ") + a.Untested).Trim(), null, Theme.Wait), 4);
        if (a.Rule != null || a.For == "game")
        {
            page.Group(a.For == "game" ? T.GameRule : T.ProgramRule);
            page.Add(new Txt(a.Rule == null ? T.NoRule : T.Verdicts[a.Verdict] + " " + a.Rule, null, Theme.Wait), 4);
            if (a.Rule != null) Link(a.RuleUrl, a.RuleRead);
        }
        page.Begin(new Fold("fontes", T.Sources));
        foreach (var f in a.Sources) { page.Add(new Txt(f[1])); Link(f[0], f[2]); }
        page.End();
    }

    // abre só no clique, e só https: o endereço veio de fora
    void Link(string url, string read)
    {
        var b = new Btn(T.OpenPage(Fit(new Uri(url).Host, Theme.Body, Theme.S(200))), Look.Quiet, () =>
        {
            if (!Catalog.Https(url)) return;
            try { OpenUrl(url); } catch (Exception e) { Window.Show(Tone.Error, T.Failed(T.OpenFailed, e.Message)); }
        }) { Ink = Theme.Signal, AccessibleDescription = url };
        Tip.Set(b, url);
        page.Add(b, 4); page.Add(new Txt(T.ReadAt(read), Theme.Small, Theme.Dim), 4);
    }

    // entra em Macros como a pessoa viu em "Ao adicionar"
    void AddMacro(Script s)
    {
        if (!s.Compatible) return;
        var x = Files.FromJson<MacroModel>(Files.ToJson(s.Macro));
        if (!withKey) x.Ligar = Config.None;
        x.Camada = plannedSet;
        var m = Host.Insert(x);
        planned = null; // na próxima vez o atalho já está em uso
        desk.Mark(s, i => { i.Usos++; i.UsadoEm = DateTime.UtcNow.ToString("o"); });
        Window.GoTo(new KeyUse { Area = Area.Macros, Owner = m, Field = "Ligar" });
        Window.Show(Tone.Info, T.MacroAdded((string)m["Nome"], x.Ligar, Host.Enabled(m)));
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
        return Common(s).Concat(desk.State.SemPergunta ? new ToolStripItem[] { new ToolStripSeparator(), Menus.Item(T.AskAgain, () => { desk.State.SemPergunta = false; desk.SaveState(); Fill(); }) } : new ToolStripItem[0]).ToArray();
    }

    ToolStripItem[] Common(Script s)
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
        foreach (var c_ in new Control[] { search, target, kind, filters }) { c_.Location = new Point(x, y); x = c_.Right + Theme.S(8); }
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
    public override bool Copy() { if (Selected == null) return false; if (Selected.Macro != null) AddMacro(Selected); else Duplicate(Selected); return true; }

    // ---- teste ----

    public override IEnumerable<string> Views { get { return desk.Items().Select(s => s.Id).Concat(new[] { "?", "~" }).ToList(); } }
    public override void View(string name)
    {
        Every(); held = null;
        search.Box.Text = name == "?" ? "nada disso existe" : "";
        if (name == "?") return;
        if (name == "~") { Fill(); ShowTimeline(Selected); return; }
        var s = desk.Items().First(x => x.Id == name);
        chosenKey = held = KeyOf(s); desk.State.Armas[held] = name; Fill();
    }
}
