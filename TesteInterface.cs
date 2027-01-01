using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// --test interface [pasta|- [escala]]: abre as cinco áreas em cada tamanho e escala e lista só as falhas. Com pasta, grava as imagens a 100%.
static class InterfaceTest
{
    static readonly Dictionary<string, List<string>> problems = new Dictionary<string, List<string>>();

    // o mesmo exemplo das imagens de referência
    static string Sample(string dir, bool empty)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "config.xml"), warning;
        var ds = Config.Load(path, out warning);
        if (empty) { ds.Tables["macro"].Clear(); Config.Save(ds, path); return path; }
        var first = ds.Tables["macro"].Rows[0];
        var swap = Config.AddMacro(ds, Config.Sequence, "Troca rápida"); swap["Ligar"] = "Ctrl+1";
        Config.AddStep(ds, swap["id"], "3", Config.Click, 25, 50); Config.AddStep(ds, swap["id"], "1", Config.Click, 25, 60); Config.AddStep(ds, swap["id"], "Mouse esquerdo", Config.Click, 30, 0);
        var reload = Config.AddMacro(ds, Config.Sequence, "Recarregar e trocar"); reload["Ligar"] = "F9"; Config.AddStep(ds, reload["id"], "R", Config.Click, 30, 100);
        var other = Config.AddMacro(ds, Config.Sequence, "Outra arma"); other["Ligar"] = "Ctrl+2"; other["Camada"] = "2"; Config.AddStep(ds, other["id"], "2", Config.Click, 30, 100);
        var phases = Config.AddMacro(ds, Config.Sequence, "Três momentos"); phases["Ligar"] = "F10"; phases["Modo"] = Config.ByPhase; Config.AddStep(ds, phases["id"], "Shift", Config.Down, 30, 100); Config.AddStep(ds, phases["id"], "Mouse esquerdo", Config.Click, 30, 100)["Fase"] = Config.PhaseHold; Config.AddStep(ds, phases["id"], "Shift", Config.Up, 30, 0)["Fase"] = Config.PhaseUp;
        var twice = Config.AddMacro(ds, Config.Sequence, "Dois toques"); twice["Toque"] = Config.TapDouble; twice["Vezes"] = 12; Config.AddStep(ds, twice["id"], "R", Config.Click, 30, 100);
        Config.Save(ds, path);
        var p = new Profile { Nome = "Fuzil", Disparo = FireMode.Cadencia, MiraLigada = true, MiraEstilo = CrosshairStyle.Cruz, MiraEspessura = 2, MiraCorHex = "#00FF41" };
        double[] xs = { 0, 0.4, 1.2, 1.6, 1.8, 1.1, -0.6, -2.6, -4, -4.8, -3.8, -1.2, 2, 5.6, 7.8, 7.4, 5, 1, -4.7 };
        for (int i = 0; i < xs.Length; i++) p.Traco.Add(new KeyPoint { T = i * 100, X = xs[i] * 10, Y = 46 * 10 * Math.Pow(i / 18.0, 0.62) });
        new ProfileStore(Path.Combine(dir, "profiles")).Save(p);
        var s = new AimSettings(); s.DefaultKeys(new[] { "F6", "F7" }); s.PerfilAtivo = "Fuzil"; s.HudVisivel = false;
        Files.WriteAtomic(Path.Combine(dir, "mira.json"), Files.ToJson(s.Normalize()));
        return path;
    }

    static void Settle() { for (int i = 0; i < 3; i++) Application.DoEvents(); }

    // larguras de referência e as que ficam entre elas, com as viradas de coluna (1000) dos dois lados
    static readonly Size[] sizes = { new Size(900, 600), new Size(1180, 760), new Size(1280, 720), new Size(1366, 768), new Size(1920, 1080) },
        between = { new Size(930, 611), new Size(961, 640), new Size(997, 653), new Size(1002, 669), new Size(1017, 683), new Size(1060, 705), new Size(1100, 737), new Size(1440, 877), new Size(1600, 900) };

    public static void Run(string dir, string images, int only)
    {
        Native.Isolated = true;
        System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; // o teste cede a vez a quem está usando o computador
        Native.DpiAware();
        Application.EnableVisualStyles();
        foreach (float scale in only > 0 ? new[] { only / 100f } : new[] { 1f, 1.25f, 1.5f, 2f })
        {
            MainWindow.TestScale = scale;
            string end = " a " + scale * 100 + "%", folder = images == null || images == "-" || scale != 1 && only == 0 ? null : images;
            var path = Sample(Path.Combine(dir, "ui" + scale), false);
            using (var w = new MainWindow(path))
            {
                w.MaximumSize = new Size(8000, 8000);
                w.StartPosition = FormStartPosition.Manual; w.Location = new Point(-30000, 0); w.ShowInTaskbar = false; // fora da tela, sem tirar o foco de ninguém
                w.Show(); Settle();
                foreach (var size in sizes.Concat(between))
                {
                    w.Size = new Size(Theme.S(size.Width), Theme.S(size.Height)); Settle();
                    foreach (Area a in Enum.GetValues(typeof(Area)))
                    {
                        w.Go(a); Settle();
                        var views = w.AreaOf(a).Views.ToList();
                        if (a == Area.Catalog && size.Width != 900 && size.Width != 1180) views = views.Where((v, i) => i == 0 || i >= views.Count - 2).ToList(); // o detalhe muda de largura só em 1000
                        foreach (var v in views)
                        {
                            w.AreaOf(a).View(v); Settle();
                            Check(w, a + "/" + v + " " + size.Width + end);
                            if (folder != null && size.Width < 1900 && sizes.Contains(size)) Shot(w, Path.Combine(folder, a + "-" + new string(v.Where(char.IsLetterOrDigit).ToArray()) + (v.EndsWith("+") ? "-mais" : v == "?" ? "vazio" : v == "~" ? "sequencia" : "") + (size.Width == 900 ? "-minimo" : "") + ".png"));
                        }
                    }
                }
                // com um modelo ligado, a faixa de cima ganha um botão e o detalhe, um aviso
                w.Desk.Ask = text => true; w.Desk.Flip(w.Desk.Items().First(s => s.Id == "quick-scope-cheytac"));
                foreach (var size in sizes.Concat(between)) { w.Size = new Size(Theme.S(size.Width), Theme.S(size.Height)); w.Go(Area.Catalog); w.AreaOf(Area.Catalog).View("quick-scope-cheytac"); Look(w, "Catalogo-ligado-" + size.Width, end, size.Width < 1200 ? folder : null); }
                Popups(w, end, folder);
                LongNames(w, end, folder);
                w.Finish();
            }
        }
        foreach (var p in problems.OrderBy(p => p.Key)) Console.WriteLine(p.Key + " | " + p.Value[0] + (p.Value.Count > 1 ? " e mais " + (p.Value.Count - 1) : ""));
        Console.WriteLine(problems.Count + " falhas na interface");
        if (problems.Count > 0) throw new Exception("FALHOU: interface");
    }

    static void Look(Form f, string name, string end, string folder)
    {
        Settle(); Check(f, name + end);
        if (folder != null) Shot(f, Path.Combine(folder, name + ".png"));
    }

    static List<Bundle.Item> Marked(List<Bundle.Item> all) { foreach (var i in all) i.On = i.Problem == null; return all; }
    // já responde, repete tecla de hoje, clique repetido, com defeito, sequência comprida e perfil
    static string Foreign { get { return Files.ToJson(new Dictionary<string, object> { { "Formato", Bundle.Format }, { "Versao", 1 }, { "Macros", new[] {
        new MacroModel { Nome = "Colar e enviar", Ligar = "Ctrl+Num 5", Passos = Keys_("Ctrl", "V", "Enter") }, new MacroModel { Nome = "Recarregar", Ligar = "F9", Passos = Keys_("R") }, new MacroModel { Nome = "Clique rápido", Tipo = Config.Mouse, Ligar = "Num 8", Gatilho = "Mouse direito" },
        new MacroModel { Nome = "Estragada", Modo = "voar" }, new MacroModel { Nome = "Combo longo", Ligar = "Num 9", Gatilho = "Mouse lateral 1", Vezes = 3, Toque = Config.TapDouble, Passos = Keys_(Enumerable.Repeat("Seta direita", 120).ToArray()) } } },
        { "Movimentos", new[] { new Profile { Nome = "Fuzil leve", Disparo = FireMode.Cadencia, MiraLigada = true, Traco = new List<KeyPoint> { new KeyPoint(), new KeyPoint { T = 1800, Y = 90 } } } } } }); } }
    static List<MacroModel.Passo> Keys_(params string[] keys) { return keys.Select(k => new MacroModel.Passo { Tecla = k }).ToList(); }

    static void Popups(MainWindow w, string end, string folder)
    {
        w.Size = new Size(Theme.S(900), Theme.S(600));
        var some = Config.KeyMap.Keys.Where(k => k != "Esc").ToList();
        Field name;
        var forms = new Dictionary<string, Func<Form>> {
            { "Janela-conjuntos", () => new SetShortcuts(w.Host) }, { "Janela-conjuntos-sozinho", () => { w.Host.Settings["ConjuntoSozinho"] = true; w.Host.Settings["Programa1"] = "EXCEL"; w.Host.Settings["Titulo1"] = "Pasta1"; return new SetShortcuts(w.Host); } }, { "Janela-programa", () => new WhereDialog(w.Host) },
            { "Janela-tecla", () => new KeyDialog(T.TurnOn, Config.Shortcuts, "Ctrl+F6") }, { "Janela-tecla-lista", () => new KeyDialog(T.WhileHolding, some, "Mouse esquerdo") },
            { "Janela-cadencia", () => { var c = new CalibratorForm(w.Host.Aim, w.Host.Aim.Settings, () => { }, () => null); c.Fill(); return c; } },
            { "Janela-sensibilidade", () => { Windows_.Open = () => new List<Windows_.Item>(); var c = new SensForm(w.Host.Aim); c.Fill(null); return c; } },
            { "Janela-guia-1", () => SensForm.Sample(0) }, { "Janela-guia-2", () => SensForm.Sample(1) }, { "Janela-guia-3", () => SensForm.Sample(2) },
            { "Janela-envio", () => new SendDialog(SendTest.Sample()) }, { "Janela-envio-vazia", () => new SendDialog(new SendLog()) },
            { "Janela-nome", () => Dialog.ForName(T.RenameTitle, T.Name, "Troca rápida", T.Rename, out name) },
            { "Janela-pergunta", () => new ReplaceDialog(T.GameRules("Point Blank") + "\n\n" + T.ReplaceMine("Fuzil", "Quick switch com mira · Cheytac M200", false)) },
            { "Janela-exportar", () => new BundleDialog(Marked(Bundle.Of(w.Host)), null, 1) }, { "Janela-importar", () => new BundleDialog(Marked(Bundle.Read(Foreign)), KeyUses.All(w.Host), 0) },
            { "Janela-importar-defeito", () => new BundleDialog(Marked(Bundle.Read(Foreign)), KeyUses.All(w.Host), 3) }, { "Janela-importar-perfil", () => new BundleDialog(Marked(Bundle.Read(Foreign)), KeyUses.All(w.Host), 5) },
            { "Janela-conflito", () => Dialog.ForQuestion(T.ConflictTitle, T.Conflict("Fuzil", T.TheCycle, "Mouse esquerdo"), T.TurnOffOther) } };
        if (w.CanDonate) forms["Janela-apoio"] = () => new SupportForm(Support.Qr(), Support.Code(), null, true);
        foreach (var f in forms)
            using (var d = f.Value())
            {
                d.StartPosition = FormStartPosition.Manual; d.Location = w.Location; d.ShowInTaskbar = false; // como a janela principal: fora da tela e sem foco, nunca ShowDialog
                d.Show();
                if (f.Key.EndsWith("lista")) d.Controls.Cast<Control>().SelectMany(c => c.Controls.Cast<Control>()).OfType<Btn>().First(b => b.Text == T.FromList).PerformClick();
                Look(d, f.Key, end, folder);
                if (f.Key == "Janela-importar-perfil") { var t = All(d).OfType<Table>().Single(); if (t.GetRowDisplayRectangle(t.Chosen, true).Height < t.RowTemplate.Height) Bad("linha escolhida fora da vista", f.Key + end); }
                if (d is CalibratorForm) ((CalibratorForm)d).Shutdown();
            }

        var menus = new Dictionary<string, ContextMenuStrip> { { "Menu-macro", Menus.Make(((MacrosArea)w.AreaOf(Area.Macros)).Actions()) }, { "Menu-perfil", Menus.Make(((MovesArea)w.AreaOf(Area.Moves)).Actions()) },
            { "Menu-nova", Menus.Make(Menus.Item(T.Repeat, () => { }, null, true, T.RepeatHelp), Menus.Item(T.Sequence, () => { }, null, true, T.SequenceHelp)) } };
        foreach (var m in menus)
            using (m.Value)
            {
                m.Value.CreateControl(); m.Value.Size = m.Value.PreferredSize; m.Value.PerformLayout();
                foreach (var i in Painted(m.Value).Where(i => i.Text != null && (i.At.Width > i.Room.Width + 1 || i.At.Height > i.Room.Height + 1))) Bad("texto cortado: \"" + i.Text + "\" no menu", m.Key + end);
                if (folder != null) using (var b = new Bitmap(m.Value.Width, m.Value.Height)) { m.Value.DrawToBitmap(b, m.Value.ClientRectangle); b.Save(Path.Combine(folder, m.Key + ".png"), ImageFormat.Png); }
            }
    }

    // nome comprido encurta, mas não empurra nem cobre o resto
    static void LongNames(MainWindow w, string end, string folder)
    {
        string name = string.Join(" ", Enumerable.Repeat("Recarregar", 5));
        w.Host.Set(w.Host.Rows.First(m => (string)m["Tipo"] == Config.Sequence), "Nome", name);
        w.Host.Aim.RenameProfile(name);
        foreach (Area a in Enum.GetValues(typeof(Area)))
        {
            w.Go(a); w.AreaOf(a).Reload(); if (a == Area.Macros) w.AreaOf(a).View(name);
            w.Show(Tone.Warn, T.DirectSequence(name, "Ctrl+1"));
            Look(w, "Nomes-compridos-" + a, end, folder);
        }
    }

    // DrawToBitmap ignora o recorte (Region) dos controles: aqui se apaga o que a janela não mostra
    public static void Shot(Form w, string file)
    {
        using (var b = new Bitmap(w.Width, w.Height))
        {
            w.DrawToBitmap(b, new Rectangle(Point.Empty, w.Size));
            var corner = w.PointToScreen(Point.Empty); corner.Offset(-w.Left, -w.Top);
            using (var g = Graphics.FromImage(b))
                foreach (var c in All(w).Where(c => c.Region != null))
                {
                    var box = w.RectangleToClient(c.Parent.RectangleToScreen(Rectangle.Intersect(c.Bounds, c.Parent.ClientRectangle))); box.Offset(corner);
                    var shown = Rectangle.Round(c.Region.GetBounds(g)); shown.Offset(w.PointToClient(c.PointToScreen(Point.Empty))); shown.Offset(corner);
                    using (var hidden = new Region(box)) using (var back = new SolidBrush(c.Parent.BackColor)) { hidden.Exclude(shown); g.FillRegion(back, hidden); }
                }
            b.Save(file, ImageFormat.Png);
        }
    }

    static string Name(Control c) { return c.GetType().Name + " \"" + (string.IsNullOrEmpty(c.Text) ? c.AccessibleName : c.Text) + "\""; }

    static Rectangle Real(Control c) { var r = c.Bounds; if (c is Pane) { int n = -Theme.S(((Pane)c).Room); r.Inflate(n, n); } return r; }

    static void Bad(string what, string where) { List<string> all; if (!problems.TryGetValue(what, out all)) problems[what] = all = new List<string>(); all.Add(where); }

    public static List<string> Found(Form w, string where) { problems.Clear(); Check(w, where); return problems.Select(p => p.Key + " | " + p.Value[0]).ToList(); }

    static IEnumerable<Control> Shown(Control c) { return c.Controls.Cast<Control>().Where(x => x.Visible && x.Width > 0 && x.Height > 0 && !(x is ScrollBar)); }
    static IEnumerable<Control> All(Control c) { return Shown(c).SelectMany(x => new[] { x }.Concat(All(x))); }

    static void Check(Form w, string where)
    {
        var main = w as MainWindow;
        mine = main == null ? new string[0] : main.Host.Rows.Select(m => (string)m["Nome"]).Concat(main.Host.Aim.Names()).ToArray();
        Boxes(w, where); Inks(w, where);
        // a rolagem para em qualquer altura
        foreach (var s in All(w).OfType<Stack>().Where(s => s.VerticalScroll.Visible).ToList())
        {
            int start = -s.AutoScrollPosition.Y, end = s.DisplayRectangle.Height - s.ClientSize.Height;
            foreach (int y in new[] { 23, end * 2 / 5, end * 3 / 4, end }) { s.AutoScrollPosition = new Point(0, y); Inks(s, where); }
            s.AutoScrollPosition = new Point(0, start);
        }
    }

    // ---- o que foi escrito e desenhado ----

    class Brush_ : Control { public void On(Control c, Graphics g) { InvokePaint(c, new PaintEventArgs(g, c.ClientRectangle)); } }
    static readonly Brush_ brush = new Brush_();
    static readonly Bitmap paper = new Bitmap(1, 1);
    static string[] mine = new string[0]; // nomes dados pela pessoa: esses podem encurtar

    static bool Mine(string text) { return mine.Any(n => text.Contains(n)); }

    static List<Draw.Ink> Painted(Control c)
    {
        var seen = Draw.Seen = new List<Draw.Ink>();
        try { using (var g = Graphics.FromImage(paper)) brush.On(c, g); } finally { Draw.Seen = null; }
        foreach (var i in seen.Where(i => i.Text != null))
        {
            i.At.Inflate(0, -Theme.S(2)); // a letra não ocupa a altura toda da linha
            if (Mine(i.Text)) i.At = Rectangle.Intersect(i.At, new Rectangle(i.Room.X, i.At.Y, i.Room.Width, i.At.Height));
        }
        return seen;
    }

    static void Inks(Control c, string where)
    {
        if (!(c is ToolStrip || c is Rain || c is PictureBox || c is TextBoxBase))
        {
            var seen = Painted(c);
            var texts = seen.Where(i => i.Text != null).ToList();
            var over = Shown(c).Where(x => !(x is Txt)).ToList();
            foreach (var t in texts)
            {
                string name = "\"" + t.Text + "\" em " + c.GetType().Name;
                var at = t.At;
                if (t.At.Width > t.Room.Width) Bad("texto cortado: " + name, where + " (" + t.At.Width + " em " + t.Room.Width + ")");
                if (t.At.Height > t.Room.Height) Bad("texto mais alto que o espaço: " + name, where);
                foreach (var o in seen.Where(o => o != t && o.At.IntersectsWith(at) && !(o.Frame && o.At.Contains(Rectangle.Inflate(at, Theme.S(2), 0)))))
                    if (o.Text == null || texts.IndexOf(o) > texts.IndexOf(t)) Bad((o.Text != null ? "texto \"" + o.Text + "\"" : o.Frame ? "borda" : "desenho") + " em cima do texto: " + name, where);
                foreach (var o in over.Where(o => o.Bounds.IntersectsWith(at))) Bad("controle em cima do texto: " + name + " e " + Name(o), where);
                if (!(c is Txt) || !((Txt)c).Wrap) { Edges(c, at, name, where); continue; }
                var lines = ((Txt)c).Cuts.ToList(); // parágrafo pode parar entre duas linhas, nunca no meio de uma
                for (int i = 1; i < lines.Count; i++) if (lines[i] - lines[i - 1] > 2 * Theme.S(2)) Edges(c, Rectangle.Intersect(at, Rectangle.FromLTRB(at.X, lines[i - 1] + Theme.S(2), at.Right, lines[i] - Theme.S(2))), name, where);
            }
            if (c is Table) Heads((Table)c, seen, where);
            if (c is KeyField || c is Btn || c is Choice || c is Toggle || c is Field) Edges(c, c.ClientRectangle, Name(c), where);
        }
        var parent = c.Parent as Pane;
        if (parent != null && c is IRing && !(c is TabBtn) && c.CanSelect)
        {
            var r = c is Toggle ? ((Toggle)c).Track : c.ClientRectangle;
            r.Offset(c.Location); r.Inflate(Theme.S(3), Theme.S(3));
            if (parent.HorizontalScroll.Visible) Bad("barra de rolagem horizontal: " + Name(parent), where);
            if (!parent.ClientRectangle.Contains(r) && !parent.AutoScroll) Bad("contorno de foco cortado: " + Name(c) + " em " + Name(parent), where);
            foreach (var o in Shown(parent).Where(o => o != c && Real(o).IntersectsWith(r))) Bad("contorno de foco em cima do vizinho: " + Name(c) + " e " + Name(o), where);
        }
        foreach (var x in Shown(c).ToList()) Inks(x, where);
    }

    // sobe pelos painéis: o que aparece tem de aparecer inteiro e sem tocar a moldura
    static void Edges(Control c, Rectangle at, string name, string where)
    {
        var left = at;
        string cut = null, near = null;
        for (var p = c; p != null && !(p is Form); p = p.Parent)
        {
            left.Intersect(p.ClientRectangle);
            if (p.Region != null) using (var g = p.CreateGraphics()) left.Intersect(Rectangle.Round(p.Region.GetBounds(g)));
            if (left.Width <= 0 || left.Height <= 0) return;
            if (left != at && cut == null) cut = "cortado pela borda: " + name + " em " + p.GetType().Name;
            if (p != c && p is Pane && ((Pane)p).Frame && !Rectangle.Inflate(p.ClientRectangle, -Theme.S(4), -Theme.S(4)).Contains(at)) near = "encostado na moldura: " + name;
            at.Offset(p.Location); left.Offset(p.Location);
        }
        if (cut != null || near != null) Bad(cut ?? near, where); // só o que ainda aparece depois de todos os recortes
    }

    // cabeçalho começa onde começa o texto das células
    static void Heads(Table t, List<Draw.Ink> seen, string where)
    {
        if (t.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) > t.ClientSize.Width) Bad("colunas mais largas que a tabela: " + Name(t), where);
        if (t.RowCount == 0 || !t.ColumnHeadersVisible) return;
        foreach (DataGridViewColumn c in t.Columns)
        {
            if (!c.Visible || c.HeaderText == "") continue;
            var head = t.GetCellDisplayRectangle(c.Index, -1, false); var cell = t.GetCellDisplayRectangle(c.Index, Math.Max(0, t.FirstDisplayedScrollingRowIndex), false);
            Func<Rectangle, Draw.Ink> first = r => seen.Where(i => (i.Text != null || i.Frame) && r.Contains(new Point(i.At.X, i.At.Y + i.At.Height / 2))).OrderBy(i => i.At.X).FirstOrDefault();
            var a = first(head); var b = first(cell);
            if (a == null || b == null) continue;
            bool right = c.DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight;
            if (Math.Abs(right ? a.At.Right - b.At.Right : a.At.X - b.At.X) > 1) Bad("cabeçalho fora da coluna: \"" + c.HeaderText + "\" em " + Name(t), where);
        }
    }

    // ---- caixas ----

    static void Boxes(Control parent, string where)
    {
        var scroll = parent is ScrollableControl && ((ScrollableControl)parent).AutoScroll;
        var shown = parent.Controls.Cast<Control>().Where(c => c.Visible && c.Width > 0 && c.Height > 0 && !(c is ScrollBar)).ToList();
        foreach (var c in shown)
        {
            var r = Real(c); var room = parent.ClientRectangle;
            if (r.Left < 0 || r.Right > room.Width || !scroll && (r.Top < 0 || r.Bottom > room.Height)) Bad("fora do contêiner: " + Name(c) + " " + r + " em " + Name(parent) + " " + room.Size, where);
            var t = c as Txt;
            if (t != null && (t.Wrap ? t.HeightFor(t.Width) > t.Height + 1 : t.NeededWidth > t.Width && t.Text != "" && !Mine(t.Text))) Bad("texto maior que o controle: " + Name(c) + " " + c.Size, where);
            if (c is Btn && ((Btn)c).NeededWidth > c.Width || c is TabBtn && ((TabBtn)c).NeededWidth > c.Width) Bad("texto maior que o botão: " + Name(c), where);
            if (c is KeyField && c.Text != Config.None && Draw.KeysWidth(c.Text) + Theme.S(5) > c.Width) Bad("tecla maior que o campo: " + Name(c), where);
            if (c.TabStop && (c is Btn || c is TextBox || c is Choice || c is Toggle || c is KeyField || c is Slider || c is Table || c is ListBox) && string.IsNullOrEmpty(c.AccessibleName) && string.IsNullOrEmpty(c is Btn ? c.Text : "")) Bad("sem nome acessível: " + c.GetType().Name + " em " + Name(parent), where);
            if (c is TextBox && !c.Focused && (Draw.Width(c.Text, c.Font) > c.Width || c.Parent is Field && Draw.Width(((Field)c.Parent).Hint, c.Font) > c.Width)) Bad("texto maior que o campo: " + Name(c), where);
            if (!(c is Table)) Boxes(c, where);
        }
        for (int i = 0; i < shown.Count; i++) for (int k = i + 1; k < shown.Count; k++)
            { var x = Rectangle.Intersect(Real(shown[i]), Real(shown[k])); if (x.Width > 0 && x.Height > 0) Bad("sobrepostos: " + Name(shown[i]) + " e " + Name(shown[k]) + " " + x, where); }
    }
}
