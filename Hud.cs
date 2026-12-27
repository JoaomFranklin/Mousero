using System;
using System.Drawing;
using System.Windows.Forms;

// Aviso por cima do jogo: não recebe clique nem foco. Linha 1, o perfil; linha 2, o estado.
class Hud : Form
{
    string title = "", text = "";
    Color color = Theme.Signal;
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
            Size a = TextRenderer.MeasureText(title, Theme.Mono), b = TextRenderer.MeasureText(text, Theme.Mono);
            Size = new Size(Math.Max(a.Width, b.Width) + Theme.S(20), a.Height + b.Height + Theme.S(18) + (sample != null ? Crosshair.Side : 0));
            Invalidate();
        }
        var at = new Point(monitor.Left + 12, monitor.Top + 12);
        if (Location != at) Location = at;
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int x = Theme.S(10), y = Theme.S(8);
        TextRenderer.DrawText(e.Graphics, title, Theme.Mono, new Point(x, y), Theme.Text, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(e.Graphics, text, Theme.Mono, new Point(x, y + TextRenderer.MeasureText(title, Theme.Mono).Height + Theme.S(2)), color, TextFormatFlags.NoPrefix);
        if (sample == null) return;
        var back = new Rectangle(x, Height - Crosshair.Side - 4, Crosshair.Side, Crosshair.Side);
        e.Graphics.FillRectangle(Brushes.Gray, back); // o contorno preto sumiria no fundo preto
        Crosshair.Draw(e.Graphics, sample, back);
    }
}
