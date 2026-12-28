using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Os quatro números da cadência. É o único lugar que os escreve num perfil.
class Cadence { public int Interval = 88, Hold = 10, TrimDy, JitterPct; }

static class CadenceApplier
{
    public static void Apply(Cadence c, Profile p)
    {
        p.Disparo = FireMode.Pulsos; p.Modo = PlayMode.Segurar;
        p.PulsoIntervalo = c.Interval; p.PulsoSegurar = c.Hold; p.PulsoTrimDy = c.TrimDy; p.PulsoJitter = c.JitterPct;
        p.Normalize();
    }

    public static Cadence Of(Profile p) { return new Cadence { Interval = p.PulsoIntervalo, Hold = p.PulsoSegurar, TrimDy = p.PulsoTrimDy, JitterPct = p.PulsoJitter }; }
}

// Pedaço fixo da tela, copiado por BitBlt.
class ScreenArea : IDisposable
{
    readonly Rectangle at;
    readonly Crosshair.Surface surface;
    public ScreenArea(Rectangle at) { this.at = at; surface = new Crosshair.Surface(at.Width, at.Height); }

    // null = o Windows não deixou copiar agora (tela bloqueada)
    public int[] Grab()
    {
        if (!Crosshair.Copy(surface, at)) return null;
        var pixels = new int[at.Width * at.Height];
        Marshal.Copy(surface.Bits, pixels, 0, pixels.Length);
        return pixels;
    }

    public void Dispose() { surface.Dispose(); }
}

// Conta quantas vezes o número da munição mudou. Não lê o número: compara o desenho.
class AmmoWatcher
{
    public const double Frame = 1000 / 60.0;
    const int Contrast = 40;       // claro menos escuro; abaixo disso não há número no retângulo
    const int MinArea = 4;         // pixels
    const double MinShare = 0.04;  // parte da tinta que precisa mudar

    bool[] stable, last;
    int count;
    readonly ManualResetEvent stop = new ManualResetEvent(false);
    Thread thread;

    public int Count { get { return Thread.VolatileRead(ref count); } }

    static int Light(int c) { return ((c >> 16 & 255) * 3 + (c >> 8 & 255) * 6 + (c & 255)) / 10; }

    // Um quadro. Só vale o que ficou igual por 2 quadros e difere do último número: brilho que vai e volta não conta.
    public void Look(int[] pixels)
    {
        if (pixels == null) return;
        int low = 255, high = 0;
        foreach (int c in pixels) { int l = Light(c); if (l < low) low = l; if (l > high) high = l; }
        if (high - low < Contrast) { last = null; return; }
        var now = new bool[pixels.Length];
        for (int i = 0; i < now.Length; i++) now[i] = Light(pixels[i]) > (low + high) / 2;
        bool settled = last != null && !Differs(now, last);
        last = now;
        if (!settled) return;
        if (stable == null) stable = now;
        else if (Differs(now, stable)) { stable = now; Interlocked.Increment(ref count); }
    }

    static bool Differs(bool[] a, bool[] b)
    {
        int changed = 0, ink = 0;
        for (int i = 0; i < a.Length; i++) { if (a[i] != b[i]) changed++; if (b[i]) ink++; }
        return changed >= Math.Max(MinArea, MinShare * Math.Min(ink, b.Length - ink));
    }

    public void Start(Func<int[]> grab)
    {
        thread = new Thread(() =>
        {
            try
            {
                for (double next = Clock.Now; !Clock.WaitUntil(next, stop); next = Math.Max(next + Frame, Clock.Now)) Look(grab());
            }
            catch (Exception e) { Log.Write("contador de munição: " + e); }
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Contador de munição" };
        thread.Start();
    }

    public void Stop() { stop.Set(); if (thread != null) thread.Join(1000); }
}

class CadenceResult
{
    public Cadence Found;         // null = nem sugestão há
    public bool Measured;         // houve contador de munição
    public bool Trimmed;          // trimDy foi medido
    public double Rate, Confidence;
    public string Problem;        // por que não vale, ou null
    public double Seconds;
    public bool Save { get { return Problem == null && Found != null && (Measured ? Confidence >= 1 : Trimmed); } }

    public string Report()
    {
        var t = new StringBuilder();
        Action<string, string> line = (name, value) => t.Append(name.PadRight(22, '.')).Append(' ').Append(value).Append("\r\n");
        if (Problem != null) t.Append("NÃO GRAVADO: ").Append(Problem).Append("\r\n\r\n");
        else if (!Save) t.Append("NÃO GRAVADO: nem todos os tiros foram registrados. Os valores são só sugestão.\r\n\r\n");
        if (Found != null)
        {
            line("intervalo", Found.Interval + " ms"); line("manter o clique", Found.Hold + " ms");
            line("taxa de registro", Measured ? (Rate * 100).ToString("0") + "%" : "não medida (sem contador)");
            line("ajuste vertical", Found.TrimDy + (Trimmed ? " px por pulso" : " (não medido)"));
            line("confiança", Measured ? (Confidence * 100).ToString("0") + "%" : "não medida");
        }
        line("tempo", Seconds.ToString("0") + " s");
        return t.Append("\r\nvalidar 3 rajadas antes de ranked").ToString();
    }
}

// Procura o menor intervalo em que todo tiro é registrado. Roda numa thread própria; a janela só lê Percent e Step.
class CadenceCalibrator
{
    public const int MinInterval = 40, MaxInterval = 250, MinHold = 8, MaxHold = 25, Pulses = 12, Rounds = 2, Limit = 90000, MaxTrim = 6;
    const int Settle = 350;         // ms até o último tiro aparecer no contador
    const int Marks = 6, Change = 40; // pixels e diferença de luz para valer como marca na parede

    class Halt : Exception { public Halt(string why) : base(why) { } }

    // trocáveis no teste
    public Action<Keys, bool> Key = Native.Send;
    public Func<double> Now = () => Clock.Now;
    public Func<double, bool> Wait;                // até esse instante; true = cancelaram
    public Func<string> Problem = () => null;      // motivo para parar, ou null

    public Func<int> Shots;                        // mudanças do contador; null = sem retângulo
    public Func<int[]> Wall;                       // região do alvo; null = sem trimDy
    public int WallWidth;
    public int Magazine = 30;                      // 0 = munição sem fim
    public volatile int Percent;
    public volatile string Step = "";

    readonly ManualResetEvent stop = new ManualResetEvent(false);
    double deadline;
    int left;

    public CadenceCalibrator() { Wait = t => Clock.WaitUntil(t, stop); }
    public void Cancel() { stop.Set(); }

    public CadenceResult Run(Cadence start)
    {
        var r = new CadenceResult { Measured = Shots != null };
        double began = Now();
        deadline = began + Limit; left = Magazine;
        try
        {
            var c = new Cadence { Interval = start.Interval, Hold = start.Hold, TrimDy = start.TrimDy, JitterPct = start.JitterPct };
            if (Shots != null)
            {
                // hold no máximo aqui: uma falha só pode ser do intervalo
                int? interval = Smallest(MinInterval, MaxInterval, 4, 0, 50, "intervalo", i => Accepts(i, MaxHold, r));
                if (interval == null) throw new Halt("nem a " + MaxInterval + " ms todos os tiros apareceram no contador. Confira o retângulo e o pente.");
                c.Interval = Math.Min(MaxInterval, (int)Math.Ceiling(interval.Value * 1.1 - 1e-9)); c.Hold = MaxHold;
                r.Found = c;
                c.Hold = Smallest(MinHold, MaxHold, 1, 50, 80, "manter o clique", h => Accepts(c.Interval, h, r)) ?? MaxHold;
                Step = "conferindo"; Percent = 80;
                r.Confidence = 1; r.Rate = 0;
                for (int i = 0; i < Rounds; i++) { double rate = Round(c.Interval, c.Hold); r.Rate += rate / Rounds; r.Confidence = Math.Min(r.Confidence, rate); }
            }
            if (Wall != null)
            {
                Step = "ajuste vertical"; Percent = 90;
                r.Found = c;
                int? trim = Trim(c);
                if (trim != null) { c.TrimDy = trim.Value; r.Trimmed = true; }
                else if (Shots == null) throw new Halt("nenhuma marca de tiro apareceu na região do alvo.");
            }
            Percent = 100;
        }
        catch (Halt e) { r.Problem = e.Message; }
        r.Seconds = (Now() - began) / 1000;
        return r;
    }

    // menor valor aprovado entre low e high, até a diferença caber em grain
    int? Smallest(int low, int high, int grain, int from, int to, string what, Func<int, bool> ok)
    {
        bool passed = false;
        double all = Math.Ceiling(Math.Log((double)(high - low + 1) / grain, 2)) + 1;
        low--; // o próprio piso também precisa ser testado
        for (int n = 0; high - low > grain; n++)
        {
            int middle = (low + high) / 2;
            Step = what + " " + middle + " ms"; Percent = from + (int)(Math.Min(1, n / all) * (to - from));
            if (ok(middle)) { high = middle; passed = true; } else low = middle;
        }
        return passed || ok(high) ? high : (int?)null;
    }

    bool Accepts(int interval, int hold, CadenceResult r)
    {
        for (int i = 0; i < Rounds; i++) if (Round(interval, hold) < 1) return false;
        return true;
    }

    // Parte dos tiros que o contador mostrou. Contador que muda mais que os tiros também reprova.
    double Round(int interval, int hold)
    {
        int fired = 0, seen = 0;
        while (fired < Pulses && seen == fired) // já perdeu um: o resto do pente não muda o resultado
        {
            if (Magazine > 0 && left <= 0) Reload();
            int n = Magazine > 0 ? Math.Min(left, Pulses - fired) : Pulses - fired, before = Shots();
            Burst(interval, hold, n);
            Sleep(Settle);
            fired += n; seen += Shots() - before;
        }
        return (double)Math.Min(seen, fired) / Math.Max(seen, fired);
    }

    void Burst(int interval, int hold, int n)
    {
        double at = Now();
        for (int i = 0; i < n; i++)
        {
            Check();
            Key(Keys.LButton, true);
            try { Until(at + hold); } finally { Key(Keys.LButton, false); } // cancelar no meio também solta
            left--;
            at += interval;
            Until(at);
        }
    }

    void Reload()
    {
        Check();
        Key(Keys.R, true);
        try { Sleep(30); } finally { Key(Keys.R, false); }
        if (Shots == null) Sleep(3000);
        else
        {
            int before = Shots();
            for (double end = Now() + 4000; Shots() == before && Now() < end; ) Sleep(20);
            for (int seen = -1; seen != Shots(); ) { seen = Shots(); Sleep(300); } // a animação da recarga acabou
        }
        left = Magazine;
    }

    // 3 rajadas de 10: quanto as marcas novas ficaram acima (positivo) ou abaixo do centro da região
    int? Trim(Cadence c)
    {
        double sum = 0;
        int found = 0;
        for (int b = 0; b < 3; b++)
        {
            int n = Magazine > 0 ? Math.Min(10, Magazine) : 10;
            if (Magazine > 0 && left < n) Reload();
            var before = Wall();
            Burst(c.Interval, c.Hold, n);
            Sleep(Settle); // a mira volta ao lugar
            double? y = Centroid(before, Wall(), WallWidth);
            if (y != null) { sum += before.Length / WallWidth / 2.0 - y.Value; found++; }
        }
        return found == 0 ? (int?)null : (int)Math.Max(-MaxTrim, Math.Min(MaxTrim, Math.Round(sum / found)));
    }

    public static double? Centroid(int[] before, int[] after, int width)
    {
        if (before == null || after == null) return null;
        double sum = 0;
        int n = 0;
        for (int i = 0; i < before.Length; i++)
        {
            int a = before[i], b = after[i];
            if (Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255)) > 3 * Change) { sum += i / width + 0.5; n++; }
        }
        return n < Marks ? (double?)null : sum / n;
    }

    void Check()
    {
        var why = Problem();
        if (why != null) throw new Halt(why);
    }

    void Sleep(double ms) { Until(Now() + ms); }
    void Until(double t)
    {
        if (Wait(Math.Min(t, deadline))) throw new Halt("cancelado.");
        if (t > deadline) throw new Halt("passou de " + Limit / 1000 + " s.");
    }
}

// Foto da tela inteira: arraste marca o retângulo, Esc desiste.
class AreaPicker : Form
{
    readonly Bitmap picture;
    readonly string hint;
    Point from;
    Rectangle area;
    bool dragging;
    Rectangle Marked { get { return new Rectangle(area.X + Left, area.Y + Top, area.Width, area.Height); } }

    AreaPicker(string hint)
    {
        this.hint = hint;
        var all = SystemInformation.VirtualScreen;
        picture = new Bitmap(all.Width, all.Height);
        using (var g = Graphics.FromImage(picture)) g.CopyFromScreen(all.Location, Point.Empty, all.Size);
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = all; TopMost = true; ShowInTaskbar = false; KeyPreview = true;
        DoubleBuffered = true; Cursor = Cursors.Cross; Font = Theme.Mono;
    }

    // coordenadas da tela, ou null
    public static Rectangle? Pick(string hint)
    {
        var mine = Application.OpenForms.Cast<Form>().Where(f => f.Visible).ToDictionary(f => f, f => f.Opacity);
        foreach (var f in mine.Keys) f.Opacity = 0; // Hide fecharia uma janela modal
        try
        {
            Application.DoEvents(); Thread.Sleep(300);
            using (var p = new AreaPicker(hint))
                return p.ShowDialog() == DialogResult.OK ? p.Marked : (Rectangle?)null;
        }
        finally { foreach (var f in mine) f.Key.Opacity = f.Value; }
    }

    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { from = e.Location; area = Rectangle.Empty; dragging = true; } }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!dragging) return;
        area = Rectangle.FromLTRB(Math.Min(from.X, e.X), Math.Min(from.Y, e.Y), Math.Max(from.X, e.X), Math.Max(from.Y, e.Y));
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e) { if (dragging) { dragging = false; if (area.Width > 3 && area.Height > 3) DialogResult = DialogResult.OK; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.DrawImageUnscaled(picture, 0, 0);
        using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
        using (var rest = new Region(ClientRectangle)) { rest.Exclude(area); e.Graphics.FillRegion(shade, rest); }
        using (var pen = new Pen(Theme.Signal, 2)) e.Graphics.DrawRectangle(pen, area);
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        TextRenderer.DrawText(e.Graphics, hint + T.EscCancels, Font, new Point(screen.X - Left + 40, screen.Y - Top + 40), Theme.Signal, Color.Black);
    }

    protected override void Dispose(bool disposing) { if (disposing) picture.Dispose(); base.Dispose(disposing); }
}

// Barra de progresso no tema
class Meter : Control, IMeasure
{
    int value;
    public Meter() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); AccessibleRole = AccessibleRole.ProgressBar; AccessibleName = T.MeasureRhythm; TabStop = false; }
    public int Value { set { if (value == this.value) return; this.value = value; AccessibleDescription = value + "%"; Invalidate(); } }
    public int HeightFor(int width) { return Theme.S(8); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Theme.Line); Draw.Fill(e.Graphics, Theme.Signal, new Rectangle(0, 0, Width * value / 100, Height)); }
}

// Janela "Medir cadência"
class CalibratorForm : Dialog
{
    readonly AimHost aim;
    readonly AimSettings settings;
    readonly Action saveSettings;
    readonly Func<string> problem;
    readonly Choice weapon;
    readonly Line_ ammo, target;
    readonly Toggle trim;
    readonly Meter progress = new Meter();
    readonly Txt state = new Txt(""), report = new Txt("", Theme.Mono);
    readonly Btn go;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
    CadenceCalibrator meter;
    bool waiting, quitting;

    public CalibratorForm(AimHost aim, AimSettings settings, Action saveSettings, Func<string> problem) : base(T.MeasureRhythm, 620, 560)
    {
        this.aim = aim; this.settings = settings; this.saveSettings = saveSettings; this.problem = problem;
        StartPosition = FormStartPosition.CenterScreen; MinimizeBox = true; ShowInTaskbar = true;
        Body.Add(new Txt(T.MeterHelp, null, Theme.Dim));
        weapon = new Choice(T.Weapon, 260, new string[0], i => aim.SelectProfile((string)weapon.Items[i]));
        Body.Add(new Line_(T.Weapon, weapon, 130), 16);
        Body.Add(new Line_(T.Magazine, new NumField(T.Magazine, 0, 200, 0, () => settings.Pente, v => { settings.Pente = (int)v; saveSettings(); }), 130, T.Shots, T.MagazineHelp));
        ammo = Body.Add(new Line_(T.AmmoArea, new Bar(8, new Btn(T.Mark, Look.Secondary, () => Mark(true)), new Btn(T.Clear, Look.Secondary, () => { settings.Municao = null; saveSettings(); ShowAreas(); })) { Room = 0, Width = Theme.S(190) }, 130));
        target = Body.Add(new Line_(T.WallArea, new Bar(8, new Btn(T.Mark, Look.Secondary, () => Mark(false))) { Room = 0, Width = Theme.S(100) }, 130));
        trim = new Toggle(T.MeasureTrim, null);
        Body.Add(new Line_(T.MeasureTrim, trim, 130, "", T.MeasureTrimHelp));
        Body.Add(progress, 16); Body.Add(state); Body.Add(report, 12);
        report.AccessibleName = T.ReportName;
        go = Button(T.StartMeter, Look.Primary, Toggle_);
        Button(T.Close, Look.Secondary, Close);
        aim.Changed += () => { if (Visible) ShowWeapons(); };
        timer.Tick += (s, e) => Progress();
    }

    public void Fill() { ShowWeapons(); ShowAreas(); }

    public void Open()
    {
        Fill();
        Theme.Fit(this, Screen.FromPoint(Cursor.Position).WorkingArea);
        Show(); WindowState = FormWindowState.Normal; Activate();
    }

    public bool Busy { get { return meter != null; } }
    public void Cancel() { if (meter != null) meter.Cancel(); }
    public void Shutdown() { quitting = true; Cancel(); timer.Dispose(); Dispose(); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !quitting) { e.Cancel = true; Cancel(); Hide(); return; }
        base.OnFormClosing(e);
    }

    void ShowWeapons() { weapon.Show(aim.Names(), aim.Current.Nome); }

    static Rectangle? Area(int[] a) { return a == null ? (Rectangle?)null : new Rectangle(a[0], a[1], a[2], a[3]); }

    // sem marcar, o alvo é o miolo do jogo
    Rectangle Target()
    {
        var r = Area(settings.Alvo);
        if (r != null) return r.Value;
        var s = Foreground.MonitorBounds();
        return new Rectangle(s.X + s.Width / 2 - 120, s.Y + s.Height / 2 - 120, 240, 240);
    }

    void ShowAreas()
    {
        var a = Area(settings.Municao);
        var b = Area(settings.Alvo);
        ammo.Help = a == null ? T.NoAmmo : T.AreaSize(a.Value);
        target.Help = b == null ? T.WallMiddle : T.AreaSize(b.Value);
        if (a == null) trim.Show(true);
        trim.Usable = a != null;
    }

    void Mark(bool counter)
    {
        if (Busy) return;
        var r = AreaPicker.Pick(counter ? T.MarkAmmo : T.MarkWall);
        if (r == null) return;
        if (r.Value.Width > 600 || r.Value.Height > 600) { Say(T.TooBig); return; }
        var a = new[] { r.Value.X, r.Value.Y, r.Value.Width, r.Value.Height };
        if (counter) settings.Municao = a; else settings.Alvo = a;
        saveSettings(); ShowAreas();
    }

    void Say(string text) { state.Text = text; Body.PerformLayout(); }

    void Toggle_()
    {
        if (Busy) { Cancel(); return; }
        aim.StopPlaying();
        var m = meter = new CadenceCalibrator { Problem = problem, Magazine = settings.Pente };
        var start = CadenceApplier.Of(aim.Current);
        var counter = Area(settings.Municao);
        bool wall = trim.Checked || counter == null;
        go.Text = T.Cancel; report.Text = ""; waiting = true; weapon.Usable = false; PerformLayout();
        new Thread(() =>
        {
            CadenceResult r;
            try { r = Measure(m, start, counter, wall); }
            catch (Exception e) { Log.Write("medir cadência: " + e); r = new CadenceResult { Problem = "erro: " + e.Message }; }
            try { BeginInvoke((Action)(() => Done(r))); } catch (InvalidOperationException) { } // o programa fechou no meio
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Medir cadência" }.Start();
        timer.Start();
    }

    CadenceResult Measure(CadenceCalibrator m, Cadence start, Rectangle? counter, bool wall)
    {
        double limit = Clock.Now + 30000;
        while (m.Problem() != null)
        {
            if (m.Wait(Clock.Now + 100)) return new CadenceResult { Problem = "cancelado." };
            if (Clock.Now > limit) return new CadenceResult { Problem = m.Problem() ?? "o jogo não ficou em foco." };
        }
        if (m.Wait(Clock.Now + 1000)) return new CadenceResult { Problem = "cancelado." };
        waiting = false;
        AmmoWatcher watcher = null;
        ScreenArea number = null, marks = null;
        try
        {
            if (counter != null) { number = new ScreenArea(counter.Value); watcher = new AmmoWatcher(); watcher.Start(number.Grab); m.Shots = () => watcher.Count; m.Wait(Clock.Now + 200); }
            if (wall) { var at = Target(); marks = new ScreenArea(at); m.Wall = marks.Grab; m.WallWidth = at.Width; }
            return m.Run(start);
        }
        finally
        {
            if (watcher != null) watcher.Stop();
            if (number != null) number.Dispose();
            if (marks != null) marks.Dispose();
        }
    }

    void Progress()
    {
        if (meter == null) return;
        progress.Value = meter.Percent;
        string text = waiting ? T.BackToGame : T.MeterStep(meter.Step, meter.Percent);
        if (state.Text == text) return;
        Say(text); aim.Toast(text);
    }

    void Done(CadenceResult r)
    {
        timer.Stop(); meter = null;
        go.Text = T.StartMeter; weapon.Usable = true; progress.Value = r.Problem == null ? 100 : 0;
        string saved = r.Save ? aim.SaveCadence(r.Found) : null;
        report.Text = r.Report() + (saved != null ? "\r\n" + T.InProfile(saved) : "");
        Say(saved != null ? T.MeterSaved : T.MeterNotSaved);
        PerformLayout();
        aim.Toast(saved != null ? T.MeterSavedIn(saved) : T.MeterNotSavedHud);
        Log.Write("medir cadência \"" + aim.Current.Nome + "\": " + report.Text.Replace("\r\n", " | "));
    }
}
