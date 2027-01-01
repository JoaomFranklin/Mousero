using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

enum Origin { Mousero, OtherProgram, Physical }

// O que o Mousero mandou ao Windows e o que o Windows devolveu, tecla a tecla, junto do que veio de fora. Só existe com a janela de diagnóstico aberta.
class SendLog
{
    public const double Late = 500; // ms sem chegar = não chegou
    const int Max = 1000;

    public class Entry { public int Number, Error; public Keys Key; public bool Down; public double At, Delay = -1; public Origin From; }
    public struct Totals { public int Sent, Arrived, Missing, Refused; public double Mean, Worst; }

    readonly List<Entry> all = new List<Entry>();
    readonly HashSet<Keys> held = new HashSet<Keys>();
    int count;

    public static string Name(Keys k) { return k == Keys.None ? T.SomeKey : Config.KeyMap.First(p => p.Value == k).Key; }

    // anotado antes do envio: a chegada vem por outra thread e pode ganhar a corrida
    public Entry Sending(Keys k, bool down)
    {
        lock (all)
        {
            return Add(new Entry { Key = k, Down = down, At = Clock.Now });
        }
    }

    // chamar com o lock
    Entry Add(Entry e)
    {
        e.Number = ++count;
        if (all.Count == Max) all.RemoveAt(0);
        all.Add(e);
        return e;
    }

    // Visto pelo hook sem a marca do Mousero. A tecla do teclado não é guardada: a pessoa pode digitar uma senha com a janela aberta.
    public void Outside(Keys k, bool down, bool injected)
    {
        lock (all)
        {
            if (!down) held.Remove(k);
            else if (!Config.IsMouse(k) && !held.Add(k)) return; // repetição automática do teclado
            Add(new Entry { Key = Config.IsMouse(k) ? k : Keys.None, Down = down, At = Clock.Now, From = injected ? Origin.OtherProgram : Origin.Physical });
        }
    }

    public void Sent(Entry e, int error) { lock (all) e.Error = error; }

    public void Arrived(double now, uint code, bool down)
    {
        lock (all)
        {
            var e = all.FirstOrDefault(x => x.From == Origin.Mousero && x.Delay < 0 && x.Error == 0 && x.Down == down && now - x.At < Late && Native.Code(x.Key) == code);
            if (e != null) e.Delay = Math.Max(0, now - e.At);
        }
    }

    public void Clear() { lock (all) { all.Clear(); count = 0; } }

    public Entry[] Copy() { lock (all) return all.Select(e => new Entry { Number = e.Number, Error = e.Error, Key = e.Key, Down = e.Down, At = e.At, Delay = e.Delay, From = e.From }).ToArray(); }

    public static Totals Sum(Entry[] all, double now)
    {
        var came = all.Where(e => e.Delay >= 0).ToList();
        return new Totals { Sent = all.Count(e => e.From == Origin.Mousero), Arrived = came.Count, Refused = all.Count(e => e.Error != 0), Missing = all.Count(e => Lost(e, now)),
            Mean = came.Count == 0 ? 0 : came.Average(e => e.Delay), Worst = came.Count == 0 ? 0 : came.Max(e => e.Delay) };
    }

    public static bool Lost(Entry e, double now) { return e.From == Origin.Mousero && e.Error == 0 && e.Delay < 0 && now - e.At >= Late; }

    // ponto e vírgula e vírgula decimal: abre direto no Excel em português
    public static string Csv(Entry[] all, double now)
    {
        var pt = CultureInfo.GetCultureInfo("pt-BR");
        var text = new StringBuilder(T.SendCsvHead + "\r\n");
        foreach (var e in all)
            text.Append(string.Join(";", new[] { e.Number.ToString(), (e.At - all[0].At).ToString("0.000", pt), Name(e.Key), e.Down ? T.Pressed : T.Released,
                T.ArrivedText(e, now), e.Delay < 0 ? "" : e.Delay.ToString("0.000", pt), e.Error.ToString(), T.InjectedText(e.From) })).Append("\r\n");
        return text.ToString();
    }
}

class SendDialog : Dialog
{
    readonly SendLog log;
    readonly Table table;
    readonly Txt help, sum;
    readonly Btn save;
    readonly Timer timer = new Timer { Interval = 200 };
    SendLog.Entry[] shown = new SendLog.Entry[0];
    double now;

    public SendDialog(SendLog log) : base(T.SendTitle, 640, 460)
    {
        this.log = log;
        Body.Visible = false;
        Controls.Add(help = new Txt(T.SendHelp, Theme.Small, Theme.Dim));
        Controls.Add(sum = new Txt("", Theme.Small));
        Controls.Add(table = new Table(T.SendTitle));
        table.Add("Nº", 10, true); table.Add(T.Key, 30); table.Add(T.What, 18, false, 0, T.Pressed, T.Released); table.Add(T.DidArrive, 24, false, 0, T.RefusedCode(9999)); table.Add(T.DelayMs, 18, true); table.Add(T.Injected, 24, false, 0, Enum.GetValues(typeof(Origin)).Cast<Origin>().Select(T.InjectedText).ToArray());
        table.Paint_ = (row, col) =>
        {
            if (row >= shown.Length) return null;
            var e = shown[shown.Length - 1 - row]; // o mais novo em cima
            bool bad = e.Error != 0 || SendLog.Lost(e, now);
            return col == 0 ? new Table.Cell { Text = e.Number.ToString(), Color = Theme.Dim } : col == 1 ? e.Key == Keys.None ? new Table.Cell { Text = T.SomeKey, Color = Theme.Dim } : new Table.Cell { Keys = SendLog.Name(e.Key) } : col == 2 ? new Table.Cell { Text = e.Down ? T.Pressed : T.Released }
                : col == 3 ? new Table.Cell { Text = T.ArrivedText(e, now), Color = bad ? Theme.Error : Theme.Text } : col == 5 ? new Table.Cell { Text = T.InjectedText(e.From) } : new Table.Cell { Text = e.Delay < 0 ? "" : e.Delay.ToString("0.0") };
        };
        AcceptButton = Button(T.Close, Look.Primary, () => End(DialogResult.OK));
        save = Button(T.SaveCsv, Look.Secondary, Save);
        Button(T.Clear_, Look.Secondary, () => { log.Clear(); Fill(); });
        timer.Tick += (s, e) => Fill();
        Fill();
    }

    public void Fill()
    {
        now = Clock.Now; shown = log.Copy();
        if (table.RowCount != shown.Length) { if (shown.Length == 0) table.Rows.Clear(); else table.RowCount = shown.Length; }
        sum.Text = T.SendSum(SendLog.Sum(shown, now));
        save.Enabled = shown.Length > 0;
        table.Invalidate();
    }

    void Save()
    {
        using (var d = new SaveFileDialog { Filter = T.CsvFilter, FileName = "mousero-envio.csv", DefaultExt = "csv" })
            if (d.ShowDialog(this) == DialogResult.OK)
                try { File.WriteAllText(d.FileName, SendLog.Csv(log.Copy(), Clock.Now), new UTF8Encoding(true)); }
                catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; Ask(this, T.SendTitle, T.Failed(T.SaveCsvFailed, e.Message), T.Understood, ""); }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (table == null) return;
        int m = Theme.S(16), w = ClientSize.Width - 2 * m, line = Theme.S(22);
        help.SetBounds(m, m, w, help.HeightFor(w));
        sum.SetBounds(m, Foot.Top - line, w, line);
        table.SetBounds(m, help.Bottom + Theme.S(12), w, sum.Top - help.Bottom - Theme.S(20));
    }

    // a macro roda pelo atalho, com esta janela aberta e o outro programa na frente
    public static void Open(IWin32Window owner, AimHost aim)
    {
        var log = new SendLog();
        if (!aim.StartDiagnosis(log)) return;
        try { using (var d = new SendDialog(log)) { d.timer.Start(); d.ShowDialog(owner); } }
        finally { aim.StopDiagnosis(); }
    }

    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
}
