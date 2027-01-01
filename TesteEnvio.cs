using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class SendTest
{
    static void Assert(bool ok, string what) { if (!ok) throw new Exception("FALHOU: " + what); }

    public static SendLog Sample()
    {
        var log = new SendLog();
        var ok = log.Sending(Keys.A, true); log.Sent(ok, 0); log.Arrived(ok.At + 0.4, Native.Code(Keys.A), true);
        log.Sent(log.Sending(Keys.LButton, true), 5);
        var lost = log.Sending(Keys.PageDown, false); lost.At -= 2 * SendLog.Late;
        log.Sending(Keys.B, true);
        log.Outside(Keys.LButton, true, false); log.Outside(Keys.P, true, true); log.Outside(Keys.P, true, true);
        return log;
    }

    public static void Rules()
    {
        var all = Sample().Copy(); double now = Clock.Now; var s = SendLog.Sum(all, now);
        Assert(s.Sent == 4 && s.Arrived == 1 && s.Refused == 1 && s.Missing == 1 && Math.Abs(s.Mean - 0.4) < 1e-6, "contagem do envio");
        Assert(string.Join(" ", all.Select(e => T.ArrivedText(e, now))) == "Sim Recusado (erro 5) Não Esperando  ", "o que aconteceu com cada um");
        var csv = SendLog.Csv(all, now).Split(new[] { "\r\n" }, StringSplitOptions.None);
        Assert(csv.Length == 8 && csv[1] == "1;0,000;A;Apertou;Sim;0,400;0;Mousero" && csv.Take(7).All(l => l.Split(';').Length == 8), "CSV: " + csv[1]);
        Assert(csv[5].EndsWith(";Mouse esquerdo;Apertou;;;0;Não (físico)") && csv[6].EndsWith(";(tecla);Apertou;;;0;Outro programa"), "origem, sem a tecla do teclado nem a repetição: " + csv[5] + " " + csv[6]);

        var clicks = new SendLog(); clicks.Outside(Keys.LButton, true, false); clicks.Outside(Keys.LButton, true, false); Assert(clicks.Copy().Length == 2, "botão solto sobre a janela de diagnóstico não esconde o próximo aperto");

        var log = new SendLog(); // a mesma tecla duas vezes: cada chegada fecha a mais antiga
        var a = log.Sending(Keys.Insert, true); var b = log.Sending(Keys.Insert, true);
        log.Arrived(a.At + 1, Native.Code(Keys.Insert), false); log.Arrived(a.At + 1, Native.Code(Keys.NumPad0), true); Assert(a.Delay < 0, "soltar, ou a tecla do numérico, não conta como apertar");
        log.Arrived(a.At + 1, Native.Code(Keys.Insert), true); Assert(a.Delay >= 0 && b.Delay < 0, "em ordem");
        for (int i = 0; i < 1500; i++) log.Sending(Keys.A, true);
        all = log.Copy(); Assert(all.Length == 1000 && all.Last().Number == 1502, "a lista não cresce sem fim");

        int before = Native.Refused;
        Assert(Native.Check(1, 5) == 0 && Native.Refused == before, "aceito não conta");
        Assert(Native.Check(0, 5) == 5 && Native.Refused == before + 1 && Native.RefusedError == 5 && Native.Check(0, 0) == -1, "recusado conta, com o motivo");
    }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    // --test envio-real: usa o teclado por uns segundos. Sem a própria janela na frente, não envia nada.
    public static void Real()
    {
        Native.DpiAware();
        var send = Runner.Send; var log = new SendLog(); RawCapture raw = null;
        using (var f = new Form { Text = "Teste do Mousero", TopMost = true, Size = new Size(420, 160), StartPosition = FormStartPosition.CenterScreen })
        {
            var box = new TextBox { Dock = DockStyle.Fill, Multiline = true }; f.Controls.Add(box); f.Show(); f.Activate(); SetForegroundWindow(f.Handle); box.Focus(); Pump(300);
            var mine = f.Handle; bool lost = false;
            Func<bool> front = () => GetForegroundWindow() == mine;
            Assert(front(), "a janela do teste não ficou na frente; nada foi enviado");
            var times = new List<double>();
            Runner.Send = (k, d) => { lock (times) times.Add(Clock.Now); if (front()) Native.Send(k, d); else lost = true; };
            try
            {
                raw = RawCapture.Start((t, x, y) => { }, (t, k, d) => { }, log.Arrived); Native.Watch = log;
                const int hold = 10, wait = 10, runs = 100; var word = new[] { Keys.A, Keys.B, Keys.C, Keys.D };
                var steps = word.Select(k => new Step { Key = k, Action = Config.Click, Hold = hold, Wait = wait }).ToArray();
                double start = Clock.Now; var r = new Runner(steps, runs, Keys.None);
                while (r.Alive && Clock.Now - start < 30000) Pump(20);
                r.Stop(); Pump(700);
                Assert(!lost, "outra janela veio para a frente no meio; rode de novo");
                var s = SendLog.Sum(log.Copy(), Clock.Now);
                Console.WriteLine("envio: " + T.SendSum(s));
                Assert(box.Text.ToLowerInvariant() == string.Concat(Enumerable.Repeat("abcd", runs)), "texto em ordem e completo: " + box.Text.Length + " de " + runs * 4);
                Assert(s.Sent == runs * 8 && s.Arrived == s.Sent && s.Refused == 0, "tudo o que saiu chegou");
                // contra o horário previsto, contado desde o primeiro envio: atraso que se acumulasse apareceria aqui
                var late = times.Select((t, i) => Math.Abs(t - times[0] - i * 10.0)).OrderBy(x => x).ToList();
                Console.WriteLine("desvio do horário: mediana " + late[late.Count / 2].ToString("0.000") + ", 99% " + late[late.Count * 99 / 100].ToString("0.000") + ", pior " + late.Last().ToString("0.000") + " ms");
                Assert(late[late.Count * 99 / 100] < 2, "99% dos envios a menos de 2 ms do horário");

                r = new Runner(new[] { new Step { Key = Keys.ShiftKey, Action = Config.Down }, new Step { Key = Keys.A, Action = Config.Click, Hold = 60000 } }, 1, Keys.None); Pump(150);
                Assert(Native.KeyState(Keys.ShiftKey) && Native.KeyState(Keys.A), "as duas presas no meio do passo");
                double stop = Clock.Now; r.Stop(); double took = Clock.Now - stop; Pump(50);
                Assert(!Native.KeyState(Keys.ShiftKey) && !Native.KeyState(Keys.A) && !lost, "parar no meio solta tudo");
                Console.WriteLine("parar no meio do passo: " + took.ToString("0.0") + " ms");
            }
            finally { Runner.Send = send; Native.Watch = null; if (raw != null) raw.Stop(); }
        }
    }

    static void Pump(int ms) { double end = Clock.Now + ms; do { Application.DoEvents(); Thread.Sleep(2); } while (Clock.Now < end); }
}
