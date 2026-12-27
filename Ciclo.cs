using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

enum ShotClass { Ferrolho, SemiAutomatica, Qualquer }

class ShotTimes { public int T1, T5, Ciclo; }

// Tiro com a mira aberta -> faca -> primária -> mira de novo. O clique físico é sempre o primeiro tiro; daqui sai só o resto.
class ShotCycle
{
    // 1 primária, 2 secundária, 3 faca, na fileira de cima; para o teclado numérico, trocar por Keys.NumPad1, NumPad2 e NumPad3
    public static readonly Dictionary<int, Keys> SLOT_KEYS = new Dictionary<int, Keys> { { 1, Keys.D1 }, { 2, Keys.D2 }, { 3, Keys.D3 }, { 4, Keys.D4 }, { 5, Keys.D5 } };

    public const int LMB_HOLD = 30;            // ms, útil 25-45
    public const int T1_FLOOR = 70;            // ms, piso do T1; útil 70-140
    public const int T3_GAP = 50;              // ms entre a faca e a primária, útil 40-80
    public const int RESCOPE_UP = 40;          // ms com o botão direito solto antes do novo aperto
    public const int KEY_HOLD = 25;            // ms de cada tecla de arma
    public const int DEBOUNCE = 40;            // ms entre gatilhos

    // T1 (tiro -> faca), T5 (primária -> mira, útil 200-500) e ciclo completo, por classe
    public static List<ShotTimes> Defaults()
    {
        return new List<ShotTimes> {
            new ShotTimes { T1 = 90, T5 = 400, Ciclo = 1100 },   // ferrolho
            new ShotTimes { T1 = 70, T5 = 250, Ciclo = 650 },    // semiautomática
            new ShotTimes { T1 = 90, T5 = 400, Ciclo = 1100 } }; // qualquer
    }

    public class Settings
    {
        public int Hold, T1, T3, T5, Cycle;
        public bool Rescope, NoAim;      // NoAim: vale sem o botão direito
        public int SlotA = 3, SlotB = 1;
    }

    // trocáveis no teste
    public Action<Keys, bool> Send = Native.Send;
    public Func<Keys, bool> Physical = Input.Physical;   // o dedo, sem nada injetado
    public Func<Keys, bool> Logical = Native.KeyState;   // o que o Windows e o jogo veem
    public Func<string> Problem = () => null;            // motivo para não injetar, ou null

    public volatile Settings Current;
    public volatile string Reason = "";
    volatile bool on, running;
    volatile int cycles;
    volatile Jitter stats = new Jitter();
    readonly AutoResetEvent edge = new AutoResetEvent(false);
    readonly ManualResetEvent stop = new ManualResetEvent(false);
    readonly object gate = new object();
    double edgeAt = double.MinValue;
    Thread thread;

    public bool Running { get { return running; } }
    public int Cycles { get { return cycles; } }
    public Jitter Stats { get { return stats; } } // ler com o ciclo parado

    public bool On
    {
        get { return on; }
        set
        {
            if (value == on) return;
            on = value;
            if (!on) { stop.Set(); if (thread != null && Thread.CurrentThread != thread) thread.Join(1000); thread = null; return; }
            stop.Reset(); edge.Reset(); Reason = "";
            thread = new Thread(Run) { IsBackground = true, Name = "Ciclo de disparo" };
            thread.Start();
        }
    }

    // na thread do hook: só anota a hora
    public void Fire()
    {
        if (!on) return;
        lock (gate)
        {
            double now = Clock.Now;
            if (now - edgeAt < DEBOUNCE) return;
            edgeAt = now;
        }
        edge.Set();
    }

    void Run()
    {
        Native.TimeCritical();
        var wake = new WaitHandle[] { stop, edge };
        while (WaitHandle.WaitAny(wake) != 0)
        {
            double at;
            lock (gate) at = edgeAt;
            if (!Current.NoAim && (!Logical(Keys.RButton) || !Physical(Keys.RButton))) continue; // sem mira: só o clique da pessoa
            var why = Problem();
            if (why != null) { Reason = why; continue; }
            int before = cycles;
            stats = new Jitter();
            Reason = "";
            running = true;
            var held = new HashSet<Keys>();
            try { Burst(at, held); }
            catch (Exception e) { Reason = e.Message; Log.Write("ciclo de disparo: " + e); }
            finally
            {
                foreach (var k in held) Send(k, false);
                FreeRight();
                running = false;
            }
            Log.Write(string.Format("ciclo de disparo: {0} ciclos, passos {1}, jitter p50 {2:0.00} p95 {3:0.00} máx {4:0.00} ms{5}",
                cycles - before, stats.Count, stats.Percentile(0.5), stats.Percentile(0.95), stats.Max, Reason == "" ? "" : ", interrompido: " + Reason));
        }
    }

    // botão direito nunca fica apertado sem o dedo
    void FreeRight() { if (!Physical(Keys.RButton) && Logical(Keys.RButton)) Send(Keys.RButton, false); }

    // false = parar já (pânico, desligado ou fora do jogo)
    bool At(double target)
    {
        if (Clock.WaitUntil(target, stop)) { if (Reason == "") Reason = "parado"; return false; }
        stats.Add(Clock.Now - target);
        var why = Problem();
        if (why != null) Reason = why;
        return why == null;
    }

    bool Tap(Keys k, double at, HashSet<Keys> held)
    {
        if (!At(at)) return false;
        Send(k, true); held.Add(k);
        bool ok = At(at + KEY_HOLD);
        Send(k, false); held.Remove(k);
        return ok;
    }

    void Burst(double t0, HashSet<Keys> held)
    {
        for (bool first = true; ; first = false)
        {
            var c = Current; // a classe pode mudar entre um ciclo e outro
            if (!first)
            {
                if (!At(t0)) return;
                Send(Keys.LButton, true); held.Add(Keys.LButton);
            }
            // solta mesmo com o dedo no botão: segurado, ele viraria golpe de faca depois da troca
            if (!At(t0 + c.Hold)) return;
            if (Logical(Keys.LButton)) Send(Keys.LButton, false);
            held.Remove(Keys.LButton);

            double knife = t0 + Math.Max(T1_FLOOR, c.T1), gun = knife + c.T3;
            if (!Tap(SLOT_KEYS[c.SlotA], knife, held) || !Tap(SLOT_KEYS[c.SlotB], gun, held)) return;
            if (c.Rescope && !Rescope(gun + c.T5)) return;
            FreeRight();
            cycles++;
            edge.Reset(); // cliques no meio da sequência não disparam outra depois

            t0 += c.Cycle;
            while (t0 - Clock.Now > 5)
            {
                if (!Physical(Keys.LButton)) return; // soltou: o próximo clique começa outro
                if (stop.WaitOne(2)) return;
            }
            if (!Physical(Keys.LButton) || !c.NoAim && !Physical(Keys.RButton)) return;
        }
    }

    bool Rescope(double at)
    {
        if (!At(at)) return false;
        if (!Physical(Keys.RButton)) return true;
        Send(Keys.RButton, false); // apertar o que já está apertado não faz nada: precisa soltar antes
        if (!At(at + RESCOPE_UP)) return false;
        if (!Physical(Keys.RButton)) return true;
        Send(Keys.RButton, true);
        FreeRight(); // soltou bem na hora do aperto
        return true;
    }
}
