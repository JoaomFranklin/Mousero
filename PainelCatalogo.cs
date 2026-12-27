using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Aba "Catálogo" da janela principal: procurar, ver, aplicar.
class CatalogPanel : TableLayoutPanel
{
    static readonly Dictionary<string, string> KindNames = new Dictionary<string, string> { { "recoil", "Anti-recuo" }, { "cycle", "Ciclo" }, { "burst", "Rajada" }, { "movement", "Movimento" }, { "crosshair", "Mira" }, { "hybrid", "Híbrido" }, { "cadence", "Cadência" } };
    static readonly Dictionary<string, string> ClassNames = new Dictionary<string, string> { { "any", "Qualquer" }, { "ar", "Fuzil" }, { "mg", "Metralhadora" }, { "smg", "Submetralhadora" }, { "pistol", "Pistola" }, { "sniper", "Sniper" }, { "shotgun", "Escopeta" } };
    static readonly Dictionary<string, string> ParamNames = new Dictionary<string, string> {
        { "lmbHold", "Clique segurado (ms)" }, { "t1", "Até a primeira troca (ms)" }, { "t3", "Entre as trocas (ms)" }, { "t5", "Da arma até a mira (ms)" }, { "cycle", "Ciclo completo (ms)" }, { "slotA", "Troca para o espaço" }, { "slotB", "Volta para o espaço" },
        { "rescore", "Abre a mira de novo" }, { "shots", "Tiros" }, { "hold", "Clique segurado (ms)" }, { "gap", "Entre um e outro (ms)" }, { "intraGap", "Pausa (ms)" }, { "amplitude", "Força do movimento" },
        { "interval", "De um clique ao outro (ms)" }, { "trimDy", "Ajuste vertical por clique" }, { "jitterPct", "Variação do intervalo (%)" },
        { "arm", "Comprimento (px)" }, { "gapPx", "Vão central (px)" }, { "thickness", "Espessura (px)" }, { "color", "Cor" }, { "opacity", "Opacidade (%)" }, { "dx", "Desvio X (px)" }, { "dy", "Desvio Y (px)" }, { "enabled", "Ligada" } };
    const string All = "Todos", Calibrate = "Exige calibração", Fits = "Compatível", InUse = "Em uso", Favorites = "Favoritos";

    readonly Catalog catalog;
    readonly AimForm aim;
    readonly TextBox search = Box(190), url = Box(330), detail = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
    readonly ComboBox kind, weapon, filter, order;
    readonly DataGridView grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false, MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
    readonly Label status = new Label { AutoSize = true, Margin = new Padding(6, 10, 3, 3) }, empty = new Label { Text = "Nenhum script com esses filtros.", AutoSize = true, Margin = new Padding(6, 10, 3, 3), Visible = false };
    readonly Button apply, copy, test, update, back, pin, remove, favorite, works, fails, diagnose, sync;
    readonly System.Windows.Forms.Timer idle = new System.Windows.Forms.Timer { Interval = 3000 };
    List<Profile> applied = new List<Profile>();
    Action queued;                     // pedido feito com o jogo em uso
    bool loading, syncing, dirty = true;

    // trocável no teste
    Func<bool> inGame;

    public CatalogPanel(string folder, AimForm aim)
    {
        this.aim = aim;
        inGame = () => aim.InGame;
        catalog = new Catalog(folder, Catalog.EmbeddedSeed());
        kind = Choice(130, new[] { "Todos os tipos" }.Concat(KindNames.Values)); weapon = Choice(140, new[] { "Todas as classes" }.Concat(ClassNames.Values));
        filter = Choice(150, new[] { All, Calibrate, Fits, InUse, Favorites }); order = Choice(130, new[] { "Relevância", "Recentes", "Atualizados", "Mais usados" });
        apply = Btn("Aplicar", Apply); test = Btn("Testar sem injetar", () => { if (Selected != null) detail.Text = Catalog.DryRun(Selected); });
        copy = Btn("Criar cópia editável", Fork); update = Btn("Atualizar", () => Update(Selected)); back = Btn("Voltar versão", Rollback); pin = Btn("Fixar versão", Pin);
        remove = Btn("Remover", RemoveItem); favorite = Btn("Favorito", () => Mark(s => s.Favorito = !s.Favorito)); works = Btn("Funciona comigo", () => Mark(s => s.Voto = s.Voto == 1 ? 0 : 1));
        fails = Btn("Não funciona", () => Mark(s => s.Voto = s.Voto == -1 ? 0 : -1)); diagnose = Btn("Diagnóstico", Diagnose); sync = Btn("Sincronizar", () => StartSync(true));

        foreach (var c in new[] { "Script|150", "Tipo|75", "Classe|95", "Calibrar|60", "Verificado|75", "Situação|120" })
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = c.Split('|')[0], FillWeight = int.Parse(c.Split('|')[1]), SortMode = DataGridViewColumnSortMode.NotSortable });
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(detail); right.Controls.Add(Bar(apply, test, copy, update, back, pin, remove, favorite, works, fails, diagnose));
        var middle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56)); middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        middle.Controls.Add(grid, 0, 0); middle.Controls.Add(right, 1, 0);
        ColumnCount = 1; RowCount = 4; Padding = new Padding(8);
        RowStyles.Add(new RowStyle(SizeType.AutoSize)); RowStyles.Add(new RowStyle(SizeType.Percent, 100)); RowStyles.Add(new RowStyle(SizeType.AutoSize)); RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(Bar(Caption("Buscar"), search, kind, weapon, filter, Caption("Ordem"), order, empty));
        Controls.Add(middle);
        Controls.Add(Bar(Caption("Catálogo na internet (opcional)"), url, sync));
        Controls.Add(status);
        search.AccessibleName = "Buscar script"; url.AccessibleName = "Endereço do catálogo na internet"; url.Text = catalog.State.Url;

        search.TextChanged += (s, e) => Fill(); 
        foreach (var c in new[] { kind, weapon, filter, order }) c.SelectedIndexChanged += (s, e) => Fill();
        grid.SelectionChanged += (s, e) => { if (!loading) ShowDetail(); };
        grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && apply.Enabled) Apply(); };
        aim.ProfilesChanged += () => { dirty = true; if (Visible) Reload(); };
        idle.Tick += (s, e) => Idle();
        idle.Start();
        HandleCreated += (s, e) => { if (catalog.State.Url != "" && !catalog.Fresh) StartSync(false); }; // sem endereço, nenhuma requisição
        Say(catalog.Items().Count + " scripts. Escolha um e clique em Aplicar.");
    }

    protected override void Dispose(bool disposing) { if (disposing) idle.Dispose(); base.Dispose(disposing); }

    static TextBox Box(int width) { return new TextBox { Width = width, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3, 7, 3, 3) }; }
    static Label Caption(string text) { return new Label { Text = text, AutoSize = true, Margin = new Padding(6, 10, 0, 0) }; }
    static FlowLayoutPanel Bar(params Control[] items) { var p = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty }; p.Controls.AddRange(items); return p; }

    static ComboBox Choice(int width, IEnumerable<string> items)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = width, Margin = new Padding(3, 6, 3, 3) };
        c.Items.AddRange(items.ToArray());
        c.SelectedIndex = 0;
        return c;
    }

    Button Btn(string text, Action click)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2) };
        b.Click += (s, e) => Guarded(click);
        return b;
    }

    void Guarded(Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Write("catálogo: " + e); Say("Não consegui: " + e.Message); }
    }

    void Say(string text) { status.Text = text; }

    // ---- lista ----

    Script Selected { get { return grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as Script : null; } }
    Profile ProfileOf(string id) { return applied.FirstOrDefault(p => p.Fonte.Split('@')[0] == id && p.Nome == aim.Current.Nome) ?? applied.FirstOrDefault(p => p.Fonte.Split('@')[0] == id); }
    static Version VersionOf(Profile p) { Version v; var part = p.Fonte.Split('@'); return part.Length == 2 && Version.TryParse(part[1], out v) ? v : new Version(0, 0, 0); }
    bool CanUpdate(Script s) { var p = ProfileOf(s.Id); return p != null && s.Compatible && s.Version > VersionOf(p); }

    public void Open() { if (dirty) Reload(); search.Focus(); }

    void Reload() { applied = aim.FromCatalog(); dirty = false; Fill(); }

    static string Plain(string s)
    {
        return new string(s.Normalize(NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
    }

    // 3 no nome, 2 na arma, 1 no resto; 0 = não combina. Cada palavra precisa aparecer.
    static int Score(Script s, string text)
    {
        int total = 0;
        foreach (var w in Plain(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int here = Plain(s.Name).Contains(w) ? 3 : s.Weapons.Any(a => Plain(a).Contains(w)) ? 2 : Plain(s.Mechanism + " " + s.Notes + " " + KindNames[s.Kind] + " " + ClassNames[s.Class]).Contains(w) ? 1 : 0;
            if (here == 0) return 0;
            total += here;
        }
        return Math.Max(1, total);
    }

    string Situation(Script s)
    {
        var p = ProfileOf(s.Id);
        var state = catalog.Of(s.Id);
        var parts = new List<string>();
        if (!s.Compatible) parts.Add("incompatível");
        if (p != null) parts.Add(Catalog.Broken(p) ? "corrompido" : p.Nome == aim.Current.Nome ? "ATIVO" : "em uso");
        if (CanUpdate(s)) parts.Add("atualização");
        else if (p == null && s.Remote && s.Compatible) parts.Add("novo");
        if (state.Fixado) parts.Add("fixo");
        return string.Join(", ", parts);
    }

    void Fill()
    {
        if (loading) return;
        string keep = Selected == null ? null : Selected.Id;
        string k = KindNames.FirstOrDefault(x => x.Value == kind.Text).Key, w = ClassNames.FirstOrDefault(x => x.Value == weapon.Text).Key;
        var found = catalog.Items().Select(s => new { S = s, Rank = Score(s, search.Text), State = catalog.Of(s.Id) })
            .Where(x => x.Rank > 0 && (k == null || x.S.Kind == k) && (w == null || x.S.Class == w))
            .Where(x => filter.Text == All || filter.Text == Calibrate && x.S.NeedsCalibration || filter.Text == Fits && x.S.Compatible || filter.Text == InUse && ProfileOf(x.S.Id) != null || filter.Text == Favorites && x.State.Favorito);
        var sorted = (order.SelectedIndex == 1 ? found.OrderByDescending(x => x.State.UsadoEm ?? "") : order.SelectedIndex == 2 ? found.OrderByDescending(x => x.S.VerifiedAt, StringComparer.Ordinal)
            : order.SelectedIndex == 3 ? found.OrderByDescending(x => x.State.Usos) : found.OrderByDescending(x => x.Rank).ThenByDescending(x => x.State.Favorito)).ThenBy(x => x.S.Name).ToList();
        loading = true;
        grid.Rows.Clear();
        foreach (var x in sorted)
        {
            int i = grid.Rows.Add((x.State.Favorito ? "★ " : "") + x.S.Name, KindNames[x.S.Kind], ClassNames[x.S.Class], x.S.NeedsCalibration ? "sim" : "não", x.S.VerifiedAt, Situation(x.S));
            grid.Rows[i].Tag = x.S;
            if (!x.S.Compatible || Situation(x.S).StartsWith("corrompido")) grid.Rows[i].DefaultCellStyle.ForeColor = Matrix.Alert;
            if (x.S.Id == keep) { grid.ClearSelection(); grid.Rows[i].Selected = true; grid.CurrentCell = grid.Rows[i].Cells[0]; }
        }
        loading = false;
        empty.Visible = sorted.Count == 0;
        ShowDetail();
    }

    void ShowDetail()
    {
        var s = Selected;
        foreach (var b in new[] { apply, test, copy, update, back, pin, remove, favorite, works, fails, diagnose }) b.Enabled = s != null;
        if (s == null) { detail.Text = ""; return; }
        var p = ProfileOf(s.Id);
        var state = catalog.Of(s.Id);
        apply.Enabled = copy.Enabled = s.Compatible;
        update.Enabled = CanUpdate(s); pin.Enabled = remove.Enabled = p != null; back.Enabled = p != null && catalog.Previous(s.Id, VersionOf(p)) != null;
        pin.Text = state.Fixado ? "Soltar versão" : "Fixar versão"; favorite.Text = state.Favorito ? "Tirar favorito" : "Favorito";
        foreach (var b in new[] { apply, copy, update, back, pin, remove }) b.Visible = b.Enabled; // desligado, o texto sumiria no fundo preto
        works.Text = (state.Voto == 1 ? "✓ " : "") + "Funciona comigo"; fails.Text = (state.Voto == -1 ? "✓ " : "") + "Não funciona";

        var t = new StringBuilder();
        Action<string> line = x => t.Append(x).Append("\r\n");
        line(s.Name + "  " + s.Version);
        line(KindNames[s.Kind] + " | " + ClassNames[s.Class] + " | " + (s.Weapons[0] == "*" ? "qualquer arma" : string.Join(", ", s.Weapons)));
        if (!s.Compatible) line("\r\nINCOMPATÍVEL: precisa do motor " + s.MinEngine + "; este é o " + Catalog.Engine + ".");
        if (p != null && Catalog.Broken(p)) line("\r\nCORROMPIDO: o perfil foi alterado fora do programa. Clique em Aplicar para refazer.");
        line("\r\n" + s.Mechanism);
        line("Como usar: " + Usage(s));
        if (p != null) line("Perfil: " + p.Nome + " (" + VersionOf(p) + ")");
        if (s.NeedsCalibration) line(s.Kind == "cadence" ? "Exige calibração: aplique e use Medir cadência, na janela Mira." : "Exige calibração: crie uma cópia editável e ajuste os tempos.");
        line("");
        foreach (var k in ParamNames.Keys.Where(s.Has)) line(ParamNames[k].PadRight(28, '.') + " " + (s.Params[k] is bool ? s.Yes(k) ? "sim" : "não" : Convert.ToString(s.Params[k])));
        if (s.Has("keys")) foreach (Dictionary<string, object> k in (System.Collections.IList)s.Params["keys"]) line(("Tecla " + k["k"]).PadRight(28, '.') + " em " + k["atMs"] + " ms, por " + k["holdMs"] + " ms");
        line("\r\nNotas: " + s.Notes);
        line("Verificado em " + s.VerifiedAt + ", segundo o autor (" + s.Author + ", " + s.License + ")");
        line("Usos: " + state.Usos);
        line("\r\nMudanças:");
        foreach (var c in s.Changelog) line("  " + c);
        detail.Text = t.ToString();
    }

    string Usage(Script s)
    {
        var p = Catalog.Build(s, null);
        string key = aim.KeyFor(p);
        if (key == Config.None) return "defina o atalho na janela Mira.";
        if (Catalog.UsesCycle(p)) return key + " liga o ciclo no jogo; depois " + (p.CicloSemMira ? "atire com o botão esquerdo." : "segure o direito e atire com o esquerdo.");
        if (s.Kind == "crosshair") return key + " liga e desliga a mira na tela.";
        return p.Modo == PlayMode.Segurar ? key + " arma no jogo; depois segure o botão esquerdo." : p.Modo == PlayMode.Automatico ? key + " começa e " + key + " para." : key + " dispara a sequência uma vez.";
    }

    // ---- ações ----

    void Mark(Action<ItemState> change) { if (Selected == null) return; change(catalog.Of(Selected.Id)); catalog.SaveState(); Fill(); }

    void When(string what, Action action) // nunca mexe no perfil no meio da partida
    {
        if (!inGame()) { action(); return; }
        queued = action;
        Say(what + ": o jogo está em uso. Faço assim que você sair dele.");
    }

    void Apply()
    {
        var s = Selected;
        if (s != null && s.Compatible) When("Aplicar", () => ApplyNow(s));
    }

    void ApplyNow(Script s)
    {
        applied = aim.FromCatalog();
        var p = ProfileOf(s.Id);
        var state = catalog.Of(s.Id);
        if (p == null || Catalog.Broken(p)) aim.UseCatalog(Catalog.Build(s, p ?? aim.Current), p == null ? null : p.Nome, true);
        else aim.SelectProfile(p.Nome); // já aplicado: só passa a ser o ativo, na versão em que está
        state.Usos++; state.UsadoEm = DateTime.UtcNow.ToString("o");
        catalog.Remember(s); // guardado aqui porque o catálogo remoto pode trazer só a versão nova
        catalog.SaveState();
        Reload();
        Say(s.Name + " aplicado. " + Usage(s));
    }

    void Fork()
    {
        var s = Selected;
        if (s == null || !s.Compatible) return;
        When("Criar cópia", () =>
        {
            var p = Catalog.Build(s, aim.Current);
            p.Nome += " (meu)"; p.Fonte = p.Selo = null;
            aim.UseCatalog(p, null, true);
            Say("Cópia criada: " + aim.Current.Nome + ". Ajuste na janela Mira; ela não recebe atualizações.");
        });
    }

    void Replace(Script s, Profile p) { aim.UseCatalog(Catalog.Build(s, p), p.Nome, false); Reload(); }

    void Update(Script s)
    {
        if (s == null || !CanUpdate(s)) return;
        When("Atualizar", () =>
        {
            var p = ProfileOf(s.Id);
            if (p == null) return;
            catalog.Of(s.Id).Fixado = false;
            Upgrade(s, p);
        });
    }

    void Upgrade(Script s, Profile p)
    {
        Replace(s, p);
        catalog.Remember(s);
        catalog.SaveState();
        Say(s.Name + " atualizado para " + s.Version + (s.Changelog.Count > 0 ? " (" + s.Changelog[0] + ")" : "") + ".");
    }

    void Rollback()
    {
        var s = Selected;
        var p = s == null ? null : ProfileOf(s.Id);
        var old = p == null ? null : catalog.Previous(s.Id, VersionOf(p));
        if (old == null) return;
        When("Voltar versão", () =>
        {
            Replace(old, p);
            catalog.Of(s.Id).Fixado = true; // senão a atualização automática desfaria
            catalog.SaveState();
            Fill();
            Say(s.Name + " voltou para " + old.Version + " e ficou fixo nela.");
        });
    }

    void Pin() { Mark(s => s.Fixado = !s.Fixado); }

    void RemoveItem()
    {
        var s = Selected;
        if (s == null) return;
        When("Remover", () =>
        {
            foreach (var p in aim.FromCatalog().Where(p => p.Fonte.Split('@')[0] == s.Id)) aim.DropCatalog(p.Nome);
            var state = catalog.Of(s.Id);
            state.Fixado = false; state.Anteriores.Clear();
            catalog.SaveState();
            Reload();
            Say(s.Name + " removido. Se era o perfil ativo, ele ficou como perfil seu.");
        });
    }

    void Diagnose()
    {
        var s = Selected;
        if (s == null) return;
        using (var d = new SaveFileDialog { Filter = "Diagnóstico|*.zip", FileName = "mousero-" + s.Id + ".zip" })
            if (d.ShowDialog(this) == DialogResult.OK) { WriteDiagnosis(s, d.FileName); Say("Diagnóstico salvo."); }
    }

    void WriteDiagnosis(Script s, string path)
    {
        string log = Log.Folder == null ? null : Path.Combine(Log.Folder, "mousero.log");
        using (var file = File.Create(path))
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
        {
            Action<string, string> add = (name, text) => { using (var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(text); };
            add("entry.json", Files.ToJson(s.Raw));
            add("estado.json", Files.ToJson(catalog.Of(s.Id)));
            add("linha-do-tempo.txt", Catalog.DryRun(s));
            add("versoes.txt", "Mousero " + typeof(Catalog).Assembly.GetName().Version + "\r\nMotor " + Catalog.Engine + "\r\n" + Environment.OSVersion);
            if (log != null && File.Exists(log)) add("mousero.log", File.ReadAllText(log));
        }
    }

    // ---- sincronização e atualização automática ----

    void StartSync(bool asked)
    {
        if (syncing) return;
        if (asked)
        {
            string problem = Catalog.UrlProblem(url.Text.Trim());
            if (problem != null) { Say(problem); return; }
            catalog.State.Url = url.Text.Trim();
            catalog.SaveState();
            catalog.Load();
            Reload();
            if (catalog.State.Url == "") { Say("Sem endereço: só os itens nativos."); return; }
            Say("Sincronizando...");
        }
        syncing = true; sync.Enabled = false;
        new Thread(() =>
        {
            string result;
            try { result = catalog.Sync(); } catch (Exception e) { Log.Write("catálogo: " + e); result = "Não consegui sincronizar: " + e.Message; }
            try { BeginInvoke((Action)(() => { syncing = false; sync.Enabled = true; catalog.SaveState(); Reload(); Say(result); })); }
            catch (InvalidOperationException) { } // o programa fechou no meio
        }) { IsBackground = true }.Start();
    }

    void Idle()
    {
        if (inGame()) return;
        var action = queued;
        queued = null;
        if (action != null) Guarded(action);
        if (syncing) return;
        if (catalog.State.Url == "") return; // sem catálogo remoto não há versão nova
        if (dirty) { applied = aim.FromCatalog(); dirty = false; }
        foreach (var s in catalog.Items().Where(s => s.Remote && CanUpdate(s) && !catalog.Of(s.Id).Fixado && !Catalog.Broken(ProfileOf(s.Id))).ToList())
            Guarded(() => Upgrade(s, ProfileOf(s.Id)));
    }
}
