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
        ((AreaPane)catalog).View(id); Wait(30); // a linha é do macro: escolhe a arma antes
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
        w.Desk.Ask = t => { asked = t; return false; }; Flip(c, "aug-a3"); Is(asked == T.GameRules("Point Blank") && !aim.Current.Ligado && All(c).OfType<Btn>().Any(b => b.Visible && b.AccessibleDescription == T.RulePage("Point Blank")[0]), "primeira vez no Point Blank: mostra a regra e só liga com o sim");
        w.Desk.Ask = ask; Modal(() => Flip(c, "aug-a3"), f => { Picture(f, "Regra-PB"); Is(!All(f).OfType<Toggle>().Any(), "a regra não pode ser calada"); Button_(f, T.TurnOn).PerformClick(); }); asked = null; Wait(); Flip(c, "aug-a3");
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

    // igualar ao CS2, do botão ao resultado: o guia aparece sobre o jogo escolhido antes de qualquer tecla
    static void Matching()
    {
        var find = Windows_.Open; var front = Windows_.InFront; var bring = Windows_.Bring; bool playing = false; int brought = 0; w.Desk.InGame = () => w.Host.Aim.InGame; // a de verdade: item na fila do catálogo espera a medição
        using (var game = new Form { Text = "Jogo", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(40, 40, 900, 600) })
        using (var f = new SensForm(w.Host.Aim))
            try
            {
                game.Show(); Windows_.Open = () => new List<Windows_.Item> { new Windows_.Item { Handle = w.Handle, Title = "Outra" }, new Windows_.Item { Handle = game.Handle, Title = "Jogo" } };
                Windows_.InFront = h => playing && h == game.Handle; Windows_.Bring = h => { if (h == game.Handle) { brought++; playing = true; } };
                f.Fill(null); f.Show(); Wait(); var go = Button_(f, T.SensMeasure);
                go.PerformClick(); Is(Shows(f, T.SensNeedValue) && !w.Host.Aim.Turning, "sem a sensibilidade de hoje, pede o valor");
                var now = Named<TextBox>(f, T.SensNow); now.Focus(); now.Text = "2"; go.Focus(); Send(now.Handle, 8, IntPtr.Zero, IntPtr.Zero); Wait();
                go.PerformClick(); Is(Shows(f, T.SensNeedWindow) && !w.Host.Aim.Turning, "sem janela, pede para escolher");
                Named<Choice>(f, T.SensWindow).SelectedIndex = 1; go.PerformClick(); Wait(200);
                var page = game.RectangleToScreen(game.ClientRectangle); Func<int, bool> at = x => Math.Abs(f.Guide.Center.X - page.X - page.Width / 2 - x) < 2 && Math.Abs(f.Guide.Center.Y - page.Y - page.Height / 2) < 2 && f.Guide.MarkVisible;
                Is(brought == 1 && f.Guide.Visible && f.Guide.Head == T.GuideAim && page.Contains(f.Guide.Bounds) && at(0), "o jogo vem para a frente com o guia e o círculo no centro, sem apertar nada");
                Action press = () => { f.Counter.Key(0, Keys.Insert, true); f.Counter.Key(0, Keys.Insert, false); Wait(200); };
                press(); Is(f.Guide.Head == T.GuideMove && at(page.Width / 4), "a tecla troca o círculo pela linha");
                playing = false; w.Activate(); Wait(300); Is(!f.Guide.Visible, "em outro programa o guia some"); playing = true; Wait(300); Is(f.Guide.Visible, "e volta com o jogo");

                // jogo de mentira: outro campo de visão, giro com deslocamento e opções com duas casas. Segue o guia até igualar
                var screen = Screen.PrimaryScreen.Bounds.Size; double slider = 2, want = Sens.Counts(page.Width / 4, 2.5, 0.022, screen, screen, false);
                Func<int> need = () => (int)Math.Round(Math.Atan(page.Width / 4 / 1100.0) * 180 / Math.PI / (0.01 + 0.09 * slider)); int rounds = 0;
                f.Counter.Move(0, -need(), 5); press(); string told = f.Guide.Head;
                Is(told.StartsWith("Troque 2,0 por ") && w.Host.Aim.Turning && at(0) && Shows(f, told), "diz o valor sem sair do jogo: " + told); Picture(f, "Sensibilidade");
                press(); f.Counter.Move(0, -need(), 0); press(); Is(f.Guide.Head == T.SensSame, "valor não salvo no jogo: avisa em vez de inventar outro");
                for (; rounds < 5 && w.Host.Aim.Turning; rounds++)
                {
                    if (told.StartsWith("Troque")) slider = Math.Round(double.Parse(told.Split(' ')[3], System.Globalization.CultureInfo.GetCultureInfo("pt-BR")), 2);
                    press(); f.Counter.Move(0, -need(), 0); press(); told = f.Guide.Head;
                }
                Is(told == T.SensEqual && Math.Abs(want / need() - 1) < 0.03 && rounds <= 3 && Shows(f, T.SensEqual), "igualou em " + rounds + " conferências: " + slider);
                go.PerformClick(); Wait(200); game.WindowState = FormWindowState.Minimized; Wait(300); Is(!f.Guide.Visible, "jogo minimizado: o guia não fica solto");
                go.PerformClick(); Is(!w.Host.Aim.Turning && !f.Guide.Visible && go.Text == T.SensMeasure, "Cancelar tira tudo da tela");
            }
            finally { Windows_.Open = find; Windows_.InFront = front; Windows_.Bring = bring; f.Shutdown(); }
    }

    static Script Model(string id) { return w.Desk.Items().First(s => s.Id == id); }
    static List<string> Lines(Control c) { var t = Named<Table>(c, T.AreaName(Area.Catalog)); return Enumerable.Range(0, t.RowCount).Select(i => (string)t[0, i].Value).ToList(); }

    // uma linha por macro, com a arma no detalhe
    static void Weapons(string own)
    {
        var aim = w.Host.Aim; aim.SelectProfile(own); w.Go(Area.Catalog); var c = w.AreaOf(Area.Catalog); c.View("generic-ar"); Wait();
        Is(Lines(c).Count(n => n.StartsWith("Rapid fire")) == 1 && Lines(c).Count(n => n.StartsWith("Quick switch com mira")) == 1, "uma linha por macro"); Shot("Catalogo-armas");
        Func<Choice> arm = () => Named<Choice>(c, T.WeaponTitle);
        Is(arm().Items.Count == w.Desk.Items().Count(s => s.Kind == "cadence"), "todas as armas no detalhe: " + arm().Items.Count);
        arm().Focus(); arm().SelectedItem = "Rapid fire · K-2"; Wait(150); Is(Lines(c).Contains("Rapid fire · K-2") && arm().Focused, "escolher a arma muda a linha e mantém o foco");
        var box = Named<TextBox>(c, T.FindScript); box.Text = "t77"; Wait(); Is(Lines(c).Count == 1 && Lines(c)[0] == "Rapid fire · T77", "busca por arma acha e já escolhe: " + string.Join(", ", Lines(c)));
        arm().SelectedItem = "Rapid fire · MP7"; Wait(150); Is(Lines(c)[0] == "Rapid fire · MP7", "outra arma, mesmo com a busca escrita"); box.Text = ""; Wait();
        Flip(c, "k2"); Is(aim.Current.Fonte.StartsWith("k2@"), "a chave liga a arma escolhida"); arm().SelectedItem = "Rapid fire · P90"; Wait(150);
        Is(aim.Current.Fonte.StartsWith("k2@") && w.Desk.OnCount == 1, "olhar outra arma não troca nada"); Shot("Catalogo-outra-arma");
        var ask = w.Desk.Ask; w.Desk.Ask = t => true; Button_(c, T.UseWeapon).PerformClick(); Wait(150); Is(aim.Current.Fonte.StartsWith("p90@"), "Usar esta arma troca"); w.Desk.Ask = ask;
        arm().SelectedItem = "Rapid fire · K-2"; Wait(150); var table = Named<Table>(c, T.AreaName(Area.Catalog)); table.Focus(); Press(Keys.Space); Wait(150); Is(w.Desk.OnCount == 0, "a chave da linha desliga a arma ligada, mesmo olhando outra");
        Undo.Clear();
    }

    // antes de ligar: o texto perto da chave e a pergunta só quando algo da pessoa sai de cena
    static void Warns(string own)
    {
        var aim = w.Host.Aim; var ask = w.Desk.Ask; int asked = 0; string said = null; w.Desk.Ask = t => { asked++; said = t; return false; };
        aim.SelectProfile(own); w.Go(Area.Catalog); var c = w.AreaOf(Area.Catalog); c.View("k2"); Wait();
        Is(Shows(c, T.TurningOn(own, false)), "diz o que ligar faz com o perfil"); Flip(c, "k2"); Is(asked == 0 && aim.Current.Ligado, "perfil sem nada da pessoa: não pergunta"); Is(!Shows(c, T.TurningOn(own, false)), "ligado, o aviso some"); Flip(c, "k2");
        var mine = new Profile { Nome = "Meu fuzil", Disparo = FireMode.Cadencia, CadenciaRpm = 750 }; aim.AddProfile(mine); string name = aim.Current.Nome, before = aim.TextOf(name); Wait(150);
        Flip(c, "k2"); Is(asked == 1 && said == T.ReplaceMine(name, T.ScriptName(Model("k2")), false) && aim.TextOf(name) == before, "perfil com ajustes da pessoa: pergunta, e sem o sim nada muda");
        Flip(c, "crosshair-x-sniper"); Is(asked == 1 && aim.Current.Ligado, "a mira do catálogo não pergunta se a pessoa não usa mira"); Flip(c, "crosshair-x-sniper"); Is(aim.TextOf(name) == before, "e devolve");
        w.Desk.State.RegrasVistas.Clear(); Flip(c, "k2"); Is(asked == 2 && said.Contains(T.GameRules("Point Blank")) && said.Contains(T.ReplaceMine(name, T.ScriptName(Model("k2")), false)), "regra e troca numa pergunta só"); w.Desk.State.RegrasVistas.Add("Point Blank"); asked = 1;
        w.Desk.Ask = ask; Modal(() => Flip(c, "k2"), f => { Picture(f, "Pergunta-perfil"); Named<Toggle>(f, T.SilentAsk).Checked = true; Button_(f, T.TurnOn).PerformClick(); }); Wait(150);
        Is(aim.Current.Ligado && w.Desk.State.SemPergunta, "com o sim, liga e guarda a escolha de não perguntar"); Flip(c, "k2"); Is(aim.TextOf(name) == before, "desligar devolve o perfil letra por letra");
        w.Desk.Ask = t => { asked++; return false; }; Flip(c, "k2"); Is(asked == 1 && aim.Current.Ligado, "não pergunta de novo"); Flip(c, "k2");
        Named<Btn>(c, T.MoreActions).PerformClick(); Wait(); Menus.Last.Items.Cast<ToolStripItem>().First(i => i.Text == T.AskAgain || i.AccessibleName == T.AskAgain).PerformClick(); Menus.Last.Close(); Is(!w.Desk.State.SemPergunta, "dá para voltar a perguntar");
        w.Desk.Ask = ask; aim.RemoveProfile(); aim.SelectProfile(own); Undo.Clear(); Wait();
    }

    // "Para": jogos, programas e sites, acessibilidade; lembra o último
    static void Targets_(string dir)
    {
        w.Go(Area.Catalog); var c = w.AreaOf(Area.Catalog); c.View("k2"); Wait(); var to = Named<Choice>(c, T.TargetTitle); int all = Lines(c).Count;
        Is((string)to.SelectedItem == T.AllTargets && to.Items.Contains("Point Blank") && to.Items.Contains("Microsoft Excel") && to.Items.Contains(T.Access), "lista de alvos: " + to.Items.Count);
        to.SelectedItem = "Microsoft Excel"; Wait(); Is(Lines(c).Count > 0 && Lines(c).Count == w.Desk.Items().Count(s => s.Game == "Microsoft Excel"), "só os do Excel"); Shot("Catalogo-excel");
        to.SelectedItem = "Point Blank"; Wait(); Is(Lines(c).Any(n => n.StartsWith("Rapid fire")) && Lines(c).Contains("Bunny hop") && Lines(c).Count < all, "Point Blank traz os dele e os de qualquer jogo, nenhum de programa");
        to.SelectedItem = T.Access; Wait(); Is(Lines(c).Count == w.Desk.Items().Count(s => s.Id.StartsWith("acesso-")), "acessibilidade num lugar só");
        to.SelectedItem = "Microsoft Excel"; Named<TextBox>(c, T.FindScript).Text = "youtube"; Wait(); Shot("Catalogo-em-outro"); Button_(c, T.SearchAll).PerformClick(); Wait();
        Is(Lines(c).Count > 0 && Named<TextBox>(c, T.FindScript).Text == "youtube" && (string)to.SelectedItem == T.AllTargets, "busca sem resultado aqui oferece procurar em todos"); Named<TextBox>(c, T.FindScript).Text = "";
        to.SelectedItem = "Microsoft Excel"; Wait(); w.Finish(); Wait(100);
        var clock = System.Diagnostics.Stopwatch.StartNew(); Open(dir); w.Go(Area.Macros); Wait();
        clock.Restart(); w.Go(Area.Catalog); w.Update(); double open = clock.Elapsed.TotalMilliseconds; c = w.AreaOf(Area.Catalog); to = Named<Choice>(c, T.TargetTitle);
        Is((string)to.SelectedItem == "Microsoft Excel" && Lines(c).Count < all, "abre no último escolhido");
        clock.Restart(); to.SelectedItem = T.AllTargets; w.Update(); double wide = clock.Elapsed.TotalMilliseconds;
        var typed = new List<double>(); foreach (var x in new[] { "c", "co", "col", "colar", "" }) { clock.Restart(); Named<TextBox>(c, T.FindScript).Text = x; w.Update(); typed.Add(clock.Elapsed.TotalMilliseconds); }
        Is(open < 600 && wide < 300 && typed.Max() < 300, "tempo na tela, em ms: abrir " + open.ToString("0") + ", mostrar todos " + wide.ToString("0") + ", cada letra até " + typed.Max().ToString("0")); // folga para computador ocupado
    }

    // macro pronta: do detalhe a Macros, com o que foi mostrado
    static void Ready()
    {
        w.Host.StopAll(); w.Go(Area.Catalog); var c = w.AreaOf(Area.Catalog); var open = CatalogArea.OpenUrl; string page = null; CatalogArea.OpenUrl = u => page = u;
        c.View("acesso-arrastar-com-trava"); Wait(); int had = w.Host.Rows.Count();
        Is((string)Named<Choice>(c, T.ShortcutField).SelectedItem == T.WithoutShortcut && Shows(c, T.EverywhereNote) && All(c).OfType<Line_>().Any(l => l.Visible && (l.AccessibleDescription ?? "").Length > 0 || All(l).OfType<Txt>().Any(t => t.Text.Contains(w.Host.Aim.Settings.Gravar + " já é usado"))), "F9 já é de gravar movimentos: o padrão é sem atalho"); Shot("Pronta-trava");
        Button_(c, T.AddMine).PerformClick(); Wait(150); var macros = (MacrosArea)w.AreaOf(Area.Macros); var m = macros.Chosen;
        Is(macros.Visible && w.Host.Rows.Count() == had + 1 && (string)m["Nome"] == "Arrastar sem segurar o botão" && (string)m["Ligar"] == Config.None && (string)m["Modo"] == Config.Toggle && !w.Host.Enabled(m), "entra em Macros, escolhida, sem atalho e desligada"); Shot("Pronta-em-Macros"); w.Host.Remove(m);

        var free = w.Desk.Items().First(s => s.Macro != null && s.Macro.Ligar == "Mouse lateral 1" && MacroHost.Direct(s.Macro.AddTo(Config.Create(), "x"))); w.Go(Area.Catalog); c.View(free.Id); Wait(); Shot("Pronta-lateral");
        Is((string)Named<Choice>(c, T.ShortcutField).SelectedItem == T.UseThis("Mouse lateral 1") && Shows(c, T.SideNote) && Shows(c, free.About.Untested), "atalho livre: sugerido, com o aviso do botão lateral e o que não foi testado");
        var pick = Named<Choice>(c, T.ShortcutField); pick.Focus(); pick.SelectedIndex = 1; Wait(150); Is(All(c).OfType<StepList>().Any(x => x.AccessibleName.Contains("sem atalho")) && Named<Choice>(c, T.ShortcutField).Focused, "sem atalho: o texto muda junto");
        Named<Choice>(c, T.ShortcutField).SelectedIndex = 0; Wait(150); Is(!Named<Choice>(c, T.ShortcutField).Items.Contains(T.AllSets) && !All(c).OfType<Choice>().Any(x => x.Visible && x.AccessibleName == T.Set), "sem conjunto ligado ao programa, não oferece conjunto");
        Button_(c, T.AddMine).PerformClick(); Wait(150); m = macros.Chosen; Is((string)m["Ligar"] == "Mouse lateral 1" && (string)m["Camada"] == Config.AllLayers && w.Host.Enabled(m) && Shows(w, "já responde a Mouse lateral 1"), "com atalho: responde, e a faixa diz");
        w.Go(Area.Catalog); Wait(); Is((string)Named<Choice>(c, T.ShortcutField).SelectedItem == T.WithoutShortcut, "de novo o mesmo item: o atalho já está em uso"); w.Host.Remove(m);

        // conjunto que a pessoa já ligou ao programa: oferecido, nunca escolhido sozinho
        var linked = w.Desk.Items().First(s => s.Macro != null && s.About.Process != ""); w.Host.Settings["ConjuntoSozinho"] = true; w.Host.Settings["Programa2"] = linked.About.Process; c.View(linked.Id); Wait(150);
        var set = Named<Choice>(c, T.Set); Is((string)set.SelectedItem == T.AllSets && set.Items.Count == 2, "conjunto do programa oferecido, sem escolher por ela"); set.SelectedIndex = 1; Wait(150); Is(!Shows(c, T.EverywhereNote), "no conjunto, some o aviso de valer em tudo"); Shot("Pronta-conjunto");
        Button_(c, T.AddMine).PerformClick(); Wait(150); Is((string)macros.Chosen["Camada"] == "2" && (string)w.Host.Settings["Programa2"] == linked.About.Process, "entra no conjunto escolhido"); w.Host.Remove(macros.Chosen); w.Host.Settings["ConjuntoSozinho"] = false; w.Host.Settings["Programa2"] = "";

        w.Go(Area.Catalog); c.View("poe-refugio"); Wait(); Is(Shows(c, T.TypesGame), "macro que digita texto avisa que sai na janela da frente"); c.View("terraria-pocoes"); Wait(); Is(!Shows(c, T.TypesGame), "e a que não digita, não avisa");
        var ruled = w.Desk.Items().First(s => s.Id == "youtube-voltar-30s"); w.Go(Area.Catalog); c.View(ruled.Id); Wait(); Is(page == null, "nenhum endereço abre sozinho"); All(c).OfType<Btn>().First(b => b.Visible && b.AccessibleDescription == ruled.About.RuleUrl).PerformClick();
        Is(page == ruled.About.RuleUrl && Shows(c, ruled.About.Rule), "regra com resumo e endereço, que abre no clique"); CatalogArea.OpenUrl = open; Shot("Pronta-regra");
        var table = Named<Table>(c, T.AreaName(Area.Catalog)); had = w.Host.Rows.Count(); table.Focus(); Press(Keys.Space); Wait(100); Is(w.Host.Rows.Count() == had && w.Desk.OnCount == 0, "Espaço não faz nada em macro pronta"); w.Go(Area.Macros); Undo.Clear();
    }

    // guardar num arquivo e trazer de volta, pelos botões
    static void Carry(string dir)
    {
        var open = Transfer.AskOpen; var save = Transfer.AskSave; string file = Path.Combine(dir, "ida e volta.mousero"), offered = null; var macros = (MacrosArea)w.AreaOf(Area.Macros);
        Action<Control, string> press = (c, name) => Named<Btn>(c, name).PerformClick(); Func<Form, Table> list = f => Named<Table>(f, T.BundleItems);
        try
        {
            Transfer.AskSave = (o, name) => { offered = name; return file; }; Transfer.AskOpen = o => file;
            w.Go(Area.Macros); macros.View("Minha sequência"); Wait(); int count = w.Host.Rows.Count(), profiles = w.Host.Aim.Names().Length;
            Modal(() => macros.Actions().First(i => i.AccessibleName == T.ExportMacro).PerformClick(), f => { Is(Button_(f, "Exportar 1").Enabled, "só a macro escolhida vem marcada"); Picture(f, "Exportar"); Button_(f, "Exportar 1").PerformClick(); });
            Is(offered == "Minha sequência.mousero" && Bundle.Open(file).Single().Name == "Minha sequência" && Shows(w, T.Exported(1, 0)), "uma macro no arquivo, com o nome dela");
            w.Go(Area.Options); Wait(); Named<Btn>(w.AreaOf(Area.Options), T.ImportFile).Focus(); Wait(); Shot("Seus-dados"); Modal(() => press(w.AreaOf(Area.Options), T.ExportAll), f => Button_(f, "Exportar " + (count + profiles)).PerformClick());
            Is(File.Exists(file) && Bundle.Open(file).Count == count + profiles && Shows(w, T.Exported(count, profiles)), "Exportar tudo leva macros e perfis");
            Modal(() => press(w.AreaOf(Area.Options), T.ImportFile), f => { }); Is(w.Host.Rows.Count() == count, "fechar a janela não importa nada");

            Files.WriteAtomic(file, "{\"Formato\":\"mousero\",\"Versao\":1,\"Macros\":[{\"Nome\":\"De fora\",\"Tipo\":\"passos\",\"Ligar\":\"Num 5\",\"Passos\":[{\"Tecla\":\"Q\"}]},{\"Nome\":\"Outra de fora\",\"Ligar\":\"Num 6\"},{\"Nome\":\"Quebrada\",\"Vezes\":-1}]}");
            string before = Values(Path.Combine(dir, "iniciante", "config.xml"));
            Modal(() => Transfer.Import(w), f =>
            {
                Is(Shows(f, T.ImportNote(1, 0, 1)) && Shows(f, T.AnswersNow("Num 5")) && Shows(f, "Ao apertar Num 5: Q."), "avisa a que já responde, a que tem defeito, e diz o que a escolhida faz"); Picture(f, "Importar");
                f.Activate(); var t = list(f); t.Focus(); t.Chosen = 2; Is(Shows(f, "Não entra: repetições fora da faixa."), "diz por que a quebrada não entra"); Press(Keys.Space); Is(Button_(f, "Importar 2").Enabled, "e não deixa marcar");
                t.Chosen = 1; Press(Keys.Space); Is(Button_(f, "Importar 1").Enabled, "espaço desmarca");
                Named<Toggle>(f, T.BareKeys).Checked = true; Is(!Shows(f, "assim que entra"), "sem atalhos, o aviso sai"); Picture(f, "Importar-sem-atalhos");
                Button_(f, "Importar 1").PerformClick();
            }); Wait(150);
            var got = w.Host.Rows.Where(m => ((string)m["Nome"]).Contains("de fora") || (string)m["Nome"] == "De fora").ToList();
            Is(got.Count == 1 && (string)got[0]["Ligar"] == Config.None && !w.Host.Enabled(got[0]) && Shows(w, T.Imported(1, 0)), "entrou só a marcada, sem atalho e parada"); Shot("Importado");
            Button_(w, T.UndoAction).PerformClick(); Wait(150); Is(Values(Path.Combine(dir, "iniciante", "config.xml")) == before, "Desfazer na faixa devolve tudo como estava");

            File.WriteAllText(file, "{\"Formato\":"); Transfer.Import(w); Wait(); Is(Shows(w, T.Failed(T.ImportFailed, T.NotOurs)), "arquivo cortado: a faixa diz"); Shot("Importar-erro");
            Transfer.Import(w, Path.Combine(dir, "nao-existe.mousero")); Wait(); Is(Application.OpenForms.Cast<Form>().All(f => !f.Modal), "arquivo que sumiu não abre janela");
            Func<string[], string> drop = names => Transfer.Dropped(new DataObject(DataFormats.FileDrop, names));
            Is(w.AllowDrop && drop(new[] { file }) == file && drop(new[] { file, file }) == null && drop(new[] { "x.exe" }) == null && Transfer.Dropped(new DataObject("texto")) == null, "soltar na janela: só um arquivo .mousero");
        }
        finally { Transfer.AskOpen = open; Transfer.AskSave = save; }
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
        var fine = w.AreaOf(Area.Moves); fine.View(T.MoveTabs[2] + "+"); Wait(); Func<string, bool> usable = n => !Named<TextBox>(fine, n).ReadOnly; string state = usable(T.ScaleX) + " " + usable(T.ScaleY) + " " + usable(T.VaryNumber) + " " + Named<Toggle>(fine, T.Vary).Enabled; bool idle = !usable(T.ScaleX) && !usable(T.ScaleY) && usable(T.VaryNumber) == (aim.Current.PulsoJitter > 0) && !Named<Toggle>(fine, T.Vary).Enabled;
        aim.Current.Disparo = FireMode.Cadencia; aim.ProfileEdited(); Wait(400); Is(idle && usable(T.ScaleX) && Named<Toggle>(fine, T.Vary).Enabled, "com cliques repetidos, o que só muda o traço fica desativado: " + idle + " " + state); aim.Current.Disparo = FireMode.Pulsos; aim.ProfileEdited(); fine.View(T.MoveTabs[0]); Wait();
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
        foreach (var s in w.Desk.Items().Where(s => s.Macro == null)) { var n = w.Desk.Duplicate(s); if (n == null || read(n).Fonte != null || s.Kind != "crosshair" && !Catalog.UsesCycle(read(n)) && read(n).Problem() != null) { bad++; Console.WriteLine("   " + s.Id); } }
        Is(bad == 0 && library() == before, "os " + w.Desk.Items().Count(s => s.Macro == null) + " modelos duplicam, e o catálogo segue igual");
        w.Go(Area.Catalog); c.View("crosshair-x-sniper"); Wait(); Button_(c, T.Duplicate).PerformClick(); Wait(); Button_(w, T.OpenCopy).PerformClick(); Wait(); Is(w.AreaOf(Area.Look).Visible && aim.Current.MiraLigada && aim.Current.Fonte == null, "a cópia da mira abre em Mira fixa");
        foreach (var n in aim.Names().Where(n => n.Contains(T.CopySuffix) && n != own).ToList()) { aim.SelectProfile(n); aim.RemoveProfile(); }
        aim.SelectProfile(own); Undo.Clear(); Wait(); Is(aim.TextOf(own) == mine, "o perfil da pessoa termina igual");
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr Send(IntPtr w, int msg, IntPtr wp, IntPtr lp);

    // aperto e soltura como o Windows entrega; ms = quanto o dedo fica no botão, com a janela atualizando no meio
    static void Click(Control c, int x, int y, int ms, Action between = null, int down = 0x201)
    {
        var at = (IntPtr)(y << 16 | x & 0xFFFF);
        PostMessage(c.Handle, down, (IntPtr)1, at); if (ms > 0) { Wait(20); if (between != null) between(); Wait(ms); }
        if (!c.IsDisposed) PostMessage(c.Handle, 0x202, IntPtr.Zero, at);
        Wait(30);
    }

    static IntPtr Spot(int x, int y) { return (IntPtr)(y << 16 | x & 0xFFFF); }
    // abre a janela de tecla e gira a roda nela
    static string Turn(int delta, ICollection<string> allowed)
    {
        string got = null;
        Modal(() => got = KeyDialog.Ask(w, T.TurnOn, allowed, Config.None), f => { Wait(450); Send(f.Handle, 0x20A, (IntPtr)(delta << 16), IntPtr.Zero); Wait(50); });
        return got;
    }
    static void Held(params int[] keys) { var state = new byte[256]; foreach (int k in keys) state[k] = 128; SetKeyboardState(state); }

    // aperta em "from", passa pelos pontos e solta no último, com a janela atualizando no meio
    static void Drag(Control c, int ms, Action between, params Point[] way)
    {
        PostMessage(c.Handle, 0x201, (IntPtr)1, Spot(way[0].X, way[0].Y)); Wait(20);
        foreach (var p in way.Skip(1)) { Held(1); PostMessage(c.Handle, 0x200, (IntPtr)1, Spot(p.X, p.Y)); Application.DoEvents(); }
        if (between != null) between(); Wait(ms); Held();
        PostMessage(c.Handle, 0x202, IntPtr.Zero, Spot(way.Last().X, way.Last().Y)); Wait(30);
    }

    // passos: escolher vários, mudar juntos, arrastar, apagar, momentos
    static void ManySteps(MacrosArea area, List<DataRow> rows, int Beats)
    {
        var m = rows[7]; w.Host.RemoveSteps(Config.StepRows(m).ToList());
        foreach (var k in "ABCDEF") w.Host.SetStep(w.Host.AddStep(m), "Tecla", k.ToString());
        area.View("Macro 6"); Wait(150); Undo.Clear();
        var t = area.Editor.StepTable; var page = (Stack)t.Parent;
        Func<string> order = () => string.Join("", Config.StepRows(m).Select(s => (string)s["Tecla"])), picked = () => string.Join(",", t.Picked);
        Func<int, int, Point> cell = (r, c) => { var b = t.GetCellDisplayRectangle(c, r, false); return new Point(b.X + b.Width / 2, b.Y + b.Height / 2); };
        Action<int, int, int> click = (r, key, ms) => { if (key != 0) Held(key); Click(t, cell(r, 0).X, cell(r, 0).Y, ms, () => w.Host.Set(rows[6], "Nome", "Durante " + r + key + ms)); Held(); };
        click(1, 0, Beats); click(3, 17, Beats); Is(picked() == "1,3", "Ctrl escolhe mais um, com clique demorado: " + picked());
        w.Host.Set(rows[6], "Nome", "Mais um"); Wait(Beats); Is(picked() == "1,3" && area.Editor.ToolsOn && area.Editor.Tools.Visible, "a escolha sobrevive à atualização da tela, e a barra aparece");
        click(3, 17, 0); Is(picked() == "1", "Ctrl de novo tira"); click(4, 16, Beats); Is(picked() == "1,2,3,4", "Shift escolhe até ali: " + picked());
        Action<Keys> key_ = k => { Held(16); Send(t.Handle, 0x100, (IntPtr)(int)k, (IntPtr)1); Held(); }; key_(Keys.Up); Is(picked() == "1,2,3", "Shift+seta encolhe: " + picked()); key_(Keys.Down);

        var hold = Named<TextBox>(area.Editor.Tools, T.ForPicked(T.Keep)); hold.Focus(); hold.Text = "71"; Wait(Beats); Is(hold.Text == "71", "atualizar não apaga o número da barra"); Send(hold.Handle, 0x100, (IntPtr)13, (IntPtr)1); Wait();
        Func<string> holds = () => string.Join(" ", Config.StepRows(m).Select(s => s["Segurar"])); Is(holds() == "30 71 71 71 71 30" && picked() == "1,2,3,4", "Manter muda nos quatro: " + holds());
        var act = Named<Choice>(area.Editor.Tools, T.Action); act.SelectedIndex = 1; Wait(); Is(Config.StepRows(m).Count(s => (string)s["Acao"] == Config.Down) == 4, "Ação muda nos quatro");
        Undo.Back(); Wait(120); Is(Config.StepRows(m).All(s => (string)s["Acao"] == Config.Click) && holds() == "30 71 71 71 71 30", "um Desfazer volta só a última mudança"); Undo.Back(); Wait(120); Is(holds() == "30 30 30 30 30 30" && !Undo.Any, "e outro, a anterior");
        t.Focus(); t.CurrentCell = t[1, 0]; click(0, 0, 0); click(2, 17, 0); t.CurrentCell = t.CurrentCell; hold.Focus(); hold.Text = "abc"; Send(hold.Handle, 0x100, (IntPtr)13, (IntPtr)1); Is(holds() == "30 30 30 30 30 30" && Shows(area.Editor.Tools, T.UseWhole), "número errado não vale e diz por quê"); hold.Text = "";

        click(0, 0, 0); Drag(t, Beats, () => { w.Host.Set(rows[6], "Nome", "Arrastando"); Is(t.Dragging, "arrastando"); }, cell(0, 0), cell(1, 0), cell(3, 0), new Point(cell(3, 0).X, cell(3, 0).Y + 12));
        Is(order() == "BCDAEF" && picked() == "3", "arrastar devagar leva o passo: " + order() + " " + picked()); Undo.Back(); Wait(120); Is(order() == "ABCDEF" && !Undo.Any, "um Desfazer devolve a ordem: " + order());
        click(1, 0, 0); click(4, 17, 0); Drag(t, 0, null, cell(4, 0), cell(2, 0), new Point(cell(0, 0).X, cell(0, 0).Y - 10)); Is(order() == "BEACDF" && picked() == "0,1", "o bloco escolhido vai junto: " + order() + " " + picked());
        Undo.Back(); Wait(120); Is(order() == "ABCDEF", "e volta com um Desfazer"); 
        click(1, 0, 0); click(2, 17, 0); Click(t, cell(2, 0).X, cell(2, 0).Y, Beats); Is(picked() == "2" && order() == "ABCDEF", "clique simples sobre vários deixa só aquele");
        Drag(t, 30, null, cell(2, 0), new Point(cell(2, 0).X + 9, cell(2, 0).Y + 7)); Is(order() == "ABCDEF" && picked() == "2" && !t.Dragging, "tremer o dedo não move");
        Drag(t, 30, () => { PostMessage(t.Handle, 0x100, (IntPtr)27, (IntPtr)1); Wait(20); }, cell(2, 0), cell(5, 0)); Is(order() == "ABCDEF", "Esc no meio desiste: " + order());
        t.Focus(); click(1, 0, 0); click(2, 17, 0); Is(area.Move_(1) && order() == "ADBCEF" && picked() == "2,3", "Alt+seta move o bloco: " + order()); area.Move_(-1); Is(order() == "ABCDEF" && picked() == "1,2", "e volta: " + order());
        Click(t, cell(1, 5).X + 10, cell(1, 5).Y, Beats); Is(order() == "ADBCEF" && picked() == "2,3", "a seta da linha leva o bloco: " + order()); Undo.Clear();
        t.Focus(); Is(area.Remove() && order() == "ADEF", "apagar vários: " + order()); Undo.Back(); Wait(120); Is(order() == "ADBCEF" && !Undo.Any, "um Desfazer traz todos: " + order());

        // página rolada: apertar um passo não faz a página pular
        foreach (var k in "GHIJKLMNOPQRSTUVXZ") w.Host.SetStep(w.Host.AddStep(m), "Tecla", k.ToString());
        area.Reload(); Named<MacroList>(area, T.MacroListName).Focus(); page.AutoScrollPosition = new Point(0, 400); Wait(150); int was = page.AutoScrollPosition.Y; click(15, 0, Beats); Is(was < -100 && page.AutoScrollPosition.Y == was && picked() == "15", "página rolada fica no lugar: " + was + " " + page.AutoScrollPosition.Y + " " + picked());
        Drag(t, 900, null, cell(15, 0), new Point(cell(15, 0).X, page.Height - t.Top - 6)); Is(page.AutoScrollPosition.Y < was && t.Picked[0] > 17, "arrastar até a borda rola a página: " + page.AutoScrollPosition.Y + " " + picked());

        // três momentos
        w.Host.RemoveSteps(Config.StepRows(m).Skip(4).ToList()); w.Host.Set(m, "Modo", Config.ByPhase); area.Reload(); Undo.Clear(); string now = order();
        Func<string> phases = () => string.Join(" ", Config.Phases.Select(p => string.Join("", Config.StepRows(m).Where(s => (string)s["Fase"] == p).Select(s => (string)s["Tecla"]))));
        Is(t.RowCount == 7 && !t.IsStep(0) && t.IsStep(1) && !t.IsStep(5) && !t.IsStep(6), "um título para cada momento, mesmo vazio");
        click(2, 0, 0); page.AutoScrollPosition = new Point(0, 999); Drag(t, Beats, null, cell(2, 0), cell(4, 0), new Point(cell(5, 0).X, cell(5, 0).Y + 12)); Is(phases() == "ABC D " || phases() == "" + now[0] + now[2] + now[3] + " " + now[1] + " ", "arrastar para outro momento muda o momento: " + phases());
        Undo.Back(); Wait(120); Is(phases() == now + "  ", "com um Desfazer: " + phases());
        click(4, 0, 0); area.Move_(1); Is(phases() == now.Substring(0, 3) + " " + now[3] + " ", "Alt+seta passa do título: " + phases()); area.Move_(1); Is(phases() == now.Substring(0, 3) + "  " + now[3], "e do outro: " + phases()); area.Move_(1); area.Move_(-1); area.Move_(-1); Is(phases() == now + "  ", "e volta: " + phases());
        click(1, 0, 0); click(2, 17, 0); Named<Choice>(area.Editor.Tools, T.PhaseField).SelectedIndex = 2; Wait(); Is(phases() == now.Substring(2) + "  " + now.Substring(0, 2) && t.Picked.Length == 2, "o momento muda pela barra: " + phases());
        int plus = t.GetCellDisplayRectangle(5, 3, false).X + 20; Click(t, plus, cell(3, 0).Y, Beats); Is(phases().Split(' ')[1].StartsWith("Mouse"), "o + do título cria o passo naquele momento: " + phases());

        // sem mudança, nada se redesenha
        int painted = 0; PaintEventHandler count = (s, e) => painted++; Wait(200); t.Paint += count; area.Editor.Paint += count; list_(area).Paint += count; Wait(600); Is(painted == 0, "parada, a tela não se redesenha: " + painted); t.Paint -= count; area.Editor.Paint -= count;
        w.Host.Set(m, "Modo", Config.Once); area.Reload(); Undo.Clear();
    }
    static MacroList list_(MacrosArea area) { return Named<MacroList>(area, T.MacroListName); }

    // também em --test macros: não depende do foco nem do mouse de verdade. Devolve quantos falharam.
    public static int Clicks(string dir)
    {
        const int Beats = 350; // três atualizações da janela
        int before = failed; float scale = MainWindow.TestScale; var send = Runner.Send; string warning;
        Native.DpiAware(); Application.EnableVisualStyles();
        MainWindow.TestScale = 1; Native.Isolated = true; Runner.Send = (k, d) => { };
        System.Threading.ThreadExceptionEventHandler broke = (s, e) => Is(false, "erro na janela: " + e.Exception); Application.ThreadException += broke;
        Directory.CreateDirectory(dir); string path = Path.Combine(dir, "config.xml");
        var ds = Config.Load(path, out warning);
        for (int i = 0; i < 30; i++) { var m = Config.AddMacro(ds, i % 2 == 0 ? Config.Sequence : Config.Mouse, "Macro " + i); m["Ligar"] = "Ctrl+" + (i % 9 + 1); if (i % 2 == 0) for (int n = 0; n < 3; n++) Config.AddStep(ds, m["id"], "QWE".Substring(n, 1), Config.Click, 30, 100); else m["Gatilho"] = "Mouse direito"; }
        Config.Save(ds, path); Undo.Clear();
        var aim = new AimSettings { Titulo = "nenhum jogo, só teste", HudVisivel = false }; aim.DefaultKeys(new string[0]); File.WriteAllText(Path.Combine(dir, "mira.json"), Files.ToJson(aim.Normalize())); // sem jogo não há atalho registrado
        w = new MainWindow(path); w.StartPosition = FormStartPosition.Manual; w.Location = new Point(-4000, 0); w.Host.Aim.Player.Key = w.Host.Aim.Cycle.Send = (k, d) => { }; w.Host.Aim.Player.Move = (x, y) => { }; w.Show(); w.Go(Area.Macros); Wait(150);
        try
        {
            var area = (MacrosArea)w.AreaOf(Area.Macros); var list = Named<MacroList>(area, T.MacroListName);
            var rows = w.Host.Rows.OrderBy(m => (int)m["id"]).ToList();
            Func<int, Rectangle> row = i => list.GetItemRectangle(i);
            Func<int, bool> shows = i => list.SelectedIndex == i && area.Chosen == rows[i] && area.Editor.Row == rows[i];

            // toda a linha abre a macro, por mais devagar que seja o clique; só a chave não
            var points = new Dictionary<string, Point> { { "nome", new Point(80, 16) }, { "resumo", new Point(80, 34) }, { "tecla", new Point(row(0).Width - 24, 25) }, { "vazio à direita", new Point(210, 40) }, { "ao lado da chave", new Point(57, 25) }, { "canto acima da chave", new Point(30, 4) }, { "beirada esquerda", new Point(2, 25) } };
            foreach (var p in points)
                foreach (int ms in new[] { 0, Beats })
                {
                    area.View("Macro 0"); Wait(20); // linha 1
                    Click(list, p.Value.X, row(3).Y + p.Value.Y, ms); bool now = shows(3); Wait(120);
                    Is(now && shows(3), "clique " + (ms == 0 ? "rápido" : "demorado") + " na linha: " + p.Key);
                }
            area.View("Macro 0"); Click(list, 80, row(4).Y + 16, 0); Click(list, 80, row(4).Y + 16, 0, null, 0x203); Wait(120); Is(shows(4), "clique duplo");
            Click(list, 80, row(2).Y + 16, Beats, () => { w.Host.Set(rows[2], "Nome", "Outro nome"); w.Host.Set(rows[5], "Ligar", "F9"); }); Is(shows(2), "a macro muda durante o clique");
            for (int i = 3; i < 6; i++) { Send(list.Handle, 0x100, (IntPtr)(int)Keys.Down, (IntPtr)1); Wait(150); Is(shows(i), "seta para a linha " + i); }

            // lista rolada: a linha certa, sem pular de lugar
            list.TopIndex = 15; Wait(120); Click(list, 80, row(18).Y + 16, Beats, () => w.Host.Set(rows[17], "Nome", "Renomeada")); Wait(150);
            Is(shows(18) && list.TopIndex == 15, "lista rolada: linha " + list.SelectedIndex + ", topo " + list.TopIndex);
            list.TopIndex = 3; Wait(250); Is(list.TopIndex == 3, "rolar não é desfeito"); 
            w.Host.Set(rows[20], "Nome", "Longe"); Wait(250); Is(list.TopIndex == 3, "nem quando uma macro muda: topo " + list.TopIndex);
            list.TopIndex = 0;

            // a chave liga e desliga sem trocar de macro, e diz por que não ligou
            Is(!w.Host.Enabled(rows[4]), "começa desligada"); Click(list, 30, row(4).Y + 25, Beats); Is(w.Host.Enabled(rows[4]) && shows(18), "a chave liga sem trocar de macro");
            Click(list, 30, row(4).Y + 25, 0); Is(!w.Host.Enabled(rows[4]), "e desliga");
            w.Host.Set(rows[4], "Ligar", Config.None); Click(list, 30, row(4).Y + 25, 0); Is(!w.Host.Enabled(rows[4]) && All(w).OfType<Banner>().Any(b => b.Visible && b.Message == T.CannotTurnOn((string)rows[4]["Nome"], T.NeedsShortcut)), "faltando o atalho, a faixa diz");
            w.Host.Set(rows[4], "Ligar", "Ctrl+4");

            // o que estava sendo digitado vale ao trocar de macro e ao ir para o jogo
            Click(list, 80, row(4).Y + 16, 0); var hold = Named<TextBox>(area, T.KeepPressed); hold.Focus(); hold.Text = "77"; Click(list, 80, row(2).Y + 16, Beats);
            Is((int)rows[4]["Segurar"] == 77 && shows(2), "número digitado fica ao trocar de macro");
            Click(list, 80, row(4).Y + 16, 0); hold = Named<TextBox>(area, T.KeepPressed); hold.Focus(); hold.Text = "88"; Wait(250); Is(hold.Text == "88", "atualizar a tela não apaga o que se digita");
            Send(w.Handle, 0x6, (IntPtr)1, IntPtr.Zero); hold.Focus(); Send(w.Handle, 0x6, IntPtr.Zero, IntPtr.Zero); Is((int)rows[4]["Segurar"] == 88, "número digitado vale ao sair para o jogo");
            Click(list, 80, row(1).Y + 16, 0); var steps = area.Editor.StepTable; steps.Focus(); steps.CurrentCell = steps[3, 0]; steps.BeginEdit(true); steps.EditingControl.Text = "45"; Click(list, 80, row(2).Y + 16, 0);
            Is((int)Config.StepRows(rows[1]).First()["Segurar"] == 45, "tempo do passo fica ao trocar de macro");
            Click(list, 80, row(1).Y + 16, 0); steps = area.Editor.StepTable; Send(w.Handle, 0x6, (IntPtr)1, IntPtr.Zero); steps.Focus(); steps.CurrentCell = steps[3, 0]; steps.BeginEdit(true); steps.EditingControl.Text = "46"; Send(w.Handle, 0x6, IntPtr.Zero, IntPtr.Zero); Wait();
            Is((int)Config.StepRows(rows[1]).First()["Segurar"] == 46, "tempo do passo vale ao sair para o jogo");

            // setas do passo: só onde aparecem
            Func<string> order = () => string.Join("", Config.StepRows(rows[1]).Select(s => (string)s["Tecla"])); Func<int, Rectangle> arrows = i => steps.GetCellDisplayRectangle(5, i, false);
            steps.CurrentCell = steps[1, 0]; Click(steps, arrows(2).X + 17, arrows(2).Y + 15, 0); Is(order() == "QWE" && steps.Chosen == 2, "clicar onde ainda não há seta só escolhe a linha: " + order());
            Click(steps, arrows(2).X + 17, arrows(2).Y + 15, Beats, () => w.Host.Set(rows[6], "Nome", "Mudou")); Is(order() == "QEW" && steps.Chosen == 1, "a seta sobe o passo: " + order());
            Click(steps, arrows(1).X + 65, arrows(1).Y + 15, 0); Is(order() == "QEW", "o vazio depois das setas não move: " + order());

            ManySteps(area, rows, Beats); Click(list, 80, row(1).Y + 16, 0);

            // a roda escolhe a tecla
            Is(Turn(120, Config.Shortcuts) == "Roda para cima" && Turn(-120, Config.Shortcuts) == "Roda para baixo", "girar a roda escolhe"); Is(Turn(120, new[] { "A" }) == null, "onde ela não vale, não escolhe");

            // conjuntos: programa e título ficam salvos
            Modal(() => { using (var d = new SetShortcuts(w.Host)) d.ShowDialog(w); }, f =>
            {
                Is(!All(f).OfType<Choice>().Any(x => x.Visible), "sem trocar sozinho, os programas nem aparecem"); Named<Toggle>(f, T.SwitchAlone).Checked = true; Wait();
                var pick = Named<Choice>(f, T.ProgramOf("2")); Is(pick.Items.Count > 1 || Native.Isolated, "lista os programas abertos"); if (pick.Items.Count > 1) pick.SelectedIndex = 1; Named<TextBox>(f, T.TitleOf("2")).Text = "Planilha"; Button_(f, T.Close).PerformClick();
            });
            Is((bool)w.Host.Settings["ConjuntoSozinho"] && (string)w.Host.Settings["Titulo2"] == "Planilha", "conjunto: chave e título salvos"); w.Host.Settings["ConjuntoSozinho"] = false; w.Host.Settings["Programa2"] = w.Host.Settings["Titulo2"] = "";

            // lista aberta: a opção sob o ponteiro não volta sozinha
            var set = Named<Choice>(area, T.Set); set.DroppedDown = true; Wait(50); Send(set.Handle, 0x14E, (IntPtr)2, IntPtr.Zero); w.Host.Set(rows[6], "Nome", "Mudou de novo"); Wait(Beats);
            Is(set.DroppedDown && Send(set.Handle, 0x147, IntPtr.Zero, IntPtr.Zero) == (IntPtr)2, "lista de escolha aberta não é mexida"); set.DroppedDown = false; Wait(150);

            // o detalhe do catálogo não é refeito debaixo do dedo
            w.Go(Area.Catalog); Wait(); var c = w.AreaOf(Area.Catalog); c.View("k2"); Wait(); int names = w.Host.Aim.Names().Length; var twin = Button_(c, T.Duplicate);
            Click(twin, 20, 12, Beats, () => w.Desk.Mark(w.Desk.Items().First(s => s.Id == "k2"), i => i.Voto = 1)); Is(w.Host.Aim.Names().Length == names + 1, "botão do catálogo funciona mesmo com o detalhe mudando");
            var table = Named<Table>(c, T.AreaName(Area.Catalog)); int wanted = table.FirstDisplayedScrollingRowIndex + 1; if (wanted == table.Chosen) wanted++; var other = table.GetCellDisplayRectangle(0, wanted, false);
            Click(table, other.X + 90, other.Y + 15, Beats, () => w.Desk.Mark(w.Desk.Items().First(s => s.Id == "k2"), i => i.Voto = 0)); Is(table.Chosen == wanted, "clique demorado na tabela do catálogo");
        }
        catch (Exception e) { Is(false, "cliques: " + e); }
        finally { w.Finish(); Wait(50); Application.ThreadException -= broke; MainWindow.TestScale = scale; Native.Isolated = false; Runner.Send = send; Undo.Clear(); }
        return failed - before;
    }

    public static void Run(string dir, string pictures, string old)
    {
        Clicks(Path.Combine(dir, "cliques"));
        // nada aqui passa de 90 s: travou, diz onde
        new System.Threading.Thread(() => { System.Threading.Thread.Sleep(90000); Console.WriteLine("TRAVOU com: " + string.Join(", ", Application.OpenForms.Cast<Form>().Select(f => f.GetType().Name + " " + f.Visible))); Console.Out.Flush(); Environment.Exit(3); }) { IsBackground = true }.Start();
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
        for (int i = 0; i < 20 && macros.Chosen == null; i++) Wait(50); // a tela se atualiza 10 vezes por segundo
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
        OnOff(first, own); Copies(first, own); Weapons(own); Warns(own); Targets_(first); Ready(); catalog = w.AreaOf(Area.Catalog); macros = (MacrosArea)w.AreaOf(Area.Macros);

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
        var over = new RawTrace(); for (int i = 0; i < 20; i++) { over.T.Add(i * 10); over.Dx.Add(3); over.Dy.Add(0); }
        w.Host.Aim.KeepRecording(over); bool replaced = w.Host.Aim.Current.Traco.Last().X > 50; Undo.Back(); Wait();
        Is(replaced && w.Host.Aim.Current.Nome == "Rodando" && w.Host.Aim.Current.Traco.Count == 11 && w.Host.Aim.Current.Traco.Last().Y == 40, "gravar por cima se desfaz");
        w.Activate(); w.Go(Area.Moves); w.AreaOf(Area.Moves).Focus_.Focus(); Wait(); Modal(() => Press(Keys.F2), f => Is(f.Text == T.RenameTitle, "F2 renomeia em Movimentos, mesmo sendo atalho no jogo"));

        // ir para o jogo com Alt+Tab não perde a cor digitada
        w.Go(Area.Look); Wait(); var code = Named<TextBox>(w.AreaOf(Area.Look), T.ColorCode); code.Focus(); code.Text = "#12AB34"; Send(code.Handle, 8, IntPtr.Zero, IntPtr.Zero); Wait();
        Is(w.Host.Aim.Current.MiraCorHex == "#12AB34", "cor digitada vale ao sair da janela: " + w.Host.Aim.Current.MiraCorHex);

        // jogo em uso: nada muda, e o pedido trocado é citado
        w.Desk.Ask = t => false; w.Desk.InGame = () => true; var items = w.Desk.Items(); string current = w.Host.Aim.Current.Nome;
        w.Desk.Apply(items.First(i => i.Id == "t77")); w.Desk.Apply(items.First(i => i.Id == "k2")); Wait();
        Is(w.Host.Aim.Current.Nome == current, "perfil não muda com o jogo em uso"); Is(Shows(w, "T77") && Shows(w, "K-2"), "diz qual pedido substituiu qual"); Shot("Em-espera");
        w.Desk.InGame = () => false;

        // janelas
        Modal(() => { using (var d = new SetShortcuts(w.Host)) d.ShowDialog(w); }, f => Picture(f, "Conjuntos"));
        Modal(() => { using (var d = new WhereDialog(w.Host)) d.ShowDialog(w); }, f => Picture(f, "Onde"));
        Modal(() => w.ShowSupport(false), f => Picture(f, "Apoiar"));
        bool stop = true; Modal(() => stop = Dialog.Ask(w, T.ConflictTitle, T.Conflict("O ciclo de disparo", "a macro “Fuzil”", "Mouse esquerdo"), T.TurnOffOther), f => Picture(f, "Conflito-janela")); Is(!stop, "fechar o aviso não desliga nada");
        Matching(); Carry(dir);
        Modal(() => w.Host.Aim.OpenCalibrator(w.Icon), f => Picture(f, "Medir-cadencia"));
        using (var h = new Hud()) { h.Display("Fuzil", "Ligado · Ferrolho", Theme.Signal, new Rectangle(0, 0, 800, 600)); Wait(); if (images != null) InterfaceTest.Shot(h, Path.Combine(images, "Aviso.png")); }
        w.Show(Tone.Error, T.TakenByOther("F9")); Wait(); Shot("Faixa-erro"); w.Show(Tone.Warn, T.PointerPrecision); Wait(); Shot("Faixa-aviso"); w.Show(Tone.Warn, T.Elevated("PointBlank"), T.ReopenElevated, () => { }); Wait(); Shot("Faixa-administrador");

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
