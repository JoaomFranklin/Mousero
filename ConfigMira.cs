using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Barra de ajuste no tema da janela
class Slider : Control
{
    readonly int min, max;
    int value;
    public event Action Changed;

    public Slider(int min, int max)
    {
        this.min = min; this.max = max; value = Math.Max(min, Math.Min(max, 0)); Height = 26; TabStop = true; AccessibleRole = AccessibleRole.Slider;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    public int Value
    {
        get { return value; }
        set { value = Math.Max(min, Math.Min(max, value)); if (value == this.value) return; this.value = value; Invalidate(); if (Changed != null) Changed(); }
    }

    int Knob { get { return Height / 3; } }
    void At(int x) { Value = min + (int)Math.Round((double)(x - Knob) * (max - min) / Math.Max(1, Width - 2 * Knob)); }

    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) At(e.X); base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) At(e.X); base.OnMouseMove(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) Value--; else if (e.KeyCode == Keys.Right) Value++;
        else if (e.KeyCode == Keys.Home) Value = min; else if (e.KeyCode == Keys.End) Value = max;
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int y = Height / 2, x = Knob + (int)((long)(value - min) * (Width - 2 * Knob) / (max - min));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var rail = new Pen(Matrix.Line, 3)) using (var done = new Pen(Matrix.Bright, 3)) using (var knob = new SolidBrush(Focused ? Color.White : Matrix.Bright))
        {
            e.Graphics.DrawLine(rail, Knob, y, Width - Knob, y);
            e.Graphics.DrawLine(done, Knob, y, x, y);
            e.Graphics.FillEllipse(knob, x - Knob, y - Knob, 2 * Knob, 2 * Knob);
        }
    }
}

// Mira ampliada e, embaixo, no tamanho em que aparece no jogo
class CrosshairPreview : Control
{
    readonly Func<Profile> profile;
    int back;
    public static readonly string[] Backs = { "Cenário", "Claro", "Escuro" };
    public int Back { set { back = value; Invalidate(); } }

    public CrosshairPreview(Func<Profile> profile)
    {
        this.profile = profile; AccessibleName = "Prévia da mira";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    void Scene(Graphics g, Rectangle r)
    {
        if (back > 0) { using (var b = new SolidBrush(back == 1 ? Color.FromArgb(225, 225, 220) : Color.FromArgb(28, 30, 34))) g.FillRectangle(b, r); return; }
        int horizon = r.Top + r.Height * 6 / 10, wall = r.Left + r.Width * 6 / 10;
        using (var sky = new LinearGradientBrush(r, Color.FromArgb(96, 146, 190), Color.FromArgb(205, 215, 215), 90f)) g.FillRectangle(sky, r);
        using (var ground = new SolidBrush(Color.FromArgb(158, 134, 98))) g.FillRectangle(ground, r.Left, horizon, r.Width, r.Bottom - horizon);
        using (var brick = new SolidBrush(Color.FromArgb(120, 92, 66))) g.FillRectangle(brick, wall, r.Top + r.Height / 5, r.Right - wall, horizon - r.Top - r.Height / 5 + r.Height / 12);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        const int S = Crosshair.Side;
        var g = e.Graphics;
        int strip = S + Font.Height + 14;
        var big = new Rectangle(0, 0, Width, Math.Max(1, Height - strip - 6));
        var real = new Rectangle(0, big.Bottom + 6, Width, strip);
        Scene(g, big); Scene(g, real);
        int zoom = Math.Max(1, Math.Min(big.Width, big.Height) / S);
        g.SetClip(big);
        Crosshair.Draw(g, profile(), new Rectangle(big.Width / 2 - S * zoom / 2, big.Height / 2 - S * zoom / 2, S * zoom, S * zoom));
        g.ResetClip();
        Crosshair.Draw(g, profile(), new Rectangle(real.Width / 2 - S / 2, real.Bottom - S - 4, S, S));
        foreach (var r in new[] { big, real })
        {
            var text = r == big ? "Ampliada " + zoom + "x" : "Tamanho real";
            TextRenderer.DrawText(g, text, Font, new Point(r.Left + 6, r.Top + 4), Matrix.Bright, Color.Black);
        }
        using (var pen = new Pen(Matrix.Line)) { g.DrawRectangle(pen, 0, 0, big.Width - 1, big.Height - 1); g.DrawRectangle(pen, 0, real.Top, real.Width - 1, real.Height - 1); }
    }
}

// Prévia parada à esquerda; os ajustes rolam à direita. Cada mudança vale na hora.
class CrosshairForm : Form
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);

    readonly Func<Profile> current;
    readonly Action edited;
    readonly CrosshairPreview preview;
    readonly Label title = new Label { AutoSize = true, Margin = new Padding(3, 3, 3, 8) }, note = new Label { AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
    readonly Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
    readonly TableLayoutPanel rows = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(8, 0, 12, 12) };
    readonly List<Action<Profile>> show = new List<Action<Profile>>(); // leva o perfil para os controles
    bool loading, quitting;

    public CrosshairForm(Func<Profile> current, Action edited, Action recenter, AimSettings settings, Action settingsChanged)
    {
        this.current = current; this.edited = edited;
        SuspendLayout();
        Text = "Mousero: mira na tela"; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Consolas", 9f);
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(1000, 680); MinimumSize = new Size(760, 480);
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); rows.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        Wide(title);
        Check("Ligada", p => p.MiraLigada, (p, v) => p.MiraLigada = v);
        Shortcut("Atalho: liga e desliga", () => settings.MiraNaTela, v => settings.MiraNaTela = v, settingsChanged);
        Shortcut("Atalho: ajustar posição", () => settings.AjustarMira, v => settings.AjustarMira = v, settingsChanged);
        Section("Estilo");
        Choice("Formato", new[] { "X", "Cruz (+)" }, p => (int)p.MiraEstilo, (p, v) => p.MiraEstilo = (CrosshairStyle)v);
        var t = Check("Estilo T (sem o braço de cima)", p => p.MiraT, (p, v) => p.MiraT = v);
        show.Add(p => t.Visible = p.MiraEstilo == CrosshairStyle.Cruz);
        Check("Ponto central", p => p.MiraPonto, (p, v) => p.MiraPonto = v);
        Section("Forma");
        Bar("Comprimento", 0, 30, p => p.MiraBraco, (p, v) => p.MiraBraco = v);
        Bar("Espessura", 1, 6, p => p.MiraEspessura, (p, v) => p.MiraEspessura = v);
        Bar("Vão central", 0, 20, p => p.MiraVao, (p, v) => p.MiraVao = v);
        Bar("Contorno", 0, 3, p => p.MiraContorno, (p, v) => p.MiraContorno = v);
        Section("Cor");
        var swatches = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        var named = new[] { "Vermelho", "Verde", "Amarelo", "Azul", "Ciano", "Rosa", "Branco" };
        var colors = new[] { Color.FromArgb(255, 0, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(255, 255, 0), Color.FromArgb(0, 90, 255), Color.FromArgb(0, 255, 255), Color.FromArgb(255, 0, 255), Color.FromArgb(255, 255, 255) };
        for (int i = 0; i < colors.Length; i++)
        {
            var c = colors[i];
            var b = new Button { Size = new Size(34, 26), FlatStyle = FlatStyle.Flat, AccessibleName = named[i], Tag = c };
            b.Click += (s, e) => Change(p => p.MiraCor = c, true);
            swatches.Controls.Add(b);
        }
        Wide(swatches);
        Bar("Vermelho", 0, 255, p => p.MiraCor.R, (p, v) => p.MiraCor = Color.FromArgb(v, p.MiraCor.G, p.MiraCor.B));
        Bar("Verde", 0, 255, p => p.MiraCor.G, (p, v) => p.MiraCor = Color.FromArgb(p.MiraCor.R, v, p.MiraCor.B));
        Bar("Azul", 0, 255, p => p.MiraCor.B, (p, v) => p.MiraCor = Color.FromArgb(p.MiraCor.R, p.MiraCor.G, v));
        Bar("Opacidade (%)", 30, 100, p => p.MiraOpacidade, (p, v) => p.MiraOpacidade = v);
        Section("Posição (0 = centro do jogo)");
        Bar("Horizontal", -200, 200, p => p.MiraDx, (p, v) => p.MiraDx = v, 20000);
        Bar("Vertical", -200, 200, p => p.MiraDy, (p, v) => p.MiraDy = v, 20000);
        Wide(Btn("Centralizar", recenter));
        Section("Luneta");
        Check("Ocultar enquanto o centro da tela estiver preto", p => p.MiraAutoOcultar, (p, v) => p.MiraAutoOcultar = v);
        Section("Compartilhar");
        var share = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        share.Controls.AddRange(new Control[] { Btn("Copiar código", Copy), Btn("Colar código", Paste), Btn("Restaurar padrão", () => Change(p => p.UseCrosshair(new Profile().MiraCodigo), true)) });
        Wide(share); Wide(note);
        scroll.Controls.Add(rows);

        preview = new CrosshairPreview(current) { Dock = DockStyle.Fill };
        var back = Combo(CrosshairPreview.Backs);
        back.SelectedIndex = 0; back.SelectedIndexChanged += (s, e) => preview.Back = back.SelectedIndex;
        var under = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        under.Controls.Add(new Label { Text = "Fundo da prévia", AutoSize = true, Margin = new Padding(3, 8, 3, 3) }); under.Controls.Add(back);
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(preview); left.Controls.Add(under);
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48)); page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        page.Controls.Add(left, 0, 0); page.Controls.Add(scroll, 1, 0);
        Controls.Add(page);
        Matrix.Apply(this);
        foreach (Control b in swatches.Controls) { b.BackColor = (Color)b.Tag; ((Button)b).FlatAppearance.MouseOverBackColor = b.BackColor; }
        ResumeLayout(true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Matrix.DarkTitle(Handle);
        SetWindowTheme(scroll.Handle, "DarkMode_Explorer", null); // barra de rolagem escura
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !quitting) { e.Cancel = true; Hide(); return; }
        base.OnFormClosing(e);
    }

    public void Open() { Reload(); Show(); WindowState = FormWindowState.Normal; Activate(); }

    public void Reload()
    {
        loading = true;
        title.Text = "Perfil: " + current().Nome;
        foreach (var s in show) s(current());
        loading = false;
        preview.Invalidate();
    }

    void Change(Action<Profile> set, bool reload)
    {
        if (loading) return;
        set(current());
        note.Text = "";
        edited();
        if (reload) Reload(); else preview.Invalidate();
    }

    void Copy()
    {
        try { Clipboard.SetText(current().MiraCodigo); note.Text = "Copiado: " + current().MiraCodigo; }
        catch (ExternalException) { note.Text = "Outro programa está usando a área de transferência. Tente de novo."; }
    }

    void Paste()
    {
        string code = "";
        try { code = Clipboard.GetText(); } catch (ExternalException) { }
        bool ok = false;
        Change(p => ok = p.UseCrosshair(code), true);
        note.Text = ok ? "Mira aplicada." : "O texto copiado não é um código de mira do Mousero.";
    }

    // ---- linhas ----

    void Wide(Control c) { rows.Controls.Add(c); rows.SetColumnSpan(c, 3); }
    void Section(string text) { Wide(new Label { Text = "[ " + text + " ]", AutoSize = true, Margin = new Padding(3, 16, 3, 6), Font = new Font(Font, FontStyle.Bold) }); }

    static Button Btn(string text, Action click)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2) };
        b.Click += (s, e) => click();
        return b;
    }

    static ComboBox Combo(string[] items)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 130 };
        c.Items.AddRange(items);
        return c;
    }

    CheckBox Check(string text, Func<Profile, bool> get, Action<Profile, bool> set)
    {
        var c = new CheckBox { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat };
        c.CheckedChanged += (s, e) => Change(p => set(p, c.Checked), false);
        show.Add(p => c.Checked = get(p));
        Wide(c);
        return c;
    }

    void Choice(string text, string[] items, Func<Profile, int> get, Action<Profile, int> set)
    {
        var c = Combo(items);
        c.AccessibleName = text;
        c.SelectedIndexChanged += (s, e) => Change(p => set(p, c.SelectedIndex), true);
        show.Add(p => c.SelectedIndex = get(p));
        rows.Controls.Add(Caption(text)); rows.Controls.Add(c); rows.SetColumnSpan(c, 2);
    }

    // lista e "...", como os campos de tecla das tabelas
    void Shortcut(string text, Func<string> get, Action<string> set, Action changed)
    {
        var c = Combo(Config.Shortcuts);
        c.AccessibleName = text; c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        c.SelectedIndexChanged += (s, e) => { if (!loading) { set((string)c.SelectedItem); changed(); } };
        show.Add(p => c.SelectedItem = get());
        var dots = Btn("...", () => { var key = KeyDialog.Ask(this, text, Config.Shortcuts); if (key != null) c.SelectedItem = key; });
        dots.AccessibleName = text + ": apertar a tecla";
        rows.Controls.Add(Caption(text)); rows.Controls.Add(c); rows.Controls.Add(dots);
    }

    static Label Caption(string text) { return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left }; }

    // typed: limite do valor digitado, quando a barra mostra só uma parte da faixa
    void Bar(string text, int min, int max, Func<Profile, int> get, Action<Profile, int> set, int typed = 0)
    {
        var bar = new Slider(min, max) { AccessibleName = text, Anchor = AnchorStyles.Left | AnchorStyles.Right };
        var box = new NumericUpDown { Minimum = typed > 0 ? -typed : min, Maximum = typed > 0 ? typed : max, Width = 70, BorderStyle = BorderStyle.FixedSingle, AccessibleName = text };
        bool linking = false;
        bar.Changed += () => { if (!linking) box.Value = bar.Value; };
        box.ValueChanged += (s, e) => { linking = true; bar.Value = (int)box.Value; linking = false; Change(p => set(p, (int)box.Value), false); };
        show.Add(p => box.Value = get(p));
        rows.Controls.Add(Caption(text)); rows.Controls.Add(bar); rows.Controls.Add(box);
    }

    public void Shutdown() { quitting = true; Dispose(); }
}
