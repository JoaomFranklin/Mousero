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
    static readonly HashSet<string> problems = new HashSet<string>();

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

    public static void Run(string dir, string images, int only)
    {
        Native.Isolated = true;
        System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; // o teste cede a vez a quem está usando o computador
        Native.DpiAware();
        Application.EnableVisualStyles();
        foreach (float scale in only > 0 ? new[] { only / 100f } : new[] { 1f, 1.25f, 1.5f, 2f })
        {
            MainWindow.TestScale = scale;
            var path = Sample(Path.Combine(dir, "ui" + scale), false);
            using (var w = new MainWindow(path))
            {
                w.MaximumSize = new Size(8000, 8000);
                w.StartPosition = FormStartPosition.Manual; w.Location = new Point(-30000, 0); w.ShowInTaskbar = false; // fora da tela, sem tirar o foco de ninguém
                w.Show(); Settle();
                foreach (var size in new[] { new Size(900, 600), new Size(1180, 760), new Size(1280, 720), new Size(1366, 768), new Size(1920, 1080) })
                {
                    w.Size = new Size(Theme.S(size.Width), Theme.S(size.Height)); Settle();
                    foreach (Area a in Enum.GetValues(typeof(Area)))
                    {
                        w.Go(a); Settle();
                        foreach (var v in w.AreaOf(a).Views.ToList())
                        {
                            w.AreaOf(a).View(v); Settle();
                            string where = a + "/" + v + " " + size.Width + " a " + scale * 100 + "%";
                            Check(w, where);
                            if (images != null && images != "-" && scale == 1 && size.Width < 1900) Shot(w, Path.Combine(images, a + "-" + new string(v.Where(char.IsLetterOrDigit).ToArray()) + (v.EndsWith("+") ? "-mais" : v == "?" ? "vazio" : v == "~" ? "sequencia" : "") + (size.Width == 900 ? "-minimo" : "") + ".png"));
                        }
                    }
                }
                w.Finish();
            }
        }
        foreach (var p in problems.OrderBy(p => p)) Console.WriteLine(p);
        Console.WriteLine(problems.Count + " falhas na interface");
        if (problems.Count > 0) throw new Exception("FALHOU: interface");
    }

    public static void Shot(Form w, string file) { using (var b = new Bitmap(w.Width, w.Height)) { w.DrawToBitmap(b, new Rectangle(Point.Empty, w.Size)); b.Save(file, ImageFormat.Png); } }

    static string Name(Control c) { return c.GetType().Name + " \"" + (string.IsNullOrEmpty(c.Text) ? c.AccessibleName : c.Text) + "\""; }

    static Rectangle Real(Control c) { var r = c.Bounds; if (c is Pane) { int n = -Theme.S(((Pane)c).Room); r.Inflate(n, n); } return r; }

    public static List<string> Found(Form w, string where) { problems.Clear(); Check(w, where); return problems.ToList(); }

    static void Check(Control parent, string where)
    {
        var scroll = parent is ScrollableControl && ((ScrollableControl)parent).AutoScroll;
        var shown = parent.Controls.Cast<Control>().Where(c => c.Visible && c.Width > 0 && c.Height > 0 && !(c is ScrollBar)).ToList();
        foreach (var c in shown)
        {
            var r = Real(c); var room = parent.ClientRectangle;
            if (r.Left < 0 || r.Right > room.Width || !scroll && (r.Top < 0 || r.Bottom > room.Height)) problems.Add("fora do contêiner: " + Name(c) + " " + r + " em " + Name(parent) + " " + room.Size + " | " + where);
            var t = c as Txt;
            if (t != null && (t.Wrap ? t.HeightFor(t.Width) > t.Height + 1 : t.NeededWidth > t.Width && t.Text != "")) problems.Add("texto maior que o controle: " + Name(c) + " " + c.Size + " | " + where);
            if (c is Btn && ((Btn)c).NeededWidth > c.Width || c is TabBtn && ((TabBtn)c).NeededWidth > c.Width) problems.Add("texto maior que o botão: " + Name(c) + " | " + where);
            if (c is KeyField && c.Text != Config.None && Draw.KeysWidth(c.Text) + Theme.S(5) > c.Width) problems.Add("tecla maior que o campo: " + Name(c) + " | " + where);
            if (c.TabStop && (c is Btn || c is TextBox || c is Choice || c is Toggle || c is KeyField || c is Slider || c is Table || c is ListBox) && string.IsNullOrEmpty(c.AccessibleName) && string.IsNullOrEmpty(c is Btn ? c.Text : "")) problems.Add("sem nome acessível: " + c.GetType().Name + " em " + Name(parent) + " | " + where);
            if (!(c is Table)) Check(c, where);
        }
        for (int i = 0; i < shown.Count; i++) for (int k = i + 1; k < shown.Count; k++)
            { var x = Rectangle.Intersect(Real(shown[i]), Real(shown[k])); if (x.Width > 0 && x.Height > 0) problems.Add("sobrepostos: " + Name(shown[i]) + " e " + Name(shown[k]) + " " + x + " | " + where); }
    }
}
