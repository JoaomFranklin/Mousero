using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Mira ampliada ou no tamanho em que aparece no jogo
class LookPreview : Control
{
    readonly Func<Profile> profile;
    readonly bool real;
    int back;
    public int Back { set { back = value; Invalidate(); } }

    public LookPreview(Func<Profile> profile, bool real)
    {
        this.profile = profile; this.real = real; AccessibleName = real ? T.RealSize : T.PreviewName; AccessibleRole = AccessibleRole.Graphic; TabStop = false;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    // o fundo é dado da prévia, não cor da interface
    void Scene(Graphics g, Rectangle r)
    {
        if (back != 1) { using (var b = new SolidBrush(back == 0 ? Color.FromArgb(92, 98, 94) : back == 2 ? Color.FromArgb(225, 225, 220) : Color.FromArgb(28, 30, 34))) g.FillRectangle(b, r); return; }
        int horizon = r.Top + r.Height * 6 / 10, wall = r.Left + r.Width * 6 / 10;
        using (var sky = new LinearGradientBrush(r, Color.FromArgb(96, 146, 190), Color.FromArgb(205, 215, 215), 90f)) g.FillRectangle(sky, r);
        using (var ground = new SolidBrush(Color.FromArgb(158, 134, 98))) g.FillRectangle(ground, r.Left, horizon, r.Width, r.Bottom - horizon);
        using (var brick = new SolidBrush(Color.FromArgb(120, 92, 66))) g.FillRectangle(brick, wall, r.Top + r.Height / 5, r.Right - wall, horizon - r.Top - r.Height / 5 + r.Height / 12);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        const int S = Crosshair.Side;
        if (Width < 4 || Height < 4) return;
        var g = e.Graphics;
        Scene(g, ClientRectangle);
        int zoom = real ? 1 : Math.Max(1, Math.Min(6, Math.Min(Width, Height) / S)), side = S * zoom;
        Crosshair.Draw(g, profile(), new Rectangle((Width - side) / 2, (Height - side) / 2, side, side));
        var text = real ? T.RealSize : T.Zoomed(zoom);
        Draw.Fill(g, Theme.Back, new Rectangle(0, 0, Draw.Width(text, Theme.Small) + Theme.S(18), Theme.S(24)));
        Draw.Text(g, text, Theme.Small, Theme.Text, new Rectangle(Theme.S(9), 0, Width, Theme.S(24)));
        using (var p = new Pen(Theme.Line)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }
}

// Cores prontas; a escolhida ganha moldura
class Swatches : Pane, IMeasure
{
    class Swatch : RadioButton, IRing
    {
        public Color Color { get; private set; }
        public Swatch(string name, Color c) { Color = c; AccessibleName = name; AutoSize = false; AutoCheck = false; Size = new Size(Theme.S(26), Theme.S(26)); TabStop = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Tip.Set(this, name); }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Color); }
        protected override bool IsInputKey(Keys k) { return base.IsInputKey(k); }
    }
    readonly Swatch[] all;
    Color chosen;

    public Swatches(Action<Color> pick)
    {
        BackColor = Theme.Surface; Room = 4; Size = new Size(Theme.S(7 * 32 + 8), Theme.S(30));
        all = T.Colors.Select(c => new Swatch(c.Key, c.Value)).ToArray();
        foreach (var s in all) { var mine = s; s.Click += (o, e) => pick(mine.Color); }
        Controls.AddRange(all);
    }
    public Color Chosen { set { if (value == chosen) return; chosen = value; foreach (var s in all) s.Checked = s.Color.ToArgb() == value.ToArgb(); Invalidate(); } }
    public int HeightFor(int width) { return Theme.S(30); }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (all != null) for (int i = 0; i < all.Length; i++) all[i].Location = new Point(Inner.X + Theme.S(2) + i * Math.Min(Theme.S(32), (Inner.Width - Theme.S(30)) / 6), Inner.Y + Theme.S(2)); }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); foreach (var s in all.Where(s => s.Checked)) using (var p = new Pen(Theme.Text)) { var r = s.Bounds; r.Inflate(2, 2); e.Graphics.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); } }
}

class LookArea : AreaPane
{
    readonly Toggle on;
    readonly Txt state, owner, backLabel;
    readonly Btn copy, paste, more;
    readonly LookPreview big, real;
    readonly Choice back;
    readonly Pane side = new Pane { Frame = true, BackColor = Theme.Surface };
    readonly Stack form = new Stack();
    readonly List<Action> show = new List<Action>();
    readonly Dictionary<string, Line_> keys = new Dictionary<string, Line_>();
    readonly Swatches swatches;
    readonly Field hex;
    readonly Line_ tee, hexLine;
    readonly Fold rgb, place;
    static int chosenBack;

    public LookArea(MainWindow window) : base(window, T.AreaName(Area.Look))
    {
        on = new Toggle(T.AreaName(Area.Look), v => { if (Aim.Current.MiraLigada != v) Aim.ToggleCrosshair(); });
        state = new Txt("") { Wrap = false }; owner = new Txt("", null, Theme.Dim) { Wrap = false };
        copy = new Btn(T.CopyCode, Look.Secondary, Copy_); paste = new Btn(T.PasteCode, Look.Secondary, Paste);
        more = Btn.Small(T.MoreActions, Icon_.More, () => Menus.Under(more, Menus.Item(T.RestoreLook, Restore)));
        big = new LookPreview(() => Aim.Current, false); real = new LookPreview(() => Aim.Current, true);
        backLabel = new Txt(T.Backdrop, null, Theme.Dim) { Wrap = false };
        back = new Choice(T.Backdrop, 150, T.Backdrops, i => { chosenBack = i; big.Back = real.Back = i; });
        back.Show(chosenBack); big.Back = real.Back = chosenBack;
        Controls.AddRange(new Control[] { on, state, owner, copy, paste, more, big, real, backLabel, back, side });
        side.Controls.Add(form);

        form.Group(T.ShortcutsGroup);
        Shortcut("MiraNaTela", T.TurnOnOff, null); Shortcut("AjustarMira", T.MoveAim, T.MoveAimHelp);
        form.Group(T.Shape);
        var shape = new Choice(T.Format, Theme.KeyWidth, T.Shapes, i => Change(p => p.MiraEstilo = (CrosshairStyle)i));
        form.Add(new Line_(T.Format, shape, 128)); show.Add(() => shape.Show((int)Aim.Current.MiraEstilo));
        Bar_(T.Length, 0, 30, "px", p => p.MiraBraco, (p, v) => p.MiraBraco = v);
        Bar_(T.Thickness, 1, 6, "px", p => p.MiraEspessura, (p, v) => p.MiraEspessura = v);
        Bar_(T.CenterGap, 0, 20, "px", p => p.MiraVao, (p, v) => p.MiraVao = v);
        Bar_(T.Outline, 0, 3, "px", p => p.MiraContorno, (p, v) => p.MiraContorno = v);
        Switch(T.CenterDot, null, p => p.MiraPonto, (p, v) => p.MiraPonto = v);
        tee = Switch(T.TeeStyle, T.TeeHelp, p => p.MiraT, (p, v) => p.MiraT = v);
        form.Group(T.Color);
        swatches = new Swatches(c => Change(p => p.MiraCor = c));
        form.Add(new Line_(T.ReadyColors, swatches, 128));
        hex = new Field(T.ColorCode) { Width = Theme.S(100) }; hex.Box.Font = Theme.Mono; hex.Box.MaxLength = 7;
        hexLine = form.Add(new Line_(T.ColorCode, hex, 128));
        hex.Box.LostFocus += (s, e) => TakeHex();
        hex.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) TakeHex(); else if (e.KeyCode == Keys.Escape) { hex.Box.Text = Aim.Current.MiraCorHex; hexLine.Error = null; } else return; e.Handled = e.SuppressKeyPress = true; };
        Bar_(T.Opacity, 30, 100, "%", p => p.MiraOpacidade, (p, v) => p.MiraOpacidade = v);
        rgb = form.Begin(new Fold("rgb", T.RedGreenBlue));
        Bar_(T.Red, 0, 255, "", p => p.MiraCor.R, (p, v) => p.MiraCor = Color.FromArgb(v, p.MiraCor.G, p.MiraCor.B));
        Bar_(T.Green, 0, 255, "", p => p.MiraCor.G, (p, v) => p.MiraCor = Color.FromArgb(p.MiraCor.R, v, p.MiraCor.B));
        Bar_(T.Blue, 0, 255, "", p => p.MiraCor.B, (p, v) => p.MiraCor = Color.FromArgb(p.MiraCor.R, p.MiraCor.G, v));
        place = form.Begin(new Fold("posicao", T.PlaceAndScope));
        Bar_(T.Sideways, -200, 200, "px", p => p.MiraDx, (p, v) => p.MiraDx = v, 20000);
        Bar_(T.Upright, -200, 200, "px", p => p.MiraDy, (p, v) => p.MiraDy = v, 20000);
        form.Add(new Btn(T.Center, Look.Secondary, () => Aim.MoveCrosshair(0, 0)));
        Switch(T.HideInScope, T.HideInScopeHelp, p => p.MiraAutoOcultar, (p, v) => p.MiraAutoOcultar = v);
        form.End();
    }

    public override Control Focus_ { get { return on; } }

    void Change(Action<Profile> set) { set(Aim.Current); Aim.LookEdited(); Reload(); }

    void Shortcut(string field, string text, string help)
    {
        var p = typeof(AimSettings).GetProperty(field);
        keys[field] = form.Add(new Line_(text, new KeyField(text, Config.Shortcuts, () => (string)p.GetValue(Aim.Settings, null), v => { p.SetValue(Aim.Settings, v, null); Aim.SettingsChanged(); }), 128, "", help));
    }

    void Bar_(string text, int min, int max, string unit, Func<Profile, int> get, Action<Profile, int> set, int typed = 0)
    {
        var b = new SliderField(text, min, max, () => get(Aim.Current), v => { set(Aim.Current, v); Aim.LookEdited(); Refresh_(); }, typed);
        form.Add(new Line_(text, b, 128, unit));
        show.Add(() => b.Sync(get(Aim.Current)));
    }

    Line_ Switch(string text, string help, Func<Profile, bool> get, Action<Profile, bool> set)
    {
        var t = new Toggle(text, v => Change(p => set(p, v)));
        show.Add(() => t.Show(get(Aim.Current)));
        return form.Add(new Line_(text, t, 128, "", help));
    }

    void TakeHex()
    {
        var text = hex.Box.Text.Trim();
        if (!text.StartsWith("#")) text = "#" + text;
        if (!System.Text.RegularExpressions.Regex.IsMatch(text, @"\A#[0-9A-Fa-f]{6}\z")) { hexLine.Error = T.UseColor; return; }
        hexLine.Error = null;
        if (!string.Equals(text, Aim.Current.MiraCorHex, StringComparison.OrdinalIgnoreCase)) Change(p => p.MiraCorHex = text.ToUpperInvariant());
        hex.Box.Text = Aim.Current.MiraCorHex;
    }

    // só o que depende da mira: a barra em uso não é mexida
    void Refresh_()
    {
        var p = Aim.Current;
        big.Invalidate(); real.Invalidate();
        swatches.Chosen = p.MiraCor;
        if (!hex.Box.Focused) { hex.Box.Text = p.MiraCorHex; hexLine.Error = null; }
        var usual = new Profile();
        place.Changed = (p.MiraDx != 0 ? 1 : 0) + (p.MiraDy != 0 ? 1 : 0) + (p.MiraAutoOcultar ? 1 : 0);
    }

    public override void Reload()
    {
        var p = Aim.Current;
        foreach (var s in show) s();
        on.Show(p.MiraLigada);
        state.Text = p.MiraLigada ? T.OnShe : T.OffShe; state.ForeColor = p.MiraLigada ? Theme.Signal : Theme.Dim;
        owner.Text = T.BelongsTo(p.Nome);
        form.Show(tee, p.MiraEstilo == CrosshairStyle.Cruz);
        var uses = KeyUses.All(Host);
        foreach (var k in keys) { k.Value.Reload(); k.Value.Error = KeyUses.Problem(uses, null, k.Key); }
        Refresh_();
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (form == null || back == null || Width < 50) return;
        int y = Theme.S(16), h = Theme.S(Theme.Control), x = PlaceTitle();
        on.Location = new Point(x, y);
        state.SetBounds(on.Right + Theme.S(8), y, state.NeededWidth, h);
        more.Location = new Point(Width - Theme.S(Theme.Margin) - more.Width, y); paste.Location = new Point(more.Left - paste.Width - Theme.S(8), y); copy.Location = new Point(paste.Left - copy.Width - Theme.S(8), y);
        owner.SetBounds(state.Right + Theme.S(20), y, Math.Max(0, Math.Min(owner.NeededWidth, copy.Left - state.Right - Theme.S(36))), h);
        var c = Content;
        int w = Theme.S(Narrow ? 380 : Theme.LookSide), left = c.Width - w - Theme.S(12), small = Theme.S(111);
        side.SetBounds(c.Right - w, c.Y, w, c.Height); form.SetBounds(1, 1, w - 2, c.Height - 2);
        big.SetBounds(c.X, c.Y, left, Math.Max(10, c.Height - small - h - Theme.S(24)));
        real.SetBounds(c.X, big.Bottom + Theme.S(12), left, small);
        backLabel.SetBounds(c.X, real.Bottom + Theme.S(12), backLabel.NeededWidth, h); back.Location = new Point(backLabel.Right + Theme.S(8), backLabel.Top);
        side.Invalidate();
    }

    // ---- código ----

    void Copy_()
    {
        try { Clipboard.SetText(Aim.Current.MiraCodigo); Window.Show(Tone.Info, T.CodeCopied); }
        catch (ExternalException) { Window.Show(Tone.Error, T.ClipboardBusy); }
    }

    void Paste()
    {
        string code = "", before = Aim.Current.MiraCodigo, name = Aim.Current.Nome;
        try { code = Clipboard.GetText(); } catch (ExternalException) { Window.Show(Tone.Error, T.ClipboardBusy); return; }
        bool ok = false;
        Change(p => ok = p.UseCrosshair(code));
        if (!ok) Window.Show(Tone.Error, T.NotACode); else Undo.Push(T.LookPasted, () => Back(name, before));
    }

    void Restore()
    {
        string before = Aim.Current.MiraCodigo, name = Aim.Current.Nome;
        Change(p => p.UseCrosshair(new Profile().MiraCodigo));
        Undo.Push(T.LookRestored, () => Back(name, before));
    }

    void Back(string name, string code) { if (Aim.Current.Nome != name) Aim.SelectProfile(name); if (Aim.Current.Nome == name) Change(p => p.UseCrosshair(code)); }

    public override void GoTo(KeyUse use) { form.ScrollControlIntoView(keys[use.Field]); keys[use.Field].Input.Focus(); }
    public override IEnumerable<string> Views { get { return new[] { "", "+" }; } }
    public override void View(string name) { rgb.Set(name == "+"); place.Set(name == "+"); form.AutoScrollPosition = Point.Empty; }
}
