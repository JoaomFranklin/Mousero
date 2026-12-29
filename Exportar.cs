using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// O arquivo .mousero: macros e perfis de Movimentos em JSON. Só dados: nada de programa, título de janela, caminho ou opção.
static class Bundle
{
    public class Item
    {
        public string Name = "", Problem; // Problem: por que não pode ir nem entrar; null = pode
        public MacroModel Macro;          // um dos dois; no que não pôde ser lido, nenhum
        public Profile Moves;
        public bool On;
    }

    public const string Ending = ".mousero", Format = "mousero";
    public const int Version = 1, MaxChars = 8000000, MaxItems = 1000;

    // ---- sair ----

    public static List<Item> Of(MacroHost host)
    {
        var all = new List<Item>();
        foreach (var m in host.Rows.OrderBy(m => (int)m["id"]))
        {
            var x = MacroModel.From(m);
            if (x.Nome.Length > 60) x.Nome = x.Nome.Substring(0, 60).TrimEnd(); // cópia de cópia passa do limite
            all.Add(new Item { Name = x.Nome, Macro = x, Problem = Check(x) });
        }
        foreach (var n in host.Aim.Names())
            try { all.Add(new Item { Name = n, Moves = Mine(host.Aim.TextOf(n), n) }); }
            catch (Exception e) { Log.Write("exportar " + n + ": " + e.Message); all.Add(new Item { Name = n, Problem = T.Unreadable }); }
        return all;
    }

    // com um modelo do catálogo ligado por cima, vai o perfil da pessoa, como era antes dele
    static Profile Mine(string text, string name)
    {
        var p = Files.FromJson<Profile>(text);
        if (p.Antes != null) p = Files.FromJson<Profile>(p.Antes);
        p.Nome = name;
        return p.Normalize().Own();
    }

    // lê de volta antes de entregar: um arquivo que não abriria depois não serve de cópia
    public static string Write(ICollection<Item> items)
    {
        var text = Files.ToJson(new Dictionary<string, object> { { "Formato", Format }, { "Versao", Version }, { "Macros", items.Where(i => i.Macro != null).Select(i => i.Macro).ToList() }, { "Movimentos", items.Where(i => i.Moves != null).Select(i => i.Moves).ToList() } });
        var bad = Read(text).FirstOrDefault(i => i.Problem != null);
        if (bad != null) throw new InvalidDataException(bad.Name + ": " + bad.Problem);
        return text;
    }

    // ---- entrar ----

    public static List<Item> Open(string path)
    {
        if (new FileInfo(path).Length > MaxChars * 2L) throw new InvalidDataException(T.FileTooBig);
        return Read(File.ReadAllText(path));
    }

    // Veio de fora: nada é presumido. O arquivo inteiro só é recusado quando nem dá para separar os itens; daí em diante, um item ruim não derruba os outros.
    public static List<Item> Read(string text)
    {
        if (text.Length > MaxChars) throw new InvalidDataException(T.FileTooBig);
        object all;
        // sem TypeResolver, o arquivo não escolhe tipo nenhum (com "__type" ele é recusado): só saem listas, dicionários, textos e números
        try { all = new JavaScriptSerializer { MaxJsonLength = MaxChars, RecursionLimit = 20 }.DeserializeObject(huge.Replace(text, m => m.Value[0] == '"' ? m.Value : "null")); }
        catch (Exception e) { Log.Write("importar: " + e.GetType().Name); throw new InvalidDataException(T.NotOurs); }
        var root = all as Dictionary<string, object>;
        if (root == null || !Format.Equals(Get(root, "Formato")) || !(Get(root, "Versao") is int) || (int)Get(root, "Versao") < 1) throw new InvalidDataException(T.NotOurs);
        if ((int)Get(root, "Versao") > Version) throw new InvalidDataException(T.FromNewer);
        object[] macros = List(root, "Macros"), moves = List(root, "Movimentos");
        if (macros.Length + moves.Length == 0) throw new InvalidDataException(T.NothingInside);
        if (macros.Length + moves.Length > MaxItems) throw new InvalidDataException(T.TooManyItems(MaxItems));
        return macros.Select((o, i) => One(o, T.MacroNumber(i + 1), Macro)).Concat(moves.Select((o, i) => One(o, T.ProfileNumber(i + 1), Moves))).ToList();
    }

    // Um número que não cabe em lugar nenhum faria o leitor do Windows recusar o arquivo inteiro: vira nulo, e só o item dele cai. Texto entre aspas passa igual.
    static readonly Regex huge = new Regex(@"""(?>[^""\\]+|\\[\s\S])*""?|-?(?:\d{300,}(?:\.\d+)?(?:[eE][+-]?\d+)?|\d{1,299}(?:\.\d{1,299})?[eE]\+?\d{3,})", RegexOptions.CultureInvariant);

    static object Get(Dictionary<string, object> d, string key) { object v; d.TryGetValue(key, out v); return v; }

    static object[] List(Dictionary<string, object> root, string key)
    {
        if (!root.ContainsKey(key)) return new object[0];
        var list = root[key] as object[];
        if (list == null) throw new InvalidDataException(T.NotOurs);
        return list;
    }

    static Item One(object o, string number, Action<Item, Dictionary<string, object>> read)
    {
        var item = new Item { Name = number };
        var d = o as Dictionary<string, object>;
        if (d == null) { item.Problem = T.Unreadable; return item; }
        var name = Get(d, "Nome") as string;
        if (!string.IsNullOrWhiteSpace(name)) item.Name = Short(name, 60);
        try { read(item, d); }
        catch (InvalidDataException e) { item.Problem = e.Message; }
        catch (Exception e) { Log.Write("importar item: " + e.GetType().Name); item.Problem = T.Unreadable; }
        if (item.Problem != null) { item.Problem = Short(item.Problem, 160); item.Macro = null; item.Moves = null; }
        return item;
    }

    // texto de fora na tela: uma linha, de tamanho certo
    static string Short(string s, int max) { s = new string(s.Take(max + 1).Select(c => char.IsControl(c) ? ' ' : c).ToArray()); return s.Length > max ? s.Substring(0, max - 1) + "…" : s; }

    static void Macro(Item item, Dictionary<string, object> d)
    {
        var x = new MacroModel();
        Fill(x, d);
        if (d.ContainsKey("Passos"))
        {
            var steps = d["Passos"] as object[];
            if (steps == null) throw new InvalidDataException(T.WrongField("Passos"));
            if (steps.Length > MacroModel.MaxSteps) throw new InvalidDataException(T.TooManySteps(steps.Length, MacroModel.MaxSteps));
            foreach (var o in steps)
            {
                var s = o as Dictionary<string, object>;
                if (s == null) throw new InvalidDataException(T.WrongField("Passos"));
                var p = new MacroModel.Passo();
                Fill(p, s);
                x.Passos.Add(p);
            }
        }
        item.Macro = x; item.Problem = Check(x);
    }

    // campo que falta fica no padrão; o que existe tem de ser do tipo certo; o que não se conhece é ignorado
    static void Fill(object to, Dictionary<string, object> d)
    {
        foreach (var f in to.GetType().GetFields().Where(f => !f.IsStatic && (f.FieldType == typeof(string) || f.FieldType == typeof(int)) && d.ContainsKey(f.Name)))
        {
            var v = d[f.Name];
            if (v == null || v.GetType() != f.FieldType) throw new InvalidDataException(T.WrongField(f.Name));
            f.SetValue(to, v);
        }
    }

    static string Check(MacroModel x)
    {
        if (x.Passos.Count > MacroModel.MaxSteps) return T.TooManySteps(x.Passos.Count, MacroModel.MaxSteps);
        if (x.Nome.Any(c => c == 0xFFFE || c == 0xFFFF)) return T.BadName; // o config.xml não aceitaria, e nada mais seria salvo
        int late = x.Passos.FindIndex(p => Math.Max(p.Segurar, p.Esperar) > MacroModel.MaxMs); // gravação longa: diz qual passo encurtar
        return late >= 0 ? T.StepTooLong(late + 1, MacroModel.MaxMs) : x.Problem();
    }

    static readonly Regex reserved = new Regex(@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(COM|LPT)[0-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static void Moves(Item item, Dictionary<string, object> d)
    {
        var p = Files.FromJson<Profile>(Files.ToJson(d)).Normalize().Own(); // Normalize tira barras e pontos do nome e limita os números
        if (reserved.IsMatch(p.Nome)) p.Nome = Cut(T.Profile + " " + p.Nome, 60); // nomes que o Windows guarda para aparelhos
        item.Moves = p; item.Name = p.Nome;
    }

    static string Cut(string s, int max) { return s.Length > max ? s.Substring(0, max).Trim(' ', '.') : s; }

    // ---- atalhos ----

    public static bool Direct(MacroModel x) { return x.Tipo == Config.Sequence && x.Gatilho == Config.None && x.Modo != Config.Toggle && x.Ligar != Config.None && x.Passos.Count > 0; }

    static IEnumerable<KeyUse> Uses(MacroModel x)
    {
        string tap = MacroHost.UsesTap(x.Tipo, x.Modo, x.Gatilho) ? x.Toque : Config.TapNormal;
        yield return new KeyUse { Key = x.Ligar, For = T.ForTurnOn(x.Nome), Area = Area.Macros, Owner = x, Field = "Ligar", Set = x.Camada, Tap = x.Tipo == Config.Sequence && x.Gatilho == Config.None ? tap : Config.TapNormal };
        if (x.Tipo == Config.Mouse) yield return new KeyUse { Key = x.Desligar, For = T.ForTurnOff(x.Nome), Area = Area.Macros, Owner = x, Field = "Desligar", Set = x.Camada };
        yield return new KeyUse { Key = x.Gatilho, For = T.ForStart(x.Nome), Area = Area.Macros, Owner = x, Field = "Gatilho", Set = x.Camada, Trigger = true, Tap = tap };
    }

    // com quem cada macro marcada disputa uma tecla: as de hoje e as que entram antes dela
    public static Dictionary<Item, string> Clashes(IEnumerable<KeyUse> now, IEnumerable<Item> items)
    {
        var all = now.ToList(); var found = new Dictionary<Item, string>();
        foreach (var i in items.Where(i => i.On && i.Macro != null && i.Macro.Ligar != Config.None))
        {
            var mine = Uses(i.Macro).ToList();
            var hit = mine.Select(u => new { Mine = u, Other = KeyUses.Rival(all, u) }).FirstOrDefault(p => p.Other != null);
            if (hit == null) all.AddRange(mine); else found[i] = T.UsedIn(hit.Mine.Key, T.AreaName(hit.Other.Area), hit.Other.For);
        }
        return found;
    }

    // Tudo desligado e um Desfazer só. Quem disputa tecla perde Ligar e Desligar; Começar com fica, porque sem ele a macro agiria de outro jeito.
    public static void Add(MacroHost host, IEnumerable<Item> items, bool withoutKeys)
    {
        var chosen = items.Where(i => i.On && i.Problem == null).ToList();
        var clash = Clashes(KeyUses.All(host), chosen);
        var macros = chosen.Where(i => i.Macro != null).ToList();
        foreach (var i in macros.Where(i => withoutKeys || clash.ContainsKey(i))) i.Macro.Ligar = i.Macro.Desligar = Config.None;
        var names = new List<string>(); Action back = null;
        try
        {
            foreach (var p in chosen.Where(i => i.Moves != null).Select(i => i.Moves))
            {
                if (host.Aim.Names().Contains(p.Nome, StringComparer.OrdinalIgnoreCase)) p.Nome = Cut(p.Nome, 50); // cabe o " (2)": cortado depois, o nome cairia em cima do perfil que já existe
                host.Aim.UseCatalog(p, null, false);
                names.Add(p.Nome);
            }
            if (macros.Count > 0) back = host.Insert(macros.Select(i => i.Macro).ToList());
        }
        finally // o disco pode falhar no meio: o que entrou também se desfaz
        {
            if (names.Count > 0 || back != null) Undo.Push(T.Imported(back == null ? 0 : macros.Count, names.Count), () => { if (back != null) back(); foreach (var n in names) host.Aim.Discard(n); });
        }
    }
}

// As duas janelas e os caminhos até elas
static class Transfer
{
    // trocáveis no teste; null = desistiu
    public static Func<IWin32Window, string> AskOpen = w => { using (var d = new OpenFileDialog { Filter = T.BundleFilter }) return d.ShowDialog(w) == DialogResult.OK ? d.FileName : null; };
    public static Func<IWin32Window, string, string> AskSave = (w, name) => { using (var d = new SaveFileDialog { Filter = T.BundleFilter, FileName = name, DefaultExt = Bundle.Ending }) return d.ShowDialog(w) == DialogResult.OK ? d.FileName : null; };

    // only: a macro que já vem marcada; null = tudo
    public static void Export(MainWindow w, DataRow only)
    {
        var items = Bundle.Of(w.Host);
        int at = only == null ? -1 : w.Host.Rows.OrderBy(m => (int)m["id"]).ToList().IndexOf(only);
        for (int i = 0; i < items.Count; i++) items[i].On = items[i].Problem == null && (only == null || i == at);
        using (var d = new BundleDialog(items, null, at)) if (d.ShowDialog(w) != DialogResult.OK) return;
        var chosen = items.Where(i => i.On).ToList();
        string name = chosen.Count == 1 ? new Profile { Nome = chosen[0].Name }.Normalize().Nome : "Mousero " + DateTime.Now.ToString("yyyy-MM-dd"), path = AskSave(w, name + Bundle.Ending);
        if (path == null) return;
        try { Files.WriteAtomic(path, Bundle.Write(chosen)); w.Show(Tone.Info, T.Exported(chosen.Count(i => i.Macro != null), chosen.Count(i => i.Moves != null))); }
        catch (Exception e) { w.Show(Tone.Error, T.Failed(T.ExportFailed, e.Message)); }
    }

    public static void Import(MainWindow w) { var path = AskOpen(w); if (path != null) Import(w, path); }

    public static void Import(MainWindow w, string path)
    {
        try
        {
            var items = Bundle.Open(path);
            foreach (var i in items) i.On = i.Problem == null;
            using (var d = new BundleDialog(items, KeyUses.All(w.Host), 0)) if (d.ShowDialog(w) == DialogResult.OK) Bundle.Add(w.Host, items, d.WithoutKeys);
        }
        catch (Exception e) { w.Show(Tone.Error, T.Failed(T.ImportFailed, e.Message)); }
    }

    // um arquivo .mousero solto em cima da janela
    public static string Dropped(IDataObject data)
    {
        var all = data.GetData(DataFormats.FileDrop) as string[];
        return all != null && all.Length == 1 && all[0].EndsWith(Bundle.Ending, StringComparison.OrdinalIgnoreCase) && !Application.OpenForms.Cast<Form>().Any(f => f.Modal) ? all[0] : null;
    }

    public static void Accept(MainWindow w)
    {
        w.AllowDrop = true;
        w.DragEnter += (s, e) => e.Effect = Dropped(e.Data) != null ? DragDropEffects.Copy : DragDropEffects.None;
        w.DragDrop += (s, e) => { var path = Dropped(e.Data); if (path != null) w.BeginInvoke((Action)(() => { w.Activate(); Import(w, path); })); }; // o Explorer espera a resposta: a janela abre depois
    }
}

// O que vai sair ou entrar, item por item, com o que cada um faz em palavras
class BundleDialog : Dialog
{
    readonly List<Bundle.Item> items;
    readonly List<KeyUse> now; // null = exportar
    readonly Txt intro, note;
    readonly Table table;
    readonly Stack detail = new Stack(12) { Frame = true };
    readonly Txt name, what, more, warn;
    readonly Toggle bare;
    readonly OptionLine bareLine;
    readonly Btn go, all;
    Dictionary<Bundle.Item, string> clash = new Dictionary<Bundle.Item, string>();
    readonly bool ready;

    public bool WithoutKeys { get { return bare.Checked; } }
    bool Importing { get { return now != null; } }

    public BundleDialog(List<Bundle.Item> items, List<KeyUse> now, int chosen) : base(now == null ? T.ExportTitle : T.ImportTitle, 720, 500)
    {
        this.items = items; this.now = now;
        Body.Visible = false;
        Controls.Add(intro = new Txt(Importing ? T.ImportIntro : T.ExportIntro, Theme.Small, Theme.Dim));
        table = new Table(T.BundleItems);
        table.Add("", 0, false, 54); table.Add(T.Name, 40); table.Add(T.KindColumn, 30, false, 0, items.Select(T.BundleKind).ToArray()); table.Add(T.Key, 20);
        if (Importing) table.Add(T.HowItEnters, 20, false, 0, T.Enters);
        table.FitKeys(3, items.Where(i => i.Macro != null).Select(i => i.Macro.Ligar));
        table.RowCount = items.Count;
        table.Paint_ = Cell;
        table.After = (g, row, col, r, on) => { if (col == 0) Toggle.Paint_(g, new Rectangle(r.X + Theme.S(11), r.Y + (r.Height - Theme.S(16)) / 2, Theme.S(32), Theme.S(16)), items[row].On, items[row].Problem == null, false); };
        table.CellMouseClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 0 && e.Button == MouseButtons.Left) Flip(e.RowIndex); };
        table.KeyDown += (s, e) => { if (e.KeyCode == Keys.Space && table.Chosen >= 0) { e.Handled = true; Flip(table.Chosen); } };
        table.SelectionChanged += (s, e) => { if (ready) Tell(); };
        Controls.Add(table);
        name = detail.Add(new Txt("", Theme.Group)); warn = detail.Add(new Txt("", null, Theme.Wait), 4); what = detail.Add(new Txt(""), 4); more = detail.Add(new Txt("", Theme.Small, Theme.Dim), 4);
        Controls.Add(detail);
        Controls.Add(note = new Txt("", null, Theme.Dim));
        bare = new Toggle(T.BareKeys, v => Refresh_());
        Controls.Add(bareLine = new OptionLine(T.BareKeys, T.BareKeysHelp, bare) { Visible = Importing });
        go = Button(Importing ? T.Import : T.Export, Look.Primary, () => End(DialogResult.OK));
        Button(T.Cancel, Look.Secondary, () => End(DialogResult.Cancel));
        all = Button(T.UnmarkAll, Look.Quiet, () => { bool on = !items.Any(i => i.On); foreach (var i in items) i.On = on && i.Problem == null; Refresh_(); });
        AcceptButton = go; ActiveControl = table;
        ready = true;
        table.Chosen = Math.Max(0, chosen);
        Refresh_();
    }

    // a macro que já vem marcada pode estar no fim da lista
    protected override void OnShown(EventArgs e) { base.OnShown(e); if (table.Chosen >= table.DisplayedRowCount(false)) table.FirstDisplayedScrollingRowIndex = table.Chosen; }

    void Flip(int row) { if (items[row].Problem != null) return; items[row].On = !items[row].On; Refresh_(); }

    string KeyOf(Bundle.Item i) { return i.Macro == null || Importing && (bare.Checked || clash.ContainsKey(i)) ? Config.None : i.Macro.Ligar; }
    bool Answers(Bundle.Item i) { return Importing && i.On && i.Macro != null && KeyOf(i) != Config.None && Bundle.Direct(i.Macro); }
    // ordem de T.Enters
    int Enters(Bundle.Item i) { return i.Problem != null ? 0 : !i.On ? 1 : i.Moves != null ? 2 : Answers(i) ? 3 : KeyOf(i) == Config.None ? 4 : 5; }

    Table.Cell Cell(int row, int col)
    {
        var i = items[row];
        if (col == 0) return new Table.Cell();
        if (col == 1) return new Table.Cell { Text = i.Name, Color = i.Problem != null ? Theme.Error : i.On ? Theme.Text : Theme.Dim };
        if (col == 2) return new Table.Cell { Text = T.BundleKind(i), Color = Theme.Dim };
        if (col == 3) return i.Macro == null ? new Table.Cell() : new Table.Cell { Keys = KeyOf(i) };
        int how = Enters(i);
        return new Table.Cell { Text = T.Enters[how], Color = how == 0 ? Theme.Error : how == 3 || how == 4 && clash.ContainsKey(i) ? Theme.Wait : Theme.Dim };
    }

    void Refresh_()
    {
        if (!ready) return;
        if (Importing) clash = Bundle.Clashes(now, items);
        for (int i = 0; i < items.Count; i++) // para o leitor de tela
        {
            table[0, i].Value = items[i].On ? T.Marked : T.Unmarked; table[1, i].Value = items[i].Name; table[2, i].Value = T.BundleKind(items[i]); table[3, i].Value = KeyOf(items[i]);
            if (Importing) table[4, i].Value = T.Enters[Enters(items[i])];
        }
        int on = items.Count(i => i.On), bad = items.Count(i => i.Problem != null), answers = items.Count(Answers), bareNow = bare.Checked ? 0 : clash.Count;
        go.Enabled = on > 0; go.Text = T.WithCount(Importing ? T.Import : T.Export, on);
        all.Text = on > 0 ? T.UnmarkAll : T.MarkAll;
        note.Text = Importing ? T.ImportNote(answers, bareNow, bad) : bad > 0 ? T.ExportNote(bad) : "";
        note.ForeColor = Theme.Wait;
        Tell(); table.Invalidate(); PerformLayout();
    }

    void Tell()
    {
        if (table.Chosen < 0) return;
        var i = items[table.Chosen]; string problem;
        name.Text = i.Name;
        warn.Text = i.Problem != null ? T.LeftOut(i.Problem, Importing) : Answers(i) ? T.AnswersNow(i.Macro.Ligar) : !bare.Checked && clash.TryGetValue(i, out problem) ? T.EntersBare(problem) : "";
        warn.ForeColor = i.Problem != null ? Theme.Error : Theme.Wait;
        what.Text = i.Problem != null ? "" : i.Macro != null ? T.Tells(i.Macro) : T.Tells(i.Moves);
        more.Text = i.Macro == null ? "" : T.TellsMore(i.Macro);
        foreach (var t in new[] { warn, what, more }) detail.Show(t, t.Text != "");
        detail.AutoScrollPosition = Point.Empty; detail.PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (!ready) return;
        int m = Theme.S(Theme.Margin), gap = Theme.S(10), w = ClientSize.Width - 2 * m, bottom = Foot.Top;
        intro.SetBounds(m, m, w, intro.HeightFor(w));
        if (Importing) { int room = Theme.S(bareLine.Room), h = bareLine.HeightFor(w); bottom -= h; bareLine.SetBounds(m - room, bottom - room, w + 2 * room, h + 2 * room); bottom -= gap; }
        note.Visible = note.Text != "";
        if (note.Visible) { int h = note.HeightFor(w); bottom -= h; note.SetBounds(m, bottom, w, h); bottom -= gap; }
        int tall = Theme.S(118), top = intro.Bottom + gap;
        detail.SetBounds(m, bottom - tall, w, tall);
        table.SetBounds(m, top, w, Math.Max(0, bottom - tall - gap - top));
    }
}
