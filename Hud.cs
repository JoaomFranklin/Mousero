using System;
using System.Drawing;
using System.Windows.Forms;

// Aviso por cima do jogo: não recebe clique nem foco. Título só no ajuste da mira; o resto do tempo, uma mensagem que some.
class Hud : Form
{
    const TextFormatFlags Wrap = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
    string title = "", text = "";
    Color color = Theme.Signal;
    int titleHeight;
    Profile sample; // mira em tamanho real, no ajuste

    public Hud()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black; Opacity = 0.85; DoubleBuffered = true;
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

    public void Display(string title, string text, Color color, Rectangle monitor, Profile crosshair = null)
    {
        if (title != this.title || text != this.text || color != this.color || crosshair != sample)
        {
            this.title = title; this.text = text; this.color = color; sample = crosshair;
            var room = new Size(Math.Min(Theme.S(460), monitor.Width - 24) - Theme.S(20), int.MaxValue); // texto longo quebra a linha
            Size a = TextRenderer.MeasureText(title, Theme.Mono, room, Wrap), b = TextRenderer.MeasureText(text, Theme.Mono, room, Wrap);
            titleHeight = title == "" ? 0 : a.Height + Theme.S(2);
            Size = new Size(Math.Max(a.Width, b.Width) + Theme.S(20), titleHeight + b.Height + Theme.S(16) + (sample != null ? Crosshair.Side : 0));
            Invalidate();
        }
        var at = new Point(monitor.Left + 12, monitor.Top + 12);
        if (Location != at) Location = at;
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int x = Theme.S(10), y = Theme.S(8);
        var area = new Rectangle(x, y, Width - 2 * x, Height - y);
        TextRenderer.DrawText(e.Graphics, title, Theme.Mono, area, Theme.Text, Wrap);
        area.Y += titleHeight;
        TextRenderer.DrawText(e.Graphics, text, Theme.Mono, area, color, Wrap);
        if (sample == null) return;
        var back = new Rectangle(x, Height - Crosshair.Side - 4, Crosshair.Side, Crosshair.Side);
        e.Graphics.FillRectangle(Brushes.Gray, back); // o contorno preto sumiria no fundo preto
        Crosshair.Draw(e.Graphics, sample, back);
    }
}
