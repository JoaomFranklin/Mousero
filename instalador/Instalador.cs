using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Baixa a última versão do GitHub e instala só para o usuário atual, sem pedir administrador. Rodar de novo atualiza.
static class Setup
{
    // trocáveis no teste
    static string Site = "https://github.com/JoaomFranklin/Mousero/releases/latest";
    static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Mousero");
    static string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    static string Menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    static string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Mousero";
    static Func<bool> MayClose = () =>
    {
        const string text = "O Mousero está aberto. Posso fechar para continuar?\n\nSuas macros ficam salvas.";
        Func<Form, bool> ask = owner => Question.Ask(owner, text, "Fechar e continuar", "Cancelar");
        var window = Application.OpenForms.Cast<Form>().FirstOrDefault();
        return window == null ? ask(null) : (bool)window.Invoke(ask, window); // na frente do instalador, não atrás
    };
    static string Name = "Mousero"; // processo a fechar

    const string Self = "Instalador-Atualizador Mousero.exe", OldSelf = "Instalador.exe"; // nome até a 1.3.0
    public static string App { get { return Path.Combine(Folder, "Mousero.exe"); } }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Use(g.DpiX / 96);
        if (args.Contains("--desinstalar")) { Uninstall(); return; }
        Application.Run(new SetupForm());
    }

    public static Version Latest()
    {
        var request = (HttpWebRequest)WebRequest.Create(Site);
        request.AllowAutoRedirect = false; request.UserAgent = "Mousero"; request.Timeout = 20000;
        using (var answer = request.GetResponse())
        {
            string tag = (answer.Headers["Location"] ?? "").Split('/').Last();
            Version v;
            if (!Version.TryParse(tag.TrimStart('v'), out v)) throw new InvalidDataException("não encontrei a última versão no GitHub");
            return v;
        }
    }

    public static Version Installed()
    {
        return File.Exists(App) ? VersionOf(App) : null;
    }

    static Version VersionOf(string exe)
    {
        var i = FileVersionInfo.GetVersionInfo(exe);
        return new Version(i.FileMajorPart, i.FileMinorPart, i.FileBuildPart);
    }

    // pela etiqueta exata: logo depois de publicar, o endereço "latest" ainda pode entregar o arquivo antigo
    public static void Download(Version version, string to, Action<int> progress)
    {
        var request = (HttpWebRequest)WebRequest.Create(Site.Substring(0, Site.LastIndexOf('/')) + "/download/v" + version + "/Mousero.zip");
        request.UserAgent = "Mousero"; request.Timeout = 20000; request.ReadWriteTimeout = 30000;
        using (var answer = request.GetResponse())
        using (var from = answer.GetResponseStream())
        using (var file = File.Create(to))
        {
            var buffer = new byte[65536];
            long total = answer.ContentLength, done = 0;
            for (int n; (n = from.Read(buffer, 0, buffer.Length)) > 0; ) { file.Write(buffer, 0, n); done += n; if (total > 0) progress((int)(done * 100 / total)); }
            if (total > 0 && done != total) throw new IOException("o download foi interrompido");
        }
    }

    // false = a pessoa preferiu não fechar o Mousero
    public static bool Install(string zip, Version version)
    {
        Directory.CreateDirectory(Folder);
        string fresh = App + ".novo";
        using (var z = ZipFile.OpenRead(zip))
        {
            var app = z.GetEntry("Mousero.exe");
            if (app == null) throw new InvalidDataException("o arquivo baixado não tem o Mousero");
            app.ExtractToFile(fresh, true);
            var license = z.GetEntry("LICENCA.txt");
            if (license != null) license.ExtractToFile(Path.Combine(Folder, "LICENCA.txt"), true);
        }
        var got = VersionOf(fresh);
        if (got != version) { File.Delete(fresh); throw new InvalidDataException("veio a versão " + got + " em vez da " + version + ". Tente de novo em alguns minutos."); }
        if (!CloseApp()) { File.Delete(fresh); return false; }
        if (File.Exists(App)) File.Replace(fresh, App, null); else File.Move(fresh, App); // uma queda no meio não deixa sem programa
        Register(version);
        return true;
    }

    public static void Register(Version version)
    {
        string me = Assembly.GetExecutingAssembly().Location, copy = Path.Combine(Folder, Self);
        if (!string.Equals(me, copy, StringComparison.OrdinalIgnoreCase)) File.WriteAllBytes(copy, File.ReadAllBytes(me));
        try { File.Delete(Path.Combine(Folder, OldSelf)); } catch (IOException) { } catch (UnauthorizedAccessException) { } // aberto agora: sai na próxima
        Shortcut(Path.Combine(Desktop, "Mousero.lnk"), App);
        Shortcut(Path.Combine(Menu, "Mousero.lnk"), App);
        Shortcut(Path.Combine(Menu, "Atualizar Mousero.lnk"), copy);
        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", "Mousero"); k.SetValue("DisplayVersion", version.ToString()); k.SetValue("Publisher", "JoaomFranklin");
            k.SetValue("DisplayIcon", App); k.SetValue("InstallLocation", Folder); k.SetValue("UninstallString", "\"" + copy + "\" --desinstalar");
            k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
    }

    static void Shortcut(string path, string target)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = target; link.WorkingDirectory = Folder; link.Save();
        Marshal.FinalReleaseComObject(link); Marshal.FinalReleaseComObject(shell);
    }

    static Process[] Open() { return Process.GetProcessesByName(Name); }

    static bool CloseApp()
    {
        if (Open().Length == 0) return true;
        if (!MayClose()) return false;
        EventWaitHandle quit;
        if (EventWaitHandle.TryOpenExisting(Name + ".Sair", out quit)) using (quit) quit.Set(); // sai sozinho, soltando teclas e salvando
        for (int i = 0; i < 50 && Open().Length > 0; i++) Thread.Sleep(100);
        foreach (var p in Open()) { p.Kill(); p.WaitForExit(5000); } // versão antiga, que não conhece o aviso
        return true;
    }

    static void Uninstall()
    {
        if (!Question.Ask(null, "Remover o Mousero deste computador?\n\nSuas macros e perfis ficam guardados, caso instale de novo.", "Remover", "Cancelar")) return;
        try { if (Remove()) Question.Ask(null, "Mousero removido.", "Fechar", null); }
        catch (Exception e) { Question.Ask(null, "Não consegui remover: " + e.Message, "Fechar", null); }
    }

    static bool Remove()
    {
        if (!CloseApp()) return false;
        foreach (var f in new[] { App, App + ".novo", Path.Combine(Folder, "LICENCA.txt"), Path.Combine(Folder, OldSelf), Path.Combine(Desktop, "Mousero.lnk"), Path.Combine(Menu, "Mousero.lnk"), Path.Combine(Menu, "Atualizar Mousero.lnk") }) File.Delete(f);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        // este arquivo ainda está em uso: some logo depois de fechar; a pasta só sai se estiver vazia
        string copy = Path.Combine(Folder, Self);
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 6 127.0.0.1 >nul & del \"" + copy + "\" & rd \"" + Folder + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        return true;
    }
}

// Peças no tema do programa
static class Parts
{
    public static Button Button(string text, bool main, Action click)
    {
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, Font = Theme.Body, BackColor = main ? Theme.Signal : Theme.Back, ForeColor = main ? Theme.OnSignal : Theme.Text, UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderColor = main ? Theme.Signal : Theme.Edge;
        b.Click += (s, e) => click();
        Fit(b);
        return b;
    }
    public static void Fit(Button b) { b.Size = new Size(Draw.Width(b.Text, b.Font) + Theme.S(32), Theme.S(30)); }
    public static void Dress(Form f, string title, int width, int height)
    {
        f.Text = title; f.AutoScaleMode = AutoScaleMode.None; f.Font = Theme.Body; f.BackColor = Theme.Back; f.ForeColor = Theme.Text; f.ClientSize = new Size(Theme.S(width), Theme.S(height));
        f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        f.HandleCreated += (s, e) => Theme.DarkTitle(f.Handle);
    }
}

class Question : Form
{
    public static bool Ask(Form owner, string text, string yes, string no)
    {
        using (var f = new Question())
        {
            int m = Theme.S(16), w = Theme.S(420) - 2 * m, h = Draw.Height(text, Theme.Body, w);
            Parts.Dress(f, "Mousero", 420, 0); f.ClientSize = new Size(Theme.S(420), h + 4 * m + Theme.S(30)); f.MinimizeBox = false;
            f.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
            f.Controls.Add(new Label { Text = text, Bounds = new Rectangle(m, m, w + m, h + m / 2), UseMnemonic = false });
            var ok = Parts.Button(yes, true, () => f.DialogResult = DialogResult.OK);
            ok.Location = new Point(f.ClientSize.Width - m - ok.Width, f.ClientSize.Height - m - ok.Height); f.Controls.Add(ok); f.AcceptButton = ok;
            if (no != null) { var cancel = Parts.Button(no, false, () => f.DialogResult = DialogResult.Cancel); cancel.Location = new Point(ok.Left - Theme.S(8) - cancel.Width, ok.Top); f.Controls.Add(cancel); f.CancelButton = cancel; }
            return f.ShowDialog(owner) == DialogResult.OK;
        }
    }
}

// -1 = sem medida, um traço que anda
class Meter : Control
{
    int value = -1, at;
    readonly System.Windows.Forms.Timer walk = new System.Windows.Forms.Timer { Interval = 40, Enabled = true };
    public Meter() { DoubleBuffered = true; AccessibleRole = AccessibleRole.ProgressBar; AccessibleName = "Progresso"; walk.Tick += (s, e) => { if (value >= 0) return; at = (at + 3) % 130; Invalidate(); }; }
    public int Value { set { this.value = value; Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Line);
        Draw.Fill(e.Graphics, Theme.Signal, value >= 0 ? new Rectangle(0, 0, Width * value / 100, Height) : new Rectangle(Width * (at - 30) / 100, 0, Width * 30 / 100, Height));
    }
    protected override void Dispose(bool disposing) { if (disposing) walk.Dispose(); base.Dispose(disposing); }
}

class SetupForm : Form
{
    readonly Label title = new Label { Text = "Mousero", ForeColor = Theme.Text, Font = Theme.Title };
    readonly Label status = new Label { UseMnemonic = false };
    readonly Meter bar = new Meter();
    readonly Button main, close;
    Action next;

    public SetupForm()
    {
        Parts.Dress(this, "Instalador/Atualizador do Mousero", 480, 190);
        StartPosition = FormStartPosition.CenterScreen;
        int m = Theme.S(16), w = ClientSize.Width - 2 * m;
        title.SetBounds(m - 3, m, w, Theme.S(30)); status.SetBounds(m - 3, Theme.S(54), w, Theme.S(54)); bar.SetBounds(m, Theme.S(116), w, Theme.S(8));
        main = Parts.Button("Abrir o Mousero", true, () => next()); close = Parts.Button("Fechar", false, Close);
        Controls.AddRange(new Control[] { title, status, bar, main, close });
        Shown += (s, e) => Begin();
    }

    void Say(string text) { Invoke((Action)(() => status.Text = text)); }

    void Begin()
    {
        main.Visible = close.Visible = false; bar.Visible = true; bar.Value = -1;
        status.Text = "Procurando a última versão...";
        new Thread(Work) { IsBackground = true }.Start();
    }

    void Work()
    {
        string zip = Path.Combine(Path.GetTempPath(), "Mousero-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            Version latest = Setup.Latest(), old = Setup.Installed();
            if (old != null && old >= latest) { Setup.Register(old); End("Você já tem a última versão (" + old + ").", true); return; }
            Say((old == null ? "Baixando o Mousero " : "Atualizando do " + old + " para o ") + latest + "...");
            Setup.Download(latest, zip, p => Invoke((Action)(() => bar.Value = Math.Min(100, p))));
            Invoke((Action)(() => bar.Value = -1));
            Say("Instalando...");
            if (!Setup.Install(zip, latest)) { End("Nada foi alterado. Feche o Mousero e tente de novo.", false); return; }
            End(old == null ? "Pronto! O Mousero " + latest + " está instalado, com um ícone na área de trabalho." : "Pronto! Mousero atualizado para " + latest + ".", true);
        }
        catch (WebException) { End("Não consegui baixar. Confira a internet e tente de novo.", false); }
        catch (Exception e) { End("Não consegui instalar: " + e.Message, false); }
        finally { try { File.Delete(zip); } catch (IOException) { } }
    }

    void End(string text, bool ok)
    {
        if (IsDisposed) return;
        Invoke((Action)(() =>
        {
            status.Text = text; bar.Visible = false;
            main.Text = ok ? "Abrir o Mousero" : "Tentar de novo";
            next = ok ? (Action)(() => { Process.Start(new ProcessStartInfo(Setup.App) { WorkingDirectory = Path.GetDirectoryName(Setup.App) }); Close(); }) : Begin;
            Parts.Fit(main); int m = Theme.S(16), y = ClientSize.Height - m - main.Height;
            main.Location = new Point(ClientSize.Width - m - main.Width, y); close.Location = new Point(main.Left - Theme.S(8) - close.Width, y);
            main.Visible = close.Visible = true; main.Focus();
        }));
    }
}
