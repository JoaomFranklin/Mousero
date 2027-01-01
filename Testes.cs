using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class AimTest
{
    static void Assert(bool ok, string what) { if (!ok) throw new Exception("FALHOU: " + what); }

    // 500 ms a 1000 Hz: desce acelerando, para 60 ms, volta para o outro lado
    static RawTrace Sample()
    {
        var raw = new RawTrace();
        double x = 0, y = 0;
        int sx = 0, sy = 0;
        for (int t = 1; t <= 500; t++)
        {
            if (t <= 220) { y += t * 0.006; x += Math.Sin(t / 40.0) * 0.5; }
            else if (t > 280) { x -= 0.7; y += 0.4; }
            int nx = (int)Math.Round(x), ny = (int)Math.Round(y);
            if (nx == sx && ny == sy && t != 1) continue;
            raw.T.Add(1000 + t); raw.Dx.Add(nx - sx); raw.Dy.Add(ny - sy);
            sx = nx; sy = ny;
        }
        raw.Eventos.Add(new ButtonEvent { T = 990, Key = Keys.ControlKey, Down = false }); // apertado antes de gravar
        raw.Eventos.Add(new ButtonEvent { T = 1000, Key = Keys.LButton, Down = true });
        raw.Eventos.Add(new ButtonEvent { T = 1100, Key = Keys.Escape, Down = true });
        raw.Eventos.Add(new ButtonEvent { T = 1120, Key = Keys.Escape, Down = false });
        raw.Eventos.Add(new ButtonEvent { T = 1500, Key = Keys.LButton, Down = false });
        raw.Eventos.Add(new ButtonEvent { T = 1500, Key = Keys.ControlKey, Down = true }); // atalho de parar
        return raw;
    }

    // part: null = tudo; as partes não dependem uma da outra e podem rodar ao mesmo tempo
    public static void Run(string dir, string part)
    {
        if (part == null || part == "motor") { Privilege(); Motor(dir); Store(dir); }
        if (part == null || part == "motor" || part == "arquivo") BundleTest.Run(Path.Combine(dir, "arquivo"));
        if (part == null || part == "tela") { OnScreen(dir); Shots(); Notices(Path.Combine(dir, "avisos")); Edits(Path.Combine(dir, "edicoes")); WheelKeys(Path.Combine(dir, "roda-mira")); }
        if (part == null || part == "catalogo") { CatalogRules(dir); CatalogSync(dir); CatalogPlay(dir); }
        if (part == null || part == "envio") SendTest.Rules();
        if (part == "envio-real") SendTest.Real(); // só a pedido: digita de verdade, numa janela própria
        if (part == "desempenho") PerfTest.Run(dir); // só a pedido: leva quase um minuto
        if (part == null || part == "cadencia") { Turns(); Conflict(); Pulses(); Ammo(); Calibrate(); }
    }

    static void Privilege()
    {
        bool admin = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        Assert(Elevation.Mine == admin, "sabe se está como administrador");
        string name = "Mousero.Teste." + Guid.NewGuid().ToString("N");
        Mutex first, second = null;
        Assert(Elevation.Alone(name, false, out first), "primeiro a abrir");
        bool other = true;
        Action<bool> try_ = wait => { var t = new Thread(() => other = Elevation.Alone(name, wait, out second)); t.Start(); if (wait) { Thread.Sleep(200); first.ReleaseMutex(); } t.Join(); second.Dispose(); };
        try_(false); Assert(!other, "o segundo não abre");
        try_(true); Assert(other, "o reaberto espera o anterior sair");
        first.Dispose();
        using (var signal = Elevation.Signal(name)) using (var updater = EventWaitHandle.OpenExisting(name)) { updater.Set(); Assert(signal.WaitOne(0), "o atualizador pede para sair"); }
    }

    static void Motor(string dir)
    {
        var raw = Sample();
        var p = new Profile();
        Trace.Compress(raw, p);
        int sumX = raw.Dx.Sum(), sumY = raw.Dy.Sum();
        var end = p.Traco.Last();
        Assert(end.X == sumX && end.Y == sumY && end.T == 500, "compressão mantém o deslocamento total");
        Assert(p.Traco.Count < raw.T.Count / 5, "compressão reduz: " + raw.T.Count + " -> " + p.Traco.Count);
        Assert(p.Eventos.Count == 2 && p.Eventos.All(e => e.Key == Keys.LButton), "só botões completos, sem Esc");
        double[] rx, ry;
        Trace.Resample(p.Traco, out rx, out ry);
        Assert(p.Traco.All(k => Math.Abs(rx[k.T / 4] - k.X) < 1e-9 && Math.Abs(ry[k.T / 4] - k.Y) < 1e-9), "pontos-chave preservados");
        double worst = 0;
        for (int i = 0; i < rx.Length; i++)
        {
            int cx = 0, cy = 0;
            for (int j = 0; j < raw.T.Count && raw.T[j] <= 1000 + i * 4; j++) { cx += raw.Dx[j]; cy += raw.Dy[j]; }
            worst = Math.Max(worst, Math.Sqrt(Math.Pow(rx[i] - cx, 2) + Math.Pow(ry[i] - cy, 2)));
        }
        Console.WriteLine("compressão: " + raw.T.Count + " leituras -> " + p.Traco.Count + " pontos, maior erro " + worst.ToString("0.00") + " px");
        Assert(worst < 2.5, "traço reconstruído fiel");

        var slow = new RawTrace(); // mouse de 125 Hz em linha reta
        for (int t = 8; t <= 800; t += 8) { slow.T.Add(t); slow.Dx.Add(4); slow.Dy.Add(6); }
        var straight = new Profile();
        Trace.Compress(slow, straight);
        Assert(straight.Traco.Count <= 10 && straight.Traco.Last().X == 400 && straight.Traco.Last().Y == 600, "125 Hz não vira escada: " + straight.Traco.Count);

        foreach (bool human in new[] { false, true })
        {
            p.MultX = 0.3713; p.MultY = 1.177; p.Humanizar = human; p.Semente = 7;
            var r = DriftReport.Run(p, 1000);
            Console.WriteLine("1000 ciclos de 500 ms, humanizado=" + human + ": desvio " + r.Drift.ToString("0.000") + " px");
            Assert(r.Drift < 3 && Math.Abs(r.IdealX - 1000 * sumX * 0.3713) < 0.01, "desvio em 1000 ciclos");
        }
        Func<string> seq = () => string.Join(" ", Plan.Build(p, 2).Select(i => i.Dx + "," + i.Dy + "," + i.Ms));
        Assert(seq() == seq(), "semente fixa repete igual");
        p.MultX = p.MultY = 1; p.Humanizar = false;
        foreach (double v in new[] { 0.25, 2 })
        {
            p.Velocidade = v;
            var all = Plan.Build(p, 1).ToList();
            Assert(all.Sum(i => i.Dx) == sumX && all.Sum(i => i.Dy) == sumY && Math.Abs(all.Last().Ms - 500 / v) < 1e-6, "velocidade não muda o traço");
        }
        p.Velocidade = 1;

        p.Disparo = FireMode.Cadencia; p.Modo = PlayMode.Rajada; p.Tiros = 7; p.CadenciaRpm = 750; p.Ciclos = 3; p.IntervaloMs = 200;
        var shots = Plan.Build(p, 0).Where(i => i.Key != Keys.None).ToList();
        Assert(shots.Count == 42 && shots.Where(i => i.Down).Take(7).Select((i, n) => Math.Abs(i.Ms - n * 80)).All(d => d < 1e-6)
            && Math.Abs(shots.Where(i => i.Down).ElementAt(7).Ms - 760) < 1e-6 && Plan.Build(p, 0).Last().Cycle == 3, "rajada de 7 na cadência");
        p.Modo = PlayMode.Automatico; p.IntervaloMs = 0; p.CadenciaRpm = 700;
        var auto = Plan.Build(p, 0).Where(i => i.Down).Take(50).Select(i => i.Ms).ToList();
        Assert(auto.Select((t, i) => Math.Abs(t - i * 60000 / 700.0)).All(d => d < 1e-6), "automático não quebra a cadência entre ciclos");
        double before = -1;
        foreach (var i in Plan.Build(p, 0).Take(5000)) { Assert(i.Ms >= before - 1e-6, "sequência em ordem de tempo"); before = i.Ms; }

        Playback(p);
        Recalibration(p);
        Swaps();
        Live();
    }

    static Profile Any(Random r)
    {
        var p = new Profile { Semente = r.Next(1, 9), Humanizar = r.Next(3) == 0, Modo = (PlayMode)r.Next(4), Disparo = (FireMode)r.Next(4), CadenciaRpm = r.Next(60, 1200), SegurarMs = r.Next(1, 400), SoltarMs = r.Next(2) * r.Next(300), Ciclos = 100000,
            Tiros = r.Next(1, 6), IntervaloMs = r.Next(3) == 0 ? r.Next(300) : 0, Velocidade = 0.5 + r.NextDouble(), PulsoJitter = r.Next(16), PulsoTrimDy = r.Next(-6, 7), Degraus = r.Next(3) == 0, BotaoDisparo = r.Next(3) == 0 ? "E" : "Mouse esquerdo" };
        int points = p.Disparo > FireMode.Gravado && r.Next(3) == 0 ? 0 : r.Next(2, 12);
        for (int i = 0, t = 0; i < points; i++, t += 4 * r.Next(1, 30)) p.Traco.Add(new KeyPoint { T = t, X = i == 0 ? 0 : r.Next(-40, 40), Y = i == 0 ? 0 : r.Next(-40, 40) });
        if (p.Disparo == FireMode.Gravado) for (int i = 0; i < 4; i++) p.Eventos.Add(new ButtonEvent { T = i * 15 + 1, Key = i < 2 ? Keys.LButton : Keys.R, Down = i % 2 == 0 });
        return p.Normalize();
    }

    // perfil trocado em qualquer ponto, sem relógio: em ordem, sem botão preso, sem tiro dobrado e sem salto
    static void Swaps()
    {
        var r = new Random(11); int swaps = 0;
        for (int round = 0; round < 400; round++)
        {
            Profile p = Any(r), was = p, used = p; double before = 0; long sx = 0, sy = 0; int left = r.Next(1, 200), changes = 0, cycle = 0;
            var open = new HashSet<Keys>(); double shot = -1e9, least = 0;
            // menor intervalo permitido desde o último tiro; a espera e o traço em degraus sempre recomeçam os tiros na volta
            Func<Profile, double> gap = q => q.Disparo == FireMode.Pulsos ? q.PulsoIntervalo * (1 - q.PulsoJitter / 100.0) : q.Disparo == FireMode.Gravado || q.IntervaloMs > 0 || q.Degraus && q.Traco.Count > 0 ? 0 : q.SoltarMs > 0 ? q.SegurarMs + q.SoltarMs : 60000 / q.CadenciaRpm;
            foreach (var i in Plan.Build(() => used = p, 0).Take(4000))
            {
                string what = "troca no meio, caso " + round + " (" + was.Disparo + " " + was.Modo + " -> " + used.Disparo + " " + used.Modo + ")";
                Assert(i.Ms >= before - 0.3 && i.Cycle >= cycle, what + ": em ordem de tempo " + before + " " + i.Ms); before = Math.Max(before, i.Ms); cycle = i.Cycle; // a variação mexe até 3% de um passo
                least = Math.Min(least, gap(used));
                if (i.Key != Keys.None)
                {
                    Assert(i.Down ? open.Add(i.Key) : open.Remove(i.Key), what + ": aperta e solta alternados");
                    if (i.Down) { Assert(i.Ms - shot >= least - 0.01, what + ": tiro dobrado, " + (i.Ms - shot) + " de " + least); shot = i.Ms; least = gap(used); }
                }
                Assert(open.Count <= 1 || used.Disparo == FireMode.Gravado, what + ": dois botões seguros");
                sx += i.Dx; sy += i.Dy;
                Assert(Math.Abs(sx - i.IdealX) < 3 && Math.Abs(sy - i.IdealY) < 3 && Math.Abs(i.Dx) < 400, what + ": a mira não salta " + (sx - i.IdealX) + " " + (sy - i.IdealY));
                if (--left > 0 || p != used) continue;
                was = p; p = Any(r); left = r.Next(1, 200); changes++;
            }
            swaps += changes;
        }
        Assert(swaps > 2000, "trocas exercitadas: " + swaps);

        // esperas longas não seguram a mudança
        Func<Profile, Profile, double> next = (a, b) => { var p = a; var downs = new List<double>(); foreach (var i in Plan.Build(() => p, 0)) { if (i.Down) downs.Add(i.Ms); if (downs.Count == 2) break; if (i.Ms > 200) p = b; } return downs[1]; };
        Func<int, int, Profile> every = (release, wait) => new Profile { Modo = PlayMode.Automatico, Disparo = FireMode.Cadencia, SegurarMs = 30, SoltarMs = release, IntervaloMs = wait };
        double rest = next(every(60000, 0), every(300, 0)), pause = next(every(100, 600000), every(100, 500));
        Assert(rest < 600 && pause < 700, "1 minuto entre cliques e 10 entre repetições encurtam na hora: " + rest + " " + pause);
    }

    // com o relógio e a thread de verdade
    static void Live()
    {
        var log = new List<string>(); var at = new List<double>(); long dy = 0; bool finger = false, second = false, stopped = false;
        var pl = new Player { Locked = () => true, Window = () => null, IsDown = k => k == Keys.LButton ? finger : k == Keys.XButton1 && second, Shield = k => { }, Move = (x, y) => Interlocked.Add(ref dy, y), Key = (k, d) => { lock (log) { log.Add(k + (d ? "+" : "-")); at.Add(Clock.Now); } } };
        Action clear = () => { lock (log) { log.Clear(); at.Clear(); } };
        Func<string, int> count = x => { lock (log) return log.Count(l => l == x); };
        Func<bool> free = () => { lock (log) return log.GroupBy(l => l.TrimEnd('+', '-')).All(g => g.Last().EndsWith("-")); };
        Action<int> run = ms => { for (double end = Clock.Now + ms; Clock.Now < end; Thread.Sleep(5)) stopped |= !pl.Busy; };
        Func<Action<Profile>, Profile> auto = set => { var p = new Profile { Modo = PlayMode.Automatico, Disparo = FireMode.Cadencia, CadenciaRpm = 300, SegurarMs = 20 }; for (int i = 0; i <= 10; i++) p.Traco.Add(new KeyPoint { T = i * 20, Y = i * 2 }); set(p); return p.Normalize(); };

        pl.Start(auto(p => { })); run(700); pl.Change(auto(p => p.CadenciaRpm = 1200)); run(300); Assert(!pl.Pending, "a mudança entrou"); clear(); run(1000);
        int fast = count("LButton+"); Assert(fast >= 18 && fast <= 21, "cadência nova sem parar: " + fast);
        pl.Change(auto(p => p.MultY = -1)); run(300); long from = dy; run(400); Assert(dy < from, "escala nova sem parar");
        pl.Change(auto(p => { p.Disparo = FireMode.Pulsos; p.PulsoIntervalo = 50; })); run(300); clear(); run(500); Assert(count("LButton+") >= 9 && count("LButton+") <= 11, "vira cliques repetidos: " + count("LButton+"));
        pl.Change(auto(p => { p.CadenciaRpm = 60; p.SegurarMs = 900; p.BotaoDisparo = "E"; })); run(300); pl.Change(auto(p => p.Disparo = FireMode.Nenhum)); run(300);
        Assert(!stopped && free(), "tirar o disparo com a tecla segura solta a tecla"); clear(); run(300); Assert(log.Count == 0 && pl.State == PlayState.Rodando, "só move a mira");
        double p95; pl.Stop(); p95 = pl.Stats.Percentile(0.95); Console.WriteLine("troca em movimento: passos " + pl.Stats.Count + ", jitter p95 " + p95.ToString("0.00") + " máx " + pl.Stats.Max.ToString("0.00") + " ms"); Assert(p95 < 2 && free(), "trocar não atrasa nem deixa preso");

        // o gatilho: armado troca na hora; no meio, vale no próximo aperto
        Action<Profile> hold = p => { p.Modo = PlayMode.Segurar; };
        stopped = false; clear(); pl.Start(auto(hold)); run(50); pl.Change(auto(p => { hold(p); p.Gatilho = "Mouse lateral 1"; })); run(50);
        finger = true; run(150); Assert(count("LButton+") == 0 && pl.State == PlayState.Armado, "o gatilho antigo não vale mais"); finger = false;
        second = true; run(150); Assert(count("LButton+") > 0, "o novo vale sem religar"); pl.Change(auto(hold)); run(300); Assert(pl.State == PlayState.Rodando, "a volta em andamento segue com o dedo que começou");
        second = false; run(60); Assert(pl.State == PlayState.Armado && free(), "soltar o gatilho antigo para"); second = true; run(80); Assert(pl.State == PlayState.Armado, "e ele não vale mais"); second = false; run(20);

        // passa a clicar com o mesmo botão que o dedo segura: solta antes do primeiro clique
        pl.Change(auto(p => { hold(p); p.Disparo = FireMode.Nenhum; })); clear(); finger = true; run(150); Assert(log.Count == 0, "só movendo, não mexe no botão");
        pl.Change(auto(hold)); run(500); Assert(log[0] == "LButton-" && log[1] == "LButton+", "solta o dedo antes de clicar: " + string.Join(" ", log)); finger = false; run(60); Assert(!stopped && free(), "nada preso");
        pl.Change(auto(p => { })); run(50); Assert(!pl.Busy && free(), "sair de Segurar não começa nada sozinho");

        pl.Start(auto(p => { })); run(100); pl.Change(auto(hold)); run(350); Assert(pl.State == PlayState.Armado && free(), "de Automático para Segurar: para no fim da volta e espera o gatilho");
        for (int i = 0; i < 300; i++) { pl.Change(auto(p => { hold(p); p.CadenciaRpm = 300 + i; p.BotaoDisparo = i % 2 == 0 ? "E" : "Mouse esquerdo"; })); finger = i % 50 < 40; Thread.Sleep(1); }
        finger = true; run(100); pl.Stop(); Assert(free(), "300 mudanças seguidas e parar no meio não prendem nada");
    }

    // a roda não fica apertada nem vira atalho do Windows: chega pelo mouse, como os botões
    static void WheelKeys(string dir)
    {
        const string up = "Roda para cima", down = "Roda para baixo";
        Directory.CreateDirectory(dir); var window = Armed.OwnWindow; Armed.OwnWindow = () => false;
        File.WriteAllText(Path.Combine(dir, "mira.json"), Files.ToJson(new AimSettings { TrocarPerfil = down, AlternarHud = "Ctrl+" + down, AjustarMira = up, Calibrar = up, MiraNaTela = "F10", CicloLigar = "F5" }));
        var host = new MacroHost(Path.Combine(dir, "config.xml")); var aim = host.Aim;
        try
        {
            aim.Ready = () => false; aim.OwnArea = () => true; aim.AddProfile(new Profile { Nome = "Outro", MiraLigada = true });
            Action pump = () => { for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(10); } };
            pump(); var keys = (Dictionary<int, string>)typeof(AimHost).GetField("hotkeys", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(aim);
            Assert(!keys.Values.Any(k => k.Contains("Roda") || k == "voltar ao centro"), "a roda não é registrada no Windows, nem na mira: " + string.Join(" ", keys.Values));
            string was = aim.Current.Nome; aim.Pressed(new[] { down }); pump(); Assert(aim.Current.Nome != was, "a roda troca de perfil");
            bool shown = aim.Settings.HudVisivel; aim.Pressed(new[] { "Ctrl+" + down }); Assert(aim.Settings.HudVisivel != shown, "Ctrl com a roda");
            Assert(aim.Settings.Calibrar == Config.None, "medir pede tecla segura: a roda sai do ajuste");
        }
        finally { host.Shutdown(); Input.Replace = null; Armed.Sources.Clear(); Armed.OwnWindow = window; }
        Assert(new Profile { Gatilho = up }.Normalize().Gatilho == "Mouse esquerdo", "a roda não serve de gatilho para segurar");
        Assert(T.KeyRefused(up).Contains("não fica apertada") && !T.KeyRefused("A").Contains("roda"), "diz por que recusa");
    }

    // a edição feita na tela chega ao que está tocando
    static void Edits(string dir)
    {
        Directory.CreateDirectory(dir); var window = Armed.OwnWindow; Armed.OwnWindow = () => false; var ask = Armed.Ask;
        File.WriteAllText(Path.Combine(dir, "mira.json"), Files.ToJson(new AimSettings().Normalize()));
        var host = new MacroHost(Path.Combine(dir, "config.xml")); var aim = host.Aim;
        try
        {
            int downs = 0; bool finger = false; aim.Ready = () => false; string said = "";
            aim.Said += (t, s) => said += s + "|";
            aim.Player.Window = () => null; aim.Player.Locked = () => true; aim.Player.IsDown = k => finger; aim.Player.Move = (x, y) => { }; aim.Player.Key = (k, d) => { if (d) downs++; };
            Action<int> pump = ms => { var until = DateTime.Now.AddMilliseconds(ms); do { Application.DoEvents(); Thread.Sleep(10); } while (DateTime.Now < until); };
            aim.Current.Modo = PlayMode.Automatico; aim.Current.Disparo = FireMode.Cadencia; aim.Current.CadenciaRpm = 60; aim.ProfileEdited();
            aim.Play(); pump(300); Assert(downs == 1, "um tiro por segundo");
            aim.Current.CadenciaRpm = 1200; aim.ProfileEdited(); pump(700); Assert(downs >= 10 && aim.PlayerState == PlayState.Rodando, "editar vale no que está tocando: " + downs);
            aim.RenameProfile("Outro nome"); Assert(aim.PlayerState == PlayState.Rodando, "renomear não para"); Assert(!said.Contains(T.NextRound), "volta curta não vira aviso");
            aim.Current.Traco.AddRange(new[] { new KeyPoint(), new KeyPoint { T = 5000, X = 50 } }); aim.ProfileEdited(); pump(300);
            aim.Current.Velocidade = 2; aim.ProfileEdited(); pump(1500); Assert(said.Contains(T.NextRound), "volta longa: diz que a mudança espera: " + said);
            aim.Current.Traco.Clear(); aim.Current.Disparo = FireMode.Nenhum; aim.ProfileEdited(); Assert(!aim.Player.Busy, "sem nada para tocar, para");

            // ligado: a edição não derruba o que espera o gatilho
            aim.Current.Modo = PlayMode.Segurar; aim.Current.Disparo = FireMode.Cadencia; aim.ProfileEdited(); aim.Ready = () => true; aim.SetOn(true); pump(300); Assert(aim.PlayerState == PlayState.Armado, "ligado espera o gatilho");
            finger = true; pump(100); downs = 0; aim.Current.CadenciaRpm = 600; aim.ProfileEdited(); Assert(aim.PlayerState == PlayState.Rodando, "editar com o gatilho seguro não interrompe"); pump(500); Assert(downs >= 4 && downs <= 7, "cadência nova: " + downs); finger = false; pump(50);
            Assert(!aim.Current.Traco.Any() && Files.FromJson<Profile>(aim.TextOf("Outro nome")).CadenciaRpm == 600, "gravado no perfil");

            // o novo gatilho é de outro: pergunta antes, como ao ligar
            var other = new Arm { Group = Armed.Macros, Name = "a macro X", Trigger = Keys.XButton2, Off = () => { } }; Armed.Sources.Add(() => new[] { other });
            said = ""; aim.Current.Gatilho = "Mouse lateral 2"; aim.ProfileEdited(); pump(200); Assert(!aim.Player.Busy && said.Contains("a macro X"), "gatilho ocupado: não liga por cima: " + said);

            // sem o que tocar: diz uma vez, em vez de tentar dez vezes por segundo
            aim.Current.Gatilho = "Mouse esquerdo"; aim.Current.Disparo = FireMode.Gravado; aim.ProfileEdited(); aim.SetOn(true); string path = Path.Combine(dir, "logs", "mousero.log"); Func<int> sessions = () => File.ReadAllLines(path).Length; int lines = sessions(); pump(1000);
            Assert(sessions() - lines <= 1 && (aim.Notice ?? "").Contains(T.NoMovement), "perfil vazio ligado não fica tentando: " + (sessions() - lines) + " " + aim.Notice);
            aim.StopPlaying(); aim.Ready = () => false; aim.AddProfile(new Profile { Modo = PlayMode.Automatico, Disparo = FireMode.Cadencia }); aim.Play(); pump(100); Assert(aim.Player.Busy, "tocando"); host.StopAll(); Assert(!aim.Player.Busy, "Parar tudo continua parando");
        }
        finally { host.Shutdown(); Input.Replace = null; Armed.Sources.Clear(); Armed.OwnWindow = window; Armed.Ask = ask; }
    }

    static void Playback(Profile p)
    {
        long x = 0, y = 0;
        int moves = 0;
        var log = new List<string>();
        string problem = null;
        bool finger = false;
        var player = new Player { Locked = () => true, Window = () => problem, IsDown = k => finger,
            Move = (dx, dy) => { Interlocked.Add(ref x, dx); Interlocked.Add(ref y, dy); Interlocked.Increment(ref moves); },
            Key = (k, d) => { lock (log) log.Add(k + (d ? "+" : "-")); } };

        p.Disparo = FireMode.Nenhum; p.Modo = PlayMode.Toque; p.Ciclos = 20; p.Humanizar = true;
        player.Start(p);
        while (player.Busy) Thread.Sleep(50);
        var end = p.Traco.Last();
        Console.WriteLine(string.Format("motor em tempo real: 20 ciclos, passos {0}, jitter p50 {1:0.00} p95 {2:0.00} máx {3:0.00} ms, desvio {4:0.00} px",
            player.Stats.Count, player.Stats.Percentile(0.5), player.Stats.Percentile(0.95), player.Stats.Max, player.Drift));
        Assert(player.Cycles == 20 && Math.Abs(x - 20 * end.X) <= 1 && Math.Abs(y - 20 * end.Y) <= 1, "motor entrega o traço inteiro");
        Assert(player.Stats.Percentile(0.95) < 2, "jitter p95 abaixo de 2 ms");

        p.Humanizar = false; p.Modo = PlayMode.Automatico; p.Disparo = FireMode.Cadencia; p.CadenciaRpm = 60; p.SegurarMs = 900;
        player.Start(p); Thread.Sleep(200);
        problem = "sem foco"; Thread.Sleep(100);
        int frozen = moves; Thread.Sleep(200);
        Assert(player.State == PlayState.Pausado && player.Reason == "sem foco" && moves == frozen && string.Join(" ", log) == "LButton+ LButton-", "perder o foco pausa e solta o botão");
        problem = null; Thread.Sleep(200);
        Assert(player.State == PlayState.Rodando && moves > frozen && log.Count == 3, "volta sozinho com o botão apertado");
        player.TogglePause(); Thread.Sleep(50); Assert(player.State == PlayState.Pausado, "pausar"); player.TogglePause(); Thread.Sleep(50);
        player.Stop(); frozen = moves; Thread.Sleep(50);
        Assert(!player.Busy && moves == frozen && log.Last() == "LButton-", "parar solta tudo");

        player.Locked = () => false; log.Clear(); player.Start(p); Thread.Sleep(100);
        Assert(!player.Busy && player.Reason != "" && moves == frozen && log.Count == 0, "sem ponteiro travado não injeta nada");
        p.CliqueInicial = true; player.Locked = () => { lock (log) return log.Contains("LButton-"); }; player.Start(p); Thread.Sleep(300);
        Assert(player.State == PlayState.Rodando && log[0] == "LButton+" && log[1] == "LButton-", "clique inicial trava o ponteiro");
        player.Stop(); p.CliqueInicial = false; player.Locked = () => true; log.Clear();

        p.Modo = PlayMode.Segurar; p.Disparo = FireMode.Nenhum; p.Gatilho = "Mouse esquerdo"; frozen = moves;
        player.Start(p); Thread.Sleep(100); Assert(player.State == PlayState.Armado && moves == frozen, "armado espera o gatilho");
        finger = true; Thread.Sleep(200); Assert(player.State == PlayState.Rodando && moves > frozen, "segurar move");
        finger = false; Thread.Sleep(50); frozen = moves; Thread.Sleep(100);
        Assert(player.State == PlayState.Armado && moves == frozen && log.Count == 0, "soltar para, sem mexer no botão");
        player.Stop();
    }

    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rectangle ltrb); // Width/Height recebem direita/baixo
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);

    class Quiet : Form { protected override bool ShowWithoutActivation { get { return true; } } }

    static void OnScreen(string dir)
    {
        var p = new Profile { MiraLigada = true };
        IntPtr game = IntPtr.Zero;
        int lost = 0;
        using (var target = new Quiet { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, TopMost = true, BackColor = Color.Gray, Bounds = new Rectangle(0, 0, 200, 150) })
        using (var c = new Crosshair(() => game) { Lost = () => lost++ })
        {
            target.Show();
            Func<Point> center2 = () => { Rectangle r; GetWindowRect(c.Handle, out r); return new Point(r.X + r.Width, r.Y + r.Height); }; // centro x 2
            Func<Point, bool> centered = off => { var b = target.RectangleToScreen(target.ClientRectangle); var m = center2(); return m.X == b.Left + b.Right + 2 * off.X && m.Y == b.Top + b.Bottom + 2 * off.Y; };
            c.Configure(p); Assert(!c.Shown, "sem jogo em foco a mira não aparece");
            game = target.Handle; c.Follow();
            Assert(c.Shown && centered(Point.Empty), "mira no centro exato");
            foreach (var b in new[] { new Rectangle(0, 0, 201, 151), new Rectangle(3, 5, 200, 151), new Rectangle(-51, -30, 333, 222), new Rectangle(0, 0, 200, 150) })
            {
                target.Bounds = b; c.Follow();
                Assert(c.Shown && centered(Point.Empty), "segue a janela, com lado par e ímpar: " + b);
            }
            Assert((GetWindowLong(c.Handle, -20) & 0x080800A8) == 0x080800A8, "sem foco, sem Alt+Tab, atravessável, por cima");
            Assert(WindowFromPoint(new Point(100, 75)) == target.Handle, "clique no centro cai no jogo");
            for (int i = 0; i < 1000; i++) { p.MiraDx++; c.Follow(); }
            Assert(centered(new Point(1000, 0)), "1000 ajustes de 1 px = 1000 px");
            for (int i = 0; i < 1000; i++) { p.MiraDx--; p.MiraDy--; c.Follow(); }
            Assert(centered(new Point(0, -1000)), "volta sem deriva");
            p.MiraDy = 0; c.Follow();

            AppDomain.MonitoringIsEnabled = true;
            long used = long.MaxValue;
            for (int round = 0; round < 5; round++) // o contador é do programa todo: vale a rodada sem interferência das outras threads
            {
                long start = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                for (int i = 0; i < 5000; i++) { p.MiraDx = i & 1; c.Follow(); Foreground.Game("x"); }
                used = Math.Min(used, AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - start);
            }
            Assert(used < 5000 * 8, "posicionar não aloca: " + used + " bytes em 5000 ciclos");
            p.MiraDx = 0; c.Follow();

            c.ScopeSample(true); Assert(c.Shown, "1 amostra escura não oculta");
            c.ScopeSample(false); c.ScopeSample(true); Assert(c.Shown, "amostras alternadas não piscam");
            c.ScopeSample(true); Assert(!c.Shown, "2 amostras escuras ocultam");
            c.ScopeSample(false); Assert(!c.Shown, "1 clara não mostra"); c.ScopeSample(false); Assert(c.Shown, "2 claras mostram");
            game = IntPtr.Zero; c.Follow(); c.Follow(); Assert(!c.Shown && lost == 1, "some ao perder o foco");
        }

        foreach (var style in new[] { CrosshairStyle.X, CrosshairStyle.Cruz }) foreach (int size in new[] { 0, 7, 30 }) foreach (int gap in new[] { 0, 4, 20 })
            foreach (int thick in new[] { 1, 2, 6 }) foreach (int line in new[] { 0, 3 }) foreach (int side in new[] { 96, 97 }) foreach (bool dot in new[] { false, true })
            {
                var q = new Profile { MiraEstilo = style, MiraBraco = size, MiraVao = gap, MiraEspessura = thick, MiraContorno = line, MiraPonto = dot };
                var pix = Crosshair.Render(q, side, side);
                string what = "desenho " + q.MiraCodigo + " lado=" + side;
                bool shifted = style == CrosshairStyle.Cruz && (side - thick & 1) != 0; // encaixada no pixel vizinho ao centro
                Func<int, int, int> px = (x, y) => x < 0 || y < 0 ? 0 : pix[y * side + x];
                int last = shifted ? side : side - 1;
                for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
                    if (pix[y * side + x] != 0 && (x == 0 || y == 0 || x == side - 1 || y == side - 1 || px(x, y) != px(last - x, last - y) || px(x, y) != px(last - x, y))) throw new Exception("FALHOU: " + what + ": simétrico e inteiro em " + x + "," + y);
                Assert(pix.Any(v => (v >> 16 & 255) > 200) == (size > 0 || dot), what + ": cor cheia");
                Assert(pix.All(v => (v >> 16 & 255) <= (v >> 24 & 255)), what + ": pré-multiplicado");
                for (int i = 0; i < 3; i++) { var at = Crosshair.SamplePoint(q, i); Assert(pix[(side / 2 + at.Y) * side + side / 2 + at.X] == 0, what + ": fora da amostra"); }
            }
        var sharp = Crosshair.Render(new Profile { MiraEstilo = CrosshairStyle.Cruz, MiraT = true }, 96, 96);
        Assert(sharp.All(v => v == 0 || v == unchecked((int)0xFF000000) || v == unchecked((int)0xFFFF0000)), "cruz sem borrão: só vermelho puro e contorno");
        Assert(sharp.Take(96 * 46).All(v => v == 0) && sharp.Skip(96 * 52).Any(v => v != 0), "estilo T tira só o braço de cima");
        var shared = new Profile { Nome = "Fica", MiraDx = 9 };
        Assert(shared.UseCrosshair(" MIRA1-1-12-3-2-0-1-1-80-00FF7F ") && shared.MiraCodigo == "MIRA1-1-12-3-2-0-1-1-80-00FF7F" && shared.MiraDx == 9 && shared.Nome == "Fica", "código de mira vai e volta");
        string kept = shared.MiraCodigo;
        foreach (var code in new[] { null, "", "MIRA1", "MIRA1-a-1-1-1-1-1-1-80-00FF7F", "MIRA1-1-12-3-2-0-1-1-80-00FF7F-9" }) Assert(!shared.UseCrosshair(code) && shared.MiraCodigo == kept, "código ruim não muda nada");
        Assert(shared.UseCrosshair("MIRA1-9-999-999-999-999-1-0-1-FFFFFF") && shared.MiraCodigo == "MIRA1-0-30-20-6-3-1-0-30-FFFFFF", "código absurdo é limitado");

        var only = Files.FromJson<AimSettings>("{\"MiraNaTela\":\"Num *\",\"AjustarMira\":\"Num -\",\"Iniciar\":\"F6\",\"Gravar\":\"F9\"}").Normalize();
        Assert(only.ProgramaDoJogo == "" && Foreground.Installed("") == IntPtr.Zero && Foreground.Fits("PointBlank", "", "pointblank.exe", ""), "ajuste antigo não escolhe jogo instalado; nome com .exe vale");
        Assert(only.ForCrosshair("Num *") && only.ForCrosshair("Num -") && !only.ForCrosshair("F6") && !only.ForCrosshair("F9"), "no jogo instalado só valem as teclas da mira");

        var eat = typeof(Input).GetMethod("Eat", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        Func<Keys, bool, bool> arrow = (k, d) => (bool)eat.Invoke(null, new object[] { k, d });
        int seen = 0;
        Assert(!arrow(Keys.Left, true) && !arrow(Keys.Left, false), "fora do ajuste a seta passa");
        Input.Arrows = k => seen++;
        Assert(arrow(Keys.Up, true) && arrow(Keys.Up, true) && !arrow(Keys.A, true) && seen == 2, "no ajuste a seta é engolida, com repetição");
        Input.Arrows = null;
        Assert(arrow(Keys.Up, true) && seen == 2 && arrow(Keys.Up, false) && !arrow(Keys.Up, true), "sair com a seta apertada não a deixa presa no jogo");

        var store = new ProfileStore(Path.Combine(dir, "profiles-mira"));
        store.Save(new Profile { Nome = "L", MiraLigada = true, MiraDx = 12, MiraDy = -4, MiraCor = Color.FromArgb(1, 2, 3), MiraOpacidade = 5, MiraBraco = 99 });
        var q2 = store.Load("L");
        Assert(q2.MiraLigada && q2.MiraDx == 12 && q2.MiraDy == -4 && q2.MiraCorHex == "#010203" && q2.MiraOpacidade == 30 && q2.MiraBraco == 30, "mira salva e saneada no perfil");
        File.WriteAllText(Path.Combine(dir, "profiles-mira", "Antigo.json"), "{\"Nome\":\"Antigo\"}");
        var old = store.Load("Antigo");
        Assert(!old.MiraLigada && old.MiraBraco == 7 && old.MiraVao == 4 && old.MiraEspessura == 1 && old.MiraOpacidade == 100 && old.MiraCorHex == "#FF0000", "perfil antigo abre com a mira desligada e no padrão");
        var s = new AimSettings { Calibrar = "F10", Pausar = "F7" };
        s.CrosshairKeys(new[] { "F6" });
        Assert(s.MiraNaTela == "F10" && s.AjustarMira == "F11" && s.Calibrar == "Ctrl+F10", "ajustes antigos: F10 vira a mira na tela");
        s = new AimSettings { Calibrar = "F9" }; s.CrosshairKeys(new[] { "F10", "F11", "Ctrl+F11" });
        Assert(s.MiraNaTela == "Ctrl+F10" && s.AjustarMira == Config.None && s.Calibrar == "F9", "atalhos da mira desviam das macros");
        Donation(dir);
        Assert(Foreground.Contains("Meu JOGO".ToCharArray(), 8, "jogo") && !Foreground.Contains("Meu JOGO".ToCharArray(), 7, "jogo") && Foreground.Contains(new char[0], 0, ""), "título contém");
    }

    // aviso no jogo: nada na tela até algo mudar, e some sozinho
    static void Notices(string dir)
    {
        const string play = "Mouse lateral 1", next = "Mouse lateral 2", notices = "Mouse meio", record = "Mouse direito"; // botões não viram atalho do Windows
        Directory.CreateDirectory(dir); string settings = Path.Combine(dir, "mira.json");
        File.WriteAllText(settings, Files.ToJson(new AimSettings { Iniciar = play, TrocarPerfil = next, AlternarHud = notices, Gravar = record }.Normalize()));
        var window = Armed.OwnWindow; bool own = false; Armed.OwnWindow = () => own;
        var host = new MacroHost(Path.Combine(dir, "config.xml")); var aim = host.Aim;
        try
        {
            string problem = null; aim.Ready = () => false; aim.OwnArea = () => true;
            aim.Player.Window = () => problem; aim.Player.Locked = () => true; aim.Player.Move = (x, y) => { }; aim.Player.Key = (k, d) => { };
            Action<int> pump = ms => { var until = DateTime.Now.AddMilliseconds(ms); do { Application.DoEvents(); Thread.Sleep(10); } while (DateTime.Now < until); };
            Action<string> press = k => { aim.Pressed(new[] { k }); pump(250); };
            Action<string, string> says = (part, what) => Assert(part == null ? aim.Notice == null : (aim.Notice ?? "").Contains(part), what + ": " + aim.Notice);
            pump(300); says(null, "nada na tela enquanto está tudo normal");

            press(play); says("não começou: " + T.NoMovement, "diz por que o perfil não começou");
            aim.Current.Modo = PlayMode.Automatico; aim.Current.Disparo = FireMode.Cadencia;
            press(play); says("iniciado", "perfil iniciado pela tecla"); Assert(aim.Player.Busy, "perfil tocando");
            pump(2600); says(null, "o aviso some com o perfil ainda tocando");
            problem = "sem foco"; pump(200); says(null, "pausa automática não vira aviso");
            press(play); says("parado", "perfil parado pela tecla"); Assert(!aim.Notice.Contains("sem foco"), "parar não repete motivo velho"); problem = null;
            press(next); says("em uso", "perfil trocado"); press(record); says(T.RecordingOn, "gravação começou"); press(record); Assert(aim.Notice != null && aim.Notice != T.RecordingOn, "gravação terminou");

            var m = host.Add(Config.Sequence); host.Set(m, "Nome", "Teste"); host.Set(m, "Modo", Config.Toggle);
            host.Switch(m, true); says("não ligou", "macro recusada diz o motivo");
            host.Set(m, "Ligar", "Num 5"); host.Switch(m, true); says("“Teste” ligada", "macro ligada"); host.Switch(m, false); says("“Teste” desligada", "macro desligada");
            host.Settings["Atalho2"] = "Num 9"; Input.Set(Keys.NumPad9, true); host.Poll(); Input.Set(Keys.NumPad9, false); says("Conjunto 2 em uso", "conjunto trocado");

            press(notices); says(T.NoticeIs(false), "a tecla confirma que desligou"); Assert(!Files.FromJson<AimSettings>(File.ReadAllText(settings)).HudVisivel, "a escolha fica gravada no mesmo campo");
            pump(2600); host.Switch(m, true); says(null, "desligado: mudança normal não aparece"); host.Set(m, "Ligar", Config.None); host.Switch(m, true); says("não ligou", "desligado: recusa aparece");
            press(notices); says(T.NoticeIs(true), "a tecla confirma que ligou"); own = true; pump(2600); host.Switch(m, true); own = false; says(null, "com a janela em uso não há aviso");
        }
        finally { host.Shutdown(); Input.Replace = null; Armed.Sources.Clear(); Armed.OwnWindow = window; }
    }

    static void Shots()
    {
        // dedo e Windows separados, como na vida real: soltar o dedo solta no Windows; injetar só mexe no Windows
        var gate = new object();
        bool fingerL = false, fingerR = false, sysL = false, sysR = false;
        string problem = null;
        var log = new List<string>(); var times = new List<double>();
        var c = new ShotCycle { Problem = () => problem, Physical = k => k == Keys.LButton ? fingerL : fingerR, Logical = k => k == Keys.LButton ? sysL : sysR };
        c.Send = (k, d) => { lock (gate) { if (k == Keys.LButton) sysL = d; if (k == Keys.RButton) sysR = d; log.Add(k + (d ? "+" : "-")); times.Add(Clock.Now); } };
        Action<bool> left = d => { lock (gate) { fingerL = sysL = d; } if (d) c.Fire(); };
        Action<bool> right = d => { lock (gate) fingerR = sysR = d; };
        Func<string> took = () => { lock (gate) { var text = string.Join(" ", log); log.Clear(); times.Clear(); return text; } };
        Action rest = () => { Thread.Sleep(20); for (int i = 0; i < 400 && c.Running; i++) Thread.Sleep(5); };
        const string swap = "D3+ D3- D1+ D1-", aim = " RButton- RButton+";
        c.Current = new ShotCycle.Settings { Hold = 30, T1 = 10, T3 = 40, T5 = 60, Cycle = 300, Rescope = true };

        right(true); left(true); Thread.Sleep(10); left(false); rest();
        Assert(took() == "", "ciclo desligado não faz nada");
        c.On = true; right(false); left(true); left(false); rest();
        Assert(took() == "", "sem mira aberta, só o clique da pessoa");

        right(true); Thread.Sleep(50);
        double p95 = 0;
        for (int i = 0; i < 20; i++)
        {
            double t = Clock.Now; left(true); Thread.Sleep(10); left(false); rest();
            double knife = times.Count > 0 ? times[0] - t : 0;
            var got = took();
            Assert(got == swap + aim, "acionamento " + (i + 1) + ": um tiro, troca e mira: " + got);
            Assert(knife >= 69.9 && knife < 85, "piso de 70 ms entre o tiro e a faca: " + knife);
            Assert(sysR && !sysL, "termina com a mira aberta e o esquerdo solto");
            p95 = Math.Max(p95, c.Stats.Percentile(0.95));
            Thread.Sleep(20);
        }
        Console.WriteLine("ciclo de disparo: 20 acionamentos, pior jitter p95 " + p95.ToString("0.00") + " ms");
        Assert(p95 < 2, "ciclo: jitter p95 abaixo de 2 ms");

        for (int i = 0; i < 10; i++) // solta o direito em pontos diferentes, inclusive no meio da re-mira
        {
            right(true); left(true); Thread.Sleep(10); left(false); Thread.Sleep(15 + i * 22); right(false); rest();
            var got = took(); Assert(!sysR && got.StartsWith(swap), "soltar o direito no meio não o deixa preso: " + got);
            Thread.Sleep(20);
        }

        right(true); left(true); Thread.Sleep(750); left(false); rest();
        var many = took(); int shots = many.Split(' ').Count(k => k == "LButton+");
        Assert(shots == 2 && many.StartsWith("LButton- " + swap) && c.Cycles > 30 && !sysL, "segurar repete a cada ciclo: " + many);

        Thread.Sleep(50); left(true); Thread.Sleep(10); left(false); Thread.Sleep(68); problem = "sem foco"; rest();
        Assert(took() == "D3+ D3-" && c.Reason == "sem foco", "trocar de janela no meio solta a tecla e para");
        left(true); left(false); rest(); Assert(took() == "", "fora do jogo não injeta"); problem = null;

        Thread.Sleep(50); left(true); Thread.Sleep(10); left(false); Thread.Sleep(68); c.On = false;
        Assert(took() == "D3+ D3-" && !c.Running, "pânico no meio solta a tecla");
        c.On = true; c.Current.Rescope = false; Thread.Sleep(50); left(true); Thread.Sleep(10); left(false); rest();
        Assert(took() == swap && sysR, "re-mira desligada não toca no botão direito");
        Thread.Sleep(50); left(true); left(false); left(true); left(false); rest(); Assert(took() == swap, "dois gatilhos em menos de 40 ms contam um");
        // tempos novos com o ciclo rodando: valem no ciclo seguinte
        Thread.Sleep(50); left(true); Thread.Sleep(20); c.Current = new ShotCycle.Settings { Hold = 30, T1 = 70, T3 = 40, T5 = 60, Cycle = 300, SlotA = 3, SlotB = 2 }; Thread.Sleep(480); left(false); rest();
        var mixed = took(); Assert(mixed == "LButton- " + swap + " LButton+ LButton- " + swap.Replace("D1", "D2") && !sysL, "ciclo ajustado em movimento: " + mixed);
        c.On = false;

        var p = new Profile { CicloT3 = 0 }; p.CicloClasses[0] = new ShotTimes { T1 = 5, T5 = 0, Ciclo = 1 }; p.CicloClasses.RemoveAt(2); p.Normalize();
        Assert(p.CicloT1 == 70 && p.CicloT5 == 50 && p.CicloMs >= 70 + p.CicloT3 + 50 + 40 && p.CicloClasses.Count == 3 && !p.CicloRemira, "tempos adulterados são limitados");
        p.CicloClasse = ShotClass.SemiAutomatica; p.CicloT1 = 80;
        var back = Files.FromJson<Profile>(Files.ToJson(p)).Normalize();
        Assert(back.CicloT1 == 80 && back.CicloClasses[0].T1 == 70 && back.CicloClasses.Count == 3, "cada classe guarda os seus tempos");
        var s = new AimSettings { Pausar = "F4" }; s.CycleKeys(new[] { "F1", "F5", "Ctrl+F5" });
        Assert(s.Classe1 == "Ctrl+F1" && s.Classe2 == "F2" && s.CicloRemira == "Ctrl+F4" && s.CicloLigar == Config.None && s.OnlyInGame("F2"), "atalhos do ciclo desviam dos usados");
    }

    // tipos que o motor aceita e a semente não usa mais: ficam só aqui, para continuarem testados
    static string Extra(string id, string kind, string cls, string weapon, string par)
    {
        return "{\"schema\":1,\"id\":\"" + id + "\",\"version\":\"1.0.0\",\"name\":\"" + id + "\",\"kind\":\"" + kind + "\",\"class\":\"" + cls + "\",\"weapons\":[\"" + weapon + "\"],\"requiresCalibration\":true,\"hotkeyHint\":\"F6\",\"mechanism\":\"x\",\"notes\":\"x\",\"minEngine\":\"2.4.0\",\"gameBuild\":\"x\",\"verifiedAt\":\"2026-12-20\",\"author\":\"x\",\"license\":\"CC0-1.0\",\"changelog\":[],\"params\":" + par + "}";
    }

    const int Models = 35, Extras = 4;
    static readonly int Native_ = Models + System.Text.RegularExpressions.Regex.Matches(Catalog.EmbeddedSeed(), "\"kind\":\"macro\"").Count;

    static string TestSeed()
    {
        Func<int, int, Func<int, int>, string> steps = (n, gap, dy) => string.Join(",", Enumerable.Range(0, n).Select(i => "[" + i * gap + "," + (i % 2) + "," + dy(i) + "]"));
        var all = new[] {
            Extra("recoil-ar-ak", "recoil", "ar", "AK-47", "{\"hold\":30,\"gap\":105,\"shots\":30,\"tick\":7,\"amplitude\":1.0,\"steps\":[" + steps(30, 105, i => 3 + i / 6) + "]}"),
            Extra("recoil-smg-tight", "recoil", "smg", "UZI", "{\"hold\":28,\"gap\":90,\"shots\":18,\"tick\":7,\"amplitude\":0.7,\"steps\":[" + steps(18, 90, i => 4) + "]}"),
            Extra("rapid-fire-pistol", "burst", "pistol", "Beretta", "{\"shots\":6,\"hold\":30,\"gap\":65,\"intraGap\":90,\"cycle\":700}"),
            Extra("tres-passos", "recoil", "mg", "M60", "{\"hold\":30,\"gap\":100,\"shots\":3,\"tick\":10,\"amplitude\":1.0,\"steps\":[[0,0,3],[120,1,2],[240,5,0]]}") };
        return Catalog.EmbeddedSeed().TrimEnd().Replace("\n]}", ",\n" + string.Join(",", all) + "]}");
    }

    internal static string Item(string id, string version, Action<Dictionary<string, object>> change)
    {
        var file = (Dictionary<string, object>)Files.FromJson<object>(TestSeed());
        var e = ((System.Collections.IList)file["entries"]).Cast<Dictionary<string, object>>().First(x => (string)x["id"] == id);
        e["version"] = version;
        if (change != null) change(e);
        return Files.ToJson(e);
    }

    internal static string Pack(string date, params string[] entries) { return "{\"schema\":1,\"generatedAt\":\"" + date + "\",\"channel\":\"x\",\"entries\":[" + string.Join(",", entries) + "]}"; }

    // gerados pela 1.5.0, um por tipo
    static readonly string[] OldSeals = { "k2|19bce59446257aaf39230b01e6a62f62fc8fec7cd809827903f3c2cbd7f8a496",
        "quick-scope-cheytac|8fcab0f5f2f689f455a690408c1ebd4a58ce7f1c394583fd5a53b34c7ee18a6e",
        "bolt-cancel|5b67f3e06eebec351bfe82545ebdd11ac9c481601f611b1063fa51af3f4cefe9",
        "pump-double-12|ce825ba95a3bda724ba7f645a1ca044ee3590a388310b717e4249eb4be638788",
        "mg-tap|23de71df67a0fa01238ca234898f1baa6b223f6efa9f101cd41d52c0a44171b1",
        "fast-melee|a8a64b0ba99224bc0e677d672a203ac8eba92b889cb6c1b8103e8b84518ed10f",
        "reload-cancel|726e58440c4545b495ef9bf0d6494bb05d9ded1bbf5b6f313d6c212ecc33e1fc",
        "bunny-hop|b6f9df57172adf7a3f6091a86d41a7081f5f1172bbc8c35e11a4d497b429c480",
        "drop-shot|a3f608f27dcc7b9c1c9c87e3f9921c7f5eba0dbf07707da6118f050c6e5387f4",
        "crosshair-x-sniper|5d5ea650b9b0909076f424d43865850752145ecf102a833dc4f318737c695727" };

    static string WhySure(Script s, string sure)
    {
        var raw = Files.FromJson<Dictionary<string, object>>(Files.ToJson(s.Raw)); raw["confidence"] = sure;
        var errors = new List<string>(); Catalog.Read(raw, false, errors); return string.Join(" / ", errors);
    }

    static void CatalogRules(string dir)
    {
        var problems = new List<string>(); DateTime when;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var all = Catalog.Parse(Catalog.EmbeddedSeed(), false, problems, out when);
        double first = clock.Elapsed.TotalMilliseconds; clock.Restart(); Catalog.Parse(Catalog.EmbeddedSeed(), false, problems, out when); double again = clock.Elapsed.TotalMilliseconds; clock.Restart();
        for (int i = 0; i < 20; i++) foreach (var s in all) CatalogDesk.Score(s, "colar valores");
        Console.WriteLine("catálogo: " + all.Count + " itens, primeira leitura " + first.ToString("0.0") + " ms, seguinte " + again.ToString("0.0") + " ms, uma busca " + (clock.Elapsed.TotalMilliseconds / 20).ToString("0.00") + " ms");
        Assert(all.Count == Native_ && problems.Count == 0 && all.All(s => s.Confidence != null), "itens nativos válidos: " + all.Count + string.Join(" / ", problems));
        var macros = all.Where(s => s.Macro != null).ToList(); all = all.Where(s => s.Macro == null).ToList();
        Assert(all.Count == Models && all.All(s => s.MinEngine == new Version(2, 6, 0)) && Catalog.Hash(string.Join("\n", all.OrderBy(s => s.Id, StringComparer.Ordinal).Select(s => Catalog.Canonical(s.Raw)))) == OldItems, "os 35 modelos continuam iguais, campo por campo");
        ReadyMacros(macros);
        foreach (var family in new[] { "ar", "smg", "pistol", "mg", "sniper", "shotgun" }) Assert(all.Any(s => s.Id == "generic-" + family && s.Class == family), "reserva da classe " + family);
        // cada modelo se explica, sem campo por preencher, e tem nome só dele (o clique na lista procura pelo nome)
        foreach (var s in all)
        {
            string told = T.ScriptShort(s) + string.Join(";", T.ScriptSteps(s)) + T.ScriptWhen(s) + T.ScriptNot(s);
            Assert(T.ScriptName(s) != s.Name && T.ScriptSteps(s).Length > 1 && T.ScriptWhen(s) != "" && T.ScriptNot(s) != "" && !told.Contains("#"), s.Id + ": explicação completa: " + told);
        }
        Assert(all.Select(s => T.ScriptName(s)).Distinct().Count() == Models && T.ScriptSteps(all.First(s => s.Id == "k2"))[1].Contains("88 ms") && T.ScriptSteps(all.First(s => s.Id == "rb-454"))[1].Contains("pistola {2}"), "nomes sem repetição; os passos usam os números do item");
        foreach (var find in new[] { "quickscope|quick-scope-l115a1", "quick scope|generic-sniper", "ferrolho|bolt-cancel", "drop shot|drop-shot", "point blank|aug-a3", "cancelamento|pump-cancel-12", "awp|quick-scope-l115a1" })
            Assert(CatalogDesk.Score(all.First(s => s.Id == find.Split('|')[1]), find.Split('|')[0]) > 0, "busca acha " + find);
        Assert(CatalogDesk.Score(all.First(s => s.Id == "k2"), "recuo") == 0, "o que o modelo não faz não conta na busca");
        // jogo: opcional, dentro de gameBuild, que as versões anteriores já aceitavam
        Assert(all.Where(s => s.Game == "").Select(s => s.Id).OrderBy(x => x).SequenceEqual(new[] { "bunny-hop", "crosshair-x-sniper", "drop-shot", "fast-melee", "generic-ar", "generic-mg", "generic-pistol", "generic-shotgun", "generic-smg", "generic-sniper", "reload-cancel" }) && all.All(s => s.Game == "" || s.Game == "Point Blank"), "jogo de cada modelo");
        foreach (var x in new[] { "2026-12|", ": 1|", "Outro Jogo: 1.2|Outro Jogo", "a:b|" })
        {
            var made = Catalog.Read(Files.FromJson<object>(Item("k2", "1.0.0", e => e["gameBuild"] = x.Split('|')[0])), false, problems);
            Assert(made != null && made.Game == x.Split('|')[1] && T.GameRules(made.Game).Contains("proíbem"), "jogo em gameBuild: " + x);
        }
        // selo de um perfil ligado na 1.5.0: nome e jogo novos não podem marcar como alterado
        foreach (var x in OldSeals) Assert(Catalog.Build(all.First(s => s.Id == x.Split('|')[0]), null).Selo == x.Split('|')[1], x + ": selo igual ao da 1.5.0");
        Assert(WhySure(all.First(s => s.Id == "k2"), "talvez").Contains("confidence"), "confiança só aceita os três graus");
        foreach (var s in all.Where(s => s.Kind == "cadence"))
            Assert(s.NeedsCalibration && s.N("hold") == 10 && s.N("trimDy") == 0 && s.N("interval") == new Dictionary<string, int> { { "ar", 88 }, { "smg", 58 }, { "pistol", 135 }, { "mg", 95 } }[s.Class], s.Id + ": valores de partida");
        Assert(Catalog.Parse(TestSeed(), false, problems, out when).Count == Native_ + Extras && problems.Count == 0, "itens só de teste válidos: " + string.Join(" / ", problems));
        Func<string, Action<Dictionary<string, object>>, string> why = (id, change) =>
        {
            var errors = new List<string>();
            Catalog.Read(Files.FromJson<object>(Item(id, "1.0.0", change)), false, errors);
            return string.Join(" / ", errors);
        };
        Func<Dictionary<string, object>, Dictionary<string, object>> par = e => (Dictionary<string, object>)e["params"];
        Assert(why("bolt-cancel", e => par(e)["t1"] = 70) == "" && why("bolt-cancel", e => par(e)["t1"] = 69).Contains("t1"), "t1: 70 passa, 69 não");
        Assert(why("bolt-cancel", e => par(e)["virus"] = 1).Contains("virus") && why("bolt-cancel", e => e["exe"] = "x").Contains("exe"), "campo desconhecido é recusado pelo nome");
        Func<int, int, object, Action<Dictionary<string, object>>> step = (i, j, v) => e => ((System.Collections.IList)((System.Collections.IList)par(e)["steps"])[i])[j] = v;
        string a = why("recoil-ar-ak", step(2, 0, 4)), b = why("recoil-ar-ak", step(0, 0, 1)), c = why("recoil-ar-ak", step(3, 2, -1));
        Assert(a.Contains("crescer") && b.Contains("primeiro tempo") && c.Contains("dy") && a != b && b != c, "três erros distintos nos passos: " + a + b + c);
        Assert(why("recoil-ar-ak", e => par(e)["tick"] = 6).Contains("tick") && why("recoil-ar-ak", e => par(e)["tick"] = 17).Contains("tick") && why("recoil-ar-ak", e => par(e)["tick"] = 16) == "", "tick de 7 a 16");
        Assert(why("tres-passos", step(1, 0, 5)).Contains("um tick") && why("tres-passos", step(2, 0, 300)).Contains("último tiro"), "t espaçado e dentro do tempo dos tiros");
        foreach (var x in new[] { "interval|40|250", "hold|8|25", "trimDy|-6|6", "jitterPct|0|15" })
        {
            var q = x.Split('|'); int lo = int.Parse(q[1]), hi = int.Parse(q[2]);
            Assert(why("k2", e => par(e)[q[0]] = lo) == "" && why("k2", e => par(e)[q[0]] = hi) == "" && why("k2", e => par(e)[q[0]] = lo - 1).StartsWith(q[0]) && why("k2", e => par(e)[q[0]] = hi + 1).StartsWith(q[0]), "cadência: faixa de " + q[0]);
        }
        Assert(why("k2", e => { par(e).Remove("trimDy"); par(e).Remove("jitterPct"); }) == "" && why("k2", e => par(e).Remove("hold")).Contains("hold") && why("rapid-fire-pistol", e => par(e)["hold"] = 14).Contains("hold"), "cadência: dois campos opcionais; hold dos outros tipos não mudou");
        var star = new System.Collections.ArrayList { "*" };
        Assert(why("recoil-ar-ak", e => e["weapons"] = star).Contains("*") && why("drop-shot", null) == "", "curinga só em class any");
        Assert(why("recoil-ar-ak", e => par(e)["amplitude"] = "1").Contains("amplitude") && why("drop-shot", e => ((Dictionary<string, object>)((System.Collections.IList)par(e)["keys"])[0])["k"] = "Esc").Contains("Esc"), "tipo errado e Esc são recusados");
        Assert(why("generic-sniper", e => e["class"] = "ar").Contains("sniper") && why("generic-sniper", e => e["id"] = "../x").Contains("id"), "rescore só em sniper; id não vira caminho");
        foreach (var junk in new[] { "", "null", "[]", "{", "{\"schema\":2}", "{\"schema\":1,\"generatedAt\":\"2026-01-01\",\"entries\":{}}" })
        {
            bool refused = false;
            try { Catalog.Parse(junk, true, problems, out when); } catch (InvalidDataException) { refused = true; }
            Assert(refused, "catálogo ilegível é recusado: " + junk);
        }
        var odd = Catalog.Parse(Pack("2026-01-01", "null", "3", "{}", "{\"id\":5}", Item("drop-shot", "1.0.0", null)), false, problems, out when);
        Assert(odd.Count == 1, "item inválido some, o resto continua");

        // hash: um caractere trocado derruba só o item
        string sealedText = Catalog.Seal(Pack("2026-01-01", Item("drop-shot", "2.0.0", null), Item("bunny-hop", "2.0.0", null)));
        problems.Clear();
        Assert(Catalog.Parse(sealedText, true, problems, out when).Count == 2, "selado passa");
        Assert(Catalog.Parse(sealedText.Replace("620", "621"), true, problems, out when).Single().Id == "drop-shot" && problems.Single().Contains("sha256"), "alterado depois de selar é recusado");
        Assert(Catalog.Parse(Pack("2026-01-01", Item("drop-shot", "2.0.0", null)), true, problems, out when).Count == 0, "de fora sem hash é recusado");
        var path = Path.Combine(dir, "meu.json"); File.WriteAllText(path, Pack("2026-01-01", Item("drop-shot", "2.0.0", null)));
        var console = Console.Out; Console.SetOut(TextWriter.Null);
        try { Assert(Catalog.Command("--catalogo-validar", path) == 1 && Catalog.Command("--catalogo-selar", path) == 0 && Catalog.Command("--catalogo-validar", path) == 0, "comandos de quem publica"); }
        finally { Console.SetOut(console); }
    }

    const string OldItems = "3375094006531d5de3c03be5212f52eb5dc1f67a574f52f8037964dbf681a303";

    // macros prontas: cada uma pode ligar assim que tiver tecla, se explica, e o leitor recusa o que não estiver no formato
    static void ReadyMacros(List<Script> macros)
    {
        foreach (var s in macros)
        {
            var row = s.Macro.AddTo(Config.Create(), s.Name); string missing = MacroHost.Missing(row);
            Assert(missing == null || missing == T.NeedsShortcut, s.Id + ": " + missing);
            Assert(s.MinEngine == Catalog.MacroEngine && s.Game != "" && s.Mechanism != "" && s.About.When != "" && s.About.Not != "" && s.About.Needs != "" && s.About.Sources.Count > 0, s.Id + ": diz para que serve, limites e fontes");
            Assert(T.ScriptSteps(s).Length > 0 && T.MacroUse(s.Macro, s.Macro.Ligar).Count > 0 && Catalog.Timeline(s).Count > 1, s.Id + ": passos legíveis");
            Assert(Catalog.Leaves(s.Macro).Count == 0 || s.Macro.Modo == Config.Toggle && T.MacroUse(s.Macro, "F6").Last().Contains(T.StopAll), s.Id + ": solta tudo o que aperta, ou é trava que diz como soltar");
        }
        Assert(macros.Select(s => s.Name + s.Game).Distinct().Count() == macros.Count, "macros prontas sem nome repetido no mesmo programa");

        Func<Action<Dictionary<string, object>>, string> why = change =>
        {
            var raw = (Dictionary<string, object>)Files.FromJson<object>(Ready); if (change != null) change(raw);
            var errors = new List<string>(); var s = Catalog.Read(Files.FromJson<object>(Files.ToJson(raw)), false, errors);
            return s == null ? string.Join(" / ", errors) : "";
        };
        Func<Dictionary<string, object>, string, Dictionary<string, object>> sub = (e, k) => (Dictionary<string, object>)e[k];
        Func<Dictionary<string, object>, int, Dictionary<string, object>> step = (e, i) => (Dictionary<string, object>)((System.Collections.IList)sub(e, "params")["Passos"])[i];
        Assert(why(null) == "", "macro de exemplo passa: " + why(null));
        Assert(why(e => sub(e, "params")["Desligar"] = "F7").Contains("Desligar") && why(e => step(e, 0)["exe"] = "x").Contains("exe") && why(e => sub(e, "about")["html"] = "x").Contains("html"), "campo desconhecido é recusado em params, passo e about");
        Assert(why(e => step(e, 0)["Tecla"] = "Esc").Contains("Esc") && why(e => step(e, 0)["Esperar"] = "10").Contains("Esperar") && why(e => step(e, 0)["Esperar"] = MacroModel.MaxMs + 1).Contains("faixa") && why(e => sub(e, "params")["Vezes"] = 0).Contains("repetições") && why(e => sub(e, "params")["Passos"] = new object[0]).Contains("vazio"), "tecla, tipo, faixa e passos conferidos");
        Action<Dictionary<string, object>> stuck = e => sub(e, "params")["Passos"] = new[] { step(e, 0) };
        Assert(why(stuck).Contains("apertada") && why(e => { stuck(e); sub(e, "params")["Modo"] = Config.Toggle; }) == "", "tecla que fica apertada só em Liga/desliga");
        Assert(why(e => e["minEngine"] = "2.6.0").Contains("2.7.0") && why(e => e.Remove("about")).Contains("about") && why(e => e["gameBuild"] = "x").Contains("gameBuild") && why(e => e["name"] = new string('a', 61)).Contains("nome"), "versão, descrição, alvo e nome obrigatórios");
        foreach (var bad in new[] { "http://a.com", "file:///c:/x.exe", "https://a@b.com/", "javascript:alert(1)", "calc.exe", "" })
            Assert(why(e => ((Dictionary<string, object>)((System.Collections.IList)sub(e, "about")["sources"])[0])["url"] = bad).Contains("https"), "endereço recusado: " + bad);
        Assert(why(e => sub(e, "about")["sources"] = new object[0]).Contains("fontes") && why(e => sub(sub(e, "about"), "rule")["verdict"] = "proibido").Contains("proibido"), "sem fonte ou com macro proibida não entra");
        Assert(why(e => sub(sub(e, "about"), "rule")["verdict"] = "sem regra encontrada").Contains("jogo online") && why(e => { sub(sub(e, "about"), "rule")["verdict"] = "sem regra encontrada"; sub(e, "about")["online"] = false; }) == "" && why(e => sub(e, "about").Remove("rule")).Contains("jogo online"), "jogo online só com regra que permita");
        Assert(macros.Where(s => Catalog.Types(s.Macro)).Any(s => s.Id == "poe-refugio") && !Catalog.Types(macros.First(s => s.Id == "terraria-pocoes").Macro), "sabe quais digitam texto");
        Console.WriteLine("digitam texto: " + string.Join(", ", macros.Where(s => Catalog.Types(s.Macro)).Select(s => s.Id)));
        var made = Catalog.Read(Files.FromJson<object>(Ready), false, new List<string>());
        Assert(made.Macro.Nome == "Exemplo" && T.ScriptSteps(made).SequenceEqual(new[] { "Aperta {Ctrl} + {Shift} + {V} e espera 200 ms.", "Aperta {Enter}." }) && made.Game == "Jogo X" && CatalogDesk.Score(made, "jogo x") > 0, "macro pronta lida: " + string.Join(" ", T.ScriptSteps(made)));
        var k2 = (Dictionary<string, object>)Files.FromJson<object>(Item("k2", "1.0.0", null)); k2["about"] = new Dictionary<string, object>(); var said = new List<string>(); Catalog.Read(k2, false, said);
        Assert(said.Count > 0 && said[0].Contains("about"), "about só em macro pronta");
    }

    internal const string Ready = "{\"schema\":1,\"id\":\"exemplo\",\"version\":\"1.0.0\",\"name\":\"Exemplo\",\"kind\":\"macro\",\"class\":\"any\",\"weapons\":[\"*\"],\"requiresCalibration\":false,\"confidence\":\"confirmado\",\"hotkeyHint\":\"F6\",\"mechanism\":\"Cola e confirma.\",\"notes\":\"\",\"minEngine\":\"2.7.0\",\"gameBuild\":\"Jogo X: 1.0\",\"verifiedAt\":\"2026-12-28\",\"author\":\"x\",\"license\":\"CC0-1.0\",\"changelog\":[],"
        + "\"params\":{\"Tipo\":\"passos\",\"Ligar\":\"Ctrl+Num 7\",\"Modo\":\"Uma vez\",\"Passos\":[{\"Tecla\":\"Ctrl\",\"Acao\":\"Pressionar\",\"Esperar\":20},{\"Tecla\":\"Shift\",\"Acao\":\"Pressionar\",\"Esperar\":20},{\"Tecla\":\"V\",\"Acao\":\"Clicar\",\"Esperar\":20},{\"Tecla\":\"Shift\",\"Acao\":\"Soltar\",\"Esperar\":20},{\"Tecla\":\"Ctrl\",\"Acao\":\"Soltar\",\"Esperar\":200},{\"Tecla\":\"Enter\",\"Acao\":\"Clicar\",\"Esperar\":0}]},"
        + "\"about\":{\"for\":\"game\",\"online\":true,\"when\":\"x\",\"not\":\"x\",\"needs\":\"x\",\"untested\":\"x\",\"process\":\"\",\"rule\":{\"verdict\":\"permitido\",\"text\":\"x\",\"url\":\"https://exemplo.com/regra\",\"read\":\"2026-12-28\"},\"sources\":[{\"url\":\"https://exemplo.com/a\",\"proves\":\"x\",\"read\":\"2026-12-28\"}]}}";

    static void CatalogSync(string dir)
    {
        int port; { var t = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); t.Start(); port = ((System.Net.IPEndPoint)t.LocalEndpoint).Port; t.Stop(); }
        string url = "http://localhost:" + port + "/", body = "", tag = "\"a\""; int hits = 0, code = 200; string asked = null;
        using (var server = new System.Net.HttpListener())
        {
            server.Prefixes.Add(url); server.Start();
            new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        var x = server.GetContext(); hits++; asked = x.Request.Headers["If-None-Match"];
                        x.Response.StatusCode = code == 200 && asked == tag ? 304 : code;
                        if (x.Response.StatusCode == 200) { x.Response.Headers["ETag"] = tag; var data = System.Text.Encoding.UTF8.GetBytes(body); x.Response.OutputStream.Write(data, 0, data.Length); }
                        x.Response.Close();
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true }.Start();

            var folder = Path.Combine(dir, "catalogo");
            var c = new Catalog(folder, TestSeed()) { Waits = new[] { 1, 1, 1 } };
            c.Sync(); Assert(hits == 0 && c.Items().Count == Native_ + Extras, "sem endereço: zero requisições e só os nativos");
            c.State.Url = "http://exemplo.com/x.json"; Assert(c.Sync().Contains("https"), "http de fora é recusado");
            c.State.Url = url;
            body = Catalog.Seal(Pack("2026-02-02", Item("drop-shot", "1.1.0", null), Item("bunny-hop", "1.0.0", null), Item("drop-shot", "3.0.0", e => { e["id"] = "futuro"; e["minEngine"] = "9.0.0"; })));
            string said = c.Sync();
            Assert(c.Items().Count == Native_ + Extras + 1 && c.Find("drop-shot").Version.Minor == 1 && c.Find("drop-shot").Remote && !c.Find("bunny-hop").Remote, "remoto mais novo vence, nativo fica: " + said);
            Assert(c.Previous("drop-shot", new Version(1, 1, 0)).Version.Minor == 0 && !c.Find("futuro").Compatible, "a versão nativa continua para voltar; motor antigo não aplica");
            hits = 0; said = c.Sync(); Assert(asked == tag && hits == 1 && c.Items().Count == Native_ + Extras + 1 && said.Contains("já estava"), "304 mantém o que havia");
            var good = File.ReadAllText(Path.Combine(folder, "remoto.json"));
            tag = "\"b\""; body = Catalog.Seal(Pack("2026-01-01", Item("drop-shot", "9.0.0", null)));
            Assert(c.Sync().Contains("mais antigo") && c.Find("drop-shot").Version.Major == 1, "manifesto mais antigo é recusado");
            foreach (var bad in new[] { "{", "<html>", new string(' ', Catalog.MaxBytes + 1) }) { body = bad; c.Sync(); }
            hits = 0; code = 500; Assert(c.Sync().Contains("Não consegui") && hits == 4, "quatro tentativas e desiste: " + hits);
            Assert(File.ReadAllText(Path.Combine(folder, "remoto.json")) == good, "falha não toca no que havia");
            c.SaveState();
            var again = new Catalog(folder, TestSeed()); Assert(again.Items().Count == Native_ + Extras + 1 && again.Fresh, "abre sem rede com o que já baixou");
            again.State.Url = ""; again.Load(); Assert(again.Items().Count == Native_ + Extras, "tirar o endereço volta só ao nativo");
            File.WriteAllText(Path.Combine(folder, "remoto.json"), "lixo"); File.WriteAllText(Path.Combine(folder, "state.json"), "{lixo");
            Assert(new Catalog(folder, TestSeed()).Items().Count == Native_ + Extras, "arquivos estragados não impedem de abrir");
            server.Stop();
        }
        var damaged = new Catalog(Path.Combine(dir, "semente"), TestSeed().Replace("\"t1\":80,\"slotA\":3,\"t3\":60", "\"t1\":69,\"slotA\":3,\"t3\":60"));
        Assert(damaged.Items().Count == Native_ + Extras - 1 && damaged.Find("fast-melee") == null, "item inválido na semente fica oculto");
    }

    // Cada item nativo vira perfil e roda no motor de verdade; só a saída é trocada por uma lista.
    static void CatalogPlay(string dir)
    {
        DateTime when; var log = new List<string>(); var at = new List<double>(); int mx = 0, my = 0;
        var store = new ProfileStore(Path.Combine(dir, "cat-perfis"));
        var all = Catalog.Parse(TestSeed(), false, new List<string>(), out when);
        Func<string, Profile> load = id => { var b = Catalog.Build(all.First(s => s.Id == id), new Profile { MiraDx = 5 }); store.Save(b); var p = store.Load(b.Nome); Assert(!Catalog.Broken(p), id + ": selo confere depois de salvar"); return p; };
        foreach (var s in all.Where(s => s.Macro == null)) { load(s.Id); Assert(s.Kind == "crosshair" ? Catalog.Timeline(s).Count == 0 : Catalog.Timeline(s).Count > 2, s.Id + ": linha do tempo"); }
        var bad = load("recoil-ar-ak"); bad.Traco[3].Y += 1; Assert(Catalog.Broken(bad), "perfil mexido fora do programa é corrompido");
        bad = load("recoil-ar-ak"); bad.MiraDx = 9; Assert(!Catalog.Broken(bad), "ajustar a mira na tela não corrompe");

        Func<string, int, string> play = (id, holdMs) =>
        {
            var p = load(id); bool finger = false; log.Clear(); at.Clear(); mx = my = 0; double begin = 0;
            var pl = new Player { Window = () => null, Locked = () => true, IsDown = k => finger, Move = (x, y) => { mx += x; my += y; }, Key = (k, d) => { log.Add(k + (d ? "+" : "-")); at.Add(Clock.Now - begin); } };
            begin = Clock.Now; pl.Start(p);
            if (p.Modo == PlayMode.Segurar) { Thread.Sleep(30); begin = Clock.Now; finger = true; }
            Thread.Sleep(holdMs); finger = false; Thread.Sleep(20);
            if (p.Modo == PlayMode.Toque) Assert(!pl.Busy, id + " termina sozinho"); else pl.Stop();
            var open = new HashSet<string>(); foreach (var x in log) if (x.EndsWith("+")) open.Add(x.TrimEnd('+')); else open.Remove(x.TrimEnd('-'));
            Assert(open.Count == 0, id + " não deixa nada preso");
            return string.Join(" ", log);
        };
        const string L = "LButton+ LButton-", swap = "D3+ D3- D1+ D1-";
        Action<string, int, string> run = (id, ms, want) => { var got = play(id, ms); Assert(got == want, id + ": " + got); };
        Func<int, string> shots = n => string.Join(" ", Enumerable.Repeat(L, n));
        run("reload-cancel", 1700, "R+ R- " + swap);
        run("fast-melee", 800, "D3+ D3- " + L + " D1+ D1-");
        run("pump-double-12", 1000, swap + " " + L + " " + swap + " " + L);
        run("drop-shot", 400, "LButton+ ControlKey+ LButton- ControlKey-");
        run("bunny-hop", 1400, "Space+ Space- Space+ Space- Space+ Space-");
        run("rapid-fire-pistol", 600, "LButton- " + shots(6));
        run("mg-tap", 700, "LButton- " + shots(5));
        run("recoil-smg-tight", 1800, "LButton- " + shots(18));
        Assert(Math.Abs(my - 0.7 * 72) <= 1, "SMG: desce o padrão inteiro uma vez, " + my);
        Assert(Plan.Build(load("recoil-ar-ak"), 1).Count(i => i.Key == Keys.LButton && i.Down) == 30, "um tiro por passo");

        // 3 passos em 0, 120 e 240: cada um sai no próprio t, de tick em tick; dy 0 não emite nada
        var three = Plan.Build(load("tres-passos"), 1).ToList();
        string moves = string.Join(" ", three.Where(i => i.Dx != 0 || i.Dy != 0).Select(i => i.Ms + ":" + i.Dx + "," + i.Dy));
        Assert(moves == "0:0,1 30:0,1 60:0,1 120:0,1 160:1,1" || moves == "0:0,1 30:0,1 60:0,1 120:1,1 160:0,1", "passos nos instantes de t: " + moves);
        Assert(three.Where(i => i.Down).Select(i => (int)Math.Round(i.Ms)).SequenceEqual(new[] { 0, 100, 200 }) && Math.Abs(three.Last().Ms - 300) < 1e-6, "os tiros seguem a cada gap");
        var cross = load("crosshair-x-sniper"); Assert(cross.MiraLigada && cross.MiraVao == 4 && cross.MiraDx == 0, "mira do catálogo");
        Assert(load("bolt-cancel").MiraDx == 5, "os outros mantêm a mira da pessoa");

        // os três do ciclo de disparo
        foreach (var id in new[] { "generic-sniper", "bolt-cancel", "generic-shotgun", "rb-454" })
        {
            bool aim = id == "generic-sniper", l = false, sl = false, sr = aim; log.Clear();
            var c = new ShotCycle { Problem = () => null, Physical = k => k == Keys.LButton ? l : aim, Logical = k => k == Keys.LButton ? sl : sr, Current = load(id).ShotSettings() };
            c.Send = (k, d) => { if (k == Keys.LButton) sl = d; if (k == Keys.RButton) sr = d; log.Add(k + (d ? "+" : "-")); };
            c.On = true; Thread.Sleep(20); l = sl = true; c.Fire(); Thread.Sleep(10); l = sl = false; Thread.Sleep(aim ? 700 : 350); c.On = false;
            Assert(string.Join(" ", log) == (id == "rb-454" ? swap.Replace("D1", "D2") : swap) + (aim ? " RButton- RButton+" : ""), id + ": " + string.Join(" ", log));
        }
    }

    static void Turns()
    {
        double s, y;
        Assert(Sens.Parse("\"zoom_sensitivity_ratio\"\t\"1\"\n\"sensitivity_y_scale\" \"1\"\n\t\"sensitivity\"\t\t\"2.5\"\n\"m_yaw\" \"0.022\"", out s, out y) && s == 2.5 && y == 0.022, "lê a sensibilidade do CS2");
        Assert(!Sens.Parse("\"sensitivity\" \"abc\"", out s, out y) && y == Sens.DefaultYaw, "arquivo sem valor não inventa");
        Size four; Assert(Sens.ParseVideo("\"setting.defaultres\"\t\t\"1440\"\n\"setting.defaultresheight\"\t\"1080\"", out four) && four == new Size(1440, 1080), "lê a resolução do CS2");
        // 16:9 em 1920x1080: a borda da tela fica a 53,13 graus; 4:3 esticado, a 45; com faixas, a borda da imagem (720 px) fica a 45
        var full = new Size(1920, 1080); Func<double, Size, bool, double> degrees = (px, r, fill) => Sens.Counts(px, 2.5, 0.022, r, full, fill) * 0.055;
        Assert(Math.Abs(degrees(960, full, true) - 53.1301) < 0.001 && Math.Abs(degrees(960, full, false) - 53.1301) < 0.001, "campo de visão em 16:9");
        Assert(Math.Abs(degrees(960, four, true) - 45) < 0.001 && Math.Abs(degrees(720, four, false) - 45) < 0.001, "campo de visão em 4:3");
        // a tecla marca começo e fim; segurar não conta duas vezes, e fora do jogo não começa
        bool ready = false; long n = -1; int away = 0, began = 0; var c = new TurnCounter(Keys.Insert, () => ready, () => away++, () => began++, v => n = v);
        c.Key(0, Keys.Insert, true); c.Key(0, Keys.Insert, false); c.Move(0, 500, 0); Assert(away == 1 && began == 0 && c.Count == 0, "fora do jogo não conta");
        ready = true; c.Key(0, Keys.Insert, true); c.Key(0, Keys.Insert, true); c.Move(0, -1010, 7); c.Move(0, 10, 0); Assert(n == -1 && began == 1, "segurar a tecla não encerra");
        c.Key(0, Keys.Insert, false); c.Key(0, Keys.End, true); c.Key(0, Keys.Insert, true); Assert(n == 1000, "voltas para a esquerda, com correção: " + n);
        var titles = new[] { "Bloco de Notas", "Vídeos - Google Chrome", "Pb Web - Google Chrome" };
        Assert(Windows_.Guess(titles, null, "") == -1 && Windows_.Guess(titles.Take(2).ToList(), null, "") == 1 && Windows_.Guess(titles, null, "pb web") == 2 && Windows_.Guess(titles, titles[2], "vídeos") == 2 && Windows_.Guess(new[] { "Calculadora" }, "sumiu", "") == -1, "escolhe a janela do jogo");
        Assert(new AimSettings { MarcarVolta = "xx" }.Normalize().MarcarVolta == "Insert", "tecla inválida volta para Insert");
    }

    static void Conflict()
    {
        bool cycle = true, own = false, answer = false; int started = 0; string said = "", asked = "";
        var ask = Armed.Ask; var window = Armed.OwnWindow;
        try
        {
            Armed.Sources.Clear();
            Armed.Sources.Add(() => cycle ? new[] { new Arm { Group = Armed.Cycle, Name = "o ciclo de disparo", Trigger = Keys.LButton, Off = () => cycle = false } } : new Arm[0]);
            Armed.Ask = t => { asked = t; return answer; }; Armed.OwnWindow = () => own;
            Action<Keys> start = k => Armed.Start(new Arm { Group = Armed.Macros, Name = "A macro \"x\"", Trigger = k }, t => said = t, () => started++);
            start(Keys.XButton1); start(Keys.None); Assert(started == 2 && cycle, "outro botão não conflita");
            start(Keys.LButton); Assert(started == 2 && cycle && said.Contains("ciclo de disparo") && said.Contains("Mouse esquerdo") && said.Contains("x"), "no jogo: bloqueia e diz o conflito");
            start(Keys.LButton); Assert(started == 3 && !cycle, "mesma tecla de novo desliga o outro e inicia");
            cycle = own = true; start(Keys.LButton); Assert(started == 3 && cycle && asked.Contains("ciclo de disparo"), "na janela: cancelar não liga");
            answer = true; start(Keys.LButton); Assert(started == 4 && !cycle, "na janela: o botão desliga o outro e inicia");
            cycle = true; Assert(Armed.Against(Armed.Cycle, Keys.LButton).Count == 0, "o ciclo não conflita consigo");
        }
        finally { Armed.Sources.Clear(); Armed.Ask = ask; Armed.OwnWindow = window; }
    }

    static void Pulses()
    {
        var p = new Profile(); CadenceApplier.Apply(new Cadence { Interval = 60, Hold = 20, TrimDy = 2, JitterPct = 0 }, p);
        bool finger = false; string problem = null; var log = new List<string>(); var at = new List<double>(); var shield = Keys.None; bool bare = false;
        Action<string> add = x => { lock (log) { log.Add(x); at.Add(Clock.Now); } };
        Func<string> all = () => { lock (log) return string.Join(" ", log); };
        var pl = new Player { Locked = () => true, Window = () => problem, IsDown = k => finger, Shield = k => shield = k, Move = (x, y) => add("dy" + y), Key = (k, d) => { if (d && shield != k) bare = true; add(d ? "+" : "-"); } };
        pl.Start(p); Thread.Sleep(30); Assert(all() == "", "cadência espera o dedo");
        finger = true; Thread.Sleep(60 * 20 + 10); finger = false; Thread.Sleep(60); // solta logo depois de um aperto
        var got = all();
        int downs = log.Count(x => x == "+"), ups = log.Count(x => x == "-"), first = log.IndexOf("+");
        Assert(got.StartsWith("dy2 - + dy2 -") && downs == 20 && ups == 21 && log.Last() == "-" && !bare && shield == Keys.None, "20 pulsos depois do clique do dedo, sem tiro duplo, protegidos: " + got);
        var held = new List<double>(); var gaps = new List<double>();
        for (int i = first; i < log.Count; i += 3) { held.Add(at[i + 2] - at[i]); if (i > first) gaps.Add(at[i] - at[i - 3]); }
        Assert(held.All(h => h > 18 && h < 24) && gaps.All(g => g > 56 && g < 64), "nenhum pulso cortado, nem o da soltura: " + held.Min().ToString("0.0") + " a " + held.Max().ToString("0.0") + " ms; intervalo " + gaps.Min().ToString("0.0") + " a " + gaps.Max().ToString("0.0"));
        log.Clear(); at.Clear(); finger = true; Thread.Sleep(150); problem = "o ponteiro não está travado"; Thread.Sleep(80); int n = log.Count; problem = null; Thread.Sleep(150);
        Assert(log.Count == n && log.Last() == "-" && pl.State == PlayState.Armado, "ponteiro solto encerra, solta o botão e só volta num novo aperto");
        finger = false; Thread.Sleep(20); finger = true; Thread.Sleep(100); pl.Stop(); Assert(log.Last() == "-" && shield == Keys.None, "parar não deixa botão preso");
        p.PulsoJitter = 15; p.Semente = 3; p.Modo = PlayMode.Toque;
        var d2 = Plan.Build(p, 400).Where(i => i.Down).Select(i => i.Ms).ToList(); var g2 = d2.Skip(1).Select((t, i) => t - d2[i]).ToList();
        Assert(g2.All(g => g >= 51 - 1e-6 && g <= 69 + 1e-6) && g2.Max() - g2.Min() > 12 && Math.Abs(g2.Average() - 60) < 1.5, "variação de 15% em torno do intervalo");
    }

    static readonly string[] Segments = { "1110111", "0010010", "1011101", "1011011", "0111010", "1101011", "1101111", "1010010", "1111111", "1111011" };

    // número de 7 segmentos com brilho e fundo à escolha
    static int[] Digits(int n, int ink, int back)
    {
        var px = Enumerable.Repeat(back * 0x10101, 40 * 24).ToArray();
        for (int d = 0; d < 2; d++)
        {
            string s = Segments[d == 0 ? n / 10 % 10 : n % 10]; int left = 4 + d * 18;
            Action<int, int, int, int> bar = (x, y, w, h) => { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) px[j * 40 + left + i] = ink * 0x10101; };
            if (s[0] == '1') bar(1, 2, 10, 2); if (s[1] == '1') bar(0, 3, 2, 9); if (s[2] == '1') bar(10, 3, 2, 9); if (s[3] == '1') bar(1, 11, 10, 2);
            if (s[4] == '1') bar(0, 12, 2, 9); if (s[5] == '1') bar(10, 12, 2, 9); if (s[6] == '1') bar(1, 20, 10, 2);
        }
        return px;
    }

    static void Ammo()
    {
        var w = new AmmoWatcher(); Action<int[]> two = f => { w.Look(f); w.Look(f); };
        two(Digits(30, 255, 60)); for (int n = 29; n >= 0; n--) two(Digits(n, 255, 60));
        Assert(w.Count == 30, "munição: 30 tiros, 30 mudanças: " + w.Count);
        w.Look(Digits(8, 255, 60)); two(Digits(0, 255, 60)); Assert(w.Count == 30, "munição: um quadro só não conta");
        for (int i = 0; i < 40; i++) two(Digits(0, 255 - i % 9 * 12, 60 + i % 5 * 8)); Assert(w.Count == 30, "munição: brilho e fundo mudando não contam");
        var spark = Digits(0, 255, 60); spark[0] = spark[1] = 0xFFFFFF; two(spark); Assert(w.Count == 30, "munição: área pequena não conta");
        two(Digits(0, 60, 60)); two(Digits(0, 255, 60)); Assert(w.Count == 30, "munição: número que apaga e volta não conta");
    }

    // Arma de mentira em relógio de mentira: registra só com o intervalo e o hold mínimos, e o contador anda como na tela.
    static CadenceResult Simulate(int rof, double minHold, int magazine, int loses, Action<CadenceCalibrator> change)
    {
        double now = 0, frame = 0, last = -1e9, down = 0, reload = -1, longest = 0; int ammo = magazine, taps = 0; bool pressed = false;
        var w = new AmmoWatcher();
        var c = new CadenceCalibrator { Magazine = magazine, Now = () => now, Shots = () => w.Count };
        c.Wait = t => { while (frame <= t) { now = Math.Max(now, frame); if (reload >= 0 && now >= reload) { ammo = magazine; reload = -1; } w.Look(Digits(ammo, 255, 60)); frame += AmmoWatcher.Frame; } now = Math.Max(now, t); return false; };
        c.Key = (k, d) =>
        {
            if (k == Keys.R) { if (d) reload = now + 2100; return; }
            Assert(d != pressed, "calibrador alterna aperta e solta"); pressed = d;
            if (d) { down = now; return; }
            longest = Math.Max(longest, now - down); taps++;
            if (now - down >= minHold - 1e-6 && down - last >= rof - 1e-6 && ammo > 0 && !(loses > 0 && taps % loses == 0)) { ammo--; last = down; }
        };
        c.Wait(200);
        if (change != null) change(c);
        var r = c.Run(new Cadence());
        Assert(!pressed && longest <= CadenceCalibrator.MaxHold + 1e-6, "calibrador solta o botão");
        return r;
    }

    static void Calibrate()
    {
        foreach (var t in new[] { new[] { 72, 12, 30 }, new[] { 40, 8, 40 }, new[] { 135, 16, 7 }, new[] { 96, 20, 99 } })
        {
            var r = Simulate(t[0], t[1], t[2], 0, null);
            Console.WriteLine("calibrador: arma de " + t[0] + " ms, hold " + t[1] + ", pente " + t[2] + " -> " + (r.Found == null ? "nada" : r.Found.Interval + " ms, hold " + r.Found.Hold) + ", " + r.Rate.ToString("P0") + ", " + r.Seconds.ToString("0.0") + " s " + r.Problem);
            Assert(r.Save && r.Confidence == 1 && r.Found.Interval >= t[0] * 1.1 - 1 && r.Found.Interval <= (t[0] + 5) * 1.1 + 1 && r.Found.Hold == t[1] && r.Seconds < 90, "calibrador acha a cadência");
        }
        var bad = Simulate(72, 12, 30, 40, null); Assert(!bad.Save && bad.Report().Contains("NÃO GRAVADO"), "um tiro perdido na conferência: não grava com " + bad.Confidence);
        var never = Simulate(400, 12, 30, 0, null); Assert(!never.Save && never.Problem.Contains("250"), "arma lenta demais: diz o motivo");
        var slow = Simulate(249, 24, 3, 0, null); Assert(!slow.Save && slow.Problem.Contains("90") && slow.Seconds < 91, "para nos 90 s");
        int calls = 0; var lost = Simulate(72, 12, 30, 0, c => c.Problem = () => ++calls > 30 ? "o ponteiro não está travado" : null); Assert(!lost.Save && lost.Problem.Contains("ponteiro"), "ponteiro solto encerra a medição");
        var quit = Simulate(72, 12, 30, 0, c => { var wait = c.Wait; int k = 0; c.Wait = x => wait(x) | ++k > 50; }); Assert(!quit.Save && quit.Problem == "cancelado.", "cancelar no meio do pulso");

        // marcas 4 px acima do centro: o ajuste desce 4; com 20 px, para no limite
        foreach (int up in new[] { 4, 20, -3 })
        {
            int shot = 0;
            var r = Simulate(72, 12, 30, 0, c => { c.Shots = null; c.WallWidth = 100; c.Wall = () => { var px = new int[100 * 100]; if (shot++ % 2 == 1) for (int y = -1; y <= 0; y++) for (int x = 40; x < 60; x++) px[(50 - up + y) * 100 + x] = 0xFFFFFF; return px; }; });
            Assert(r.Save && r.Trimmed && !r.Measured && r.Found.TrimDy == Math.Min(6, up) && r.Found.Interval == 88, "só trimDy: " + (r.Found == null ? r.Problem : r.Found.TrimDy.ToString()));
        }
        Assert(!Simulate(72, 12, 30, 0, c => { c.Shots = null; c.WallWidth = 10; c.Wall = () => new int[100]; }).Save, "sem marca na parede não grava");
    }

    static void Donation(string dir)
    {
        var now = new DateTime(2026, 12, 27);
        Func<Support.State> old = () => new Support.State { Aberturas = 6, Fechamentos = 4, Instalado = now.AddDays(-30) };
        Func<Support.State, double, int, bool> good = (s, session, noise) => Support.Good(s, false, now, 12, session, 1, noise);
        var a = old(); Assert(good(a, 20, -1), "apoio: bom momento convida");
        Assert(!good(a, 9, 1), "apoio: nunca nos 10 primeiros minutos");
        a.Aberturas = 1; Assert(!good(a, 60, 1), "apoio: nunca na primeira vez");
        a = old(); a.UltimoConvite = now.AddHours(-71); Assert(!good(a, 60, 1), "apoio: 72 h entre convites");
        a.UltimoConvite = now.AddHours(-73); Assert(good(a, 60, 0), "apoio: volta depois de 72 h");
        a.Recusas = 3; Assert(!good(a, 60, 1), "apoio: 3 recusas = 7 dias"); a.UltimoConvite = now.AddDays(-8); Assert(good(a, 60, 0), "apoio: volta depois de 7 dias");
        a.SilencioAte = now.AddDays(1); Assert(!good(a, 60, 1), "apoio: silêncio depois de doar");
        var weak = new Support.State { Aberturas = 2, Instalado = now }; Assert(!Support.Good(weak, false, now, 12, 12, 99, 1), "apoio: momento fraco fecha direto");
        var one = new Support(dir); one.Donated(); one.Refused(); one.Exit();
        var two = new Support(dir);
        Assert(two.Data.Aberturas == 2 && two.Data.Recusas == 1 && two.Data.SilencioAte > DateTime.UtcNow.AddDays(59) && !two.ShouldInvite(), "apoio: pausas sobrevivem ao reinício");

        Assert(!Support.Genuine(new byte[] { 1, 2, 3 }), "Pix: QR trocado é recusado");
        string code = Support.Code();
        if (code == null) return; // compilado sem doação
        var ids = new List<string>();
        for (int i = 0; i < code.Length; ) { ids.Add(code.Substring(i, 2)); i += 4 + int.Parse(code.Substring(i + 2, 2)); Assert(i <= code.Length, "Pix: tamanho dos campos"); }
        Assert(string.Join(" ", ids) == "00 26 52 53 58 59 60 62 63", "Pix: campos na ordem");
        Func<string, int> crc = t => { int v = 0xFFFF; foreach (char ch in t) { v ^= ch << 8; for (int i = 0; i < 8; i++) v = ((v & 0x8000) != 0 ? v << 1 ^ 0x1021 : v << 1) & 0xFFFF; } return v; };
        Assert(crc("123456789") == 0x29B1 && crc(code.Substring(0, code.Length - 4)).ToString("X4") == code.Substring(code.Length - 4), "Pix: CRC");
        Assert(Support.MaskedKey(code).Contains("*") || Support.MaskedKey(code).EndsWith("…"), "Pix: chave mascarada");
    }

    static void Recalibration(Profile p)
    {
        p.CalX = p.CalY = p.GravX = p.GravY = 0; p.MultX = p.MultY = 1;
        p.Calibrate(true, 0.5); Assert(p.ScaleX == 1 && p.ScaleY == 1, "primeira calibração não muda o traço");
        p.Calibrate(true, 0.25); Assert(p.ScaleX == 2 && p.ScaleY == 1, "metade da sensibilidade dobra as contagens, só no eixo X");
    }

    static void Store(string dir)
    {
        var store = new ProfileStore(Path.Combine(dir, "profiles"));
        var p = new Profile { Nome = "AK: 47?" };
        Trace.Compress(Sample(), p);
        store.Save(p); store.SaveRecording(p, Sample());
        Assert(store.Names().Single() == "AK 47" && store.Load("AK 47").Traco.Count == p.Traco.Count, "salvar e abrir perfil");
        Assert(store.Load("AK 47").Eventos.All(e => e.Key == Keys.LButton) && store.LoadRaw("AK 47").Eventos.Any(e => e.Key == Keys.LButton) && !store.LoadRaw("AK 47").Eventos.Any(e => e.Key == Keys.D1), "clique gravado continua clique ao reabrir");
        // nome no limite: a cópia não cai por cima do original
        var names = new ProfileStore(Path.Combine(dir, "nomes")); string longest = new string('a', 60);
        for (int i = 0; i < 12; i++) { var q = new Profile { Nome = i % 2 == 0 ? longest : longest + " (cópia)", Tiros = i + 1 }.Normalize(); q.Nome = names.FreeName(q.Nome); names.Save(q); }
        Assert(names.Names().Length == 12 && names.Load(longest).Tiros == 1 && names.Names().All(n => n.Length <= 60) && names.Names().Select(n => names.Load(n).Tiros).Distinct().Count() == 12, "12 perfis de nome igual e comprido: nenhum se perde: " + names.Names().Length);
        foreach (var n in new[] { "CON", "nul", "Com1", "LPT9.x", "CON .y" }) { string free = names.FreeName(n); Assert(free == "Perfil " + n, "nome de aparelho do Windows: " + free); names.Save(new Profile { Nome = free }); Assert(names.Load(free).Nome == free, "grava e abre " + free); }
        Assert(names.FreeName("Console") == "Console" && names.FreeName("COM10") == "COM10", "nome parecido fica como está");
        p.Nome = "M4"; store.Rename("AK 47", p);
        Assert(store.Names().Single() == "M4" && store.LoadRaw("M4").T.Count == Sample().T.Count, "renomear leva a gravação crua");
        var file = Path.Combine(dir, "fora.json");
        File.WriteAllText(file, "{\"Nome\":\"..\\\\..\\\\x\",\"Velocidade\":99,\"CadenciaRpm\":0,\"Modo\":42,\"BotaoDisparo\":\"Esc\",\"Traco\":[{\"T\":8,\"X\":1,\"Y\":1},{\"T\":0},{\"T\":8,\"X\":2,\"Y\":2},{\"T\":-5}],\"Eventos\":[{\"T\":1,\"Key\":27,\"Down\":true}]}");
        var bad = ProfileStore.ReadFile(file);
        Assert(!bad.Nome.Contains("\\") && bad.Velocidade == 2 && bad.CadenciaRpm == 10 && bad.Modo == PlayMode.Segurar && bad.BotaoDisparo == "Mouse esquerdo"
            && bad.Traco.Count == 2 && bad.Traco[1].X == 2 && bad.Eventos.Count == 0, "perfil importado é saneado");
        var s = new AimSettings();
        s.DefaultKeys(new[] { "F6", "F8", "Ctrl+F8" });
        Assert(s.Iniciar == "Ctrl+F6" && s.Pausar == "F7" && s.Panico == Config.None && s.Gravar == "F9", "atalhos padrão desviam dos que já existem");
        Assert(Files.FromJson<AimSettings>(Files.ToJson(s)).Normalize().Iniciar == "Ctrl+F6", "ajustes da mira salvos");
        Log.Folder = Path.Combine(dir, "logs");
        for (int i = 0; i < 60; i++) Log.Write(new string('x', 40000));
        Log.Folder = null;
        Assert(Directory.GetFiles(Path.Combine(dir, "logs")).Length == 4, "log gira e guarda 3 antigos");
    }
}
