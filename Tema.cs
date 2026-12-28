using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Todas as cores, letras e medidas. Nenhuma tela escreve esses valores.
static class Theme
{
    public static readonly Color Back = Hex(0x070A08), Surface = Hex(0x0D120F), Raised = Hex(0x141B16), Pick = Hex(0x16301F), Line = Hex(0x24302A), Edge = Hex(0x56775F), EdgeHot = Hex(0x8FA396),
        Text = Hex(0xD3DED6), Dim = Hex(0x8FA396), Off = Hex(0x6F8276), Signal = Hex(0x00E639), OnSignal = Hex(0x031006), Wait = Hex(0xE8B931), Error = Hex(0xFF5C5C);

    // em pixels a 100%; usar sempre por S()
    public const int Gap = 8, Margin = 16, GroupGap = 24, Control = 30, Row = 38, TableRow = 34, TableHead = 28, MacroRow = 51, NumberWidth = 76, KeyWidth = 176, KeyNarrow = 150,
        Strip = 44, Status = 36, List = 340, ListNarrow = 280, Narrow = 1000, Side = 372, LookSide = 420;

    public static float Scale { get; private set; }
    public static Font Title, Item, Group, Body, Small, Mono, Brand, Rain;

    static Theme() { Use(1); }

    static Color Hex(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }

    public static int S(double px) { return (int)Math.Round(px * Scale); }

    // As letras já nascem no tamanho escalado. As antigas ficam para quem ainda não foi refeito.
    public static void Use(float scale)
    {
        Scale = scale;
        Title = New("Segoe UI Semibold", 20); Item = New("Segoe UI Semibold", 17); Group = New("Segoe UI Semibold", 15);
        Body = New("Segoe UI", 13); Small = New("Segoe UI", 12); Mono = New("Consolas", 14); Brand = new Font("Consolas", S(17), FontStyle.Bold, GraphicsUnit.Pixel); Rain = New("MS Gothic", 12);
    }

    static Font New(string family, int px) { return new Font(family, S(px), GraphicsUnit.Pixel); }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);

    // Windows antigo devolve erro e fica com a barra normal
    public static void DarkTitle(IntPtr window)
    {
        int on = 1, back = ColorTranslator.ToWin32(Back), text = ColorTranslator.ToWin32(Dim);
        DwmSetWindowAttribute(window, 20, ref on, 4);
        DwmSetWindowAttribute(window, 35, ref back, 4);
        DwmSetWindowAttribute(window, 36, ref text, 4);
    }

    public static void DarkScroll(IntPtr window) { SetWindowTheme(window, "DarkMode_Explorer", null); }

    public static float ScaleOf(IntPtr window)
    {
        try { return GetDpiForWindow(window) / 96f; }
        catch (EntryPointNotFoundException) { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96; }
    }

    // cabe na área livre da tela, seja qual for o tamanho pedido
    public static void Fit(Form f, Rectangle area)
    {
        f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, area.Width), Math.Min(f.MinimumSize.Height, area.Height));
        f.Size = new Size(Math.Min(f.Width, area.Width), Math.Min(f.Height, area.Height));
        f.StartPosition = FormStartPosition.Manual;
        if (!area.Contains(f.Bounds)) f.Location = new Point(Math.Max(area.X, Math.Min(f.Left, area.Right - f.Width)), Math.Max(area.Y, Math.Min(f.Top, area.Bottom - f.Height)));
    }
}

enum Icon_ { None, Add, More, Down, Right, Up, Close, Search, Alert, Record, Star, Info }
enum Mark { None, Empty, Full }

// Desenhos usados por mais de um controle
static class Draw
{
    const TextFormatFlags Plain = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    static readonly Graphics ruler = Graphics.FromImage(new Bitmap(1, 1)); // sem um Graphics, MeasureText ignora NoPadding e devolve largura a mais

    // o teste lê aqui o que cada controle escreveu (Text) ou desenhou; Room é o espaço dado ao texto
    public class Ink { public string Text; public Rectangle At, Room; public bool Frame; }
    public static List<Ink> Seen;

    public static void Note(string text, Font font, Rectangle room, TextFormatFlags flags)
    {
        if (Seen == null || string.IsNullOrEmpty(text)) return;
        var s = TextRenderer.MeasureText(ruler, text, font, new Size((flags & TextFormatFlags.WordBreak) != 0 ? room.Width : int.MaxValue, int.MaxValue), flags & ~TextFormatFlags.EndEllipsis);
        int x = (flags & TextFormatFlags.Right) != 0 ? room.Right - s.Width : (flags & TextFormatFlags.HorizontalCenter) != 0 ? room.X + (room.Width - s.Width) / 2 : room.X;
        Seen.Add(new Ink { Text = text, At = new Rectangle(x, (flags & TextFormatFlags.VerticalCenter) != 0 ? room.Y + (room.Height - s.Height) / 2 : room.Y, s.Width, s.Height), Room = room });
    }
    public static void Note(Rectangle at, bool frame) { if (Seen != null) Seen.Add(new Ink { At = at, Frame = frame }); }

    public static int Width(string text, Font font) { return TextRenderer.MeasureText(ruler, text, font, Size.Empty, Plain).Width; }

    public static void Text(Graphics g, string text, Font font, Color color, Rectangle at, bool right = false)
    {
        Text(g, text, font, color, at, Plain | TextFormatFlags.EndEllipsis | (right ? TextFormatFlags.Right : 0));
    }

    public static void Text(Graphics g, string text, Font font, Color color, Rectangle at, TextFormatFlags flags)
    {
        Note(text, font, at, flags);
        TextRenderer.DrawText(g, text, font, at, color, flags);
    }

    public static int Height(string text, Font font, int width)
    {
        return string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(ruler, text, font, new Size(Math.Max(1, width), 0), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak).Height;
    }

    // canto de 2 px
    public static void Box(Graphics g, Rectangle r, Color fill, Color edge)
    {
        Note(r, true);
        int d = 2 * Theme.S(2);
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = new GraphicsPath())
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(edge))
        {
            int x = r.X, y = r.Y, right = r.Right - 1 - d, bottom = r.Bottom - 1 - d;
            path.AddArc(x, y, d, d, 180, 90); path.AddArc(right, y, d, d, 270, 90); path.AddArc(right, bottom, d, d, 0, 90); path.AddArc(x, bottom, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        g.SmoothingMode = old;
    }

    public static void Fill(Graphics g, Color c, Rectangle r) { using (var b = new SolidBrush(c)) g.FillRectangle(b, r); }
    public static void Line(Graphics g, Color c, int x1, int y1, int x2, int y2) { using (var p = new Pen(c)) g.DrawLine(p, x1, y1, x2, y2); }

    // Área de 16, traço de 1,6. center é o meio do ícone.
    public static void Icon(Graphics g, Icon_ icon, Point center, Color color)
    {
        if (icon == Icon_.None) return;
        Note(new Rectangle(center.X - Theme.S(5), center.Y - Theme.S(5), Theme.S(10), Theme.S(10)), false);
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(center.X, center.Y);
        g.ScaleTransform(Theme.Scale, Theme.Scale);
        using (var pen = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var brush = new SolidBrush(color))
            switch (icon)
            {
                case Icon_.Add: g.DrawLine(pen, -5, 0, 5, 0); g.DrawLine(pen, 0, -5, 0, 5); break;
                case Icon_.More: foreach (int x in new[] { -5, 0, 5 }) g.FillEllipse(brush, x - 1.4f, -1.4f, 2.8f, 2.8f); break;
                case Icon_.Down: g.DrawLines(pen, new[] { new PointF(-3.5f, -1.8f), new PointF(0, 1.8f), new PointF(3.5f, -1.8f) }); break;
                case Icon_.Up: g.DrawLines(pen, new[] { new PointF(-3.5f, 1.8f), new PointF(0, -1.8f), new PointF(3.5f, 1.8f) }); break;
                case Icon_.Right: g.DrawLines(pen, new[] { new PointF(-1.8f, -3.5f), new PointF(1.8f, 0), new PointF(-1.8f, 3.5f) }); break;
                case Icon_.Close: g.DrawLine(pen, -3, -3, 3, 3); g.DrawLine(pen, -3, 3, 3, -3); break;
                case Icon_.Search: g.DrawEllipse(pen, -5, -5, 7.5f, 7.5f); g.DrawLine(pen, 1.8f, 1.8f, 5, 5); break;
                case Icon_.Alert: g.DrawPolygon(pen, new[] { new PointF(0, -5.5f), new PointF(6, 5), new PointF(-6, 5) }); g.DrawLine(pen, 0, -1.6f, 0, 1.4f); g.FillEllipse(brush, -.9f, 2.6f, 1.8f, 1.8f); break;
                case Icon_.Info: g.DrawEllipse(pen, -6, -6, 12, 12); g.DrawLine(pen, 0, -.4f, 0, 2.8f); g.FillEllipse(brush, -.95f, -3.8f, 1.9f, 1.9f); break;
                case Icon_.Record: g.FillEllipse(brush, -4.5f, -4.5f, 9, 9); break;
                case Icon_.Star:
                    g.FillPolygon(brush, Enumerable.Range(0, 10).Select(i => { double a = -Math.PI / 2 + i * Math.PI / 5, r = i % 2 == 0 ? 6 : 2.6; return new PointF((float)(r * Math.Cos(a)), (float)(r * Math.Sin(a))); }).ToArray());
                    break;
            }
        g.Restore(state);
    }

    // quadrado de estado: vazio ou cheio
    public static void State(Graphics g, Mark mark, Color color, int x, int middle)
    {
        int side = Theme.S(8);
        var r = new Rectangle(x, middle - side / 2, side, side);
        if (mark != Mark.None) Note(r, false);
        if (mark == Mark.Full) Fill(g, color, r);
        else if (mark == Mark.Empty) using (var p = new Pen(color)) g.DrawRectangle(p, r.X, r.Y, side - 1, side - 1);
    }

    // "Ctrl+F6" vira duas teclas; "Num +" é uma só
    public static string[] KeyParts(string key)
    {
        int plus = key.IndexOf('+');
        return plus > 0 && new[] { "Ctrl", "Shift", "Alt" }.Contains(key.Substring(0, plus)) ? new[] { key.Substring(0, plus), key.Substring(plus + 1) } : new[] { key };
    }

    const int KeyPad = 6, KeyGap = 4, KeyHeight = 22;

    public static int KeysWidth(string key) { return KeyParts(key).Sum(k => Width(k, Theme.Mono) + 2 * Theme.S(KeyPad)) + Theme.S(KeyGap) * (KeyParts(key).Length - 1); }

    public static void Keys(Graphics g, string key, int x, int middle, bool off = false)
    {
        int h = Theme.S(KeyHeight);
        foreach (var k in KeyParts(key))
        {
            var r = new Rectangle(x, middle - h / 2, Width(k, Theme.Mono) + 2 * Theme.S(KeyPad), h);
            Box(g, r, Theme.Raised, off ? Theme.Line : Theme.Edge);
            Line(g, off ? Theme.Line : Theme.Edge, r.X + 2, r.Bottom - 2, r.Right - 3, r.Bottom - 2); // borda de baixo dupla: parece tecla
            Text(g, k, Theme.Mono, off ? Theme.Off : Theme.Text, new Rectangle(r.X + Theme.S(KeyPad), r.Y, r.Width, r.Height - 1));
            x = r.Right + Theme.S(KeyGap);
        }
    }
}
