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
        Func<Form, bool> ask = owner => MessageBox.Show(owner, text, "Mousero", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;
        var window = Application.OpenForms.Cast<Form>().FirstOrDefault();
        return window == null ? ask(null) : (bool)window.Invoke(ask, window); // na frente do instalador, não atrás
    };
    static string Name = "Mousero"; // processo a fechar

    const string Self = "Instalador.exe";
    public static string App { get { return Path.Combine(Folder, "Mousero.exe"); } }

    [STAThread]
    static void Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        Application.EnableVisualStyles();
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
        if (!File.Exists(App)) return null;
        var i = FileVersionInfo.GetVersionInfo(App);
        return new Version(i.FileMajorPart, i.FileMinorPart, i.FileBuildPart);
    }

    public static void Download(string to, Action<int> progress)
    {
        var request = (HttpWebRequest)WebRequest.Create(Site + "/download/Mousero.zip");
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
        if (!CloseApp()) { File.Delete(fresh); return false; }
        if (File.Exists(App)) File.Replace(fresh, App, null); else File.Move(fresh, App); // uma queda no meio não deixa sem programa
        Register(version);
        return true;
    }

    public static void Register(Version version)
    {
        string me = Assembly.GetExecutingAssembly().Location, copy = Path.Combine(Folder, Self);
        if (!string.Equals(me, copy, StringComparison.OrdinalIgnoreCase)) File.WriteAllBytes(copy, File.ReadAllBytes(me));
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
        if (MessageBox.Show("Remover o Mousero deste computador?\n\nSuas macros e perfis ficam guardados, caso instale de novo.", "Mousero", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { if (Remove()) MessageBox.Show("Mousero removido.", "Mousero"); }
        catch (Exception e) { MessageBox.Show("Não consegui remover: " + e.Message, "Mousero", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    static bool Remove()
    {
        if (!CloseApp()) return false;
        foreach (var f in new[] { App, App + ".novo", Path.Combine(Folder, "LICENCA.txt"), Path.Combine(Desktop, "Mousero.lnk"), Path.Combine(Menu, "Mousero.lnk"), Path.Combine(Menu, "Atualizar Mousero.lnk") }) File.Delete(f);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        // este arquivo ainda está em uso: some logo depois de fechar; a pasta só sai se estiver vazia
        string copy = Path.Combine(Folder, Self);
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 6 127.0.0.1 >nul & del \"" + copy + "\" & rd \"" + Folder + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        return true;
    }
}

class SetupForm : Form
{
    static readonly Color Green = Color.FromArgb(0, 255, 65);
    readonly Label title = new Label { Text = "MOUSERO", AutoSize = true, Font = new Font("Consolas", 24f, FontStyle.Bold), ForeColor = Green, Margin = new Padding(3, 3, 3, 12) };
    readonly Label status = new Label { Text = "Procurando a última versão...", AutoSize = true, MaximumSize = new Size(430, 0), Margin = new Padding(6, 3, 3, 12) };
    readonly ProgressBar bar = new ProgressBar { Width = 430, Height = 18, Style = ProgressBarStyle.Marquee, Margin = new Padding(8, 3, 3, 16) };
    readonly Button main, close;
    Action next;

    public SetupForm()
    {
        SuspendLayout();
        Text = "Instalador do Mousero"; Font = new Font("Consolas", 10f); BackColor = Color.Black; ForeColor = Color.FromArgb(0, 205, 60);
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(480, 240);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        main = Btn("Abrir o Mousero"); close = Btn("Fechar");
        main.Click += (s, e) => next(); close.Click += (s, e) => Close();
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        buttons.Controls.AddRange(new Control[] { main, close });
        var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(14) };
        page.Controls.AddRange(new Control[] { title, status, bar, buttons });
        Controls.Add(page);
        ResumeLayout(true);
        Shown += (s, e) => Begin();
    }

    static Button Btn(string text)
    {
        var b = new Button { Text = text, AutoSize = true, Padding = new Padding(8, 3, 8, 3), FlatStyle = FlatStyle.Flat, ForeColor = Green, Visible = false };
        b.FlatAppearance.BorderColor = Color.FromArgb(0, 90, 30);
        return b;
    }

    void Say(string text) { Invoke((Action)(() => status.Text = text)); }

    void Begin()
    {
        main.Visible = close.Visible = false; bar.Visible = true; bar.Style = ProgressBarStyle.Marquee;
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
            Setup.Download(zip, p => Invoke((Action)(() => { bar.Style = ProgressBarStyle.Continuous; bar.Value = Math.Min(100, p); })));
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
            main.Visible = close.Visible = true; main.Focus();
        }));
    }
}
