using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Doação por Pix, sem internet. O QR e o código vêm de apoio.png e apoio.txt na compilação; sem eles, nada disto aparece.
class Support
{
    public class State
    {
        public DateTime Instalado { get; set; }
        public DateTime UltimoConvite { get; set; }
        public DateTime SilencioAte { get; set; }
        public int Aberturas { get; set; }
        public int Fechamentos { get; set; }
        public int Recusas { get; set; } // seguidas, sem copiar o código
        public bool SaiuBem { get; set; }
    }

    const int Enough = 5; // TODO: calibrar — pontos para o momento valer um convite
    readonly string file;
    readonly double opened = Clock.Now;
    readonly bool crashed;
    public readonly State Data = new State();
    double lastMacro = double.MinValue;
    bool invited;

    // Só o QR oficial vale: trocado, a doação não aparece. Ao mudar a chave, atualizar este SHA-256 (apoio.png seguido de apoio.txt).
    const string Official = "D230BE1751C0142493CCA636626EDC00C6CBCA44254319845B8254755A12DDF3";
    static readonly byte[] image = Resource("apoio.png"), text = Resource("apoio.txt");
    static readonly bool genuine = image != null && text != null && Genuine(image.Concat(text).ToArray());

    public static bool Genuine(byte[] data)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "") == Official;
    }

    static byte[] Resource(string name)
    {
        using (var s = typeof(Support).Assembly.GetManifestResourceStream(name))
        using (var m = new MemoryStream()) { if (s == null) return null; s.CopyTo(m); return m.ToArray(); }
    }

    public static Bitmap Qr() { return genuine ? new Bitmap(new MemoryStream(image)) : null; }

    // Pix copia e cola
    public static string Code() { return genuine ? Encoding.ASCII.GetString(Convert.FromBase64String(Encoding.ASCII.GetString(text))) : null; }

    public static string MaskedKey(string code)
    {
        const string before = "br.gov.bcb.pix01";
        int at = code.IndexOf(before) + before.Length;
        var key = code.Substring(at + 2, int.Parse(code.Substring(at, 2)));
        return key.Length == 11 ? key.Substring(0, 3) + ".***.***-" + key.Substring(9) : key.Substring(0, 4) + "…";
    }

    public Support(string folder)
    {
        file = Path.Combine(folder, "apoio.json");
        try { if (File.Exists(file)) Data = Files.FromJson<State>(File.ReadAllText(file)) ?? Data; }
        catch (Exception e) { Log.Write("apoio: " + e.Message); } // recomeça a contagem
        crashed = Data.Aberturas > 0 && !Data.SaiuBem;
        if (Data.Aberturas++ == 0) Data.Instalado = DateTime.UtcNow;
        Data.SaiuBem = false;
        Save();
    }

    public void MacroWorking() { lastMacro = Clock.Now; }

    // chamado quando a pessoa clica no X
    public bool ShouldInvite()
    {
        Data.Fechamentos++;
        Save();
        double now = Clock.Now;
        return !invited && Good(Data, crashed, DateTime.UtcNow, DateTime.Now.Hour, (now - opened) / 60000, (now - lastMacro) / 60000, new Random().Next(-1, 2));
    }

    public static bool Good(State s, bool crashed, DateTime now, int hour, double sessionMinutes, double macroMinutesAgo, int noise)
    {
        if (s.Aberturas < 2 || sessionMinutes < 10 || now < s.SilencioAte) return false;
        if (now - s.UltimoConvite < TimeSpan.FromHours(s.Recusas >= 3 ? 168 : 72)) return false;
        int score = noise + (sessionMinutes > 15 ? 3 : 0) + (macroMinutesAgo <= 5 ? 3 : 0) + (s.Aberturas >= 5 ? 2 : 0) + (now - s.Instalado > TimeSpan.FromDays(7) ? 2 : 0)
            + (hour >= 18 && hour < 23 ? 1 : 0) + (s.Fechamentos >= 3 ? 1 : 0) - (crashed ? 2 : 0);
        return score >= Enough;
    }

    public bool CopiedNow { get; private set; }
    public void Invited() { invited = true; CopiedNow = false; Data.UltimoConvite = DateTime.UtcNow; Save(); }
    public void Refused() { Data.Recusas++; Save(); }
    public void Copied() { CopiedNow = true; Data.Recusas = 0; Save(); }
    public void Donated() { Data.SilencioAte = DateTime.UtcNow.AddDays(60); Data.Recusas = 0; Save(); }
    public void Exit() { Data.SaiuBem = true; Save(); }

    void Save()
    {
        try { Files.WriteAtomic(file, Files.ToJson(Data)); }
        catch (IOException) { } // contador não pode atrapalhar a macro
        catch (UnauthorizedAccessException) { }
    }
}

// closing: veio do X. DialogResult.OK = pode fechar a janela; Esc só fecha este convite.
class SupportForm : Form
{
    readonly Timer copied = new Timer { Interval = 2000 };

    public SupportForm(Bitmap qr, string code, Support support, bool closing)
    {
        SuspendLayout();
        Text = "Apoie o Mousero"; Font = new Font("Consolas", 10f); StartPosition = FormStartPosition.CenterParent; KeyPreview = true;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(720, 380);
        var picture = new PictureBox { Image = qr, SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, AccessibleName = "QR Code Pix para apoiar o projeto" };
        var title = new Label { Text = "Este app é gratuito.", AutoSize = true, Font = new Font("Consolas", 14f, FontStyle.Bold), Margin = new Padding(12, 6, 3, 14) };
        var text = new Label { AutoSize = true, MaximumSize = new Size(370, 0), Margin = new Padding(12, 0, 3, 14), Text =
            "Sem anúncios, sem assinatura, sem coleta de dados. Se ele te poupou tempo, o Pix ao lado é a forma mais direta de retribuir: qualquer valor, uma vez só, sem contrapartida nenhuma.\n\n" +
            "Chave: " + Support.MaskedKey(code) + "\nFunciona com qualquer banco." };
        var copy = Btn("Copiar código Pix");
        copy.Click += (s, e) =>
        {
            try { Clipboard.SetText(code); copy.Text = "Copiado"; support.Copied(); }
            catch (ExternalException) { copy.Text = "Tente de novo"; } // outro programa usando a área de transferência
            copied.Stop(); copied.Start();
        };
        copied.Tick += (s, e) => { copied.Stop(); copy.Text = "Copiar código Pix"; };
        var done = Btn("Já doei");
        done.Click += (s, e) => { support.Donated(); DialogResult = DialogResult.OK; };
        var leave = Btn(closing ? "Fechar a janela" : "Voltar");
        leave.Click += (s, e) => DialogResult = DialogResult.OK;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
        var words = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var others = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(9, 6, 0, 0) };
        copy.Margin = new Padding(12, 3, 3, 3);
        others.Controls.AddRange(new Control[] { done, leave });
        words.Controls.AddRange(new Control[] { title, text, copy, others });
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(12) };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44)); page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        page.Controls.Add(words, 1, 0); page.Controls.Add(picture, 0, 0);
        Controls.Add(page);
        AcceptButton = copy; ActiveControl = copy;
        Matrix.Apply(this);
        title.ForeColor = Matrix.Bright;
        copy.BackColor = Matrix.Pick; copy.FlatAppearance.BorderColor = Matrix.Bright;
        leave.FlatAppearance.BorderColor = Color.Black;
        ResumeLayout(true);
    }

    static Button Btn(string text) { return new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 3, 8, 3) }; }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Matrix.DarkTitle(Handle); }
    protected override void Dispose(bool disposing) { if (disposing) copied.Dispose(); base.Dispose(disposing); }
}

// Botão de QR à esquerda do minimizar. A barra de título é do Windows, então ele é uma janelinha que acompanha a principal.
class SupportButton : Form
{
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect r);

    readonly Form owner;
    readonly ToolTip tip = new ToolTip();
    bool hot;

    public SupportButton(Form owner, Action open)
    {
        this.owner = owner;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black;
        DoubleBuffered = true; AccessibleName = "Apoiar o projeto com Pix"; AccessibleRole = AccessibleRole.PushButton;
        tip.SetToolTip(this, AccessibleName);
        Click += (s, e) => open();
        MouseEnter += (s, e) => { hot = true; Invalidate(); }; MouseLeave += (s, e) => { hot = false; Invalidate(); };
        owner.Move += (s, e) => Place(); owner.Resize += (s, e) => Place(); owner.VisibleChanged += (s, e) => Place(); owner.Shown += (s, e) => Place();
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } } // NOACTIVATE, TOOLWINDOW

    void Place()
    {
        Rect window, buttons;
        if (!owner.Visible || owner.WindowState == FormWindowState.Minimized || owner.Width < 480) { Hide(); return; }
        // 5 = área dos três botões, relativa à janela
        if (DwmGetWindowAttribute(owner.Handle, 5, out buttons, 16) != 0 || buttons.R <= buttons.L || !GetWindowRect(owner.Handle, out window)) { Hide(); return; }
        int w = (buttons.R - buttons.L) / 3, h = buttons.B - buttons.T;
        Bounds = new Rectangle(window.L + buttons.L - w, window.T + buttons.T, w, h);
        Invalidate();
        if (!Visible) Show(owner);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(hot ? Color.FromArgb(45, 45, 45) : Color.Black); // como os botões do Windows no escuro
        int cell = Math.Max(1, Height / 16), side = cell * 9, x = (Width - side) / 2, y = (Height - side) / 2;
        using (var ink = new SolidBrush(Color.White))
        using (var hole = new SolidBrush(hot ? Color.FromArgb(45, 45, 45) : Color.Black))
        {
            // três cantos e alguns pontos: lê-se como QR mesmo pequeno
            foreach (var p in new[] { new Point(0, 0), new Point(6, 0), new Point(0, 6) })
            {
                g.FillRectangle(ink, x + p.X * cell, y + p.Y * cell, 3 * cell, 3 * cell);
                g.FillRectangle(hole, x + (p.X + 1) * cell, y + (p.Y + 1) * cell, cell, cell);
            }
            foreach (var p in new[] { new Point(4, 1), new Point(4, 4), new Point(1, 4), new Point(6, 4), new Point(8, 5), new Point(6, 6), new Point(4, 7), new Point(7, 7), new Point(8, 8), new Point(5, 8) })
                g.FillRectangle(ink, x + p.X * cell, y + p.Y * cell, cell, cell);
        }
    }
}
