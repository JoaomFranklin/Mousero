using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// Caminho que será reproduzido, o que foi gravado e onde saem os cliques
class TraceView : Control
{
    PointF[] planned = new PointF[0], recorded = new PointF[0], shots = new PointF[0];
    public bool Empty { get; private set; }
    public string Summary { get; private set; }
    public string Hint = "";

    public TraceView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface; AccessibleName = T.GraphName; AccessibleRole = AccessibleRole.Graphic; TabStop = false; Summary = "";
    }

    public void Display(Profile p)
    {
        var path = new List<PointF> { PointF.Empty };
        var clicks = new List<PointF>();
        double fx = p.CalX > 0 ? p.CalX : 1, fy = p.CalY > 0 ? p.CalY : 1, x = 0, y = 0, end = 0;
        if (!Catalog.UsesCycle(p) || p.Traco.Count > 0) foreach (var i in Plan.Build(p, 1).Take(200000))
        {
            end = Math.Max(end, i.Ms);
            if (i.Key != Keys.None) { if (i.Down) clicks.Add(new PointF((float)x, (float)y)); continue; }
            x += i.Dx * fx; y += i.Dy * fy;
            if (i.Dx != 0 || i.Dy != 0) path.Add(new PointF((float)x, (float)y));
        }
        planned = path.ToArray(); shots = clicks.ToArray();
        recorded = p.Traco.Where(k => k.X != 0 || k.Y != 0).Select(k => new PointF((float)(k.X * p.ScaleX * fx), (float)(k.Y * p.ScaleY * fy))).ToArray();
        Empty = planned.Length < 2 && p.Eventos.Count == 0;
        Summary = Empty ? "" : T.TraceSummary(end, shots.Length);
        AccessibleDescription = Empty ? T.NoMovement : Summary;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (Empty)
        {
            int y = Height / 2 - Theme.S(24);
            Draw.Text(g, T.NoMovement, Theme.Group, Theme.Text, new Rectangle(0, y, Width, Theme.S(24)), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            Draw.Text(g, Hint, Theme.Body, Theme.Dim, new Rectangle(Theme.S(8), y + Theme.S(28), Width - Theme.S(16), Theme.S(24)), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            return;
        }
        var all = planned.Concat(recorded).Concat(new[] { PointF.Empty }).ToArray();
        float left = all.Min(p => p.X), right = all.Max(p => p.X), top = all.Min(p => p.Y), bottom = all.Max(p => p.Y);
        int axis = Theme.S(40), foot = Theme.S(22), pad = Theme.S(24);
        float w = Width - axis - 2 * pad, h = Height - foot - 2 * pad;
        if (w < 20 || h < 20) return;
        float scale = Math.Min(w / Math.Max(20, right - left), h / Math.Max(20, bottom - top)); // mesma escala nos dois eixos
        float ox = axis + pad + (w - (right - left) * scale) / 2 - left * scale, oy = pad + (h - (bottom - top) * scale) / 2 - top * scale;
        Func<PointF, PointF> at = p => new PointF(ox + p.X * scale, oy + p.Y * scale);
        double unit = 1;
        for (int i = 0; unit * scale < Theme.S(60); i++) unit = new[] { 1, 2, 5 }[i % 3] * Math.Pow(10, i / 3);

        using (var line = new Pen(Theme.Line)) using (var zero = new Pen(Theme.Edge)) using (var path = new Pen(Theme.Signal, Theme.S(2)) { LineJoin = LineJoin.Round })
        {
            for (int i = (int)Math.Ceiling((axis - ox) / scale / unit); ox + i * unit * scale < Width; i++)
            {
                int x = (int)(ox + i * unit * scale);
                g.DrawLine(i == 0 ? zero : line, x, Theme.S(10), x, Height - foot);
                var text = (i * unit).ToString("0.##");
                int size = Draw.Width(text, Theme.Small);
                if (x - size / 2 >= axis - Theme.S(4) && x + size / 2 <= Width - Theme.S(6)) Draw.Text(g, text, Theme.Small, Theme.Dim, new Rectangle(x - size / 2, Height - foot + Theme.S(2), size, Theme.S(16)));
            }
            for (int i = (int)Math.Ceiling((Theme.S(10) - oy) / scale / unit); oy + i * unit * scale < Height - foot; i++)
            {
                int y = (int)(oy + i * unit * scale);
                g.DrawLine(i == 0 ? zero : line, axis, y, Width, y);
                if (y + Theme.S(8) <= Height - foot) Draw.Text(g, (i * unit).ToString("0.##"), Theme.Small, Theme.Dim, new Rectangle(Theme.S(12), y - Theme.S(8), axis - Theme.S(12), Theme.S(16)));
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (planned.Length > 1) g.DrawLines(path, planned.Select(at).ToArray());
            g.SmoothingMode = SmoothingMode.None;
            int side = Theme.S(4), up = Theme.S(4);
            foreach (var p in recorded.Select(at)) Draw.Fill(g, Theme.Dim, new Rectangle((int)p.X - side / 2, (int)p.Y - side / 2, side, side));
            foreach (var p in shots.Select(at)) Draw.Fill(g, Theme.Text, new Rectangle((int)p.X + Theme.S(9), (int)p.Y - up, Math.Max(1, Theme.S(2)), 2 * up));
        }
    }
}

// Legenda embaixo do gráfico
class TraceLegend : Control
{
    readonly TraceView view;
    public TraceLegend(TraceView view) { this.view = view; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Surface; TabStop = false; AccessibleName = T.LegendName; AccessibleRole = AccessibleRole.StaticText; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Draw.Line(g, Theme.Line, 0, 0, Width, 0);
        int x = Theme.S(12), y = Height / 2, right = Width - Theme.S(12) - Draw.Width(view.Summary, Theme.Mono);
        Draw.Text(g, view.Summary, Theme.Mono, Theme.Dim, new Rectangle(right, 0, Width - right, Height));
        for (int i = 0; i < 3; i++)
        {
            var text = T.Legend[i];
            int w = Draw.Width(text, Theme.Small), mark = Theme.S(i == 0 ? 14 : 5);
            if (x + mark + w > right - Theme.S(12)) break;
            Draw.Fill(g, i == 0 ? Theme.Signal : i == 1 ? Theme.Dim : Theme.Text, i == 0 ? new Rectangle(x, y, mark, Theme.S(2)) : i == 1 ? new Rectangle(x, y - mark / 2, mark, mark) : new Rectangle(x, y - Theme.S(5), Theme.S(2), Theme.S(10)));
            Draw.Text(g, text, Theme.Small, Theme.Dim, new Rectangle(x + mark + Theme.S(6), 0, w + 1, Height));
            x += mark + w + Theme.S(24);
        }
    }
}

// Aperto de uma tecla gravada: aperta e solta juntos
class PressRow { public ButtonEvent Down, Up; }

class MovesArea : AreaPane
{
    class Bind { public Line_ Line; public Func<Profile, string> Useless; public Func<bool> Changed; public bool OfProfile; public string Key; public Stack Tab; }

    static readonly Profile Usual = new Profile();
    readonly Choice profiles;
    readonly Btn add, more, record;
    readonly TraceView view = new TraceView();
    readonly TraceLegend legend;
    readonly Pane graph = new Pane { Frame = true, BackColor = Theme.Surface }, side = new Pane { Frame = true, BackColor = Theme.Surface };
    readonly Banner banner = new Banner(false) { Visible = false };
    readonly Stack[] tabs = { new Stack(), new Stack(), new Stack() };
    readonly TabBtn[] heads;
    readonly List<Bind> binds = new List<Bind>();
    readonly Toggle cycleOn, rescope, noAim, vary, oneTime, firstClick, startAtShot;
    readonly Choice mode, fire, weapon;
    readonly Table times;
    readonly Txt timesTitle, timesError, pulseTitle, drift, delay, usedX, usedY;
    readonly Line_ timesLength;
    readonly Btn measure;
    readonly Fold[] folds = new Fold[3];
    List<PressRow> presses = new List<PressRow>();
    string[] listed = new string[0];
    string shown = "";
    static int tab;
    bool filling;

    static readonly string[] Send_ = Config.KeyMap.Keys.Where(k => k != "Esc").ToArray(), Hold_ = Send_.Where(k => !Config.IsWheel(Config.KeyMap[k])).ToArray(),
        HoldShortcuts = Config.Shortcuts.Where(k => !Config.IsWheel(Config.KeyOf(k))).ToArray(); // a roda não fica apertada

    public MovesArea(MainWindow window) : base(window, T.AreaName(Area.Moves))
    {
        profiles = new Choice(T.Profile, 200, new string[0], i => Aim.SelectProfile((string)profiles.Items[i]));
        add = new Btn(T.New, Look.Secondary, AskNew, Icon_.Add, true);
        more = Btn.Small(T.MoreActions, Icon_.More, () => Menus.Under(more, Actions()));
        record = new Btn(T.Record, Look.Primary, Aim.ToggleRecording);
        legend = new TraceLegend(view);
        Controls.AddRange(new Control[] { profiles, add, more, record, banner, graph, side });
        graph.Controls.Add(view); graph.Controls.Add(legend);
        heads = Enumerable.Range(0, 3).Select(i => new TabBtn(T.MoveTabs[i], () => Tab(i)) { Pad = 10 }).ToArray();
        side.Controls.AddRange(heads); side.Controls.AddRange(tabs);

        // ---- Uso ----
        var u = tabs[0];
        profiles.On = Window.Desk.IsOn;
        var alone = new Toggle(T.AloneOn, v => { if (v != Aim.Current.Ligado) Window.Desk.Flip(Aim.Current); Reload(); });
        var aloneLine = u.Add(new Line_(T.AloneOn, alone, 150, "", T.AloneHelp));
        aloneLine.Reload = () => alone.Show(Aim.Current.Ligado);
        binds.Add(new Bind { Line = aloneLine, Changed = () => false, Tab = u });
        u.Group(T.ShortcutsGroup);
        Shortcut(u, "Iniciar", T.StartStop); Shortcut(u, "Pausar", T.Pause); Shortcut(u, "Gravar", T.Record);
        u.Group(T.Playback);
        mode = Pick(u, T.Mode, T.PlayModes, p => (int)p.Modo, (p, v) => p.Modo = (PlayMode)v);
        Key(u, "Gatilho", T.WhileHolding, p => p.Gatilho, (p, v) => p.Gatilho = v, p => p.Modo == PlayMode.Segurar ? null : T.OnlyMode(PlayMode.Segurar));
        Num(u, T.Rhythm, 10, 3000, 0, p => p.CadenciaRpm, (p, v) => p.CadenciaRpm = v, T.PerMinute, null, p => p.Disparo == FireMode.Pulsos ? T.PulseHasInterval : p.Disparo != FireMode.Cadencia && p.Modo != PlayMode.Rajada ? T.OnlyFire(FireMode.Cadencia) : p.SoltarMs > 0 ? T.HoldPlusRelease : null, 600);
        Num(u, T.Repeats, 1, 100000, 0, p => p.Ciclos, (p, v) => p.Ciclos = (int)v, T.Times, null, p => p.Modo == PlayMode.Automatico || p.Modo == PlayMode.Segurar && (!p.UmaVez || p.Disparo == FireMode.Pulsos) ? T.RepeatsUntilStop : null, 1);
        Num(u, T.Speed, 0.25, 2, 2, p => p.Velocidade, (p, v) => p.Velocidade = v, "×", null, p => p.Disparo == FireMode.Pulsos ? T.NotPulses : null, 1);

        pulseTitle = u.Group(T.PulseGroup);
        Func<Profile, string> pulse = p => p.Disparo == FireMode.Pulsos ? null : T.OnlyFire(FireMode.Pulsos);
        Num(u, T.PulseInterval, CadenceCalibrator.MinInterval, CadenceCalibrator.MaxInterval, 0, p => p.PulsoIntervalo, (p, v) => p.PulsoIntervalo = (int)v, "ms", null, pulse, 88, "PulsoIntervalo");
        Num(u, T.PulseHold, CadenceCalibrator.MinHold, CadenceCalibrator.MaxHold, 0, p => p.PulsoSegurar, (p, v) => p.PulsoSegurar = (int)v, "ms", null, pulse, 10, "PulsoSegurar");
        Num(u, T.PulseTrim, -CadenceCalibrator.MaxTrim, CadenceCalibrator.MaxTrim, 0, p => p.PulsoTrimDy, (p, v) => p.PulsoTrimDy = (int)v, "px", T.PulseTrimHelp, pulse, 0, "PulsoTrimDy");
        Num(u, T.PulseVary, 0, 15, 0, p => p.PulsoJitter, (p, v) => p.PulsoJitter = (int)v, "%", null, pulse, 0, "PulsoJitter");

        timesTitle = u.Group(T.TimesTitle);
        times = new Table(T.TimesTitle) { EditMode = DataGridViewEditMode.EditOnF2 };
        times.Add(T.KeyOrButton, 48).ReadOnly = true; times.Add(T.StartsAt, 28, true); times.Add(T.HoldMs, 28, true); times.FitKeys(0, new[] { "Mouse esquerdo" });
        times.Paint_ = (row, col) => row >= presses.Count ? null : col == 0 ? new Table.Cell { Keys = Armed.KeyName(presses[row].Down.Key) } : new Table.Cell { Text = Convert.ToString(times[col, row].Value), Font = Theme.Mono, Color = Locked ? Theme.Off : Theme.Text };
        times.CellEndEdit += TimeEdited; times.KeyDown += TimeKey;
        times.CellClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex > 0 && !Locked) times.BeginEdit(true); };
        u.Add(times, 8);
        timesError = u.Add(new Txt("", Theme.Small, Theme.Error), 4);
        timesLength = Num(u, T.WholeTime, 4, 60000, 0, p => p.Traco.Count == 0 ? 0 : p.Traco.Last().T, SetLength, "ms", T.WholeTimeHelp, null, 0, "Duracao");

        folds[0] = u.Begin(new Fold("uso", T.MoreOptions));
        Shortcut(u, "TrocarPerfil", T.NextProfile, () => Aim.Settings.TrocarPerfil != Config.None);
        fire = Pick(u, T.Fire, T.FireModes, p => (int)p.Disparo, (p, v) => p.Disparo = (FireMode)v, p => p.Disparo != FireMode.Nenhum);
        Func<Profile, string> shoots = p => p.Disparo == FireMode.Cadencia || p.Disparo == FireMode.Pulsos ? null : T.OnlyFire(FireMode.Cadencia);
        Func<Profile, string> rhythm = p => p.Disparo == FireMode.Cadencia ? null : T.OnlyFire(FireMode.Cadencia);
        Key(u, "BotaoDisparo", T.FireButton, p => p.BotaoDisparo, (p, v) => p.BotaoDisparo = v, shoots, Usual.BotaoDisparo);
        Num(u, T.HoldClick, 1, 5000, 0, p => p.SegurarMs, (p, v) => p.SegurarMs = (int)v, "ms", null, rhythm, Usual.SegurarMs, "SegurarMs");
        Num(u, T.ReleaseClick, 0, 60000, 0, p => p.SoltarMs, (p, v) => p.SoltarMs = (int)v, "ms", T.ReleaseHelp, rhythm, Usual.SoltarMs);
        Num(u, T.BurstShots, 1, 1000, 0, p => p.Tiros, (p, v) => p.Tiros = (int)v, T.Shots, null, p => p.Modo == PlayMode.Rajada ? null : T.OnlyMode(PlayMode.Rajada), Usual.Tiros);
        oneTime = Switch(u, T.StopAtEnd, p => p.UmaVez, (p, v) => p.UmaVez = v, T.StopAtEndHelp, p => p.Modo != PlayMode.Segurar ? T.OnlyMode(PlayMode.Segurar) : p.Disparo == FireMode.Pulsos ? T.NotPulses : null);
        Num(u, T.BetweenRepeats, 0, 600000, 0, p => p.IntervaloMs, (p, v) => p.IntervaloMs = (int)v, "ms", null, p => p.Disparo == FireMode.Pulsos ? T.NotPulses : null, 0);
        firstClick = Switch(u, T.FirstClick, p => p.CliqueInicial, (p, v) => p.CliqueInicial = v, T.FirstClickHelp, null);
        measure = u.Add(new Btn(T.MeasureRhythm, Look.Secondary, () => Aim.OpenCalibrator(Window.Icon)), 12);
        u.End();

        // ---- Ciclo de disparo ----
        var c = tabs[1];
        c.Add(new Txt(T.CycleHelp, Theme.Small, Theme.Dim));
        cycleOn = new Toggle(T.CycleTitle, v => { if (v != CycleOn) { if (Aim.Current.Ligado) Window.Desk.Flip(Aim.Current); else Aim.ToggleCycle(); } Reload(); });
        c.Add(new Line_(T.TurnedOn, cycleOn, 150), 12);
        Shortcut(c, "CicloLigar", T.TurnOnOff);
        weapon = Pick(c, T.WeaponClass, T.Classes, p => (int)p.CicloClasse, (p, v) => p.CicloClasse = (ShotClass)v);
        c.Group(T.CycleTimes);
        Num(c, T.HoldClick, 10, 80, 0, p => p.CicloClique, (p, v) => p.CicloClique = (int)v, "ms", null, null, ShotCycle.LMB_HOLD, "CicloClique");
        Num(c, T.ToFirstSwap, ShotCycle.T1_FLOOR, 1000, 0, p => p.CicloT1, (p, v) => p.CicloT1 = (int)v, "ms", null, null, 0, "CicloT1");
        Num(c, T.BetweenSwaps, ShotCycle.KEY_HOLD + 5, 500, 0, p => p.CicloT3, (p, v) => p.CicloT3 = (int)v, "ms", null, null, ShotCycle.T3_GAP);
        Num(c, T.GunToAim, 50, 2000, 0, p => p.CicloT5, (p, v) => p.CicloT5 = (int)v, "ms", null, p => p.CicloRemira ? null : T.OnlyRescope, 0);
        Num(c, T.WholeCycle, 200, 10000, 0, p => p.CicloMs, (p, v) => p.CicloMs = (int)v, "ms", T.WholeCycleHelp, null, 0);
        folds[1] = c.Begin(new Fold("ciclo", T.MoreOptions));
        rescope = Switch(c, T.AimAgain, p => p.CicloRemira, (p, v) => p.CicloRemira = v, T.AimAgainHelp, null);
        Shortcut(c, "CicloRemira", T.AimAgainKey, () => false);
        noAim = Switch(c, T.WithoutAim, p => p.CicloSemMira, (p, v) => p.CicloSemMira = v, T.WithoutAimHelp, null);
        Shortcut(c, "Classe1", T.ClassKey(0), () => false); Shortcut(c, "Classe2", T.ClassKey(1), () => false); Shortcut(c, "Classe3", T.ClassKey(2), () => false);
        Num(c, T.SlotAway, 1, 5, 0, p => p.CicloSlotA, (p, v) => p.CicloSlotA = (int)v, "", null, null, Usual.CicloSlotA);
        Num(c, T.SlotBack, 1, 5, 0, p => p.CicloSlotB, (p, v) => p.CicloSlotB = (int)v, "", null, null, Usual.CicloSlotB);
        c.End();

        // ---- Ajuste fino ----
        var f = tabs[2];
        f.Group(T.Sensitivity);
        Num(f, T.SensX, 0, 1000, 4, p => p.CalX, (p, v) => p.CalX = v, "px", T.SensHelp, null, 0);
        Num(f, T.SensY, 0, 1000, 4, p => p.CalY, (p, v) => p.CalY = v, "px", null, null, 0);
        Shortcut(f, "Calibrar", T.MeasureSens, null, T.MeasureSensHelp);
        f.Group(T.Recorded_);
        Num(f, T.Fidelity, 0.1, 50, 1, p => p.Tolerancia, (p, v) => p.Tolerancia = v, "px", T.FidelityHelp, null, 1);
        f.Add(new Bar(8, new Btn(T.RedoFromRecording, Look.Secondary, Aim.Recompress), new Btn(T.CheckPrecision, Look.Secondary, Check)), 12);
        drift = f.Add(new Txt("", Theme.Small, Theme.Dim), 8);
        folds[2] = f.Begin(new Fold("fino", T.MoreOptions));
        Func<Profile, string> traced = p => p.Disparo == FireMode.Pulsos ? T.NotPulses : null;
        Num(f, T.ScaleX, -20, 20, 2, p => p.MultX, (p, v) => p.MultX = v, "×", T.ScaleHelp, traced, 1);
        Num(f, T.ScaleY, -20, 20, 2, p => p.MultY, (p, v) => p.MultY = v, "×", null, traced, 1);
        vary = Switch(f, T.Vary, p => p.Humanizar, (p, v) => p.Humanizar = v, T.VaryHelp, traced);
        Num(f, T.VaryNumber, 0, int.MaxValue, 0, p => p.Semente, (p, v) => p.Semente = (int)v, "", T.VaryNumberHelp, p => (p.Disparo == FireMode.Pulsos ? p.PulsoJitter > 0 : p.Humanizar) ? null : T.OnlyVary, 0);
        startAtShot = Switch(f, T.StartAtShot, p => p.ComecarNoTiro, (p, v) => p.ComecarNoTiro = v, T.StartAtShotHelp, null, true);
        usedX = ReadOnly(f, T.UsedX); usedY = ReadOnly(f, T.UsedY);
        Setting(f, T.KnownDistance, 1, 100000, 0, s => s.DistanciaPx, (s, v) => s.DistanciaPx = v, "px", T.KnownDistanceHelp, 500);
        Setting(f, T.TestRepeats, 1, 10000, 0, s => s.CiclosTeste, (s, v) => s.CiclosTeste = (int)v, T.Times, null, 1000);
        Setting(f, T.DriftLimit, 0.1, 1000, 1, s => s.LimiteDesvio, (s, v) => s.LimiteDesvio = v, "px", null, 3);
        delay = ReadOnly(f, T.DelayName);
        f.End();
        Tab(tab);
    }

    bool CycleOn { get { return Aim.CycleOn || Aim.Current.Ligado && Catalog.UsesCycle(Aim.Current); } }
    bool Locked { get { return Aim.Current.Fonte != null; } }

    // ---- linhas ----

    void Edit(Action<Profile> change) { change(Aim.Current); Aim.ProfileEdited(); }

    Line_ Num(Stack s, string text, double min, double max, int decimals, Func<Profile, double> get, Action<Profile, double> set, string unit, string help, Func<Profile, string> useless, double usual, string key = null)
    {
        var line = s.Add(new Line_(text, new NumField(text, min, max, decimals, () => get(Aim.Current), v => Edit(p => set(p, v))), 150, unit, help));
        binds.Add(new Bind { Line = line, Useless = useless, Changed = () => get(Aim.Current) != usual, OfProfile = true, Tab = s, Key = key });
        return line;
    }

    void Setting(Stack s, string text, double min, double max, int decimals, Func<AimSettings, double> get, Action<AimSettings, double> set, string unit, string help, double usual)
    {
        var line = s.Add(new Line_(text, new NumField(text, min, max, decimals, () => get(Aim.Settings), v => { set(Aim.Settings, v); Aim.SettingsChanged(); }), 150, unit, help));
        binds.Add(new Bind { Line = line, Changed = () => get(Aim.Settings) != usual, Tab = s });
    }

    void Key(Stack s, string key, string text, Func<Profile, string> get, Action<Profile, string> set, Func<Profile, string> useless, string usual = null)
    {
        var line = s.Add(new Line_(text, new KeyField(text, key == "Gatilho" ? Hold_ : Send_, () => get(Aim.Current), v => Edit(p => set(p, v))), 150));
        binds.Add(new Bind { Line = line, Useless = useless, Changed = () => usual != null && get(Aim.Current) != usual, OfProfile = true, Tab = s, Key = key });
    }

    void Shortcut(Stack s, string field, string text, Func<bool> changed = null, string help = null)
    {
        var p = typeof(AimSettings).GetProperty(field);
        var line = s.Add(new Line_(text, new KeyField(text, field == "Calibrar" ? HoldShortcuts : Config.Shortcuts, () => (string)p.GetValue(Aim.Settings, null), v => { p.SetValue(Aim.Settings, v, null); Aim.SettingsChanged(); }), 150, "", help));
        binds.Add(new Bind { Line = line, Changed = changed ?? (() => false), Tab = s, Key = field });
    }

    Toggle Switch(Stack s, string text, Func<Profile, bool> get, Action<Profile, bool> set, string help, Func<Profile, string> useless, bool usual = false)
    {
        var t = new Toggle(text, v => Edit(p => set(p, v)));
        var line = s.Add(new Line_(text, t, 150, "", help));
        line.Reload = () => t.Show(get(Aim.Current));
        binds.Add(new Bind { Line = line, Useless = useless, Changed = () => get(Aim.Current) != usual, OfProfile = true, Tab = s });
        return t;
    }

    Choice Pick(Stack s, string text, string[] names, Func<Profile, int> get, Action<Profile, int> set, Func<Profile, bool> changed = null)
    {
        var c = new Choice(text, Theme.KeyWidth, names, i => Edit(p => set(p, i)));
        var line = s.Add(new Line_(text, c, 150));
        line.Reload = () => c.Show(get(Aim.Current));
        binds.Add(new Bind { Line = line, Changed = () => changed != null && changed(Aim.Current), OfProfile = true, Tab = s });
        return c;
    }

    Txt ReadOnly(Stack s, string text) { var v = new Txt("", Theme.Mono) { Wrap = false }; v.Width = Theme.S(190); s.Add(new Line_(text, v, 150)); return v; }

    // ---- tela ----

    void Tab(int i)
    {
        tab = i;
        for (int k = 0; k < 3; k++) { heads[k].On = k == i; tabs[k].Visible = k == i; }
        side.PerformLayout();
    }

    public override Control Focus_ { get { return profiles; } }

    public override void Reload()
    {
        var p = Aim.Current;
        var names = Aim.Names();
        if (!names.SequenceEqual(listed) || !Equals(profiles.SelectedItem, p.Nome)) { listed = names; profiles.Show(names, p.Nome); }
        var uses = KeyUses.All(Host);
        for (int i = 0; i < folds.Length; i++) { var fold = folds[i]; int n = binds.Count(b => InFold(b) && b.Tab == tabs[i] && b.Changed()); fold.Changed = n; }
        foreach (var b in binds)
        {
            b.Line.Reload();
            string why = b.Useless == null ? null : b.Useless(p);
            b.Line.Useless = why ?? (b.OfProfile && Locked ? "" : null);
            if (b.Key != null && b.Line.Input is KeyField) b.Line.Error = KeyUses.Problem(uses, null, b.Key);
        }
        cycleOn.Show(CycleOn);
        bool pulses = p.Disparo == FireMode.Pulsos, recorded = p.Disparo == FireMode.Gravado && p.Eventos.Count > 0 && p.Eventos.Count <= 400;
        tabs[0].Show(pulseTitle, pulses);
        foreach (var b in binds.Where(b => b.Key != null && b.Key.StartsWith("Pulso"))) tabs[0].Show(b.Line, pulses);
        tabs[0].Show(timesTitle, recorded); tabs[0].Show(times, recorded); tabs[0].Show(timesLength, recorded && Still(p));
        if (!recorded) timesError.Text = "";
        tabs[0].Show(timesError, recorded && timesError.Text != "");
        if (recorded) FillTimes();
        usedX.Text = p.GravX > 0 ? NumField.Format(p.GravX, 4) + " px" : T.NotMeasured; usedY.Text = p.GravY > 0 ? NumField.Format(p.GravY, 4) + " px" : T.NotMeasured;
        record.KeyText = Aim.Settings.Gravar == Config.None ? "" : Aim.Settings.Gravar;
        record.Enabled = !Locked;
        view.Hint = Catalog.UsesCycle(p) ? T.CycleProfile : Locked ? "" : Aim.Settings.Gravar == Config.None ? T.RecordNoKey : T.RecordHint(Aim.Settings.Gravar);
        view.Display(p); legend.Invalidate();
        if (shown != p.Nome) { shown = p.Nome; drift.Text = ""; }
        Beat();
        PerformLayout();
    }

    bool InFold(Bind b) { return b.Tab.Folded(b.Line) != null; }

    public override void Beat()
    {
        if (Aim.Recording) { banner.Say(Tone.Error, T.Recording_, T.Stop, Aim.ToggleRecording, Aim.Settings.Gravar == Config.None ? "" : Aim.Settings.Gravar); banner.Recording(T.Recording_, T.Clock((long)Aim.RecordingMs), T.Moves(Aim.Recorded)); }
        else if (Locked && banner.Message != T.LockedProfile) banner.Say(Tone.Warn, T.LockedProfile, T.CopyToEdit, () => Aim.DuplicateProfile());
        if (banner.Visible != (Aim.Recording || Locked)) { banner.Visible = !banner.Visible; PerformLayout(); }
        cycleOn.Show(CycleOn);
        int count;
        double late = Aim.Delay(out count);
        var text = late < 0 ? T.NoDelay : T.Delay(late, count);
        if (delay.Text != text) delay.Text = text;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (heads == null || Width < 50) return;
        int y = Theme.S(16), x = PlaceTitle();
        record.Location = new Point(Width - Theme.S(Theme.Margin) - record.Width, y);
        profiles.SetBounds(x, y, Math.Max(Theme.S(120), Math.Min(Theme.S(200), record.Left - x - add.Width - more.Width - Theme.S(32))), profiles.Height);
        add.Location = new Point(profiles.Right + Theme.S(8), y); more.Location = new Point(add.Right + Theme.S(8), y);
        var c = Content;
        if (banner.Visible) { banner.SetBounds(c.X, c.Y, c.Width, Theme.S(46)); c = new Rectangle(c.X, c.Y + Theme.S(54), c.Width, c.Height - Theme.S(54)); }
        int w = Theme.S(Theme.Side), foot = Theme.S(33), top = Theme.S(37);
        graph.SetBounds(c.X, c.Y, c.Width - w - Theme.S(12), c.Height);
        view.SetBounds(1, 1, graph.Width - 2, graph.Height - foot - 2); legend.SetBounds(1, graph.Height - foot - 1, graph.Width - 2, foot);
        side.SetBounds(c.Right - w, c.Y, w, c.Height);
        x = Theme.S(8);
        foreach (var t in heads) { t.SetBounds(x, 1, t.NeededWidth, top - 1); x = t.Right; }
        foreach (var t in tabs) t.SetBounds(1, top + 1, w - 2, c.Height - top - 2);
        graph.Invalidate(); side.Invalidate();
    }

    // ---- ações ----

    public ToolStripItem[] Actions()
    {
        return new[] { Menus.Item(T.Rename, () => Rename(), "F2"), Menus.Item(T.Duplicate, () => Copy(), "Ctrl+D"), new ToolStripSeparator(), Menus.Item(T.Import, Import), Menus.Item(T.Export, Export), new ToolStripSeparator(), Menus.Item(T.Remove, RemoveProfile, "Delete") };
    }

    void AskNew() { Menus.Under(add, Menus.Item(T.PlainProfile, () => Aim.AddProfile(new Profile())), Menus.Item(T.ScopeProfile, () => Aim.AddProfile(new Profile { Nome = T.ScopeName, MiraLigada = true }))); }
    public override bool New() { AskNew(); Menus.Last.Items[0].Select(); return true; }
    public override bool Copy() { Aim.DuplicateProfile(); return true; }
    public override bool Rename()
    {
        var name = Dialog.Prompt(Window, T.RenameTitle, T.Name, Aim.Current.Nome, T.Rename);
        if (name != null) Aim.RenameProfile(name);
        return true;
    }
    void RemoveProfile() { Aim.RemoveProfile(); }
    public override bool Remove() { if (!profiles.Focused) return false; RemoveProfile(); return true; }
    void Import() { using (var d = new OpenFileDialog { Filter = T.ProfileFilter }) if (d.ShowDialog(Window) == DialogResult.OK) Aim.Import(d.FileName); }
    void Export() { using (var d = new SaveFileDialog { Filter = T.ProfileFilter, FileName = Aim.Current.Nome + ".json" }) if (d.ShowDialog(Window) == DialogResult.OK) Aim.Export(d.FileName); }

    void Check()
    {
        string text;
        bool ok = Aim.TestDrift(out text);
        drift.ForeColor = ok ? Theme.Dim : Theme.Error; drift.Text = text;
        tabs[2].PerformLayout();
    }

    public override void GoTo(KeyUse use)
    {
        var b = binds.FirstOrDefault(x => x.Key == use.Field);
        if (use.Field == null) { Tab(1); cycleOn.Focus(); return; }
        if (b != null) Reveal(b);
    }

    void Reveal(Bind b)
    {
        Tab(Array.IndexOf(tabs, b.Tab));
        var fold = b.Tab.Folded(b.Line);
        if (fold != null) fold.Set(true);
        b.Tab.PerformLayout();
        b.Tab.ScrollControlIntoView(b.Line);
        b.Line.Input.Focus();
        var box = b.Line.Input as Field;
        if (box != null) box.Box.Focus();
    }

    // o catálogo manda para o primeiro tempo que interessa
    public void FocusTimes()
    {
        var p = Aim.Current;
        Reload();
        if (p.Disparo == FireMode.Gravado) { Tab(0); times.Focus(); tabs[0].ScrollControlIntoView(times); return; }
        string key = p.Disparo == FireMode.Pulsos ? "PulsoIntervalo" : Catalog.UsesCycle(p) ? "CicloT1" : "SegurarMs";
        Reveal(binds.First(b => b.Key == key));
    }

    // ---- tempos de cada aperto ----

    static bool Still(Profile p) { return p.Traco.Count > 0 && p.Traco.All(k => k.X == 0 && k.Y == 0); }

    static List<PressRow> Presses(Profile p)
    {
        var all = new List<PressRow>();
        foreach (var e in p.Eventos)
            if (e.Down) all.Add(new PressRow { Down = e }); else { var open = all.LastOrDefault(r => r.Up == null && r.Down.Key == e.Key); if (open != null) open.Up = e; }
        return all.Where(r => r.Up != null).ToList();
    }

    void FillTimes()
    {
        if (times.IsCurrentCellInEditMode) return;
        filling = true;
        presses = Presses(Aim.Current);
        times.ReadOnly = false; times.Columns[0].ReadOnly = true; times.Columns[1].ReadOnly = times.Columns[2].ReadOnly = Locked;
        while (times.RowCount > presses.Count) times.Rows.RemoveAt(times.RowCount - 1);
        while (times.RowCount < presses.Count) times.Rows.Add();
        for (int i = 0; i < presses.Count; i++)
        {
            times[0, i].Value = Armed.KeyName(presses[i].Down.Key); times[1, i].Value = Math.Round(presses[i].Down.T).ToString(); times[2, i].Value = Math.Round(presses[i].Up.T - presses[i].Down.T).ToString();
        }
        int height = times.ColumnHeadersHeight + Math.Min(12, presses.Count) * Theme.S(Theme.TableRow) + 1;
        if (times.Height != height) { times.Height = height; tabs[0].PerformLayout(); }
        filling = false;
    }

    void TimeKey(object s, KeyEventArgs e)
    {
        if (e.Modifiers != Keys.None || e.KeyCode != Keys.Enter || times.CurrentCell == null) return;
        e.Handled = e.SuppressKeyPress = true;
        if (times.CurrentCell.ColumnIndex > 0 && !Locked) times.BeginEdit(true);
    }

    void TimeEdited(object s, DataGridViewCellEventArgs e)
    {
        if (filling || e.RowIndex >= presses.Count || e.ColumnIndex == 0 || Locked) return;
        int v;
        var row = presses[e.RowIndex];
        double from = row.Down.T, to = row.Up.T;
        bool ok = int.TryParse(Convert.ToString(times[e.ColumnIndex, e.RowIndex].Value).Trim(), out v) && v >= (e.ColumnIndex == 1 ? 0 : 1) && v <= 60000;
        if (ok) { if (e.ColumnIndex == 1) { to += v - from; from = v; } else to = from + v; }
        // a mesma tecla não pode ser apertada de novo antes de soltar
        bool clash = ok && presses.Any(o => o != row && o.Down.Key == row.Down.Key && from < o.Up.T && o.Down.T < to);
        timesError.Text = !ok ? T.UseWhole : clash ? T.StillPressed : "";
        if (ok && !clash)
            Edit(p =>
            {
                row.Down.T = from; row.Up.T = to;
                p.Eventos = p.Eventos.OrderBy(x => x.T).ToList();
                if (p.Traco.Count > 0 && Still(p) && p.Traco.Last().T < to + Trace.Tick) SetLength(p, to + Trace.Tick);
            });
        BeginInvoke((Action)(() => { if (!IsDisposed) Reload(); }));
    }

    // a duração é o último ponto do caminho parado; nunca corta um aperto
    static void SetLength(Profile p, double ms)
    {
        double end = Math.Max(ms, p.Eventos.Count == 0 ? 0 : p.Eventos.Max(e => e.T) + Trace.Tick);
        p.Traco = new List<KeyPoint> { new KeyPoint(), new KeyPoint { T = (int)Math.Ceiling(end / Trace.Tick) * Trace.Tick } };
    }

    // ---- teste ----

    public override IEnumerable<string> Views { get { return T.MoveTabs.SelectMany(t => new[] { t, t + "+" }); } }
    public override void View(string name)
    {
        int i = Array.IndexOf(T.MoveTabs, name.TrimEnd('+'));
        Tab(i); folds[i].Set(name.EndsWith("+"));
    }
}
