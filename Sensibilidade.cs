using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

// Quanto a câmera gira por contagem do mouse. No CS2 sai do arquivo dele; em outro jogo, de voltas medidas.
static class Sens
{
    public const int Turns = 5;
    public const double DefaultYaw = 0.022;

    // o mais novo entre as contas da Steam deste computador; null = não achou
    public static string Cs2File()
    {
        string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (string.IsNullOrEmpty(steam) || !Directory.Exists(Path.Combine(steam, "userdata"))) return null;
        return Directory.GetDirectories(Path.Combine(steam, "userdata"))
            .SelectMany(d => new[] { Path.Combine(d, @"730\local\cfg\cs2_user_convars_0_slot0.vcfg"), Path.Combine(d, @"730\remote\cs2_user_convars.vcfg") })
            .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }

    public static bool Parse(string text, out double sens, out double yaw)
    {
        if (!Number(text, "m_yaw", out yaw)) yaw = DefaultYaw;
        return Number(text, "sensitivity", out sens);
    }

    static bool Number(string text, string name, out double v)
    {
        var m = Regex.Match(text, "\"" + name + "\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase); v = 0;
        return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 && v < 1000;
    }

    public static double PerTurn(double sens, double yaw) { return 360 / (sens * yaw); }

    // want e got em contagens por volta. A primeira conta supõe giro proporcional ao valor; com duas medidas, usa a reta entre elas
    public static double Suggest(double want, double value, double got, double oldValue = 0, double oldGot = 0)
    {
        double wantRate = 1 / want, rate = 1 / got;
        if (oldGot > 0 && Math.Abs(value - oldValue) > value * 0.02)
        {
            double slope = (rate - 1 / oldGot) / (value - oldValue), v = slope > 0 ? value + (wantRate - rate) / slope : 0;
            if (v > 0) return v;
        }
        return value * wantRate / rate;
    }
}

// Insert marca o começo e o fim das voltas; aqui só se lê o mouse, nada é enviado ao jogo
class TurnCounter
{
    readonly Action<string> started;
    readonly Action<long> done;
    readonly Func<bool> locked;
    long count;
    bool counting, held;
    public TurnCounter(Func<bool> locked, Action<string> started, Action<long> done) { this.locked = locked; this.started = started; this.done = done; }

    public void Move(double t, int x, int y) { if (counting) count += x; }

    public void Key(double t, Keys k, bool down)
    {
        if (k != Keys.Insert) return;
        if (!down) { held = false; return; }
        if (held) return; // repetição da tecla segurada
        held = true;
        if (!locked()) { counting = false; started(T.TurnNotInGame); }
        else if (!counting) { count = 0; counting = true; started(T.TurnGo); }
        else { counting = false; done(Math.Abs(count)); }
    }
}

class SensForm : Dialog
{
    readonly AimHost aim;
    readonly Line_ csLine, gameLine;
    readonly Txt state = new Txt("", Theme.Group), detail = new Txt("", Theme.Small, Theme.Dim);
    readonly Btn go, copy;
    double cs = 2.5, yaw = Sens.DefaultYaw, game = 1, oldValue, oldGot, found;
    bool quitting;

    public SensForm(AimHost aim) : base(T.SensTitle, 620, 400)
    {
        this.aim = aim; StartPosition = FormStartPosition.CenterScreen; MinimizeBox = true; ShowInTaskbar = true;
        Body.Add(new Txt(T.SensIntro, null, Theme.Dim));
        csLine = Body.Add(new Line_(T.SensCs, new NumField(T.SensCs, 0.001, 100, 4, () => cs, v => { cs = v; ShowTurn(); }), 200), 16);
        gameLine = Body.Add(new Line_(T.SensNow, new NumField(T.SensNow, 0.0001, 1000, 4, () => game, v => game = v), 200, "", T.SensNowHelp));
        Body.Add(new Txt(T.SensSteps), 16);
        Body.Add(state, 16); Body.Add(detail, 4);
        go = Button(T.SensMeasure, Look.Primary, Toggle_);
        copy = Button(T.SensCopy, Look.Secondary, () => { Clipboard.SetText(found.ToString("0.####", CultureInfo.InvariantCulture)); detail.Text = T.SensCopied; Body.PerformLayout(); });
        copy.Enabled = false;
        Button(T.Close, Look.Secondary, Close);
    }

    // file: o do CS2, trocado nos testes
    public void Fill(string file)
    {
        double s, y; string note = T.SensNoCs;
        try
        {
            if (file != null && Sens.Parse(File.ReadAllText(file), out s, out y)) { cs = s; yaw = y; note = null; }
        }
        catch (IOException e) { Log.Write("sensibilidade do CS2: " + e.Message); }
        catch (UnauthorizedAccessException e) { Log.Write("sensibilidade do CS2: " + e.Message); }
        csLine.Reload(); gameLine.Reload();
        if (note == null) ShowTurn(); else csLine.Help = note;
        Body.PerformLayout();
    }

    void ShowTurn() { csLine.Help = T.SensTurn(yaw, Sens.PerTurn(cs, yaw)); Body.PerformLayout(); }

    public void Open()
    {
        if (!Visible) { string f = null; try { f = Sens.Cs2File(); } catch (Exception e) { Log.Write("procurar o CS2: " + e.Message); } Fill(f); }
        Theme.Fit(this, Screen.FromPoint(Cursor.Position).WorkingArea);
        Show(); WindowState = FormWindowState.Normal; Activate();
    }

    void Toggle_()
    {
        if (aim.Turning) { aim.StopTurns(); Stopped(); Say(T.SensCanceled, ""); return; }
        var c = new TurnCounter(Foreground.PointerLocked, s => Ui(() => { aim.Toast(s); Say(s, ""); }), n => Ui(() => Done(n)));
        if (!aim.StartTurns(c)) return;
        go.Text = T.Cancel; copy.Enabled = false; PerformLayout(); Say(T.SensWaiting, "");
    }

    void Ui(Action a) { try { BeginInvoke((Action)(() => { if (aim.Turning) a(); })); } catch (InvalidOperationException) { } } // fechou no meio

    void Stopped() { go.Text = T.SensMeasure; PerformLayout(); }

    public void Done(long counts)
    {
        aim.StopTurns(); Stopped();
        double got = counts / (double)Sens.Turns, want = Sens.PerTurn(cs, yaw);
        if (got < 100) { aim.Toast(T.SensTooShort); Say(T.SensTooShort, ""); return; }
        found = Sens.Suggest(want, game, got, oldValue, oldGot);
        double off = (want / got - 1) * 100; // positivo: o jogo gira mais que o CS2
        oldValue = game; oldGot = got; copy.Enabled = true;
        string text = Math.Abs(off) < 0.3 ? T.SensEqual : T.SensPut(NumField.Format(found, 4));
        aim.Toast(text); Say(text, T.SensOff(off, got, want));
    }

    void Say(string a, string b) { state.Text = a; detail.Text = b; Body.PerformLayout(); }

    public void Shutdown() { quitting = true; Dispose(); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (aim.Turning) { aim.StopTurns(); Stopped(); }
        if (e.CloseReason == CloseReason.UserClosing && !quitting) { e.Cancel = true; Hide(); return; }
        base.OnFormClosing(e);
    }
}
