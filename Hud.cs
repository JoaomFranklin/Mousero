using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// Aviso por cima do jogo: não recebe clique nem foco.
class Hud : Form
{
    string text = "";
    Color color = Matrix.Bright;
    Profile sample; // mira em tamanho real, no ajuste

    public Hud()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black; Opacity = 0.8; Font = new Font("Consolas", 10f, FontStyle.Bold); DoubleBuffered = true;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x08000000 | 0x80 | 0x8; // LAYERED, TRANSPARENT, NOACTIVATE, TOOLWINDOW, TOPMOST
            return p;
        }
    }

    public void Display(string value, Color front, Rectangle monitor, Profile crosshair = null)
    {
        if (value != text || front != color || crosshair != sample)
        {
            text = value; color = front; sample = crosshair;
            var s = TextRenderer.MeasureText(text, Font);
            Size = new Size(s.Width + 16, s.Height + 12 + (sample != null ? Crosshair.Side : 0));
            Invalidate();
        }
        var at = new Point(monitor.Left + 12, monitor.Top + 12);
        if (Location != at) Location = at;
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e) 
    {
        TextRenderer.DrawText(e.Graphics, text, Font, new Point(8, 6), color);
        if (sample == null) return;
        var back = new Rectangle(8, Height - Crosshair.Side - 4, Crosshair.Side, Crosshair.Side);
        e.Graphics.FillRectangle(Brushes.Gray, back); // o contorno preto sumiria no fundo preto
        Crosshair.Draw(e.Graphics, sample, back);
    }
}

// Desenha o que seria injetado, sem mexer no mouse.
class TraceCanvas : Control
{
    PointF[] planned = new PointF[0], recorded = new PointF[0];
    PointF[] shots = new PointF[0];

    public TraceCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public void Display(Profile p)
    {
        var path = new List<PointF> { PointF.Empty };
        var clicks = new List<PointF>();
        double fx = p.CalX > 0 ? p.CalX : 1, fy = p.CalY > 0 ? p.CalY : 1, x = 0, y = 0;
        foreach (var i in Plan.Build(p, 1))
        {
            if (i.Key != Keys.None) { if (i.Down) clicks.Add(new PointF((float)x, (float)y)); continue; }
            x += i.Dx * fx; y += i.Dy * fy;
            if (i.Dx != 0 || i.Dy != 0) path.Add(new PointF((float)x, (float)y));
        }
        planned = path.ToArray(); shots = clicks.ToArray();
        recorded = p.Traco.Select(k => new PointF((float)(k.X * p.ScaleX * fx), (float)(k.Y * p.ScaleY * fy))).ToArray();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.Black);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var all = planned.Concat(recorded).Concat(new[] { PointF.Empty }).ToArray();
        float left = all.Min(p => p.X), right = all.Max(p => p.X), top = all.Min(p => p.Y), bottom = all.Max(p => p.Y);
        float margin = Font.Height * 3, w = Width - 2 * margin, h = Height - 2 * margin;
        if (w < 20 || h < 20) return;
        float scale = Math.Min(w / Math.Max(20, right - left), h / Math.Max(20, bottom - top)); // mesma escala nos dois eixos
        float ox = margin + (w - (right - left) * scale) / 2 - left * scale, oy = margin + (h - (bottom - top) * scale) / 2 - top * scale;
        Func<PointF, PointF> at = p => new PointF(ox + p.X * scale, oy + p.Y * scale);

        double raw = 60 / scale, power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double unit = new[] { 1, 2, 5, 10 }.Select(m => m * power).First(m => m >= raw * 0.999);
        using (var grid = new Pen(Color.FromArgb(0, 40, 14)))
        using (var axis = new Pen(Matrix.Line, 2))
        using (var ink = new SolidBrush(Matrix.Text))
        using (var line = new Pen(Matrix.Bright, 2))
        using (var dots = new SolidBrush(Color.Gold))
        using (var shot = new Pen(Matrix.Alert, 2))
        {
            for (int i = (int)Math.Ceiling(-ox / scale / unit); (float)(ox + i * unit * scale) < Width; i++)
            {
                float x = (float)(ox + i * unit * scale);
                g.DrawLine(i == 0 ? axis : grid, x, 0, x, Height);
                g.DrawString((i * unit).ToString("0.##"), Font, ink, x + 2, Height - Font.Height - 2);
            }
            for (int i = (int)Math.Ceiling(-oy / scale / unit); (float)(oy + i * unit * scale) < Height; i++)
            {
                float y = (float)(oy + i * unit * scale);
                g.DrawLine(i == 0 ? axis : grid, 0, y, Width, y);
                g.DrawString((i * unit).ToString("0.##"), Font, ink, 2, y + 1);
            }
            if (planned.Length > 1) g.DrawLines(line, planned.Select(at).ToArray());
            foreach (var p in recorded.Select(at)) g.FillEllipse(dots, p.X - 3, p.Y - 3, 6, 6);
            foreach (var p in shots.Select(at)) g.DrawEllipse(shot, p.X - 6, p.Y - 6, 12, 12);
            g.DrawString("px   verde: injetado   amarelo: pontos gravados   vermelho: cliques", Font, ink, margin, 4);
        }
    }
}
