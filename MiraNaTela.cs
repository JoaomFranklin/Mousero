using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Mira em X por cima do jogo. Desenhada uma vez por mudança; parada, só acorda 4 vezes por segundo.
// Tudo em pixels físicos. Usar sempre na mesma thread.
class Crosshair : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, XPels, YPels, Used, Important, Color; }
    delegate void WinEvent(IntPtr hook, uint what, IntPtr window, int obj, int child, uint thread, uint time);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point at, ref Size size, IntPtr source, ref Point from, int key, ref Blend blend, int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out Rect r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window, ref Point p);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent proc, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int op);

    // memória fixa, reaproveitada em todo desenho
    public class Surface : IDisposable
    {
        public readonly IntPtr Dc, Bits;
        readonly IntPtr bitmap, old;

        public Surface(int w, int h)
        {
            var info = new BitmapInfo { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
            bitmap = CreateDIBSection(IntPtr.Zero, ref info, 0, out Bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) throw new Win32Exception();
            Dc = CreateCompatibleDC(IntPtr.Zero);
            old = SelectObject(Dc, bitmap);
        }

        public void CopyTo(IntPtr dc, Rectangle at, int x, int y) { BitBlt(dc, at.X, at.Y, at.Width, at.Height, Dc, x, y, 0xCC0020); }
        public void Dispose() { SelectObject(Dc, old); DeleteObject(bitmap); DeleteDC(Dc); }
    }

    // CAPTUREBLT fica de fora: o cursor piscaria a cada cópia
    public static bool Copy(Surface to, Rectangle from)
    {
        var screen = GetDC(IntPtr.Zero);
        try { return BitBlt(to.Dc, 0, 0, from.Width, from.Height, screen, from.X, from.Y, 0xCC0020); }
        finally { ReleaseDC(IntPtr.Zero, screen); }
    }

    public const int Side = 96; // cabe a maior mira; 97 quando a área do jogo é ímpar
    public const int SampleAt = 11; // fora do traço em qualquer ajuste: a amostra nunca lê a própria mira
    const int Dark = 24;        // calibrado a olho: canal mais claro que ainda conta como preto da luneta

    readonly Func<IntPtr> findGame;
    readonly Surface canvas = new Surface(Side + 1, Side + 1), sample = new Surface(3, 1);
    readonly Timer watchdog = new Timer { Interval = 250 }, scope = new Timer { Interval = 50 };
    readonly WinEvent onForeground; // campo: o GC não pode recolher o callback
    readonly IntPtr hook;
    Profile profile;
    Point at;
    Size size;
    string look; // aparência já desenhada
    bool dirty, shown, adjusting, hidden;
    int changing;

    public Action Lost;                          // o jogo saiu de foco
    public Func<bool> CanSample = () => true;    // ler a tela de um jogo instalado pode travar o quadro
    public bool OverGame { get; private set; }
    public bool Shown { get { return shown; } }

    public Crosshair(Func<IntPtr> findGame)
    {
        this.findGame = findGame;
        CreateHandle(new CreateParams { Caption = "", Style = unchecked((int)0x80000000), // POPUP
            ExStyle = 0x80000 | 0x20 | 0x80 | 0x08000000 | 0x8 });                      // LAYERED, TRANSPARENT, TOOLWINDOW, NOACTIVATE, TOPMOST
        onForeground = (h, w, window, o, c, t, ms) => Follow();
        hook = SetWinEventHook(3, 3, IntPtr.Zero, onForeground, 0, 0, 0); // EVENT_SYSTEM_FOREGROUND
        watchdog.Tick += (s, e) => Follow();
        scope.Tick += (s, e) => LookAtScope();
    }

    public void Configure(Profile p)
    {
        profile = p;
        if (look != p.MiraCodigo) { look = p.MiraCodigo; dirty = true; }
        watchdog.Enabled = p.MiraLigada;
        Follow();
    }

    // no ajuste a mira fica sempre à vista
    public bool Adjusting { get { return adjusting; } set { adjusting = value; Follow(); } }

    // ---- posição ----

    public void Follow()
    {
        var game = profile != null && profile.MiraLigada ? findGame() : IntPtr.Zero;
        Rect r;
        Point origin;
        if (game == IntPtr.Zero || !Area(game, out r, out origin))
        {
            scope.Enabled = hidden = false; changing = 0;
            Show(false);
            if (OverGame) { OverGame = false; if (Lost != null) Lost(); }
            return;
        }
        OverGame = true;
        // lado com a mesma paridade da área: o centro cai exato, sem arredondar
        var wanted = new Size(Side + (r.R & 1), Side + (r.B & 1));
        var to = new Point(origin.X + (r.R - wanted.Width) / 2 + profile.MiraDx, origin.Y + (r.B - wanted.Height) / 2 + profile.MiraDy);
        if (dirty || wanted != size) { at = to; size = wanted; Paint(); }
        else if (to != at) { at = to; SetWindowPos(Handle, IntPtr.Zero, at.X, at.Y, 0, 0, 0x15); } // NOSIZE, NOZORDER, NOACTIVATE

        scope.Enabled = profile.MiraAutoOcultar && !adjusting && CanSample();
        if (!scope.Enabled) { hidden = false; changing = 0; }
        Show(!hidden);
        if (shown && Covered(game)) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // TOPMOST sem mover nem ativar
    }

    // o mesmo, em pontos da tela; null = minimizada ou fechada
    public static Rectangle? Page(IntPtr window)
    {
        Rect r; Point at;
        return !IsIconic(window) && Area(window, out r, out at) ? new Rectangle(at.X, at.Y, r.R, r.B) : (Rectangle?)null;
    }

    // Área da página: em janela, o cliente do navegador inclui abas e barra de endereço, e o centro dele não é o do jogo.
    static bool Area(IntPtr game, out Rect r, out Point origin)
    {
        IntPtr best = IntPtr.Zero;
        long most = 0;
        for (var w = IntPtr.Zero; (w = FindWindowEx(game, w, "Chrome_RenderWidgetHostHWND", null)) != IntPtr.Zero; )
            if (IsWindowVisible(w) && GetClientRect(w, out r) && (long)r.R * r.B > most) { most = (long)r.R * r.B; best = w; }
        if (best == IntPtr.Zero) best = game;
        origin = Point.Empty;
        return GetClientRect(best, out r) && r.R > 0 && r.B > 0 && ClientToScreen(best, ref origin) && MonitorFromWindow(best, 0) != IntPtr.Zero;
    }

    bool Covered(IntPtr game)
    {
        if ((GetWindowLong(Handle, -20) & 8) == 0) return true;
        var w = Handle;
        for (int i = 0; i < 200 && (w = GetWindow(w, 3)) != IntPtr.Zero; i++) if (w == game) return true; // 3 = a de cima
        return false;
    }

    void Show(bool on)
    {
        if (on == shown) return;
        shown = on;
        ShowWindow(Handle, on ? 4 : 0); // SW_SHOWNOACTIVATE
    }

    // ---- desenho ----

    void Paint()
    {
        var pixels = Render(profile, size.Width, size.Height);
        for (int y = 0; y < size.Height; y++) Marshal.Copy(pixels, y * size.Width, IntPtr.Add(canvas.Bits, y * (Side + 1) * 4), size.Width);
        var from = Point.Empty;
        var blend = new Blend { Alpha = (byte)Math.Round(profile.MiraOpacidade * 2.55), Format = 1 };
        if (UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref size, canvas.Dc, ref from, 0, ref blend, 2)) dirty = false;
        else Log.Write("mira na tela: " + new Win32Exception().Message); // tenta de novo no próximo ciclo
    }

    // ARGB pré-multiplicado. Conta 8x8 pontos por pixel em vez de usar o GDI+, que desloca o traço suavizado em até 0,16 px.
    public static int[] Render(Profile p, int w, int h)
    {
        const int N = 8;
        var result = new int[w * h];
        bool cross = p.MiraEstilo == CrosshairStyle.Cruz, arms = p.MiraBraco > 0;
        double k = Math.Sqrt(0.5), half = p.MiraEspessura / 2.0, line = p.MiraContorno, cx = w / 2.0, cy = h / 2.0, near = p.MiraVao / 2.0;
        if (cross) // traço reto só fica nítido alinhado aos pixels
        {
            if ((w - p.MiraEspessura & 1) != 0) cx += 0.5;
            if ((h - p.MiraEspessura & 1) != 0) cy += 0.5;
            near += (p.MiraEspessura & 1) / 2.0;
        }
        double far = near + p.MiraBraco, dot = cross ? half : Math.Max(1, half), reach = half + line + 1;
        for (int i = 0; i < result.Length; i++)
        {
            double mx = Math.Abs(i % w + 0.5 - cx), my = Math.Abs(i / w + 0.5 - cy);
            if ((cross ? Math.Min(mx, my) : Math.Abs(mx - my) * k) > reach) continue; // longe de qualquer traço
            int ink = 0, edge = 0;
            for (int s = 0; s < N * N; s++)
            {
                double dx = i % w + (s % N + 0.5) / N - cx, dy = i / w + (s / N + 0.5) / N - cy, x = Math.Abs(dx), y = Math.Abs(dy);
                double outside = double.MaxValue; // distância para fora da cor; até "line" é contorno
                if (arms && !cross) outside = Beyond((x + y) * k, Math.Abs(x - y) * k, near, far, half);
                if (arms && cross) outside = Math.Min(Beyond(x, y, near, far, half), p.MiraT && dy < 0 ? double.MaxValue : Beyond(y, x, near, far, half));
                if (p.MiraPonto) outside = Math.Min(outside, (cross ? Math.Max(x, y) : Math.Sqrt(x * x + y * y)) - dot);
                if (outside <= 0) ink++; else if (outside <= line) edge++;
            }
            var c = p.MiraCor;
            result[i] = 255 * (ink + edge) / (N * N) << 24 | c.R * ink / (N * N) << 16 | c.G * ink / (N * N) << 8 | c.B * ink / (N * N);
        }
        return result;
    }

    static double Beyond(double along, double across, double near, double far, double half) { return Math.Max(across - half, Math.Max(near - along, along - far)); }

    // para a prévia e o aviso na tela; ampliada, cada pixel vira um quadrado
    public static void Draw(Graphics g, Profile p, Rectangle to)
    {
        var pin = GCHandle.Alloc(Render(p, Side, Side), GCHandleType.Pinned);
        try
        {
            using (var b = new Bitmap(Side, Side, Side * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject()))
            using (var look = new ImageAttributes())
            {
                look.SetColorMatrix(new ColorMatrix { Matrix33 = p.MiraOpacidade / 100f });
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(b, to, 0, 0, Side, Side, GraphicsUnit.Pixel, look);
            }
        }
        finally { pin.Free(); }
    }

    // ---- luneta ----

    // entre os braços: dos lados e em cima do X, nas diagonais da cruz
    public static Point SamplePoint(Profile p, int i)
    {
        int d = SampleAt;
        if (p.MiraEstilo == CrosshairStyle.Cruz) return new Point(i == 0 ? -d : d, i == 2 ? d : -d);
        return i == 2 ? new Point(0, -d) : new Point(i == 0 ? -d : d, 0);
    }

    void LookAtScope()
    {
        int x = at.X + size.Width / 2, y = at.Y + size.Height / 2, dark = 0;
        var screen = GetDC(IntPtr.Zero);
        for (int i = 0; i < 3; i++) { var p = SamplePoint(profile, i); BitBlt(sample.Dc, i, 0, 1, 1, screen, x + p.X, y + p.Y, 0xCC0020); }
        ReleaseDC(IntPtr.Zero, screen);
        for (int i = 0; i < 3; i++)
        {
            int c = Marshal.ReadInt32(sample.Bits, i * 4);
            if ((c & 255) < Dark && (c >> 8 & 255) < Dark && (c >> 16 & 255) < Dark) dark++;
        }
        ScopeSample(dark >= 2);
    }

    // só muda depois de 2 amostras seguidas iguais, para não piscar
    public void ScopeSample(bool dark)
    {
        changing = dark == hidden ? 0 : changing + 1;
        if (changing < 2) return;
        hidden = dark; changing = 0;
        Show(!hidden);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x7E || m.Msg == 0x2E0) Follow(); // DISPLAYCHANGE, DPICHANGED
    }

    public void Dispose()
    {
        UnhookWinEvent(hook);
        watchdog.Dispose(); scope.Dispose();
        DestroyHandle();
        canvas.Dispose(); sample.Dispose();
    }
}
