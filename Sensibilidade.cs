using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

// Iguala o quanto a imagem anda na tela por movimento do mouse, perto da mira. Igualar a volta de 360° não basta:
// com outro campo de visão, a mesma volta passa mais rápido ou mais devagar na tela.
static class Sens
{
    public const double DefaultYaw = 0.022;

    // o mais novo entre as contas da Steam deste computador; null = não achou
    public static string Cs2File()
    {
        string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (string.IsNullOrEmpty(steam) || !Directory.Exists(Path.Combine(steam, "userdata"))) return null;
        return Directory.GetDirectories(Path.Combine(steam, "userdata"))
            .SelectMany(d => new[] { Path.Combine(d, @"730\local\cfg\cs2_user_convars_0_slot0.vcfg"), Path.Combine(d, @"730\remote\cs2_user_convars.vcfg") })
            .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }

    public static bool Parse(string text, out double sens, out double yaw)
    {
        if (!Number(text, "m_yaw", out yaw)) yaw = DefaultYaw;
        return Number(text, "sensitivity", out sens);
    }

    static bool Number(string text, string name, out double v)
    {
        var m = Regex.Match(text, "\"" + name + "\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase); v = 0;
        return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 && v < 100000;
    }

    // resolução em que o CS2 desenha; a imagem pode ser esticada para o monitor inteiro
    public static bool ParseVideo(string text, out Size size)
    {
        double w, h; bool ok = Number(text, "setting.defaultres", out w) & Number(text, "setting.defaultresheight", out h);
        size = new Size((int)w, (int)h); return ok;
    }

    // Contagens do mouse que, no CS2, levam um ponto do centro até pixels de distância na tela.
    // O campo de visão vertical do CS2 é fixo: meia altura = 0,75 da distância focal
    public static double Counts(double pixels, double sens, double yaw, Size render, Size monitor, bool stretched)
    {
        double focal = stretched ? monitor.Width / 2.0 / (0.75 * render.Width / render.Height) : monitor.Height / 2.0 / 0.75;
        return Math.Atan(pixels / focal) * 180 / Math.PI / (sens * yaw);
    }
}

// Uma tecla marca o começo e o fim do movimento; aqui só se lê o mouse, nada é enviado ao jogo
class TurnCounter
{
    public readonly Keys Mark;
    readonly Action started, away;
    readonly Action<long> done;
    readonly Func<bool> ready;
    long count;
    bool counting, held;
    public TurnCounter(Keys mark, Func<bool> ready, Action away, Action started, Action<long> done) { Mark = mark; this.ready = ready; this.away = away; this.started = started; this.done = done; }
    public long Count { get { return Math.Abs(count); } }

    public void Move(double t, int x, int y) { if (counting) count += x; }

    public void Key(double t, Keys k, bool down)
    {
        if (k != Mark) return;
        if (!down) { held = false; return; }
        if (held) return; // repetição da tecla segurada
        held = true;
        if (!ready()) { counting = false; away(); }
        else if (!counting) { count = 0; counting = true; started(); }
        else { counting = false; done(Count); }
    }
}

// Janelas abertas. De um navegador só dá para ver a aba que está na frente em cada janela.
static class Windows_
{
    public class Item { public IntPtr Handle; public string Title; }
    delegate bool Each(IntPtr w, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr w);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int index);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr w, StringBuilder text, int max);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int what, out int value, int size);

    // trocados nos testes
    public static Func<List<Item>> Open = Find;
    public static Func<IntPtr, bool> InFront = w => GetForegroundWindow() == w;
    public static Action<IntPtr> Bring = w => { if (IsIconic(w)) ShowWindow(w, 9); SetForegroundWindow(w); }; // 9: RESTORE

    static List<Item> Find()
    {
        var all = new List<Item>(); uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        EnumWindows((w, p) =>
        {
            uint pid; int cloaked; var text = new StringBuilder(300);
            GetWindowThreadProcessId(w, out pid);
            if (pid == me || !IsWindowVisible(w) || (GetWindowLong(w, -20) & 0x80) != 0 || GetWindowText(w, text, 300) == 0) return true; // 0x80: TOOLWINDOW
            if (DwmGetWindowAttribute(w, 14, out cloaked, 4) == 0 && cloaked != 0) return true; // app suspenso ou em outra área de trabalho
            all.Add(new Item { Handle = w, Title = text.ToString() });
            return true;
        }, IntPtr.Zero);
        return all;
    }

    // a escolhida antes, a página do jogo das Opções, o navegador se só houver um; na dúvida, a pessoa escolhe
    public static int Guess(IList<string> titles, string before, string page)
    {
        Func<Func<string, bool>, int> at = f => { for (int i = 0; i < titles.Count; i++) if (f(titles[i])) return i; return -1; };
        int n = string.IsNullOrEmpty(before) ? -1 : at(t => t == before);
        if (n < 0 && !string.IsNullOrEmpty(page)) n = at(t => t.IndexOf(page, StringComparison.OrdinalIgnoreCase) >= 0);
        Func<string, bool> browser = t => new[] { "Google Chrome", "Brave", "Edge", "Opera", "Vivaldi" }.Any(b => t.EndsWith(b));
        return n >= 0 ? n : titles.Count(browser) == 1 ? at(browser) : -1;
    }

    public static bool Alive(IntPtr w) { return w != IntPtr.Zero && IsWindow(w); }
}

// O que aparece por cima do jogo: um painel com o passo atual e, na página, o círculo do começo ou a linha do fim
class TurnGuide : Hud
{
    class Ring : Hud
    {
        readonly bool line;
        public Ring(bool line) { this.line = line; Opacity = 1; BackColor = TransparencyKey = Color.Black; Size = line ? new Size(8, 240) : new Size(72, 72); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (line) { e.Graphics.Clear(Color.FromArgb(1, 1, 1)); using (var b = new SolidBrush(Theme.Signal)) e.Graphics.FillRectangle(b, 3, 0, 2, Height); return; }
            using (var dark = new Pen(Color.FromArgb(1, 1, 1), 6)) e.Graphics.DrawEllipse(dark, 5, 5, 61, 61); // contorno, para aparecer em fundo claro
            using (var p = new Pen(Theme.Signal, 2)) e.Graphics.DrawEllipse(p, 5, 5, 61, 61);
        }
    }

    const int Pad = 16;
    readonly Ring ring = new Ring(false), line = new Ring(true);
    public bool ToLine; // o ponto vai do círculo até a linha
    public static int Reach(int width) { return width / 4; }
    string head = "", body = "";
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);

    public TurnGuide() { Opacity = 0.92; }

    public string Head { get { return head; } }
    public Point Center { get { var m = ToLine ? line : ring; return new Point(m.Left + m.Width / 2, m.Top + m.Height / 2); } }
    public bool MarkVisible { get { return ToLine ? line.Visible && !ring.Visible : ring.Visible && !line.Visible; } }
    public void Say(string head, string body) { this.head = head; this.body = body; Measure(); Invalidate(); }

    Size Text_(string s, Font f) { return TextRenderer.MeasureText(s, f, new Size(Theme.S(440), int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak); }
    void Measure()
    {
        Size a = Text_(head, Theme.Group), b = Text_(body, Theme.Body); int p = Theme.S(Pad);
        Size = new Size(Theme.S(440) + 2 * p, a.Height + Theme.S(4) + b.Height + 2 * p);
    }

    // null = nada na tela
    public void Over(Rectangle? page)
    {
        if (page == null) { Hide(); ring.Hide(); line.Hide(); return; }
        var r = page.Value;
        Put(this, new Point(r.X + (r.Width - Width) / 2, r.Y + Theme.S(24)));
        var show = ToLine ? line : ring; (ToLine ? ring : line).Hide();
        Put(show, new Point(r.X + (r.Width - show.Width) / 2 + (ToLine ? Reach(r.Width) : 0), r.Y + (r.Height - show.Height) / 2));
    }

    static void Put(Form f, Point at)
    {
        if (f.Location != at) f.Location = at;
        if (!f.Visible) f.Show();
        if (!Native.Isolated) SetWindowPos(f.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // volta para cima quando o jogo entra em tela cheia
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int p = Theme.S(Pad), w = Width - 2 * p, h = Text_(head, Theme.Group).Height; const TextFormatFlags wrap = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
        TextRenderer.DrawText(e.Graphics, head, Theme.Group, new Rectangle(p, p, w, h), Theme.Signal, wrap);
        int y = p + h + Theme.S(4), b = Text_(body, Theme.Body).Height;
        TextRenderer.DrawText(e.Graphics, body, Theme.Body, new Rectangle(p, y, w, b), Theme.Text, wrap);
        using (var line = new Pen(Theme.Signal)) e.Graphics.DrawRectangle(line, 0, 0, Width - 1, Height - 1);
    }

    protected override void Dispose(bool all) { if (all) { ring.Dispose(); line.Dispose(); } base.Dispose(all); }
}

class SensForm : Dialog
{
    readonly AimHost aim;
    readonly Line_ csLine, gameLine;
    readonly Choice window;
    readonly Txt state = new Txt("", Theme.Group), detail = new Txt("", Theme.Small, Theme.Dim);
    readonly Btn go, copy;
    readonly TurnGuide guide = new TurnGuide();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
    List<Windows_.Item> open = new List<Windows_.Item>();
    IntPtr target;
    TurnCounter counter;
    public TurnCounter Counter { get { return counter; } }
    public TurnGuide Guide { get { return guide; } }
    bool quitting;
    DateTime until; // o resultado fica um tempo no jogo
    readonly Toggle stretch;
    Size render = new Size(1920, 1080), screen = new Size(1920, 1080);
    double cs = 2.5, yaw = Sens.DefaultYaw, found, oldRate; // found: valor sugerido que a pessoa deve pôr no jogo; 0 = nenhum
    double game { get { return aim.Settings.SensOutro; } set { aim.Settings.SensOutro = value; aim.SettingsChanged(); } }

    public SensForm(AimHost aim) : base(T.SensTitle, 620, 560)
    {
        this.aim = aim; StartPosition = FormStartPosition.CenterScreen; MinimizeBox = true; ShowInTaskbar = true;
        Body.Add(new Txt(T.SensIntro, null, Theme.Dim));
        csLine = Body.Add(new Line_(T.SensCs, new NumField(T.SensCs, 0.001, 100, 4, () => cs, v => { cs = v; ShowCs(); }), 200), 16);
        stretch = new Toggle(T.SensStretch, null); Body.Add(new Line_(T.SensStretch, stretch, 200, "", T.SensStretchHelp));
        window = new Choice(T.SensWindow, 370, new string[0], i => { target = open[i].Handle; aim.Settings.JanelaVolta = open[i].Title; aim.SettingsChanged(); });
        window.DropDown += (s, e) => List_();
        Body.Add(new Line_(T.SensWindow, window, 200, "", T.SensWindowHelp));
        gameLine = Body.Add(new Line_(T.SensNow, new NumField(T.SensNow, 0, 1000, 4, () => game, v => { game = v; found = 0; }), 200, "", T.SensNowHelp));
        Body.Add(new Line_(T.SensKey, new KeyField(T.SensKey, Config.KeyMap.Keys.Where(k => k != "Esc" && !k.StartsWith("Mouse")).ToList(), () => aim.Settings.MarcarVolta, v => { aim.Settings.MarcarVolta = v; aim.SettingsChanged(); }), 200, "", T.SensKeyHelp));
        Body.Add(state, 16); Body.Add(detail, 4);
        go = Button(T.SensMeasure, Look.Primary, Toggle_);
        copy = Button(T.SensCopy, Look.Secondary, Copy_);
        copy.Enabled = false;
        Button(T.Close, Look.Secondary, Close);
        timer.Tick += (s, e) => Follow();
        Say(T.SensReady, T.SensReadyHelp);
    }

    // file: o do CS2, trocado nos testes
    public void Fill(string file)
    {
        double s, y; bool read = false;
        try
        {
            if (file != null && Sens.Parse(File.ReadAllText(file), out s, out y)) { cs = s; yaw = y; read = true; }
        }
        catch (IOException e) { Log.Write("sensibilidade do CS2: " + e.Message); }
        catch (UnauthorizedAccessException e) { Log.Write("sensibilidade do CS2: " + e.Message); }
        screen = Screen.PrimaryScreen.Bounds.Size; render = screen;
        try
        {
            string video = file == null ? "" : Path.Combine(Path.GetDirectoryName(file), @"..\..\local\cfg\cs2_video.txt"); Size size;
            if (File.Exists(video) && Sens.ParseVideo(File.ReadAllText(video), out size)) render = size;
        }
        catch (IOException e) { Log.Write("vídeo do CS2: " + e.Message); }
        catch (UnauthorizedAccessException e) { Log.Write("vídeo do CS2: " + e.Message); }
        stretch.Show(render.Width * screen.Height != render.Height * screen.Width);
        csLine.Reload(); gameLine.Reload(); List_();
        if (read) ShowCs(); else csLine.Help = T.SensNoCs;
        Body.PerformLayout();
    }

    void List_()
    {
        open = Windows_.Open();
        int at = open.FindIndex(w => w.Handle == target);
        if (at < 0) at = Windows_.Guess(open.Select(w => w.Title).ToList(), aim.Settings.JanelaVolta, aim.Settings.Titulo);
        window.Show(open.Select(w => w.Title), null); window.Show(at);
        target = at < 0 ? IntPtr.Zero : open[at].Handle;
    }

    void ShowCs() { csLine.Help = T.SensRead(render.Width, render.Height); Body.PerformLayout(); }

    public void Open()
    {
        if (!Visible) { string f = null; try { f = Sens.Cs2File(); } catch (Exception e) { Log.Write("procurar o CS2: " + e.Message); } Fill(f); }
        Theme.Fit(this, Screen.FromPoint(Cursor.Position).WorkingArea);
        Show(); WindowState = FormWindowState.Normal; Activate();
    }

    void Copy_()
    {
        if (found > 0) Clipboard.SetText(found.ToString("0.####", CultureInfo.InvariantCulture));
        detail.Text = T.SensCopied; Body.PerformLayout();
    }

    void Toggle_()
    {
        if (aim.Turning) { Stop(); Say(T.SensCanceled, ""); return; }
        if (game <= 0) { Say(T.SensNeedValue, ""); gameLine.Input.Focus(); return; }
        if (!Windows_.Alive(target)) { List_(); Say(T.SensNeedWindow, ""); return; }
        var w = target; string key = aim.Settings.MarcarVolta;
        counter = new TurnCounter(Config.KeyMap[key], () => Windows_.InFront(w), () => Ui(() => Windows_.Bring(w)), () => Ui(() => Turn(key)), n => Ui(() => Done(n)));
        if (!aim.StartTurns(counter)) return;
        found = oldRate = 0; guide.ToLine = false; guide.Say(T.GuideAim, T.GuideAimHelp(key));
        go.Text = T.Cancel; copy.Enabled = false; PerformLayout(); Say(T.SensWaiting, T.SensWaitingHelp);
        Windows_.Bring(w); Follow(); timer.Start();
    }

    void Turn(string key) { guide.ToLine = true; guide.Say(T.GuideMove, T.GuideMoveHelp(key)); Follow(); }

    // o guia só fica por cima do jogo e desta janela; em outro programa, some
    void Follow()
    {
        if (!aim.Turning && DateTime.Now > until || !Windows_.Alive(target)) { timer.Stop(); guide.Over(null); if (aim.Turning) { Stop(); Say(T.SensNeedWindow, ""); } else if (go.Text != T.SensMeasure) { Stop(); Say(T.SensCanceled, ""); } return; }
        guide.Over(Windows_.InFront(target) || ContainsFocus && aim.Turning ? Crosshair.Page(target) : null);
    }

    void Ui(Action a) { try { BeginInvoke((Action)(() => { if (aim.Turning) a(); })); } catch (InvalidOperationException) { } } // fechou no meio

    void Stop() { aim.StopTurns(); until = DateTime.MinValue; guide.Over(null); timer.Stop(); go.Text = T.SensMeasure; PerformLayout(); }

    // rate: quantas vezes a imagem do jogo anda mais que a do CS2 para o mesmo movimento. O jogo continua ouvindo a tecla, para conferir em seguida
    public void Done(long counts)
    {
        string key = aim.Settings.MarcarVolta; var page = Crosshair.Page(target); guide.ToLine = false;
        if (page == null) return;
        int reach = TurnGuide.Reach(page.Value.Width);
        double want = Sens.Counts(reach, cs, yaw, render, screen, stretch.Checked), rate = want / Math.Max(1, counts);
        Log.Write(string.Format(CultureInfo.InvariantCulture, "igualar ao CS2: {0} px, {1} contagens, CS2 {2:0.0}, valor {3}, sugerido {4:0.####}, {5}x{6} esticado {7}", reach, counts, want, game, found, render.Width, render.Height, stretch.Checked));
        if (counts < 15) { Tell(T.SensTooShort, T.SensAgain(key)); return; }
        if (Math.Abs(rate - 1) < 0.03) { if (found > 0) { game = found; gameLine.Reload(); } Stop(); Tell(T.SensEqual, T.SensEqualHelp); until = DateTime.Now.AddSeconds(20); timer.Start(); Follow(); return; }
        if (found > 0 && Math.Abs(rate / oldRate - 1) < 0.03) { Tell(T.SensSame, T.SensSameHelp(NumField.Format(found, 4), key)); return; }
        if (found > 0) { game = found; gameLine.Reload(); } // a velocidade mudou: o valor sugerido está no jogo
        oldRate = rate; found = Math.Round(game / rate, 4); copy.Enabled = true;
        Tell(T.SensPut(NumField.Format(game, 4), NumField.Format(found, 4)), T.SensOff(rate) + " " + T.SensAgain(key));
    }

    void Tell(string a, string b) { Say(a, b); guide.Say(a, b); Follow(); }

    void Say(string a, string b) { state.Text = a; detail.Text = b; Body.PerformLayout(); }

    // passos do guia, para as telas de teste
    public static TurnGuide Sample(int step)
    {
        var g = new TurnGuide();
        g.Say(step == 0 ? T.GuideAim : step == 1 ? T.GuideMove : T.SensPut("1,0", "0,5278"), step == 0 ? T.GuideAimHelp("Insert") : step == 1 ? T.GuideMoveHelp("Insert") : T.SensOff(1.9) + " " + T.SensAgain("Insert")); return g;
    }

    public void Shutdown() { quitting = true; timer.Dispose(); guide.Dispose(); Dispose(); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Stop();
        if (e.CloseReason == CloseReason.UserClosing && !quitting) { e.Cancel = true; Hide(); return; }
        base.OnFormClosing(e);
    }
}
