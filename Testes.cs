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

    public static void Run(string dir)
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
        Store(dir);
        OnScreen(dir);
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
