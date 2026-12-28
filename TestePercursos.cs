using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// --test percursos [pasta de imagens|-] [pasta com dados de uma versão anterior]: usa a janela de verdade, por teclado e pelos próprios botões.
static class Journeys
{
    [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] state);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr w, int msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] static extern IntPtr GetFocus();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int msg, IntPtr wp, int[] rect);
    static string images;
    static MainWindow w;

    static void Is(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FALHA ") + what); if (!ok) failed++; }
    static int failed;
    static void Wait(int ms = 60) { var until = DateTime.Now.AddMilliseconds(ms); do { Application.DoEvents(); System.Threading.Thread.Sleep(5); } while (DateTime.Now < until); }

    static void Press(Keys k)
    {
        var state = new byte[256];
        if ((k & Keys.Control) != 0) state[17] = state[162] = 128;
        if ((k & Keys.Shift) != 0) state[16] = state[160] = 128;
        if ((k & Keys.Alt) != 0) state[18] = state[164] = 128;
        SetKeyboardState(state);
        var at = GetFocus(); if (at == IntPtr.Zero) at = w.Handle;
        PostMessage(at, (k & Keys.Alt) != 0 ? 0x104 : 0x100, (IntPtr)(int)(k & Keys.KeyCode), (IntPtr)((k & Keys.Alt) != 0 ? 0x20000001 : 1));
        Application.DoEvents();
        SetKeyboardState(new byte[256]);
        Wait();
    }

    static IEnumerable<Control> All(Control c) { return c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x))); }
    static Btn Button_(Control c, string text) { return All(c).OfType<Btn>().First(b => b.Visible && b.Text == text); }
    static TX Named<TX>(Control c, string name) where TX : Control { return All(c).OfType<TX>().First(x => x.Visible && x.AccessibleName == name); }
    static bool Shows(Control c, string text) { return All(c).OfType<Txt>().Any(t => t.Visible && t.Text.Contains(text)); }
    static void Shot(string name) { if (images != null) InterfaceTest.Shot(w, Path.Combine(images, name + ".png")); }

    // abre uma janela modal, age nela e a fecha
    static void Modal(Action open, Action<Form> act)
    {
        var before = Application.OpenForms.Cast<Form>().ToList();
        bool done = false;
        var t = new Timer { Interval = 120 };
        t.Tick += (s, e) =>
        {
            var f = Application.OpenForms.Cast<Form>().FirstOrDefault(x => !before.Contains(x));
            if (f == null) return;
            t.Stop(); done = true;
            try { act(f); } catch (Exception x) { Is(false, f.Text + ": " + x.Message); }
            if (!f.IsDisposed && f.Visible) f.Close();
        };
        t.Start(); open(); Wait(150);
        for (int i = 0; i < 20 && !done; i++) Wait(100);
        t.Dispose();
        Is(done, "abriu a janela esperada");
    }

    static void Choose(Form f, string key) { Button_(f, T.FromList).PerformClick(); Named<TextBox>(f, T.FindKey).Text = key; Wait(30); Button_(f, T.UseKey).PerformClick(); }
    static void Picture(Form f, string name) { Wait(80); if (images != null) InterfaceTest.Shot(f, Path.Combine(images, name + ".png")); }

    static MainWindow Open(string dir) { Directory.CreateDirectory(dir); Undo.Clear(); w = new MainWindow(Path.Combine(dir, "config.xml")); w.Show(); w.Activate(); Wait(200); return w; }

    static string Values(string path) { string why; var ds = Config.Load(path, out why); return string.Join("\n", ds.Tables.Cast<DataTable>().SelectMany(t => t.Rows.Cast<DataRow>().Select(r => t.TableName + ":" + string.Join("|", r.ItemArray)))); }

    // clique de verdade na chave da linha, sem abrir o detalhe
    static void Flip(Control catalog, string id)
    {
        var t = All(catalog).OfType<Table>().First(x => x.AccessibleName == T.AreaName(Area.Catalog));
        int row = Enumerable.Range(0, t.RowCount).First(i => (string)t[0, i].Value == T.ScriptName(w.Desk.Items().First(s => s.Id == id)));
        t.FirstDisplayedScrollingRowIndex = row; Wait(30);
        var r = t.GetCellDisplayRectangle(0, row, false);
        var at = (IntPtr)((r.Y + r.Height / 2) << 16 | r.X + Theme.S(20));
        PostMessage(t.Handle, 0x201, (IntPtr)1, at); PostMessage(t.Handle, 0x202, IntPtr.Zero, at); Wait(200);
    }

    // ligar, desligar, desfazer, trocar, reiniciar: o perfil da pessoa volta letra por letra
    static void OnOff(string dir, string own)
    {
        var aim = w.Host.Aim; var ask = w.Desk.Ask; string asked = null;
        aim.SelectProfile(own); w.Go(Area.Catalog); Wait();
        var c = w.AreaOf(Area.Catalog); c.View("aug-a3"); Wait();
        string plain = aim.TextOf(own);
        Action<bool, string> clean = (on, what) => Is(on ? aim.Current.Ligado : !aim.Current.Ligado && aim.TextOf(own) == plain, what);
        Flip(c, "aug-a3"); clean(true, "um clique na chave liga"); Is(aim.Current.Nome == own && aim.Current.Fonte.StartsWith("aug-a3@") && aim.Current.PulsoTrimDy == 0, "no mesmo perfil, sem puxar a mira"); Shot("Ligado");
        Is(Shows(c, T.OnNow(1)) && Button_(c, T.TurnAllOff).Visible && Shows(c, T.AppliedBanner("")), "cabeçalho conta os ligados e a faixa diz Ligado");
        Flip(c, "aug-a3"); clean(false, "um clique desliga e devolve o perfil");
        w.Activate(); Named<Table>(c, T.AreaName(Area.Catalog)).Focus();
        Press(Keys.Control | Keys.Z); clean(true, "Ctrl+Z religa"); string first_ = aim.TextOf(own);
        Press(Keys.Control | Keys.Z); clean(false, "Ctrl+Z de novo desfaz o ligar");
        aim.SelectProfile(own); w.Desk.TurnAllOff(); Wait(); Undo.Clear(); clean(false, "nada ligado antes de trocar");

        Flip(c, "aug-a3"); first_ = aim.TextOf(own);
        w.Desk.Ask = t => { asked = t; return false; }; Flip(c, "generic-shotgun"); Is(asked != null && asked.Contains("AUG A3") && aim.TextOf(own) == first_, "outro item no mesmo perfil pergunta; não troca sem o sim");
        w.Desk.Ask = t => true; Flip(c, "generic-shotgun"); Is(aim.Current.Fonte.StartsWith("generic-shotgun@"), "com o sim, troca");
        Undo.Back(); Wait(); Is(aim.TextOf(own) == first_, "Ctrl+Z traz o item anterior");
        Flip(c, "generic-shotgun"); Flip(c, "generic-shotgun"); clean(false, "desligar o segundo volta ao perfil da pessoa");
        Flip(c, "crosshair-x-sniper"); Is(aim.Current.MiraLigada && aim.Current.SoMira, "a mira do catálogo liga"); Flip(c, "crosshair-x-sniper"); clean(false, "e desliga sem deixar rastro");
        w.Desk.Ask = ask;

        // o motor começa sozinho com o jogo pronto, e para quando ele sai
        bool ready = false; int clicks = 0; var player = aim.Player; var win = player.Window; var locked = player.Locked; var key = player.Key; var down = player.IsDown; var move = player.Move;
        aim.Ready = () => ready; player.Window = () => null; player.Locked = () => true; player.IsDown = k => true; player.Move = (x, y) => { }; player.Key = (k, d) => { if (d) clicks++; };
        Flip(c, "aug-a3"); Wait(400); Is(clicks == 0 && !player.Busy, "fora do jogo não clica");
        ready = true; Wait(700); Is(clicks > 2, "no jogo, começa sem apertar nada: " + clicks + " cliques");
        w.Host.StopAll(); Wait(400); int seen = clicks; Wait(300); Is(clicks == seen && aim.Paused, "Parar tudo pausa e não volta sozinho");
        Flip(c, "aug-a3"); ready = false; aim.Ready = null; player.Window = win; player.Locked = locked; player.Key = key; player.IsDown = down; player.Move = move; clean(false, "desligado depois de usar");

        // reiniciar mantém, e a lista de perfis mostra
        Flip(c, "aug-a3"); w.Finish(); Wait(100); Open(dir); aim = w.Host.Aim;
        Is(aim.Current.Ligado && w.Desk.OnCount == 1 && w.Desk.IsOn(own), "continua ligado depois de reabrir"); w.Go(Area.Moves); Wait(150); Shot("Ligado-movimentos");
        w.Go(Area.Catalog); Wait(); c = w.AreaOf(Area.Catalog); Button_(c, T.TurnAllOff).PerformClick(); Wait(150); clean(false, "Desligar tudo devolve o perfil, mesmo depois de reabrir");

        // item da internet: um clique baixa, aplica e liga; depois continua aqui sem o endereço
        w.Finish(); Wait(100); string folder = Path.Combine(dir, "catalog"), saved = Path.Combine(folder, "state.json"); Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "remoto.json"), Catalog.Seal(AimTest.Pack("2026-12-27", AimTest.Item("k2", "1.0.0", e => { e["id"] = "de-fora"; e["name"] = "De fora"; }), AimTest.Item("k2", "1.0.0", e => { e["id"] = "ruim"; ((Dictionary<string, object>)e["params"])["interval"] = 5; }))));
        Action<string> url = to => { var st = File.Exists(saved) ? Files.FromJson<CatalogState>(File.ReadAllText(saved)) : new CatalogState(); st.Url = to; st.SincronizadoEm = DateTime.UtcNow.ToString("o"); File.WriteAllText(saved, Files.ToJson(st)); };
        url("http://localhost:9/x.json"); Open(dir); aim = w.Host.Aim; w.Go(Area.Catalog); c = w.AreaOf(Area.Catalog); c.View("de-fora"); Wait();
        Is(!w.Desk.Items().Any(s => s.Id == "ruim"), "item da internet com erro não aparece"); Shot("Baixar");
        Button_(c, T.Download).PerformClick(); Wait(200); Is(aim.Current.Ligado && aim.Current.Fonte == "de-fora@1.0.0", "Baixar e usar: um clique baixa e liga");
        w.Finish(); Wait(100); url(""); Open(dir); aim = w.Host.Aim; Is(w.Desk.Items().Any(s => s.Id == "de-fora") && aim.Current.Ligado, "o que foi baixado continua sem o endereço");
        w.Desk.Remove(w.Desk.Items().First(s => s.Id == "de-fora")); Wait(); clean(false, "remover desliga e devolve o perfil"); Is(!w.Desk.Items().Any(s => s.Id == "de-fora"), "e tira o item baixado");
    }

    // duplicar: cópia da pessoa, independente do modelo, das outras cópias e do que estiver ligado
    static void Copies(string dir, string own)
    {
        var aim = w.Host.Aim; w.Go(Area.Catalog); Wait(); var c = w.AreaOf(Area.Catalog);
        Func<string, Script> model = id => w.Desk.Items().First(s => s.Id == id);
        Func<string> library = () => string.Join("\n", w.Desk.Items().OrderBy(s => s.Id).Select(s => Files.ToJson(s.Raw) + T.States[(int)w.Desk.StateOf(s)]));
        Func<string, Profile> read = n => Files.FromJson<Profile>(aim.TextOf(n));
        aim.SelectProfile(own); c.View("k2"); Wait(); string before = library(), mine = aim.TextOf(own), one = T.ScriptName(model("k2")) + T.CopySuffix, two = one + " (2)";
        Is(!All(c).OfType<Btn>().Any(b => b.Visible && b.Text == "Aplicar") && Named<Btn>(c, T.DuplicateWhat).AccessibleDescription == T.DuplicateHelp, "sem Aplicar; Duplicar tem a explicação ao lado"); Shot("Duplicar");
        Named<Btn>(c, T.DuplicateWhat).PerformClick(); Wait();
        Button_(c, T.Duplicate).PerformClick(); Wait(); Shot("Duplicado"); Button_(c, T.Duplicate).PerformClick(); Wait();
        Is(aim.Names().Contains(one) && aim.Names().Contains(two), "duplicar duas vezes cria duas cópias com nomes diferentes");
        Is(aim.Current.Nome == own && aim.TextOf(own) == mine && library() == before && w.Desk.OnCount == 0, "perfil em uso e catálogo iguais; nada ligou sozinho");
        var p = read(one); Is(p.Fonte == null && p.Selo == null && p.Item == null && p.Antes == null && !p.Ligado && p.Disparo == FireMode.Pulsos && p.PulsoIntervalo == model("k2").N("interval") && p.PulsoTrimDy == 0, "cópia sem vínculo, desligada, com os valores do modelo");

        Button_(w, T.OpenCopy).PerformClick(); Wait(150); Is(aim.Current.Nome == two && w.AreaOf(Area.Moves).Visible && !Shows(w, T.LockedProfile), "Abrir a cópia: em Movimentos, editável"); Shot("Copia-aberta");
        string other = aim.TextOf(one); aim.Current.PulsoIntervalo = 101; aim.ProfileEdited(); Modal(() => w.AreaOf(Area.Moves).Rename(), f => { Named<TextBox>(f, T.Name).Text = "Minha K-2"; Button_(f, T.Rename).PerformClick(); }); Wait();
        Is(aim.Current.Nome == "Minha K-2" && read("Minha K-2").PulsoIntervalo == 101 && !aim.Names().Contains(two), "cópia editada e renomeada");
        Is(aim.TextOf(one) == other && library() == before, "a outra cópia e o modelo não mudaram");

        // o modelo ligado e a cópia não se misturam
        string edited = aim.TextOf("Minha K-2"); aim.SelectProfile(own); w.Go(Area.Catalog); Flip(c, "k2"); string lit = aim.TextOf(own);
        Button_(c, T.Duplicate).PerformClick(); Wait(); Is(aim.TextOf(own) == lit && w.Desk.OnCount == 1 && read(two).Fonte == null && !read(two).Ligado, "duplicar com o modelo ligado não desliga nem troca nada");
        Flip(c, "k2"); Is(aim.TextOf(own) == mine && aim.TextOf("Minha K-2") == edited, "desligar o modelo não toca nas cópias");

        // versão nova do modelo: a cópia fica como está
        w.Finish(); Wait(100); string folder = Path.Combine(dir, "catalog"), saved = Path.Combine(folder, "state.json"), remote = Path.Combine(folder, "remoto.json");
        File.WriteAllText(remote, Catalog.Seal(AimTest.Pack("2026-12-28", AimTest.Item("k2", "9.0.0", e => ((Dictionary<string, object>)e["params"])["interval"] = 120))));
        var st = Files.FromJson<CatalogState>(File.ReadAllText(saved)); st.Url = "http://localhost:9/x.json"; st.UrlDoETag = st.Url; st.SincronizadoEm = DateTime.UtcNow.ToString("o"); File.WriteAllText(saved, Files.ToJson(st));
        Open(dir); aim = w.Host.Aim; w.Go(Area.Catalog); c = w.AreaOf(Area.Catalog); c.View("k2"); Wait(3300); // passa pela atualização automática
        Is(model("k2").N("interval") == 120 && aim.TextOf("Minha K-2") == edited && aim.TextOf(one) == other, "modelo atualizado no catálogo: cópias iguais, letra por letra");
        w.Finish(); Wait(100); st.Url = ""; File.WriteAllText(saved, Files.ToJson(st)); File.Delete(remote); Open(dir); aim = w.Host.Aim; w.Go(Area.Catalog); c = w.AreaOf(Area.Catalog);

        // excluir: só a cópia sai; duas de mesmo nome voltam cada uma com o seu conteúdo
        aim.SelectProfile("Minha K-2"); aim.RemoveProfile(); Wait(); Is(!aim.Names().Contains("Minha K-2") && aim.Names().Contains(one) && library() == before, "excluir uma cópia não mexe no catálogo nem nas outras");
        aim.SelectProfile(one); aim.Current.PulsoIntervalo = 111; aim.ProfileEdited(); aim.RemoveProfile(); c.View("k2"); Wait(); w.Desk.Duplicate(model("k2")); aim.SelectProfile(one); aim.RemoveProfile(); Wait();
        Undo.Back(); Undo.Back(); Wait(); Is(aim.Names().Where(n => n.StartsWith(one)).Select(n => read(n).PulsoIntervalo).Contains(111), "desfazer traz de volta a cópia editada, mesmo com outra de mesmo nome excluída depois");

        // todo modelo vira cópia que roda igual
        aim.SelectProfile(own); int bad = 0;
        foreach (var s in w.Desk.Items()) { var n = w.Desk.Duplicate(s); if (n == null || read(n).Fonte != null || s.Kind != "crosshair" && !Catalog.UsesCycle(read(n)) && read(n).Problem() != null) { bad++; Console.WriteLine("   " + s.Id); } }
        Is(bad == 0 && library() == before, "os " + w.Desk.Items().Count + " modelos duplicam, e o catálogo segue igual");
        w.Go(Area.Catalog); c.View("crosshair-x-sniper"); Wait(); Button_(c, T.Duplicate).PerformClick(); Wait(); Button_(w, T.OpenCopy).PerformClick(); Wait(); Is(w.AreaOf(Area.Look).Visible && aim.Current.MiraLigada && aim.Current.Fonte == null, "a cópia da mira abre em Mira fixa");
        foreach (var n in aim.Names().Where(n => n.Contains(T.CopySuffix) && n != own).ToList()) { aim.SelectProfile(n); aim.RemoveProfile(); }
        aim.SelectProfile(own); Undo.Clear(); Wait(); Is(aim.TextOf(own) == mine, "o perfil da pessoa termina igual");
    }

    public static void Run(string dir, string pictures, string old)
    {
        // nada aqui passa de 60 s: travou, diz onde
        new System.Threading.Thread(() => { System.Threading.Thread.Sleep(60000); Console.WriteLine("TRAVOU com: " + string.Join(", ", Application.OpenForms.Cast<Form>().Select(f => f.GetType().Name + " " + f.Visible))); Console.Out.Flush(); Environment.Exit(3); }) { IsBackground = true }.Start();
        images = pictures == "-" ? null : pictures;
        Application.ThreadException += (s, e) => Is(false, "erro na janela: " + e.Exception); // em vez da janela de erro, que travaria o teste
        Native.DpiAware(); Application.EnableVisualStyles(); MainWindow.TestScale = 1;

        // --- dados da versão anterior: nada muda ao abrir, usar as áreas e fechar
        if (old != null)
        {
            var mine = Path.Combine(dir, "antiga");
            foreach (var f in Directory.GetFiles(old, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".log") && !f.EndsWith("interface.json"))) { var to = Path.Combine(mine, f.Substring(old.TrimEnd('\\', '/').Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(f, to); }
            string config = Path.Combine(mine, "config.xml"), values = Values(config);
            var aim = Files.FromJson<Dictionary<string, object>>(File.ReadAllText(Path.Combine(mine, "mira.json")));
            var profiles = Directory.GetFiles(Path.Combine(mine, "profiles"), "*.json").ToDictionary(f => f, f => File.ReadAllText(f));
            Open(mine); foreach (Area a in Enum.GetValues(typeof(Area))) { w.Go(a); Wait(120); } w.Finish(); Wait(100);
            Is(Values(config) == values, "macros da versão anterior iguais depois de abrir e fechar");
            var now = Files.FromJson<Dictionary<string, object>>(File.ReadAllText(Path.Combine(mine, "mira.json")));
            var changed = aim.Where(p => !now.ContainsKey(p.Key) || Files.ToJson(now[p.Key]) != Files.ToJson(p.Value)).Select(p => p.Key).ToList();
            Is(changed.Count == 0, "opções da versão anterior iguais" + (changed.Count == 0 ? "" : ": mudou " + string.Join(", ", changed)));
            Is(profiles.All(p => File.Exists(p.Key) && File.ReadAllText(p.Key) == p.Value), profiles.Count + " perfis iguais, byte a byte");
            Is(File.Exists(Path.Combine(mine, "copia-da-versao-anterior", "config.xml")), "cópia de antes guardada");
        }

        // --- iniciante: vazio, criar, tecla, ligar, remover, desfazer
        var first = Path.Combine(dir, "iniciante"); Directory.CreateDirectory(first);
        string warning; var empty = Config.Load(Path.Combine(first, "config.xml"), out warning); empty.Tables["macro"].Clear(); Config.Save(empty, Path.Combine(first, "config.xml"));
        Open(first);
        var macros = (MacrosArea)w.AreaOf(Area.Macros);
        Is(Shows(macros, T.NoMacros), "lista vazia diz o que fazer"); Shot("Vazio-macros");
        Button_(macros, T.Repeat).PerformClick(); Wait();
        Is(w.Host.Rows.Count() == 1 && macros.Editor.FirstKey.Focused, "macro criada, com nome, e a tecla em foco");
        Is(!w.Host.Enabled(macros.Chosen) && MacroHost.Missing(macros.Chosen) == T.NeedsShortcut, "nasce desligada, dizendo que falta o atalho"); Shot("Nova-macro");
        Modal(() => Press(Keys.Enter), f => { Picture(f, "Tecla"); Button_(f, T.FromList).PerformClick(); Picture(f, "Tecla-lista"); Named<TextBox>(f, T.FindKey).Text = "F6"; Wait(30); Button_(f, T.UseKey).PerformClick(); });
        Is((string)macros.Chosen["Ligar"] == "F6", "tecla definida pela lista");
        Is(MacroHost.Missing(macros.Chosen) == null, "não falta mais nada");
        w.Host.Switch(macros.Chosen, true); Wait(); Is(w.Host.Enabled(macros.Chosen), "ligada"); Shot("Ligada");
        w.Go(Area.Options); Wait(150); Is(w.Host.Enabled(macros.Chosen), "trocar de área não desliga"); w.Go(Area.Macros); Wait();
        Named<ListBox>(macros, T.MacroListName).Focus(); Press(Keys.Delete);
        Is(!w.Host.Rows.Any() && Shows(w, "removida"), "Delete remove na hora e oferece Desfazer"); Shot("Desfazer");
        Press(Keys.Control | Keys.Z); Is(w.Host.Rows.Count() == 1 && (string)w.Host.Rows.First()["Ligar"] == "F6", "Ctrl+Z traz de volta com a tecla");

        // aviso de tecla repetida entre áreas
        w.Host.Set(macros.Chosen, "Ligar", w.Host.Aim.Settings.Gravar); string clash = T.UsedIn(w.Host.Aim.Settings.Gravar, T.AreaName(Area.Moves), "para gravar"); Func<string> shown = () => { var line = macros.Editor.LineOf("Ligar"); return line == null ? null : line.Error; }; for (int i = 0; i < 20 && shown() != clash; i++) Wait(100);
        Is(shown() == clash, "conflito: " + shown()); Shot("Conflito");
        w.Host.Set(macros.Chosen, "Ligar", "F6");

        // --- regular: ligar Quick Scope, descobrir a tecla, abrir em Movimentos
        w.Go(Area.Catalog); Wait();
        var catalog = w.AreaOf(Area.Catalog);
        Press(Keys.Control | Keys.F); Is(Named<TextBox>(catalog, T.FindScript).Focused, "Ctrl+F busca");
        Named<TextBox>(catalog, T.FindScript).Text = "ferrolho"; catalog.View("generic-sniper"); Wait();
        string own = w.Host.Aim.Current.Nome, plain = w.Host.Aim.TextOf(own);
        Flip(catalog, "generic-sniper"); Wait(100);
        Is(w.Host.Aim.Current.Fonte != null && w.Host.Aim.Current.Fonte.StartsWith("generic-sniper@") && w.Host.Aim.Current.Ligado, "Quick Scope ligado num clique");
        Is(All(catalog).OfType<StepList>().Any(x => x.AccessibleName.Contains("F5")), "o detalhe diz a tecla"); Shot("Quick-scope");
        Button_(catalog, T.OpenInMoves).PerformClick(); Wait(150); Is(w.AreaOf(Area.Moves).Visible && Shows(w, T.LockedProfile), "abre em Movimentos, protegido"); Shot("Do-catalogo");
        Button_(w, T.CopyToEdit).PerformClick(); Wait(250); Is(w.Host.Aim.Current.Fonte == null && w.Host.Aim.Current.Ligado, "cópia pode ser editada e segue ligada");
        Is(w.Host.Aim.TextOf(own) == plain, "o perfil onde o item estava volta ao que era");
        string copy = w.Host.Aim.Current.Nome; 
        w.Host.Aim.RemoveProfile(); Wait(200); Is(!w.Host.Aim.Names().Contains(copy), "perfil removido sem perguntar"); Undo.Back(); Wait(150); Is(w.Host.Aim.Names().Contains(copy), "e desfeito");
        w.Host.Aim.SelectProfile(copy); w.Desk.TurnAllOff(); Wait(); Is(w.Desk.OnCount == 0, "desligar tudo pega a cópia também");
        OnOff(first, own); Copies(first, own); catalog = w.AreaOf(Area.Catalog); macros = (MacrosArea)w.AreaOf(Area.Macros);

        // --- experiente: só teclado
        w.Go(Area.Macros); Wait(); w.Activate();
        Press(Keys.Control | Keys.N); Shot("Menu-nova"); Is(Menus.Last != null && Menus.Last.Visible, "Ctrl+N abre as opções"); if (images != null && Menus.Last != null) using (var b = new Bitmap(Menus.Last.Width, Menus.Last.Height)) { Menus.Last.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(Path.Combine(images, "Menu.png")); }
        Press(Keys.Down); Press(Keys.Enter); Wait(150);
        Is((string)macros.Chosen["Tipo"] == Config.Sequence, "sequência criada pelo teclado");
        for (int i = 0; i < 3; i++) { Button_(macros, T.Step).PerformClick(); Wait(); }
        var steps = macros.Editor.StepTable; steps.Focus(); steps.CurrentCell = steps[1, 0];
        Modal(() => Press(Keys.Enter), f => Choose(f, "Q"));
        Is((string)Config.StepRows(macros.Chosen).ToList()[0]["Tecla"] == "Q", "tecla do passo trocada");
        steps.CurrentCell = steps[3, 0]; Press(Keys.F2); var box = steps.EditingControl; Is(box != null, "F2 edita a célula"); if (box != null) { box.Text = "45"; Press(Keys.Enter); }
        Is((int)Config.StepRows(macros.Chosen).ToList()[0]["Segurar"] == 45, "tempo editado na tabela");
        steps.Focus(); steps.CurrentCell = steps[1, 0]; Press(Keys.Alt | Keys.Down);
        Is((string)Config.StepRows(macros.Chosen).ToList()[1]["Tecla"] == "Q" && steps.Chosen == 1, "Alt+↓ desce o passo e a seleção vai junto"); Shot("Sequencia-editada");
        int count = w.Host.Rows.Count(), many = Config.StepRows(macros.Chosen).Count(); Named<ListBox>(macros, T.MacroListName).Focus(); Press(Keys.Control | Keys.D);
        Is(w.Host.Rows.Count() == count + 1 && Config.StepRows(macros.Chosen).Count() == many, "Ctrl+D duplica com os passos: " + (w.Host.Rows.Count() - count) + " a mais, " + Config.StepRows(macros.Chosen).Count() + " passos");
        Modal(() => Press(Keys.F2), f => { Named<TextBox>(f, T.Name).Text = "Minha sequência"; Picture(f, "Renomear"); Button_(f, T.Rename).PerformClick(); }); Is((string)macros.Chosen["Nome"] == "Minha sequência", "F2 renomeia");
        w.Go(Area.Macros); Wait(); for (int i = 0; i < 5; i++) Press(Keys.Control | Keys.Tab); Is(macros.Visible, "Ctrl+Tab passa pelas cinco áreas");

        // campo numérico: erro embaixo, Esc desfaz
        macros.View("Clique repetido"); Wait(); var hold = Named<TextBox>(macros, T.KeepPressed); hold.Focus(); int was = (int)macros.Chosen["Segurar"];
        Press(Keys.Up); Press(Keys.Enter); Is((int)macros.Chosen["Segurar"] == was + 1, "seta soma 1"); Press(Keys.Shift | Keys.Up); Press(Keys.Enter); Is((int)macros.Chosen["Segurar"] == was + 11, "Shift soma 10");
        hold.Text = "abc"; Press(Keys.Enter); Is(Shows(macros, T.UseWhole), "erro abaixo do campo"); Shot("Erro-campo"); Press(Keys.Escape); Is(hold.Text == (was + 11).ToString(), "Esc desfaz");

        // movimento rodando (saída trocada por um contador): passear pelas áreas não interrompe
        var run = new Profile { Nome = "Rodando", Modo = PlayMode.Automatico }; for (int i = 0; i <= 10; i++) run.Traco.Add(new KeyPoint { T = i * 50, Y = i * 4 });
        new ProfileStore(Path.Combine(first, "profiles")).Save(run); w.Host.Aim.SelectProfile("Rodando"); Wait();
        int moved = 0; var player = w.Host.Aim.Player; player.Window = () => null; player.Locked = () => true; player.Move = (x, y) => moved++; player.Key = (k, d) => { };
        w.Host.Switch(macros.Chosen, true); w.Host.Aim.Play(); Wait(200); bool all = w.Host.Aim.Playing; int seen = moved;
        foreach (Area a in Enum.GetValues(typeof(Area))) { w.Go(a); Wait(120); all &= w.Host.Aim.Playing && moved > seen && w.Host.Enabled(macros.Chosen); seen = moved; }
        Is(all, "movimento e macro seguem em todas as áreas: " + moved + " passos"); Shot("Executando");
        w.Host.StopAll(); Wait(150); Is(!w.Host.Aim.Playing && w.Host.OnCount == 0, "Parar tudo para os dois");

        // jogo em uso: nada muda, e o pedido trocado é citado
        w.Desk.InGame = () => true; var items = w.Desk.Items(); string current = w.Host.Aim.Current.Nome;
        w.Desk.Apply(items.First(i => i.Id == "t77")); w.Desk.Apply(items.First(i => i.Id == "k2")); Wait();
        Is(w.Host.Aim.Current.Nome == current, "perfil não muda com o jogo em uso"); Is(Shows(w, "T77") && Shows(w, "K-2"), "diz qual pedido substituiu qual"); Shot("Em-espera");
        w.Desk.InGame = () => false;

        // janelas
        Modal(() => { using (var d = new SetShortcuts(w.Host)) d.ShowDialog(w); }, f => Picture(f, "Conjuntos"));
        Modal(() => { using (var d = new WhereDialog(w.Host)) d.ShowDialog(w); }, f => Picture(f, "Onde"));
        Modal(() => w.ShowSupport(false), f => Picture(f, "Apoiar"));
        bool stop = true; Modal(() => stop = Dialog.Ask(w, T.ConflictTitle, T.Conflict("O ciclo de disparo", "a macro “Fuzil”", "Mouse esquerdo"), T.TurnOffOther), f => Picture(f, "Conflito-janela")); Is(!stop, "fechar o aviso não desliga nada");
        Modal(() => w.Host.Aim.OpenCalibrator(w.Icon), f => Picture(f, "Medir-cadencia"));
        using (var h = new Hud()) { h.Display("Fuzil", "Ligado · Ferrolho", Theme.Signal, new Rectangle(0, 0, 800, 600)); Wait(); if (images != null) InterfaceTest.Shot(h, Path.Combine(images, "Aviso.png")); }
        w.Show(Tone.Error, T.TakenByOther("F9")); Wait(); Shot("Faixa-erro"); w.Show(Tone.Warn, T.PointerPrecision); Wait(); Shot("Faixa-aviso");

        // fechar e abrir: lembra a área; o que ficou, ficou
        w.Go(Area.Options); w.Size = new Size(1000, 640); Wait(); w.Finish(); Wait(100); Open(first);
        Is(w.AreaOf(Area.Options).Visible && w.Width == 1000 && w.Height == 640, "lembra a área e o tamanho"); Is(w.Host.Rows.Any(m => (string)m["Nome"] == "Minha sequência"), "macros salvas");

        // bandeja: abre a área pedida
        var tray = w.TrayMenu.Items.OfType<ToolStripMenuItem>().ToList(); w.Hide(); tray.First(i => i.AccessibleName == T.AreaName(Area.Look)).PerformClick(); Wait(150);
        Is(w.Visible && w.AreaOf(Area.Look).Visible && tray.Count == (w.CanDonate ? 8 : 7), "menu da bandeja: " + string.Join(", ", tray.Select(i => i.AccessibleName)));

        // outro monitor: a escala muda com a janela aberta e uma macro ligada
        MainWindow.TestScale = 0; var on = w.Host.Rows.First(m => MacroHost.Missing(m) == null); w.Host.Switch(on, true);
        foreach (int dpi in new[] { 144, 192, 96 })
        {
            SendMessage(w.Handle, 0x2E0, (IntPtr)(dpi | dpi << 16), new[] { 0, 0, 1180 * dpi / 96, 760 * dpi / 96 }); Wait(200);
            var bad = new List<string>(); foreach (Area a in Enum.GetValues(typeof(Area))) { w.Go(a); Wait(60); bad.AddRange(InterfaceTest.Found(w, a.ToString())); }
            Is(Theme.Scale == dpi / 96f && bad.Count == 0 && w.Host.Enabled(on), "escala " + dpi * 100 / 96 + "% com a janela aberta" + (bad.Count > 0 ? ": " + bad[0] : ""));
        }
        w.Finish();
        if (failed > 0) throw new Exception("FALHOU: " + failed + " percursos");
    }
}
