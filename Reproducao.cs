using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

enum PlayState { Parado, Armado, Rodando, Pausado }

// Uma sessão de reprodução por vez, em thread própria de prioridade máxima.
class Player
{
    // trocáveis no teste
    public Action<int, int> Move = Native.Move;
    public Action<Keys, bool> Key = Native.Send;
    public Func<Keys, bool> IsDown = Input.IsDown;
    public Action<Keys> Shield = k => Input.Shield = k; // botão cuja soltura pelo dedo não chega ao jogo
    public Func<string> Window = () => null; // motivo para não tocar, ou null
    public Func<bool> Locked = Foreground.PointerLocked;
    public bool AutoResume = true;

    readonly ManualResetEvent stop = new ManualResetEvent(false);
    Thread thread;
    volatile bool paused;
    volatile string reason = "";
    volatile Profile next, current; // o último pedido e o que está tocando; trocados inteiros, nunca editados
    volatile int state, cycles;
    long lastJitterUs;

    public PlayState State { get { return (PlayState)state; } }
    public string Reason { get { return reason; } }
    public int Cycles { get { return cycles; } }
    public double LastJitter { get { return Interlocked.Read(ref lastJitterUs) / 1000.0; } }
    public Jitter Stats { get; private set; } // ler só depois de parar
    public double Drift { get; private set; }
    public bool Busy { get { return thread != null && thread.IsAlive; } }

    public bool Pending { get { return Busy && next != current; } } // a mudança espera a volta terminar

    // Já tocando: entra no começo da próxima volta; armado, na hora. Passe uma cópia, como em Start.
    public void Change(Profile p) { next = p; }

    // p não pode mudar enquanto toca: passe uma cópia
    public void Start(Profile p)
    {
        Stop();
        next = current = p;
        stop.Reset();
        paused = false; reason = ""; cycles = 0; Drift = 0;
        Interlocked.Exchange(ref lastJitterUs, 0);
        Stats = new Jitter();
        thread = new Thread(() => Run(p)) { IsBackground = true, Name = "Injecao" };
        thread.Start();
    }

    public void Stop() { stop.Set(); if (Busy && Thread.CurrentThread != thread) thread.Join(1000); }

    public void TogglePause() { if (Busy) paused = !paused; }

    void Set(PlayState s) { state = (int)s; }

    string Problem() { return Window() ?? (Locked() ? null : "o ponteiro não está travado: clique no jogo"); }

    void Run(Profile p)
    {
        try
        {
            Native.TimeCritical();
            reason = p.Problem() ?? Window() ?? "";
            if (reason != "") return;
            if (!Locked() && p.CliqueInicial)
            {
                Key(Keys.LButton, true);
                stop.WaitOne(30);
                Key(Keys.LButton, false);
                for (int i = 0; i < 50 && !Locked(); i++) if (stop.WaitOne(20)) return;
            }
            reason = Problem() ?? "";
            if (reason != "") return;

            if (next.Modo != PlayMode.Segurar && PlayOnce(Keys.None)) return;
            while (true)
            {
                current = next;
                if (current.Modo != PlayMode.Segurar) return; // terminou, ou o modo mudou: os outros só começam pela tecla
                var trigger = Config.KeyMap[current.Gatilho];
                Set(paused ? PlayState.Pausado : PlayState.Armado);
                if (stop.WaitOne(2)) return;
                if (paused || !IsDown(trigger)) continue;
                string why = Problem();
                if (why == null) { reason = ""; if (PlayOnce(trigger)) return; }
                else reason = why;
                Set(PlayState.Armado);
                while (IsDown(trigger)) if (stop.WaitOne(2)) return; // só recomeça com um novo aperto
            }
        }
        catch (Exception e) { reason = "erro: " + e.Message; Log.Write(e.ToString()); }
        finally
        {
            Set(PlayState.Parado);
            Log.Write(string.Format("sessão \"{0}\" {1}: ciclos={2} passos={3} jitter p50={4:0.00} p95={5:0.00} máx={6:0.00} ms desvio={7:0.00} px{8}",
                current.Nome, current.Modo, cycles, Stats.Count, Stats.Percentile(0.5), Stats.Percentile(0.95), Stats.Max, Drift, reason == "" ? "" : " motivo: " + reason));
        }
    }

    // true = mandaram parar
    bool PlayOnce(Keys trigger)
    {
        var p = current = next;
        var held = new HashSet<Keys>();
        int before = cycles;
        long sentX = 0, sentY = 0;
        bool pulse = p.Disparo == FireMode.Pulsos;
        try
        {
            Set(PlayState.Rodando);
            Func<bool> same = () => trigger != Keys.None && (p.Disparo == FireMode.Gravado ? p.Eventos.Any(e => e.Key == trigger) : p.Disparo != FireMode.Nenhum && Config.KeyMap[p.BotaoDisparo] == trigger);
            bool finger = pulse && same(); // o aperto do dedo já é o primeiro clique: repetir daria tiro duplo
            if (!pulse && same()) Key(trigger, false); // o dedo já segura o botão: solta antes de clicar
            // chamado por Plan entre uma volta e outra, nesta mesma thread
            Func<Profile> now = () =>
            {
                var n = next;
                if (n == p) return p;
                if (trigger == Keys.None && n.Modo == PlayMode.Segurar) return null; // passa a esperar o gatilho
                p = current = n; pulse = p.Disparo == FireMode.Pulsos;
                if (same() && !held.Contains(trigger)) Key(trigger, false);
                return p;
            };
            double begin = Clock.Now;
            foreach (var item in Plan.Build(now, 0))
            {
                // passo que não envia nada só confere o dedo e o jogo: dormir basta, sem a espera ativa que garante a precisão dos outros
                bool idle = item.Key == Keys.None && item.Dx == 0 && item.Dy == 0 && before + item.Cycle == cycles;
                if (idle ? stop.WaitOne((int)Math.Max(0, begin + item.Ms - Clock.Now)) : Clock.WaitUntil(begin + item.Ms, stop)) return true;
                if (trigger != Keys.None && !IsDown(trigger) && !(pulse && held.Count > 0)) return false; // pulso começado vai até o fim
                double late = Clock.Now - begin - item.Ms;
                string why = paused ? "pausado" : Problem();
                if (why != null && pulse) { reason = why; return false; } // solta no finally e espera um novo aperto
                if (why != null)
                {
                    double from = Clock.Now;
                    foreach (var k in held) Key(k, false);
                    Set(PlayState.Pausado);
                    if (!paused && !AutoResume) paused = true;
                    for (; why != null; why = paused ? "pausado" : Problem())
                    {
                        reason = why;
                        if (stop.WaitOne(5)) { held.Clear(); return true; }
                        if (trigger != Keys.None && !IsDown(trigger)) { held.Clear(); return false; }
                    }
                    foreach (var k in held) Key(k, true);
                    reason = "";
                    Set(PlayState.Rodando);
                    begin += Clock.Now - from; // continua de onde parou, sem correr atrás do tempo perdido
                }
                else if (!idle) { Stats.Add(late); Interlocked.Exchange(ref lastJitterUs, (long)(Math.Abs(late) * 1000)); }

                if (item.Key != Keys.None)
                {
                    if (pulse && item.Down) Shield(item.Key);
                    if (finger)
                    {
                        finger = false;
                        held.Add(item.Key);
                        if (!IsDown(trigger)) return false; // clique curtíssimo: o finally solta, caso a soltura do dedo tenha sido retida
                    }
                    else
                    {
                        if (item.Down) held.Add(item.Key); else held.Remove(item.Key);
                        Key(item.Key, item.Down);
                    }
                    if (pulse && !item.Down) Shield(Keys.None);
                }
                else if (item.Dx != 0 || item.Dy != 0) { Move(item.Dx, item.Dy); sentX += item.Dx; sentY += item.Dy; }
                cycles = before + item.Cycle;
                Drift = Math.Sqrt(Math.Pow(sentX - item.IdealX, 2) + Math.Pow(sentY - item.IdealY, 2));
            }
            return false;
        }
        finally { foreach (var k in held) Key(k, false); if (pulse) Shield(Keys.None); } // nunca deixa botão preso
    }
}
