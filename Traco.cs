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

// A mesma sequência alimenta o motor, o desenho e o relatório de desvio.
static class Plan
{
    // cycles: 0 = o que o perfil manda (sem fim em Automatico e Segurar)
    public static IEnumerable<PlanItem> Build(Profile p, int cycles)
    {
        return p.Disparo == FireMode.Pulsos ? Pulses(p, cycles) : p.Degraus && p.Disparo == FireMode.Cadencia && p.Traco.Count > 0 ? Stairs(p, cycles) : Curve(p, cycles);
    }

    static bool Endless(Profile p, int cycles) { return cycles == 0 && (p.Modo == PlayMode.Automatico || p.Modo == PlayMode.Segurar && !p.UmaVez); }

    // Reclique: cada pulso é aperta, segura, solta. O ajuste vertical sai antes de soltar, para fazer parte do pulso. Um ciclo = um pulso.
    static IEnumerable<PlanItem> Pulses(Profile p, int cycles)
    {
        bool endless = cycles == 0 && (p.Modo == PlayMode.Automatico || p.Modo == PlayMode.Segurar);
        if (cycles == 0) cycles = p.Modo == PlayMode.Rajada ? p.Ciclos * p.Tiros : p.Ciclos;
        var fire = Config.KeyMap[p.BotaoDisparo];
        var random = p.Semente == 0 ? new Random() : new Random(p.Semente);
        double at = 0, y = 0;
        for (int c = 0; endless || c < cycles; c++)
        {
            yield return Button(at, fire, true, 0, y, c);
            double up = at + p.PulsoSegurar;
            if (p.PulsoTrimDy != 0) { y += p.PulsoTrimDy; yield return new PlanItem { Ms = up, Dy = p.PulsoTrimDy, IdealY = y, Cycle = c }; }
            yield return Button(up, fire, false, 0, y, c + 1);
            at += p.PulsoIntervalo * (1 + (random.NextDouble() * 2 - 1) * p.PulsoJitter / 100);
        }
    }

    // Traço do catálogo: cada ponto sai no próprio instante; os tiros têm horário à parte.
    static IEnumerable<PlanItem> Stairs(Profile p, int cycles)
    {
        bool endless = Endless(p, cycles);
        if (cycles == 0) cycles = p.Ciclos;
        double shot = p.SoltarMs > 0 ? p.SegurarMs + p.SoltarMs : 60000 / p.CadenciaRpm, holdMs = Math.Max(1, Math.Min(p.SegurarMs, shot - 1));
        double length = p.Modo == PlayMode.Rajada ? p.Tiros * shot : Math.Max(shot, p.Traco.Last().T / p.Velocidade);
        var fire = Config.KeyMap[p.BotaoDisparo];
        var random = p.Semente == 0 ? new Random() : new Random(p.Semente);
        double begin = 0, idealX = 0, idealY = 0, sentX = 0, sentY = 0;
        for (int c = 0; endless || c < cycles; c++)
        {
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
                idealX += i.IdealX; idealY += i.IdealY; i.IdealX = idealX; i.IdealY = idealY;
                if (i.Key == Keys.None)
                {
                    double nx = p.Humanizar ? random.NextDouble() * 2 - 1 : 0, ny = p.Humanizar ? random.NextDouble() * 2 - 1 : 0; // em torno do ponto: não acumula
                    i.Dx = (int)Math.Round(idealX + nx - sentX); i.Dy = (int)Math.Round(idealY + ny - sentY);
                    if (i.Dx == 0 && i.Dy == 0) continue;
                    sentX += i.Dx; sentY += i.Dy;
                }
                yield return i;
            }
            begin += length;
            int rx = (int)Math.Round(idealX - sentX), ry = (int)Math.Round(idealY - sentY);
            sentX += rx; sentY += ry;
            yield return new PlanItem { Ms = begin, Dx = rx, Dy = ry, IdealX = idealX, IdealY = idealY, Cycle = c + 1 }; // fim do ciclo
            begin += p.IntervaloMs;
        }
    }

    static IEnumerable<PlanItem> Curve(Profile p, int cycles)
    {
        double[] x, y;
        Trace.Resample(p.Traco, out x, out y);
        int n = x.Length - 1;
        double step = Trace.Tick / p.Velocidade, shot = 60000 / p.CadenciaRpm;
        if (p.SoltarMs > 0) shot = p.SegurarMs + p.SoltarMs;
        double holdMs = Math.Max(1, Math.Min(p.SegurarMs, shot - 1));
        bool cadence = p.Disparo == FireMode.Cadencia, recorded = p.Disparo == FireMode.Gravado;
        bool endless = Endless(p, cycles);
        if (cycles == 0) cycles = p.Ciclos;
        double trace = n * step;
        double length = p.Modo == PlayMode.Rajada ? p.Tiros * shot : trace > 0 ? trace : shot;
        int ticks = (int)Math.Max(1, Math.Round(length / step));
        length = p.Modo == PlayMode.Rajada ? length : ticks * step;

        var random = p.Semente == 0 ? new Random() : new Random(p.Semente);
        double restX = 0, restY = 0, idealX = 0, idealY = 0, jx = 0, jy = 0, begin = 0, nextShot = 0, shotUp = -1;
        var fire = Config.KeyMap[p.BotaoDisparo];
        var held = new HashSet<Keys>();

        for (int c = 0; endless || c < cycles; c++)
        {
            int e = 0, loop = 0; // próximo evento gravado e volta do traço dentro da rajada
            for (int i = 1; i <= ticks; i++)
            {
                double at = begin + i * step;
                if (i == ticks) at = begin + length;
                while (cadence) // botões com horário próprio, entre um movimento e outro
                {
                    if (shotUp >= 0 && shotUp <= at) { held.Remove(fire); yield return Button(shotUp, fire, false, idealX, idealY, c); shotUp = -1; }
                    else if (shotUp < 0 && nextShot < at - 1e-6)
                    {
                        held.Add(fire); yield return Button(nextShot, fire, true, idealX, idealY, c);
                        shotUp = nextShot + holdMs; nextShot += shot;
                    }
                    else break;
                }
                while (recorded && p.Eventos.Count > 0)
                {
                    if (e == p.Eventos.Count) { if (n == 0) break; e = 0; loop++; }
                    var ev = p.Eventos[e];
                    double t = begin + loop * trace + Math.Min(ev.T / p.Velocidade, trace);
                    if (t > at) break;
                    e++;
                    if (loop * trace >= length - 1e-6) break; // a volta seguinte já é outro ciclo
                    if (ev.Down ? held.Add(ev.Key) : held.Remove(ev.Key)) yield return Button(t, ev.Key, ev.Down, idealX, idealY, c);
                }

                double dx = 0, dy = 0;
                if (n > 0) { int k = (i - 1) % n; dx = (x[k + 1] - x[k]) * p.ScaleX; dy = (y[k + 1] - y[k]) * p.ScaleY; }
                idealX += dx; idealY += dy;
                if (p.Humanizar)
                {
                    // variação em torno do caminho: a do passo anterior é devolvida, e o ciclo termina em zero
                    bool last = i == ticks;
                    double nx = last ? 0 : random.NextDouble() * 2 - 1, ny = last ? 0 : random.NextDouble() * 2 - 1;
                    dx += nx - jx; dy += ny - jy; jx = nx; jy = ny;
                    if (!last) at += (random.NextDouble() * 2 - 1) * 0.03 * step;
                }
                // só a parte inteira sai; o resto fica para o próximo passo
                restX += dx; restY += dy;
                int ix = (int)Math.Round(restX), iy = (int)Math.Round(restY);
                restX -= ix; restY -= iy;
                yield return new PlanItem { Ms = at, Dx = ix, Dy = iy, IdealX = idealX, IdealY = idealY, Cycle = i == ticks ? c + 1 : c };
            }
            begin += length;
            bool lastCycle = !endless && c + 1 == cycles;
            if (recorded || lastCycle || p.IntervaloMs > 0)
            {
                foreach (var k in held.ToList()) yield return Button(begin, k, false, idealX, idealY, c + 1);
                held.Clear(); shotUp = -1;
            }
            begin += p.IntervaloMs;
            if (p.IntervaloMs > 0) nextShot = begin;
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
