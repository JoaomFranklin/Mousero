using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// --test arquivo (e dentro de motor): exportar, importar, arquivo hostil, atalho repetido e desfazer
static class BundleTest
{
    static void Assert(bool ok, string what) { if (!ok) throw new Exception("FALHOU: " + what); }
    static string Pack(string macros, string moves = "") { return "{\"Formato\":\"mousero\",\"Versao\":1,\"Macros\":[" + macros + "],\"Movimentos\":[" + moves + "]}"; }
    static string Rows(MacroHost h) { return string.Join("\n", h.Rows.Select(m => Files.ToJson(MacroModel.From(m)))); }
    static string Folder(string dir) { return string.Join("\n", Directory.GetFiles(Path.Combine(dir, "profiles"), "*.json").OrderBy(f => f).Select(f => f + File.ReadAllText(f))); }

    static MacroModel Full()
    {
        var x = new MacroModel { Nome = "Tudo “diferente” <&> ção \uD83C\uDFAF", Tipo = Config.Sequence, Ligar = "Ctrl+Num 5", Desligar = "Shift+F4", Gatilho = "Mouse lateral 2", Botao = "Roda para cima", Modo = Config.ByPhase, Toque = Config.TapLong, Camada = "3", Intervalo = 77, Segurar = 11, Vezes = 9 };
        x.Passos.Add(new MacroModel.Passo { Tecla = "Num +", Acao = Config.Down, Fase = Config.PhaseHold, Segurar = 1, Esperar = 2 });
        x.Passos.Add(new MacroModel.Passo { Tecla = "Num +", Acao = Config.Up, Fase = Config.PhaseUp, Segurar = 0, Esperar = MacroModel.MaxMs });
        return x;
    }

    static Profile FullProfile()
    {
        var p = new Profile { Nome = "Fuzil é", CadenciaRpm = 712.123456789, Disparo = FireMode.Gravado, BotaoDisparo = "Mouse direito", SegurarMs = 31, SoltarMs = 7, PulsoIntervalo = 91, PulsoSegurar = 14, PulsoTrimDy = 2, PulsoJitter = 3, Modo = PlayMode.Rajada, Gatilho = "Mouse meio", Tiros = 6, Ciclos = 4, UmaVez = true, IntervaloMs = 12, Velocidade = 1.1, MultX = 1.0 / 3, MultY = -0.7,
            CliqueInicial = true, Humanizar = true, Semente = -5, CalX = 1.5, CalY = 2.5, GravX = 3.5, GravY = 4.5, Tolerancia = 0.3, ComecarNoTiro = false, CicloClasse = ShotClass.SemiAutomatica, CicloT3 = 61, CicloClique = 33, CicloRemira = true, CicloSemMira = true, CicloSlotA = 2, CicloSlotB = 4,
            MiraLigada = true, MiraDx = 5, MiraDy = -6, MiraEstilo = CrosshairStyle.Cruz, MiraBraco = 9, MiraVao = 3, MiraEspessura = 2, MiraContorno = 2, MiraPonto = true, MiraT = true, MiraOpacidade = 55, MiraCorHex = "#12AB34", Degraus = true, MiraAutoOcultar = true };
        p.CicloClasses[1].T1 = 88;
        p.Traco.Add(new KeyPoint { T = 0, X = 0.1, Y = 1e-7 }); p.Traco.Add(new KeyPoint { T = 90, X = -3.3333333333333335, Y = 12345.678 });
        p.Eventos.Add(new ButtonEvent { T = 1.5, Key = Keys.LButton, Down = true }); p.Eventos.Add(new ButtonEvent { T = 40, Key = Keys.LButton });
        return p.Normalize();
    }

    static MacroHost Host(string dir) { Directory.CreateDirectory(dir); return new MacroHost(Path.Combine(dir, "config.xml")); }
    static List<Bundle.Item> Chosen(string text) { var all = Bundle.Read(text); foreach (var i in all) i.On = i.Problem == null; return all; }
    static void Clear(MacroHost h) { foreach (var m in h.Rows.ToList()) h.Remove(m); Undo.Clear(); }

    public static void Run(string dir)
    {
        var hosts = new List<MacroHost>(); var send = Runner.Send; Runner.Send = (k, d) => { }; bool isolated = Native.Isolated; Native.Isolated = true;
        try
        {
            string a = Path.Combine(dir, "sai"), b = Path.Combine(dir, "entra");
            var from = Host(a); hosts.Add(from); var to = Host(b); hosts.Add(to); Clear(from); Clear(to);

            // --- ida e volta, campo a campo
            var full = Full(); var plain = new MacroModel();
            foreach (var f in typeof(MacroModel).GetFields().Where(f => !f.IsStatic && f.Name != "Passos" && f.Name != "Tipo")) Assert(!Equals(f.GetValue(full), f.GetValue(plain)) || f.Name == "Tipo", "o exemplo muda o campo " + f.Name);
            Assert(full.Problem() == null, "exemplo válido: " + full.Problem());
            from.Insert(full); from.Insert(new MacroModel { Nome = "Clique", Tipo = Config.Mouse, Ligar = "F6", Desligar = "F6", Gatilho = "Mouse direito", Intervalo = 0 });
            var p = FullProfile(); var usual = new Profile();
            var own = new[] { "Fonte", "Selo", "Item", "Antes", "SoMira", "Ligado" };
            foreach (var q in typeof(Profile).GetProperties().Where(q => q.CanWrite && !own.Contains(q.Name) && !q.IsDefined(typeof(System.Web.Script.Serialization.ScriptIgnoreAttribute), true))) Assert(Files.ToJson(q.GetValue(p, null)) != Files.ToJson(q.GetValue(usual, null)), "o exemplo de perfil muda " + q.Name);
            from.Aim.UseCatalog(p, null, false);
            string secret = Environment.UserName; from.Settings["Programa"] = "programa-secreto"; from.Settings["Titulo"] = "titulo-secreto"; from.Settings["Programa2"] = "programa-secreto"; from.Aim.Settings.Titulo = "titulo-secreto";
            var out_ = Bundle.Of(from); foreach (var i in out_) i.On = true;
            string text = Bundle.Write(out_), file = Path.Combine(dir, "copia.mousero"); Files.WriteAtomic(file, text);
            Assert(!text.Contains("secreto") && !text.Contains(a) && !text.Contains(secret), "sem programa, título, caminho nem usuário");
            var back = Bundle.Open(file); foreach (var i in back) i.On = i.Moves == null || i.Name == p.Nome;
            Assert(back.All(i => i.Problem == null) && back.Count == out_.Count, "tudo volta a abrir");
            string rowsBefore = Rows(to), filesBefore = Folder(b), used = to.Aim.Current.Nome;
            Bundle.Add(to, back, false);
            Assert(Rows(to) == Rows(from), "macros idênticas, todos os campos:\n" + Rows(from) + "\n" + Rows(to));
            Assert(to.Aim.TextOf(p.Nome) == from.Aim.TextOf(p.Nome), "perfil idêntico, letra por letra");
            Assert(to.OnCount == 0 && to.Aim.Current.Nome == used && !to.Aim.Playing, "nada ligado, e o perfil em uso é o mesmo");
            string warning; Assert(Config.Load(Path.Combine(b, "config.xml"), out warning).Tables["macro"].Rows.Count == 2 && warning == null, "gravado no disco");
            Undo.Back();
            Assert(Rows(to) == rowsBefore && Folder(b) == filesBefore && !Undo.Any, "um Desfazer tira tudo e não deixa outro");

            Undoing(to, back, p.Nome);
            Catalogued(from, to);
            Hostile(to, b);
            Keys_(to);
            TooLong(to);
        }
        finally { foreach (var h in hosts) h.Shutdown(); Input.Replace = null; Armed.Sources.Clear(); Undo.Clear(); Runner.Send = send; Native.Isolated = isolated; }
    }

    static void Undoing(MacroHost to, List<Bundle.Item> items, string profile)
    {
        // apagada pela pessoa antes de desfazer
        Bundle.Add(to, items, false); to.Remove(to.Rows.First()); Undo.Clear();
        Bundle.Add(to, Chosen(Pack("{\"Nome\":\"Uma\"},{\"Nome\":\"Duas\"}")), false);
        to.Remove(to.Rows.First(m => (string)m["Nome"] == "Uma")); Undo.Back(); // a remoção volta com outra linha
        Assert(to.Rows.Any(m => (string)m["Nome"] == "Uma"), "a remoção se desfaz"); Undo.Back();
        Assert(!to.Rows.Any(m => (string)m["Nome"] == "Uma" || (string)m["Nome"] == "Duas"), "a que foi removida e voltou também sai");
        var gone = to.Insert(new[] { new MacroModel { Nome = "Uma" }, new MacroModel { Nome = "Duas" } }); to.Remove(to.Rows.First(m => (string)m["Nome"] == "Uma")); int rest = to.Rows.Count(); gone();
        Assert(to.Rows.Count() == rest - 1 && !to.Rows.Any(m => (string)m["Nome"] == "Duas"), "a que a pessoa já apagou é ignorada"); gone(); Assert(to.Rows.Count() == rest - 1, "de novo, nada");
        Clear(to);

        // rodando na hora de desfazer
        int sent = 0; Runner.Send = (k, d) => Interlocked.Increment(ref sent); to.OwnWindow = () => false;
        Bundle.Add(to, Chosen(Pack("{\"Nome\":\"Roda\",\"Tipo\":\"passos\",\"Modo\":\"Liga/desliga\",\"Ligar\":\"Num 7\",\"Passos\":[{\"Tecla\":\"A\",\"Segurar\":5,\"Esperar\":5}]}")), false);
        var run = to.Rows.Single(); to.Switch(run, true); for (int i = 0; i < 10; i++) { to.Poll(); Thread.Sleep(10); }
        Assert(sent > 0 && to.Any, "a importada roda depois de ligada"); Undo.Back(); int seen = sent; Thread.Sleep(80);
        Assert(sent == seen && !to.Any && !to.Rows.Any(), "desfazer para a que está rodando antes de tirar"); Runner.Send = (k, d) => { };

        // perfil importado em uso
        string first = to.Aim.Current.Nome; foreach (var n in to.Aim.Names().Where(n => n == profile).ToList()) to.Aim.Discard(n);
        Bundle.Add(to, Chosen(Pack("", "{\"Nome\":\"Novo daqui\",\"Modo\":2,\"Disparo\":2}")), false);
        to.Aim.SelectProfile("Novo daqui"); var player = to.Aim.Player; player.Window = () => null; player.Locked = () => true; player.IsDown = k => false; player.Key = (k, d) => { }; player.Move = (x, y) => { };
        to.Aim.Play(); Thread.Sleep(100); Assert(player.Busy, "perfil importado tocando"); Undo.Back(); Thread.Sleep(50);
        Assert(!player.Busy && to.Aim.Current.Nome == first && to.Aim.Names().Contains(first) && !to.Aim.Names().Contains("Novo daqui"), "desfazer para o perfil em uso e volta a um que existe: " + to.Aim.Current.Nome);
        foreach (var n in to.Aim.Names()) to.Aim.Discard(n);
        Assert(to.Aim.Names().Contains(to.Aim.Current.Nome), "sem nenhum outro, cria um perfil novo"); Undo.Clear();
    }

    // com um modelo do catálogo por cima, a cópia leva o perfil da pessoa
    static void Catalogued(MacroHost from, MacroHost to)
    {
        var mine = new Profile { Nome = "Meu", Tiros = 17 }.Normalize(); from.Aim.UseCatalog(mine, null, false); string before = from.Aim.TextOf("Meu");
        var over = new Profile { Nome = "Meu", Tiros = 3, Fonte = "x@1.0.0", Selo = "s", Item = "X", Antes = before, Ligado = true }; from.Aim.UseCatalog(over, "Meu", false);
        var i = Bundle.Of(from).Single(x => x.Name == "Meu");
        Assert(i.Moves.Tiros == 17 && i.Moves.Fonte == null && i.Moves.Antes == null && !i.Moves.Ligado, "vai o perfil da pessoa, sem o modelo");
    }

    static void Hostile(MacroHost to, string dir)
    {
        // arquivo inteiro recusado, sem exceção estranha
        string good = "{\"Nome\":\"Boa\",\"Tipo\":\"passos\",\"Passos\":[{\"Tecla\":\"A\"}]}", fine = Pack(good);
        var refused = new List<string> { "", " ", "null", "[]", "1", "\"x\"", "{}", "lixo", "{\"Formato\":\"outro\",\"Versao\":1,\"Macros\":[" + good + "]}", "{\"Formato\":\"mousero\",\"Macros\":[" + good + "]}", fine.Replace("\"Versao\":1", "\"Versao\":2"), fine.Replace("\"Versao\":1", "\"Versao\":\"1\""), fine.Replace("\"Versao\":1", "\"Versao\":0"), fine.Replace("\"Versao\":1", "\"Versao\":99999999999999999999"),
            "{\"Formato\":\"mousero\",\"Versao\":1,\"Macros\":{}}", "{\"Formato\":\"mousero\",\"Versao\":1,\"Macros\":null}", "{\"Formato\":\"mousero\",\"Versao\":1,\"Macros\":\"x\"}", Pack(""), Pack("{\"__type\":\"System.IO.FileInfo\",\"Nome\":\"x\"}"), Pack(good, "{\"Nome\":{\"__type\":\"x\"}}"), Pack(string.Join(",", Enumerable.Repeat(good, Bundle.MaxItems + 1))),
            new string('[', 100000), Pack(new string('[', 5000) + new string(']', 5000)), new string(' ', Bundle.MaxChars + 1), string.Concat(Enumerable.Repeat("{\"a\":", 50000)) };
        for (int i = 1; i < fine.Length; i++) refused.Add(fine.Substring(0, i)); // cortado em qualquer ponto
        foreach (var t in refused)
            try { Bundle.Read(t); Assert(false, "devia recusar: " + t.Substring(0, Math.Min(80, t.Length))); }
            catch (InvalidDataException) { }
        var big = Path.Combine(dir, "grande.mousero"); using (var f = File.Create(big)) f.SetLength(Bundle.MaxChars * 2L + 1);
        try { Bundle.Open(big); Assert(false, "arquivo enorme"); } catch (InvalidDataException e) { Assert(e.Message == T.FileTooBig, "recusa pelo tamanho, sem ler"); }

        // uma ruim não derruba as boas
        Func<string, string> macro = fields => "{\"Nome\":\"Ruim\"," + fields + "}"; Func<string, string> step = fields => macro("\"Tipo\":\"passos\",\"Passos\":[" + fields + "]");
        var bad = new[] { "null", "7", "\"x\"", "[]", macro("\"Intervalo\":\"10\""), macro("\"Intervalo\":null"), macro("\"Intervalo\":99999999999999999999999"), macro("\"Intervalo\":1e400"), macro("\"Intervalo\":-1.5E+999"), macro("\"Intervalo\":" + new string('9', 5000)), macro("\"Intervalo\":-1"), macro("\"Intervalo\":2147483647"), macro("\"Intervalo\":1.5"), macro("\"Intervalo\":true"), macro("\"Vezes\":0"), macro("\"Vezes\":1000000"),
            macro("\"Tipo\":null"), macro("\"Tipo\":{}"), macro("\"Tipo\":\"System.Diagnostics.Process\""), macro("\"Ligar\":\"Ctrl+Alt+Delete\""), macro("\"Ligar\":\"" + new string('x', 100000) + "\""), macro("\"Gatilho\":\"nada\""), macro("\"Botao\":\"" + Config.None + "\""), macro("\"Modo\":\"x\""), macro("\"Camada\":\"9\""), macro("\"Toque\":\"x\""),
            macro("\"Passos\":null"), macro("\"Passos\":{}"), macro("\"Tipo\":\"mouse\",\"Passos\":[{}]"), step("null"), step("{\"Tecla\":\"Esc\"}"), step("{\"Tecla\":5}"), step("{\"Acao\":\"Executar\"}"), step("{\"Fase\":\"\"}"), step("{\"Esperar\":-5}"), step("{\"Segurar\":99999999}"), step(string.Join(",", Enumerable.Repeat("{}", MacroModel.MaxSteps + 1))),
            "{\"Nome\":\"\"}", "{\"Nome\":null}", "{\"Nome\":5}", "{\"Nome\":\"a\\u0000b\"}", "{\"Nome\":\"a\\nb\"}", "{\"Nome\":\"a\\uFFFFb\"}", "{\"Nome\":\"a\\uFFFEb\"}", "{\"Nome\":\"" + new string('n', 61) + "\"}", "{\"Nome\":\"\\/Date(0)\\/\"}" };
        var all = Bundle.Read(Pack(good + "," + string.Join(",", bad) + "," + good));
        Assert(all.Count == bad.Length + 2 && all.First().Problem == null && all.Last().Problem == null, "as boas entram");
        for (int i = 0; i < bad.Length; i++) { var x = all[i + 1]; Assert(x.Problem != null && x.Problem.Length <= 160 && x.Macro == null && x.Name.Length <= 60 && x.Name.Trim() != "" && !x.Name.Any(char.IsControl), "recusada e com o motivo: " + bad[i].Substring(0, Math.Min(90, bad[i].Length)) + " -> " + x.Name + ": " + x.Problem); }
        Assert(all[5].Name == "Ruim" && all[5].Problem.Contains("Intervalo"), "diz qual e por quê: " + all[5].Problem);
        foreach (var i in all) i.On = true; // mesmo marcada à força, a ruim não entra
        Bundle.Add(to, all, false); Assert(to.Rows.Count() == 2, "só as boas entraram"); Undo.Back();

        // o arquivo não escolhe tipos nem liga nada
        var typed = Chosen(Pack("{\"Nome\":\"Tipo\",\"Desconhecido\":{\"x\":[1]}}", "{\"Nome\":\"P\",\"Ligado\":true,\"SoMira\":true,\"Fonte\":\"k2@1.0.0\",\"Selo\":\"x\",\"Item\":\"K\",\"Antes\":\"{}\"}"));
        var q = typed[1].Moves; Assert(typed[0].Problem == null && q.Fonte == null && q.Selo == null && q.Item == null && q.Antes == null && !q.Ligado && !q.SoMira, "sem tipo do arquivo, sem vínculo, sem ligar");

        // nomes de perfil: sempre um arquivo novo dentro da pasta
        string sixty = new string('n', 60); to.Aim.UseCatalog(new Profile { Nome = sixty, Tiros = 9 }, null, false);
        string root = Path.Combine(dir, "profiles"), kept = to.Aim.TextOf(sixty), before = Folder(dir); int outside = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length;
        var names = new[] { "..", "../../fora", "..\\\\..\\\\fora", "C:\\\\Windows\\\\x", "\\\\\\\\servidor\\\\x", "CON", "con", "NUL.txt", "COM1", "lpt9.a.b", "a:fluxo", "x\\u0000y", ".", "", "   ", "fim. . .", sixty, sixty.ToUpper(), new string('n', 300), "a/b*c?d|e" };
        var moves = Chosen(Pack("", string.Join(",", names.Select(n => "{\"Nome\":\"" + n + "\"}")) + ",{\"Nome\":null},{\"Nome\":7},{},{\"Traco\":[null,{\"T\":-1},{\"T\":5,\"X\":1e30}],\"Eventos\":[null,{\"Key\":27}],\"CicloClasses\":[null],\"Velocidade\":1e30}"));
        Assert(moves.All(i => i.Problem == null), "nomes ruins viram nomes bons: " + string.Join(", ", moves.Select(i => i.Problem)));
        Assert(moves.All(i => !System.Text.RegularExpressions.Regex.IsMatch(i.Moves.Nome, @"^(CON|NUL|COM1|LPT9)(\.|$)|[\\/:*?|]|^\.+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)), "nome seguro: " + string.Join(", ", moves.Select(i => i.Moves.Nome)));
        Bundle.Add(to, moves, false);
        Assert(Directory.GetFiles(root, "*.json").Length == before.Split('\n').Length + moves.Count && Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length == outside + moves.Count, "cada perfil num arquivo novo, dentro da pasta");
        Assert(to.Aim.TextOf(sixty) == kept, "nome de 60 letras repetido não grava por cima");
        Undo.Back(); Assert(Folder(dir) == before, "desfazer tira só os importados");
        foreach (var n in new[] { "{\"Tiros\":\"abc\"}", "{\"Tiros\":99999999999999999999}", "{\"Traco\":7}", "{\"Velocidade\":1e308}", "{\"Eventos\":[{\"Key\":\"x\"}]}", "{\"Velocidade\":null}", "null", "[]" })
            { var i = Bundle.Read(Pack(good, n)); Assert(i[0].Problem == null && i[1].Problem != null && i[1].Moves == null, "perfil ruim fica de fora: " + n); }
        to.Aim.Discard(sixty);
    }

    static void Keys_(MacroHost to)
    {
        Clear(to); to.Insert(new MacroModel { Nome = "Já existe", Tipo = Config.Mouse, Ligar = "Num 1", Desligar = "Num 2", Gatilho = "Mouse direito" });
        Func<string, string, string, string> seq = (name, on, more) => "{\"Nome\":\"" + name + "\",\"Tipo\":\"passos\",\"Ligar\":\"" + on + "\"" + more + ",\"Passos\":[{\"Tecla\":\"A\"}]}";
        string text = Pack(string.Join(",", seq("livre", "Num 3", ""), seq("repete a de hoje", "Num 1", ""), seq("repete a do arquivo", "Num 3", ""), seq("outro conjunto", "Num 4", ",\"Camada\":\"1\""), seq("mesma tecla, outro conjunto", "Num 4", ",\"Camada\":\"2\""),
            seq("gatilho repetido", "Num 5", ",\"Gatilho\":\"Num 2\""), seq("movimentos", to.Aim.Settings.Gravar, ""), "{\"Nome\":\"mouse\",\"Tipo\":\"mouse\",\"Ligar\":\"Num 6\",\"Desligar\":\"Num 1\",\"Gatilho\":\"Mouse esquerdo\"}"));
        var items = Chosen(text); var clash = Bundle.Clashes(KeyUses.All(to), items);
        Assert(string.Join("|", clash.Keys.Select(i => i.Name)) == "repete a de hoje|repete a do arquivo|gatilho repetido|movimentos|mouse", "conflitos: " + string.Join("|", clash.Keys.Select(i => i.Name)));
        Assert(clash.Values.First() == T.UsedIn("Num 1", "Macros", T.ForTurnOn("Já existe")), "diz com quem: " + clash.Values.First());
        items[0].On = false; Assert(!Bundle.Clashes(KeyUses.All(to), items).ContainsKey(items[2]), "desmarcar a primeira libera a tecla para a outra"); items[0].On = true;
        var taps = Chosen(Pack(string.Join(",", seq("toque longo", "Num 7", ",\"Toque\":\"Longo\""), seq("toque duplo", "Num 7", ",\"Toque\":\"Duplo\""), seq("outro duplo", "Num 7", ",\"Toque\":\"Duplo\""))));
        Assert(string.Join("|", Bundle.Clashes(KeyUses.All(to), taps).Keys.Select(x => x.Name)) == "outro duplo", "toque duplo e longo dividem a tecla; dois duplos, não");
        Bundle.Add(to, items, false);
        Func<string, DataRow> row = n => to.Rows.First(m => (string)m["Nome"] == n);
        Assert((string)row("livre")["Ligar"] == "Num 3" && clash.Keys.All(i => (string)row(i.Name)["Ligar"] == Config.None && (string)row(i.Name)["Desligar"] == Config.None && !to.Enabled(row(i.Name))), "a repetida entra sem atalho e parada");
        Assert((string)row("gatilho repetido")["Gatilho"] == "Num 2", "Começar com fica");
        Assert((string)row("Já existe")["Ligar"] == "Num 1" && to.Enabled(row("livre")) && Bundle.Direct(items[0].Macro), "a de hoje não muda; a livre já responde, como a janela avisa");
        Undo.Back(); Assert(to.Rows.Count() == 1, "desfeito");
        Bundle.Add(to, Chosen(text), true); Assert(to.Rows.Skip(1).All(m => (string)m["Ligar"] == Config.None && !to.Enabled(m)), "sem atalhos, nenhuma responde"); Undo.Back();
    }

    // o que não abriria depois não sai calado
    static void TooLong(MacroHost to)
    {
        Clear(to); var x = new MacroModel { Nome = "Comprida" }; for (int i = 0; i <= MacroModel.MaxSteps; i++) x.Passos.Add(new MacroModel.Passo());
        to.Insert(x); to.Insert(new MacroModel { Nome = new string('c', 75) });
        var all = Bundle.Of(to); Assert(all[0].Problem != null && all[1].Problem == null && all[1].Name.Length == 60, "passos demais é dito; nome comprido é cortado");
        var slow = new MacroModel { Nome = "Demorada" }; slow.Passos.Add(new MacroModel.Passo()); slow.Passos.Add(new MacroModel.Passo { Esperar = MacroModel.MaxMs + 1 }); to.Insert(slow);
        Assert(Bundle.Of(to)[2].Problem == T.StepTooLong(2, MacroModel.MaxMs), "gravação com espera longa demais: diz o passo");
        slow.Passos[1].Esperar = MacroModel.MaxMs; Assert(Bundle.Read(Bundle.Write(new[] { new Bundle.Item { Macro = slow } }))[0].Problem == null, "no limite, vai e volta");
        try { Bundle.Write(all); Assert(false, "não grava arquivo que não abre"); } catch (InvalidDataException) { }
        Clear(to);
    }
}
