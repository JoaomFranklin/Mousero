using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

static class Trace
{
    public const int Tick = 4; // ms

    // Preenche Traco e Eventos do perfil a partir da gravação crua.
    public static void Compress(RawTrace raw, Profile p)
    {
        p.Traco = new List<KeyPoint>();
        p.Eventos = new List<ButtonEvent>();
        p.Degraus = false;
        p.GravX = p.CalX; p.GravY = p.CalY;
        var events = Paired(raw.Eventos);
        if (raw.T.Count == 0 && events.Count == 0) return;

        double start = Math.Min(raw.T.Count > 0 ? raw.T[0] : double.MaxValue, events.Count > 0 ? events[0].T : double.MaxValue);
        var shot = p.ComecarNoTiro ? events.FirstOrDefault(e => e.Down && e.Key == Config.KeyMap[p.BotaoDisparo]) : null;
        if (shot != null) start = shot.T;
        p.Eventos = Paired(events.Where(e => e.T >= start).Select(e => new ButtonEvent { T = Math.Round(e.T - start, 2), Key = e.Key, Down = e.Down }));

        double end = Math.Max(raw.T.Count > 0 ? raw.T[raw.T.Count - 1] : start, p.Eventos.Count > 0 ? start + p.Eventos[p.Eventos.Count - 1].T : start);
        int n = Math.Max(1, (int)Math.Ceiling((end - start) / Tick));
        double fx = p.CalX > 0 ? p.CalX : 1, fy = p.CalY > 0 ? p.CalY : 1;

        // posição acumulada em cada tick, ignorando tremor menor que 1 px até ele somar 1 px
        double[] x = new double[n + 1], y = new double[n + 1];
        double sx = 0, sy = 0, previous = start;
        int j = 0;
        while (j < raw.T.Count && raw.T[j] < start) j++;
        for (int i = 1; i <= n; i++)
        {
            double t = start + i * Tick, nowX, nowY;
            for (; j < raw.T.Count && (raw.T[j] <= t || i == n); j++) { sx += raw.Dx[j]; sy += raw.Dy[j]; previous = raw.T[j]; }
            nowX = sx; nowY = sy;
            if (j < raw.T.Count)
            {
                // mouse de 125 Hz só avisa a cada 8 ms: distribui o movimento entre os avisos em vez de fazer escada
                double from = Math.Max(previous, raw.T[j] - 20), u = Math.Max(0, (t - from) / (raw.T[j] - from));
                nowX += u * raw.Dx[j]; nowY += u * raw.Dy[j];
            }
            bool moved = i == n || Length((nowX - x[i - 1]) * fx, (nowY - y[i - 1]) * fy) >= 1;
            x[i] = moved ? nowX : x[i - 1]; y[i] = moved ? nowY : y[i - 1];
        }

        var keep = new SortedSet<int> { 0, n };
        foreach (int k in Turns(x, y, fx, fy)) keep.Add(k);
        var marks = keep.ToList();
        for (int i = 1; i < marks.Count; i++) DouglasPeucker(x, y, fx, fy, marks[i - 1], marks[i], p.Tolerancia, keep);
        do p.Traco = keep.Select(i => new KeyPoint { T = i * Tick, X = x[i], Y = y[i] }).ToList();
        while (AddWorst(p, x, y, fx, fy, keep));
    }

    // O Douglas-Peucker mede contra retas; a reprodução usa curva. Acrescenta pontos até a curva também caber na tolerância.
    static bool AddWorst(Profile p, double[] x, double[] y, double fx, double fy, ISet<int> keep)
    {
        double[] cx, cy;
        Resample(p.Traco, out cx, out cy);
        bool added = false;
        for (int s = 1; s < p.Traco.Count; s++)
        {
            int worst = -1;
            double max = p.Tolerancia;
            for (int i = p.Traco[s - 1].T / Tick + 1; i < p.Traco[s].T / Tick; i++)
            {
                double d = Length((cx[i] - x[i]) * fx, (cy[i] - y[i]) * fy);
                if (d > max) { max = d; worst = i; }
            }
            if (worst >= 0) added |= keep.Add(worst);
        }
        return added;
    }

    static double Length(double x, double y) { return Math.Sqrt(x * x + y * y); }

    // tira "soltar" de algo apertado antes de gravar e "apertar" que nunca soltou (Ctrl do atalho de parar)
    static List<ButtonEvent> Paired(IEnumerable<ButtonEvent> source)
    {
        var open = new Dictionary<Keys, ButtonEvent>();
        var ok = new List<ButtonEvent>();
        foreach (var e in source)
        {
            if (e.Key == Keys.Escape || !Config.KeyMap.ContainsValue(e.Key)) continue;
            if (e.Down) { if (!open.ContainsKey(e.Key)) open[e.Key] = e; }
            else if (open.ContainsKey(e.Key)) { ok.Add(open[e.Key]); ok.Add(e); open.Remove(e.Key); }
        }
        return ok.OrderBy(e => e.T).ToList(); // OrderBy é estável
    }

    // Pontos em que a direção vira mais de 45° ou a velocidade dobra/cai à metade, medidos em janelas de 16 ms
    static IEnumerable<int> Turns(double[] x, double[] y, double fx, double fy)
    {
        const int w = 4;
        const double min = 2; // px por janela; abaixo disso é ruído de contagem
        for (int k = w; k + w < x.Length; k++)
        {
            double ax = (x[k] - x[k - w]) * fx, ay = (y[k] - y[k - w]) * fy, bx = (x[k + w] - x[k]) * fx, by = (y[k + w] - y[k]) * fy;
            double a = Length(ax, ay), b = Length(bx, by), fast = Math.Max(a, b), slow = Math.Min(a, b);
            if (fast < min) continue;
            bool speed = fast > 2 * Math.Max(slow, min / 2), turn = slow >= min && ax * bx + ay * by < 0.7071 * a * b;
            if (speed || turn) { yield return k; k += w - 1; }
        }
    }

    // distância entre o ponto real e a reta no mesmo instante: preserva o tempo, não só a forma
    static void DouglasPeucker(double[] x, double[] y, double fx, double fy, int from, int to, double tolerance, ISet<int> keep)
    {
        var work = new Stack<int[]>();
        work.Push(new[] { from, to });
        while (work.Count > 0)
        {
            var s = work.Pop();
            int a = s[0], b = s[1], worst = -1;
            double max = tolerance;
            for (int i = a + 1; i < b; i++)
            {
                double u = (double)(i - a) / (b - a);
                double d = Length((x[i] - x[a] - u * (x[b] - x[a])) * fx, (y[i] - y[a] - u * (y[b] - y[a])) * fy);
                if (d > max) { max = d; worst = i; }
            }
            if (worst < 0) continue;
            keep.Add(worst);
            work.Push(new[] { a, worst }); work.Push(new[] { worst, b });
        }
    }

    // Posição a cada 4 ms. Os pontos-chave gravados caem exatamente num tick, então saem intactos.
    public static void Resample(IList<KeyPoint> k, out double[] x, out double[] y)
    {
        int n = k.Count < 2 ? 0 : (int)Math.Ceiling(k[k.Count - 1].T / (double)Tick);
        x = new double[n + 1]; y = new double[n + 1];
        if (n == 0) return;
        double[] mx = Tangents(k, p => p.X), my = Tangents(k, p => p.Y);
        for (int i = 0, s = 0; i <= n; i++)
        {
            double t = Math.Min(i * Tick, k[k.Count - 1].T);
            while (s < k.Count - 2 && t > k[s + 1].T) s++;
            double h = k[s + 1].T - k[s].T, u = Math.Max(0, (t - k[s].T) / h);
            x[i] = Hermite(k[s].X, k[s + 1].X, mx[s] * h, mx[s + 1] * h, u);
            y[i] = Hermite(k[s].Y, k[s + 1].Y, my[s] * h, my[s + 1] * h, u);
        }
    }

    static double Hermite(double a, double b, double ma, double mb, double u)
    {
        double u2 = u * u, u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * a + (u3 - 2 * u2 + u) * ma + (3 * u2 - 2 * u3) * b + (u3 - u2) * mb;
    }

    // Catmull-Rom para tempos desiguais, limitada para a curva não passar do ponto numa parada brusca
    static double[] Tangents(IList<KeyPoint> k, Func<KeyPoint, double> v)
    {
        var m = new double[k.Count];
        for (int i = 1; i < k.Count - 1; i++)
        {
            double h0 = k[i].T - k[i - 1].T, h1 = k[i + 1].T - k[i].T;
            double d0 = (v(k[i]) - v(k[i - 1])) / h0, d1 = (v(k[i + 1]) - v(k[i])) / h1;
            if (d0 * d1 <= 0) continue;
            double t = (h1 * d0 + h0 * d1) / (h0 + h1), max = 3 * Math.Min(Math.Abs(d0), Math.Abs(d1));
            m[i] = Math.Max(-max, Math.Min(max, t));
        }
        m[0] = (v(k[1]) - v(k[0])) / (k[1].T - k[0].T);
        int z = k.Count - 1;
        m[z] = (v(k[z]) - v(k[z - 1])) / (k[z].T - k[z - 1].T);
        return m;
    }
}

struct PlanItem
{
    public double Ms;             // instante, a partir do início
    public int Dx, Dy;            // o que vai para o SendInput
    public double IdealX, IdealY; // onde a mira deveria estar, sem arredondar
    public Keys Key;              // None = movimento
    public bool Down;
    public int Cycle;             // ciclos completos até aqui
}

// O que passa de uma volta para a outra. A troca de perfil no meio continua daqui: a mira não salta e a cadência não dobra um tiro.
class Flow
{
    public Profile For;                       // perfil da volta anterior
    public int Cycle;
    public double Begin, NextShot, ShotUp = -1;
    public double IdealX, IdealY, SentX, SentY, RestX, RestY, Jx, Jy;
    public double[] X, Y;
    public Random Random;
    public readonly HashSet<Keys> Held = new HashSet<Keys>();
}

// A mesma sequência alimenta o motor, o desenho e o relatório de desvio.
static class Plan
{
    const int Look = 50; // ms entre uma olhada e outra durante a espera entre repetições

    // cycles: 0 = o que o perfil manda (sem fim em Automatico e Segurar)
    public static IEnumerable<PlanItem> Build(Profile p, int cycles) { return Build(() => p, cycles); }

    // now é lido no começo de cada volta: outro perfil entra ali; null encerra. O perfil entregue não pode mudar depois.
    public static IEnumerable<PlanItem> Build(Func<Profile> now, int cycles)
    {
        var f = new Flow();
        Profile p;
        while ((p = now()) != null && f.Cycle < Total(p, cycles))
        {
            if (p != f.For) foreach (var i in Change(p, f)) yield return i;
            foreach (var i in p.Disparo == FireMode.Pulsos ? Pulse(p, f) : Stepped(p) ? Stairs(p, f) : Curve(p, f, cycles, now)) yield return i;
            f.Cycle++;
            if (p.IntervaloMs == 0 || p.Disparo == FireMode.Pulsos) continue;
            double at = f.Begin, due = at + p.IntervaloMs;
            if (cycles == 0) // no motor a espera acompanha o ajuste: 10 minutos trocados por 1 s valem já
                for (; ; at += Look)
                {
                    p = now();
                    due = p == null || f.Cycle >= Total(p, 0) ? at : Math.Max(at, f.Begin + (p.Disparo == FireMode.Pulsos ? 0 : p.IntervaloMs));
                    if (due - at <= Look) break;
                    yield return new PlanItem { Ms = at + Look, IdealX = f.IdealX, IdealY = f.IdealY, Cycle = f.Cycle };
                }
            f.Begin = f.NextShot = due;
        }
    }

    static bool Stepped(Profile p) { return p.Degraus && p.Disparo == FireMode.Cadencia && p.Traco.Count > 0; }

    // Um ciclo de cliques repetidos é um pulso.
    static int Total(Profile p, int cycles)
    {
        bool pulse = p.Disparo == FireMode.Pulsos;
        if (cycles == 0 && (p.Modo == PlayMode.Automatico || p.Modo == PlayMode.Segurar && (pulse || !p.UmaVez))) return int.MaxValue;
        return cycles > 0 ? cycles : pulse && p.Modo == PlayMode.Rajada ? p.Ciclos * p.Tiros : p.Ciclos;
    }

    static double Shot(Profile p) { return p.Disparo == FireMode.Pulsos ? p.PulsoIntervalo : p.SoltarMs > 0 ? p.SegurarMs + p.SoltarMs : 60000 / p.CadenciaRpm; }

    // entra outro perfil entre duas voltas
    static IEnumerable<PlanItem> Change(Profile p, Flow f)
    {
        if (f.For == null || f.For.Semente != p.Semente) f.Random = p.Semente == 0 ? new Random() : new Random(p.Semente);
        bool first = f.For == null, curve = p.Disparo != FireMode.Pulsos && !Stepped(p);
        if (curve) Trace.Resample(p.Traco, out f.X, out f.Y);
        f.For = p;
        if (first) yield break;
        // o clique em andamento só continua se o novo também clica com esse botão
        if (f.Held.Count > 0 && !(curve && p.Disparo == FireMode.Cadencia && f.Held.Contains(Config.KeyMap[p.BotaoDisparo])))
        {
            foreach (var k in f.Held.ToList()) yield return Button(f.Begin, k, false, f.IdealX, f.IdealY, f.Cycle);
            f.Held.Clear(); f.ShotUp = -1;
        }
        // o próximo tiro respeita o intervalo do último, sem esperar mais que um intervalo novo
        f.NextShot = Math.Min(Math.Max(f.NextShot, f.Begin), f.Begin + Shot(p));
        if (f.ShotUp >= 0) f.NextShot = Math.Max(f.NextShot, f.ShotUp + 1);
        if (!curve || p.Modo == PlayMode.Rajada) f.Begin = f.NextShot;
        f.RestX = f.IdealX - f.SentX; f.RestY = f.IdealY - f.SentY;
    }

    // Reclique: cada pulso é aperta, segura, solta. O ajuste vertical sai antes de soltar, para fazer parte do pulso.
    static IEnumerable<PlanItem> Pulse(Profile p, Flow f)
    {
        var fire = Config.KeyMap[p.BotaoDisparo];
        yield return Button(f.Begin, fire, true, f.IdealX, f.IdealY, f.Cycle);
        double up = f.Begin + p.PulsoSegurar;
        if (p.PulsoTrimDy != 0) { f.IdealY += p.PulsoTrimDy; f.SentY += p.PulsoTrimDy; yield return new PlanItem { Ms = up, Dy = p.PulsoTrimDy, IdealX = f.IdealX, IdealY = f.IdealY, Cycle = f.Cycle }; }
        yield return Button(up, fire, false, f.IdealX, f.IdealY, f.Cycle + 1);
        f.Begin += p.PulsoIntervalo * (1 + (f.Random.NextDouble() * 2 - 1) * p.PulsoJitter / 100);
    }

    // Traço do catálogo: cada ponto sai no próprio instante; os tiros têm horário à parte.
    static IEnumerable<PlanItem> Stairs(Profile p, Flow f)
    {
        double shot = Shot(p), holdMs = Math.Max(1, Math.Min(p.SegurarMs, shot - 1)), begin = f.Begin;
        double length = p.Modo == PlayMode.Rajada ? p.Tiros * shot : Math.Max(shot, p.Traco.Last().T / p.Velocidade);
        var fire = Config.KeyMap[p.BotaoDisparo];
        int c = f.Cycle;
        var all = new List<PlanItem>();
        for (int i = 0; i * shot < length - 1e-6; i++) { all.Add(Button(begin + i * shot, fire, true, 0, 0, c)); all.Add(Button(begin + Math.Min(length, i * shot + holdMs), fire, false, 0, 0, c)); }
        double x = 0, y = 0;
        foreach (var k in p.Traco.Where(k => k.T / p.Velocidade < length))
        {
            if (k.X != x || k.Y != y) all.Add(new PlanItem { Ms = begin + k.T / p.Velocidade, IdealX = (k.X - x) * p.ScaleX, IdealY = (k.Y - y) * p.ScaleY, Cycle = c });
            x = k.X; y = k.Y;
        }
        foreach (var item in all.OrderBy(i => i.Ms)) // estável: no mesmo instante, o tiro vem antes do movimento
        {
            var i = item;
            f.IdealX += i.IdealX; f.IdealY += i.IdealY; i.IdealX = f.IdealX; i.IdealY = f.IdealY;
            if (i.Key == Keys.None)
            {
                double nx = p.Humanizar ? f.Random.NextDouble() * 2 - 1 : 0, ny = p.Humanizar ? f.Random.NextDouble() * 2 - 1 : 0; // em torno do ponto: não acumula
                i.Dx = (int)Math.Round(f.IdealX + nx - f.SentX); i.Dy = (int)Math.Round(f.IdealY + ny - f.SentY);
                if (i.Dx == 0 && i.Dy == 0) continue;
                f.SentX += i.Dx; f.SentY += i.Dy;
            }
            yield return i;
        }
        f.Begin = f.NextShot = begin + length;
        int rx = (int)Math.Round(f.IdealX - f.SentX), ry = (int)Math.Round(f.IdealY - f.SentY);
        f.SentX += rx; f.SentY += ry;
        yield return new PlanItem { Ms = f.Begin, Dx = rx, Dy = ry, IdealX = f.IdealX, IdealY = f.IdealY, Cycle = c + 1 }; // fim do ciclo
    }

    static IEnumerable<PlanItem> Curve(Profile p, Flow f, int cycles, Func<Profile> now)
    {
        double[] x = f.X, y = f.Y;
        int n = x.Length - 1, c = f.Cycle;
        double step = Trace.Tick / p.Velocidade, shot = Shot(p), holdMs = Math.Max(1, Math.Min(p.SegurarMs, shot - 1)), begin = f.Begin;
        bool cadence = p.Disparo == FireMode.Cadencia, recorded = p.Disparo == FireMode.Gravado;
        double trace = n * step;
        double length = p.Modo == PlayMode.Rajada ? p.Tiros * shot : trace > 0 ? trace : shot;
        int ticks = (int)Math.Max(1, Math.Round(length / step));
        length = p.Modo == PlayMode.Rajada ? length : ticks * step;
        var fire = Config.KeyMap[p.BotaoDisparo];

        int e = 0, loop = 0; // próximo evento gravado e volta do traço dentro da rajada
        for (int i = 1; i <= ticks; i++)
        {
            double at = begin + i * step;
            if (i == ticks) at = begin + length;
            while (cadence) // botões com horário próprio, entre um movimento e outro
            {
                if (f.ShotUp >= 0 && f.ShotUp <= at) { double up = f.ShotUp; f.ShotUp = -1; f.Held.Remove(fire); yield return Button(up, fire, false, f.IdealX, f.IdealY, c); }
                else if (f.ShotUp < 0 && f.NextShot < at - 1e-6)
                {
                    double down = f.NextShot; f.ShotUp = down + holdMs; f.NextShot += shot;
                    f.Held.Add(fire); yield return Button(down, fire, true, f.IdealX, f.IdealY, c);
                }
                else break;
            }
            // clicando parado, a espera até o próximo tiro (pode ser de 1 minuto) é encurtada pela mudança
            if (cycles == 0 && n == 0 && cadence && p.Modo != PlayMode.Rajada && f.ShotUp < 0 && f.NextShot > at && i < ticks && now() != p) { ticks = i; length = i * step; }
            while (recorded && p.Eventos.Count > 0)
            {
                if (e == p.Eventos.Count) { if (n == 0) break; e = 0; loop++; }
                var ev = p.Eventos[e];
                double t = begin + loop * trace + Math.Min(ev.T / p.Velocidade, trace);
                if (t > at) break;
                e++;
                if (loop * trace >= length - 1e-6) break; // a volta seguinte já é outro ciclo
                if (ev.Down ? f.Held.Add(ev.Key) : f.Held.Remove(ev.Key)) yield return Button(t, ev.Key, ev.Down, f.IdealX, f.IdealY, c);
            }

            double dx = 0, dy = 0;
            if (n > 0) { int k = (i - 1) % n; dx = (x[k + 1] - x[k]) * p.ScaleX; dy = (y[k + 1] - y[k]) * p.ScaleY; }
            f.IdealX += dx; f.IdealY += dy;
            if (p.Humanizar)
            {
                // variação em torno do caminho: a do passo anterior é devolvida, e o ciclo termina em zero
                bool last = i == ticks;
                double nx = last ? 0 : f.Random.NextDouble() * 2 - 1, ny = last ? 0 : f.Random.NextDouble() * 2 - 1;
                dx += nx - f.Jx; dy += ny - f.Jy; f.Jx = nx; f.Jy = ny;
                if (!last) at += (f.Random.NextDouble() * 2 - 1) * 0.03 * step;
            }
            // só a parte inteira sai; o resto fica para o próximo passo
            f.RestX += dx; f.RestY += dy;
            int ix = (int)Math.Round(f.RestX), iy = (int)Math.Round(f.RestY);
            f.RestX -= ix; f.RestY -= iy; f.SentX += ix; f.SentY += iy;
            yield return new PlanItem { Ms = at, Dx = ix, Dy = iy, IdealX = f.IdealX, IdealY = f.IdealY, Cycle = i == ticks ? c + 1 : c };
        }
        f.Begin += length;
        if (recorded || c + 1 >= Total(p, cycles) || p.IntervaloMs > 0)
        {
            foreach (var k in f.Held.ToList()) yield return Button(f.Begin, k, false, f.IdealX, f.IdealY, c + 1);
            f.Held.Clear(); f.ShotUp = -1;
        }
    }

    static PlanItem Button(double ms, Keys key, bool down, double x, double y, int cycle)
    {
        return new PlanItem { Ms = ms, Key = key, Down = down, IdealX = x, IdealY = y, Cycle = cycle };
    }
}

struct DriftReport
{
    public long SumX, SumY;
    public double IdealX, IdealY, Drift;

    // Roda a mesma sequência do motor, sem esperar nem mexer no mouse. O desvio não depende do relógio.
    public static DriftReport Run(Profile p, int cycles)
    {
        var r = new DriftReport();
        foreach (var i in Plan.Build(p, cycles)) { r.SumX += i.Dx; r.SumY += i.Dy; r.IdealX = i.IdealX; r.IdealY = i.IdealY; }
        r.Drift = Math.Sqrt(Math.Pow(r.SumX - r.IdealX, 2) + Math.Pow(r.SumY - r.IdealY, 2));
        return r;
    }
}
