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

    const int Enough = 5; // pontos para o momento valer um convite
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
class SupportForm : Dialog
{
    readonly Timer copied = new Timer { Interval = 2000 };
    readonly PictureBox picture;

    public SupportForm(Bitmap qr, string code, Support support, bool closing) : base(T.SupportTitle, 680, 360)
    {
        picture = new PictureBox { Image = qr, SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = T.QrName };
        Controls.Add(picture);
        Body.Add(new Txt(T.SupportHead, Theme.Item)); Body.Add(new Txt(T.SupportText), 12);
        Body.Add(new Txt(T.PixKey(Support.MaskedKey(code)), Theme.Mono), 16); Body.Add(new Txt(T.SupportBank, Theme.Small, Theme.Dim), 4);
        Btn copy = null;
        copy = Button(T.CopyPix, Look.Primary, () =>
        {
            try { Clipboard.SetText(code); copy.Text = T.Copied; support.Copied(); }
            catch (ExternalException) { copy.Text = T.TryAgain; } // outro programa usando a área de transferência
            PerformLayout(); copied.Stop(); copied.Start();
        });
        copied.Tick += (s, e) => { copied.Stop(); copy.Text = T.CopyPix; PerformLayout(); };
        Button(T.Donated, Look.Secondary, () => { support.Donated(); DialogResult = DialogResult.OK; });
        Button(closing ? T.CloseWindow : T.Back, Look.Quiet, () => DialogResult = DialogResult.OK);
        AcceptButton = copy; ActiveControl = copy;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (picture == null) return;
        int side = Body.Height - 2 * Theme.S(16);
        picture.SetBounds(Theme.S(16), Theme.S(16), side, side);
        Body.SetBounds(picture.Right, 0, ClientSize.Width - picture.Right, Body.Height);
    }

    protected override void Dispose(bool disposing) { if (disposing) { copied.Dispose(); picture.Image = null; } base.Dispose(disposing); }
}
