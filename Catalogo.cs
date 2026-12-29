using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// Um item do catálogo: só dados, já conferidos por Catalog.Read.
class Script
{
    public Dictionary<string, object> Raw, Params;
    public string Confidence, Id, Name, Kind, Class, Mechanism, Notes, GameBuild, VerifiedAt, Author, License, Hint;
    public string[] Weapons;
    public Version Version, MinEngine;
    public bool NeedsCalibration, Remote;
    public List<string> Changelog = new List<string>();
    public MacroModel Macro;   // só em kind "macro": o que entra em Macros
    public MacroAbout About;   // idem: para que serve, regra e fontes
    public string[] Find;      // textos da busca, prontos; feitos na primeira vez

    public bool Compatible { get { return MinEngine <= Catalog.Engine; } }
    // "Jogo: versão" em gameBuild; sem jogo, serve em qualquer um. Vai num texto que já existia porque um campo novo faria as versões anteriores ocultarem o item.
    public string Game { get { int i = GameBuild.IndexOf(": "); return i < 1 || i > 40 ? "" : GameBuild.Substring(0, i).Trim(); } }
    public string Source { get { return Id + "@" + Version; } }
    public int N(string name) { return Convert.ToInt32(Params[name], CultureInfo.InvariantCulture); }
    public bool Has(string name) { return Params.ContainsKey(name); }
    public bool Yes(string name) { return Has(name) && (bool)Params[name]; }
}

class MacroAbout
{
    public string For, When, Not, Needs, Untested, Process, Verdict, Rule, RuleUrl, RuleRead;
    public bool Online;
    public List<string[]> Sources = new List<string[]>(); // endereço, o que prova, lido em
}

class ItemState
{
    public bool Favorito, Fixado;
    public int Voto, Usos;             // voto: 1 funciona, -1 não funciona
    public string UsadoEm;
    public string Instalado;           // item da internet que a pessoa baixou: continua aqui sem rede e sem endereço
    public List<string> Anteriores = new List<string>(); // os dois últimos itens aplicados, o mais novo no fim
}

class CatalogState
{
    public string Url = "", ETag, UrlDoETag, SincronizadoEm;
    public string Para = "";                     // último "Para" escolhido
    public bool SemPergunta;                     // a pessoa não quer mais ser perguntada ao trocar o perfil
    public List<string> RegrasVistas = new List<string>(); // jogos cuja regra a pessoa já aceitou antes de ligar
    public Dictionary<string, string> Armas = new Dictionary<string, string>(); // macro -> item da última arma escolhida
    public Dictionary<string, ItemState> Itens = new Dictionary<string, ItemState>();
}

// Catálogo de scripts: os itens embutidos e, se houver endereço, um JSON remoto somado a eles. Nada daqui executa código.
class Catalog
{
    public static readonly Version Engine = new Version(2, 7, 0), MacroEngine = new Version(2, 7, 0); // versão do formato que este motor entende; a primeira com kind macro
    public const int MaxBytes = 1024 * 1024, MaxEntries = 500, MaxEntryBytes = 256 * 1024;

    // ---- leitura e regras ----

    static readonly Dictionary<string, int[]> Ranges = new Dictionary<string, int[]> {
        { "lmbHold", new[] { 20, 80 } }, { "t1", new[] { 70, 200 } }, { "t3", new[] { 35, 90 } }, { "t5", new[] { 0, 600 } }, { "cycle", new[] { 300, 2500 } },
        { "slotA", new[] { 1, 5 } }, { "slotB", new[] { 1, 5 } }, { "shots", new[] { 1, 80 } }, { "hold", new[] { 15, 60 } }, { "gap", new[] { 60, 400 } },
        { "intraGap", new[] { 30, 400 } }, // o texto pedia até 200, mas recoil-mg-tap usa 380
        { "tick", new[] { 7, 16 } }, { "arm", new[] { 3, 20 } }, { "gapPx", new[] { 0, 12 } }, { "thickness", new[] { 1, 3 } }, { "opacity", new[] { 30, 100 } },
        { "dx", new[] { -400, 400 } }, { "dy", new[] { -400, 400 } }, { "holdMs", new[] { 10, 2000 } }, { "atMs", new[] { 0, 2000 } },
        // na cadência os nomes têm faixa própria
        { "cadence.interval", new[] { 40, 250 } }, { "cadence.hold", new[] { 8, 25 } }, { "cadence.trimDy", new[] { -6, 6 } }, { "cadence.jitterPct", new[] { 0, 15 } } };
    const string Recoil = "hold gap shots tick amplitude steps", Cross = "arm gapPx thickness color opacity dx dy enabled";
    static readonly Dictionary<string, string[]> Fields = new Dictionary<string, string[]> {
        { "cycle", "lmbHold t1 slotA t3 slotB t5 cycle rescore".Split(' ') }, { "burst", "shots hold gap intraGap cycle".Split(' ') },
        { "recoil", Recoil.Split(' ') }, { "movement", new[] { "keys" } }, { "crosshair", Cross.Split(' ') }, { "hybrid", (Recoil + " " + Cross).Split(' ') }, { "cadence", "interval hold".Split(' ') } };
    static readonly Dictionary<string, string[]> Optional = new Dictionary<string, string[]> { { "movement", new[] { "lmbHold", "cycle" } }, { "cadence", new[] { "trimDy", "jitterPct" } } };
    public static readonly string[] Sure = { "confirmado", "provavel", "suposicao" }; // quanta prova há do mecanismo
    public static readonly string[] Classes = { "any", "ar", "mg", "smg", "pistol", "sniper", "shotgun" };
    static readonly string[] Texts = "id version name kind class hotkeyHint mechanism notes minEngine gameBuild verifiedAt author license".Split(' ');
    static readonly string[] Known = Texts.Concat("schema weapons requiresCalibration params changelog sha256 confidence about".Split(' ')).ToArray();

    public static Keys KeyOf(string name)
    {
        Keys k;
        if (name == "Space") name = "Espaço";
        return name != null && Config.KeyMap.TryGetValue(name, out k) && k > Keys.XButton2 && k != Keys.Escape ? k : Keys.None;
    }

    static bool Int(object o, out int n)
    {
        n = 0;
        if (o is int) { n = (int)o; return true; }
        if (!(o is decimal) || (decimal)o != Math.Truncate((decimal)o) || Math.Abs((decimal)o) > 1000000) return false;
        n = (int)(decimal)o;
        return true;
    }

    // Item só volta com a lista de erros vazia. sealedOnly = veio de fora: o hash é obrigatório.
    public static Script Read(object source, bool sealedOnly, List<string> errors)
    {
        var raw = source as Dictionary<string, object>;
        if (raw == null) { errors.Add("item não é um objeto"); return null; }
        foreach (var k in raw.Keys.Except(Known)) errors.Add("campo desconhecido: " + k);
        foreach (var k in Texts) if (!(raw.ContainsKey(k) && raw[k] is string && ((string)raw[k]).Length <= 2000)) errors.Add("falta o texto " + k);
        int schema;
        if (!raw.ContainsKey("schema") || !Int(raw["schema"], out schema) || schema != 1) errors.Add("schema precisa ser 1");
        object value;
        if (raw.TryGetValue("confidence", out value) && !Sure.Contains(value as string)) errors.Add("confidence precisa ser " + string.Join(", ", Sure));
        var weapons = raw.TryGetValue("weapons", out value) ? value as IEnumerable : null;
        var arms = weapons == null || value is string ? new List<object>() : weapons.Cast<object>().ToList();
        if (arms.Count == 0 || arms.Any(a => !(a is string))) errors.Add("weapons precisa listar armas");
        if (!raw.TryGetValue("requiresCalibration", out value) || !(value is bool)) errors.Add("requiresCalibration precisa ser true ou false");
        var par = raw.TryGetValue("params", out value) ? value as Dictionary<string, object> : null;
        if (par == null) errors.Add("falta params");
        if (errors.Count > 0) return null;

        var s = new Script { Raw = raw, Params = par, Id = (string)raw["id"], Name = (string)raw["name"], Kind = (string)raw["kind"], Class = (string)raw["class"],
            Mechanism = (string)raw["mechanism"], Notes = (string)raw["notes"], GameBuild = (string)raw["gameBuild"], VerifiedAt = (string)raw["verifiedAt"],
            Author = (string)raw["author"], License = (string)raw["license"], Hint = (string)raw["hotkeyHint"], Weapons = arms.Cast<string>().ToArray(),
            NeedsCalibration = (bool)raw["requiresCalibration"], Remote = sealedOnly, Confidence = raw.ContainsKey("confidence") ? raw["confidence"] as string : null };
        if (!Regex.IsMatch(s.Id, @"\A[a-z0-9]+(-[a-z0-9]+)*\z") || s.Id.Length > 60) errors.Add("id inválido: use letras minúsculas, números e hífen");
        if (!SemVer((string)raw["version"], out s.Version)) errors.Add("version precisa ser x.y.z");
        if (!SemVer((string)raw["minEngine"], out s.MinEngine)) errors.Add("minEngine precisa ser x.y.z");
        if (s.Name.Trim() == "") errors.Add("name vazio");
        if (!Classes.Contains(s.Class)) errors.Add("class desconhecida: " + s.Class);
        // a mira vale para qualquer arma da classe; nos outros tipos o curinga só cabe em class any
        if (s.Weapons.Contains("*") && (s.Weapons.Length > 1 || s.Class != "any" && s.Kind != "crosshair")) errors.Add("\"*\" só vale sozinho e com class any");
        var log = raw.TryGetValue("changelog", out value) ? value as IList : null;
        foreach (var c in log ?? new object[0])
        {
            var d = c as Dictionary<string, object>;
            if (d == null || d.Count != 2 || !d.ContainsKey("v") || !d.ContainsKey("d")) { errors.Add("changelog precisa de v e d"); break; }
            s.Changelog.Add(d["v"] + ": " + d["d"]);
        }
        if (log == null) errors.Add("falta changelog");
        if (s.Kind == "macro") ReadMacro(s, raw, errors);
        else if (raw.ContainsKey("about")) errors.Add("about só vale em kind macro");
        else if (!Fields.ContainsKey(s.Kind)) errors.Add("kind desconhecido: " + s.Kind); else ReadParams(s, errors);

        object hash;
        if (!sealedOnly && !raw.ContainsKey("sha256")) return errors.Count == 0 ? s : null; // veio no programa: não há o que conferir, e refazer o texto de cada item é o que mais demora
        string text = Canonical(raw);
        if (Encoding.UTF8.GetByteCount(text) > MaxEntryBytes) errors.Add("item maior que 256 KiB");
        if (raw.TryGetValue("sha256", out hash) ? !Equals(hash, Hash(text)) : sealedOnly) errors.Add(hash == null ? "falta o sha256" : "sha256 não confere: o item foi alterado");
        return errors.Count == 0 ? s : null;
    }

    public static readonly string[] Targets = { "game", "program", "platform", "access" }, Verdicts = { "permitido", "permitido com limite", "sem regra encontrada" };
    static readonly string[] AboutTexts = { "for", "when", "not", "needs", "untested", "process" }, RuleTexts = { "verdict", "text", "url", "read" }, SourceTexts = { "url", "proves", "read" };

    public static bool Https(string url) { Uri u; return url != null && url.Length <= 500 && Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.UserInfo == ""; }

    // objeto só com os textos pedidos, todos presentes; null = erro já anotado
    static Dictionary<string, object> Only(object o, string where, string[] texts, string[] others, List<string> errors)
    {
        var d = o as Dictionary<string, object>;
        if (d == null) { errors.Add("falta " + where); return null; }
        int before = errors.Count;
        foreach (var k in d.Keys.Except(texts).Except(others)) errors.Add("campo desconhecido em " + where + ": " + k);
        foreach (var k in texts) if (!(d.ContainsKey(k) && d[k] is string && ((string)d[k]).Length <= 1000)) errors.Add("falta o texto " + where + "." + k);
        if (d.ContainsKey("url") && !Https(d["url"] as string)) errors.Add(where + ".url precisa ser https");
        DateTime day;
        if (d.ContainsKey("read") && !DateTime.TryParseExact(d["read"] as string, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) errors.Add(where + ".read precisa ser aaaa-mm-dd");
        return errors.Count == before ? d : null;
    }

    // teclas que os passos apertam e não soltam: trava de propósito, que só acaba ao desligar
    public static List<string> Leaves(MacroModel m)
    {
        var held = new List<string>();
        foreach (var p in m.Passos) { if (p.Acao == Config.Down && !held.Contains(p.Tecla)) held.Add(p.Tecla); else if (p.Acao == Config.Up) held.Remove(p.Tecla); }
        return held;
    }

    // escreve palavras: cinco letras ou números soltos, sem Ctrl, Alt ou Win segurados. Sai em qualquer janela que estiver na frente
    public static bool Types(MacroModel m)
    {
        int held = 0, letters = 0;
        foreach (var p in m.Passos)
        {
            bool mod = p.Tecla == "Ctrl" || p.Tecla == "Alt" || p.Tecla == "Win";
            if (mod && p.Acao == Config.Down) held++; else if (mod && p.Acao == Config.Up) held--;
            else if (held == 0 && p.Acao == Config.Click && p.Tecla.Length == 1) letters++;
        }
        return letters >= 5;
    }

    static void ReadMacro(Script s, Dictionary<string, object> raw, List<string> errors)
    {
        if (s.MinEngine != null && s.MinEngine < MacroEngine) errors.Add("kind macro pede minEngine " + MacroEngine);
        if (s.Class != "any" || s.Weapons[0] != "*") errors.Add("kind macro pede class any e weapons \"*\"");
        if (s.Game == "") errors.Add("gameBuild precisa dizer o jogo ou programa");
        s.Macro = new MacroModel();
        Fill(s.Macro, s.Params, "params", new[] { "Tipo", "Ligar", "Gatilho", "Botao", "Intervalo", "Segurar", "Modo", "Vezes", "Toque" }, new[] { "Passos" }, errors);
        s.Macro.Nome = s.Name;
        object v;
        var steps = s.Params.TryGetValue("Passos", out v) ? v as IList : new object[0];
        if (steps == null || steps.Count > MacroModel.MaxSteps) { errors.Add("Passos precisa ser uma lista de até " + MacroModel.MaxSteps); return; }
        foreach (var o in steps)
        {
            var step = new MacroModel.Passo();
            if (!(o is Dictionary<string, object>)) errors.Add("Passos: cada passo é um objeto");
            else Fill(step, (Dictionary<string, object>)o, "Passos", new[] { "Tecla", "Acao", "Segurar", "Esperar", "Fase" }, new string[0], errors);
            s.Macro.Passos.Add(step);
        }
        var about = Only(raw.TryGetValue("about", out v) ? v : null, "about", AboutTexts, new[] { "online", "rule", "sources" }, errors);
        if (errors.Count > 0) return;
        string problem = s.Macro.Problem();
        if (problem != null) errors.Add(problem);
        if (s.Macro.Tipo == Config.Sequence && steps.Count == 0) errors.Add("Passos está vazio");
        if (Leaves(s.Macro).Count > 0 && s.Macro.Modo != Config.Toggle) errors.Add("fica apertada no fim, o que só vale em " + Config.Toggle + ": " + string.Join(", ", Leaves(s.Macro)));

        var a = s.About = new MacroAbout { For = (string)about["for"], When = (string)about["when"], Not = (string)about["not"], Needs = (string)about["needs"], Untested = (string)about["untested"], Process = (string)about["process"] };
        if (!Targets.Contains(a.For)) errors.Add("about.for precisa ser " + string.Join(", ", Targets));
        if (about.TryGetValue("online", out v)) { if (v is bool) a.Online = (bool)v; else errors.Add("about.online precisa ser true ou false"); }
        else if (a.For == "game") errors.Add("falta about.online");
        if (about.TryGetValue("rule", out v))
        {
            var rule = Only(v, "about.rule", RuleTexts, new string[0], errors);
            if (rule != null) { a.Verdict = (string)rule["verdict"]; a.Rule = (string)rule["text"]; a.RuleUrl = (string)rule["url"]; a.RuleRead = (string)rule["read"]; }
            if (rule != null && !Verdicts.Contains(a.Verdict)) errors.Add("about.rule.verdict não permite publicar: " + a.Verdict);
        }
        if (a.Online && (a.Verdict == null || a.Verdict == Verdicts[2])) errors.Add("jogo online precisa de regra que permita");
        var sources = about.TryGetValue("sources", out v) ? v as IList : null;
        if (sources == null || sources.Count == 0 || sources.Count > 10) { errors.Add("about.sources precisa ter de 1 a 10 fontes"); return; }
        foreach (var o in sources) { var d = Only(o, "about.sources", SourceTexts, new string[0], errors); if (d != null) a.Sources.Add(SourceTexts.Select(k => (string)d[k]).ToArray()); }
    }

    // só os campos da lista, cada um no seu tipo; o que falta fica no padrão. As faixas quem confere é MacroModel.Problem
    static void Fill(object to, Dictionary<string, object> from, string where, string[] fields, string[] others, List<string> errors)
    {
        foreach (var k in from.Keys.Except(others))
        {
            int n;
            if (!fields.Contains(k)) { errors.Add("campo desconhecido em " + where + ": " + k); continue; }
            var f = to.GetType().GetField(k);
            if (f.FieldType == typeof(string) ? from[k] is string : Int(from[k], out n)) f.SetValue(to, f.FieldType == typeof(string) ? from[k] : Convert.ToInt32(from[k]));
            else errors.Add(where + "." + k + " tem o tipo errado");
        }
    }

    static void ReadParams(Script s, List<string> errors)
    {
        var p = s.Params;
        var allowed = Fields[s.Kind].Concat(Optional.ContainsKey(s.Kind) ? Optional[s.Kind] : new string[0]).ToArray();
        foreach (var k in p.Keys.Except(allowed)) errors.Add("campo desconhecido em params: " + k);
        foreach (var k in Fields[s.Kind].Where(k => !p.ContainsKey(k))) errors.Add("falta params." + k);
        if (errors.Count > 0) return;
        int n;
        foreach (var k in p.Keys)
            if (Ranges.ContainsKey(s.Kind + "." + k)) InRange(p[k], s.Kind + "." + k, errors);
            else if (Ranges.ContainsKey(k)) InRange(p[k], k, errors);
            else if ((k == "rescore" || k == "enabled") && !(p[k] is bool)) errors.Add(k + " precisa ser true ou false");
            else if (k == "color" && !Regex.IsMatch(p[k] as string ?? "", @"\A#[0-9A-Fa-f]{6}\z")) errors.Add("color precisa ser #RRGGBB");
            else if (k == "amplitude" && !(p[k] is int && (int)p[k] >= 1 && (int)p[k] <= 2 || p[k] is decimal && (decimal)p[k] >= 0.5m && (decimal)p[k] <= 2m)) errors.Add("amplitude precisa ficar entre 0,5 e 2");
        if (errors.Count > 0) return;

        if (s.Kind == "cycle")
        {
            if (s.Yes("rescore") && s.N("t5") < 100) errors.Add("t5 precisa de pelo menos 100 com rescore");
            if (s.Yes("rescore") && s.Class != "sniper") errors.Add("rescore só vale em sniper");
            if (s.N("lmbHold") >= s.N("t1")) errors.Add("lmbHold precisa ser menor que t1");
            if (s.N("t1") + s.N("t3") + s.N("t5") + ShotCycle.RESCOPE_UP + 50 > s.N("cycle")) errors.Add("cycle é curto demais para a sequência");
        }
        if (s.Has("gap") && s.N("hold") >= s.N("gap")) errors.Add("hold precisa ser menor que gap");
        if (s.Has("steps"))
        {
            var steps = p["steps"] as IList;
            if (steps == null) { errors.Add("steps precisa ser uma lista"); return; }
            if (steps.Count != s.N("shots")) errors.Add("steps precisa ter um passo por tiro (shots)");
            int last = -1, tick = s.N("tick");
            bool order = true, room = true, side = true, down = true, shape = true;
            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i] as IList;
                int t, dx, dy;
                if (step == null || step.Count != 3 || !Int(step[0], out t) || !Int(step[1], out dx) || !Int(step[2], out dy)) { shape = false; break; }
                if (i == 0 && t != 0) errors.Add("steps: o primeiro tempo precisa ser 0");
                if (i > 0 && t <= last) order = false; else if (i > 0 && t - last < tick) room = false;
                last = t;
                side &= Math.Abs(dx) <= 12; down &= dy >= 0 && dy <= 15;
            }
            if (!shape) errors.Add("steps: cada passo é [t, dx, dy] em números inteiros");
            if (!order) errors.Add("steps: os tempos precisam crescer");
            if (!room) errors.Add("steps: entre um tempo e outro cabe pelo menos um tick");
            if (last >= s.N("shots") * s.N("gap")) errors.Add("steps: o último tempo passa do último tiro");
            if (!side) errors.Add("steps: dx precisa ficar entre -12 e 12");
            if (!down) errors.Add("steps: dy precisa ficar entre 0 e 15");
        }
        if (s.Has("keys"))
        {
            var keys = p["keys"] as IList;
            if (keys == null || keys.Count == 0 || keys.Count > 20) { errors.Add("keys precisa ter de 1 a 20 teclas"); return; }
            foreach (var o in keys)
            {
                var k = o as Dictionary<string, object>;
                if (k == null || k.Count != 3 || !k.ContainsKey("k") || !k.ContainsKey("holdMs") || !k.ContainsKey("atMs")) { errors.Add("keys: cada tecla tem k, holdMs e atMs"); return; }
                if (KeyOf(k["k"] as string) == Keys.None) errors.Add("keys: tecla desconhecida " + k["k"]);
                if (!InRange(k["holdMs"], "holdMs", errors) | !InRange(k["atMs"], "atMs", errors)) return;
                if (s.Has("cycle") && Int(k["atMs"], out n) && n + (int)Convert.ToDecimal(k["holdMs"]) >= s.N("cycle")) errors.Add("keys: a tecla não cabe em cycle");
            }
        }
    }

    static bool InRange(object o, string name, List<string> errors)
    {
        int n;
        var r = Ranges[name];
        if (Int(o, out n) && n >= r[0] && n <= r[1]) return true;
        errors.Add(name.Substring(name.IndexOf('.') + 1) + " precisa ser inteiro entre " + r[0] + " e " + r[1]);
        return false;
    }

    static bool SemVer(string text, out Version v)
    {
        v = null;
        return Regex.IsMatch(text, @"\A(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\z") && Version.TryParse(text, out v);
    }

    // mesmo item = mesmo texto: chaves em ordem, sem espaços e sem o próprio hash
    public static string Canonical(Dictionary<string, object> raw)
    {
        var b = new StringBuilder();
        Write(raw, b, true);
        return b.ToString();
    }

    static void Write(object o, StringBuilder b, bool top)
    {
        var d = o as Dictionary<string, object>;
        var a = o as IList;
        if (d != null)
        {
            b.Append('{');
            bool first = true;
            foreach (var k in d.Keys.Where(k => !top || k != "sha256").OrderBy(k => k, StringComparer.Ordinal))
            {
                if (!first) b.Append(',');
                first = false;
                b.Append(Files.ToJson(k)).Append(':');
                Write(d[k], b, false);
            }
            b.Append('}');
        }
        else if (a != null)
        {
            b.Append('[');
            for (int i = 0; i < a.Count; i++) { if (i > 0) b.Append(','); Write(a[i], b, false); }
            b.Append(']');
        }
        else b.Append(o is decimal ? ((decimal)o).ToString("0.############", CultureInfo.InvariantCulture) : Files.ToJson(o)); // 1.0 e 1 são o mesmo número
    }

    public static string Hash(string text)
    {
        using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(x => x.ToString("x2")));
    }

    // Arquivo inteiro. Erro no arquivo lança; erro num item só tira o item e vai para problems.
    public static List<Script> Parse(string text, bool sealedOnly, List<string> problems, out DateTime generated)
    {
        if (Encoding.UTF8.GetByteCount(text) > MaxBytes) throw new InvalidDataException("catálogo maior que 1 MiB");
        Dictionary<string, object> file;
        try { file = Files.FromJson<object>(text) as Dictionary<string, object>; }
        catch (Exception e) { throw new InvalidDataException("o catálogo não é um JSON válido: " + e.Message); }
        if (file == null) throw new InvalidDataException("o catálogo não é um objeto JSON");
        var extra = file.Keys.Except(new[] { "schema", "generatedAt", "channel", "entries" }).FirstOrDefault();
        if (extra != null) throw new InvalidDataException("campo desconhecido no catálogo: " + extra);
        object v;
        int schema;
        if (!file.TryGetValue("schema", out v) || !Int(v, out schema) || schema != 1) throw new InvalidDataException("schema do catálogo precisa ser 1");
        if (!file.TryGetValue("generatedAt", out v) || !DateTime.TryParse(v as string, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out generated))
            throw new InvalidDataException("generatedAt inválido");
        var entries = file.TryGetValue("entries", out v) ? v as IList : null;
        if (entries == null || entries.Count > MaxEntries) throw new InvalidDataException("entries precisa ser uma lista de até " + MaxEntries + " itens");
        var ok = new List<Script>();
        foreach (var e in entries)
        {
            var errors = new List<string>();
            var s = Read(e, sealedOnly, errors);
            if (s != null && ok.Any(x => x.Source == s.Source)) { errors.Add("repetido no catálogo"); s = null; }
            if (s != null) { ok.Add(s); continue; }
            var raw = e as Dictionary<string, object>;
            problems.Add((raw != null && raw.ContainsKey("id") ? raw["id"] : "item sem id") + ": " + string.Join("; ", errors));
        }
        return ok;
    }

    // calcula o sha256 de cada item, para quem publica o próprio catálogo
    public static string Seal(string text)
    {
        var file = (Dictionary<string, object>)Files.FromJson<object>(text);
        foreach (Dictionary<string, object> e in (IList)file["entries"]) e["sha256"] = Hash(Canonical(e));
        return Files.ToJson(file);
    }

    public static int Command(string what, string path)
    {
        try
        {
            string text = File.ReadAllText(path);
            if (what == "--catalogo-selar") { text = Seal(text); Files.WriteAtomic(path, text); }
            var problems = new List<string>();
            DateTime when;
            var ok = Parse(text, true, problems, out when);
            foreach (var p in problems) Console.WriteLine("ERRO " + p);
            Console.WriteLine(ok.Count + " itens válidos, " + problems.Count + " com erro");
            return problems.Count == 0 ? 0 : 1;
        }
        catch (Exception e) { Console.WriteLine("ERRO " + e.Message); return 2; }
    }

    // ---- estado e sincronização ----

    readonly string folder;
    readonly string seed;
    readonly object gate = new object();
    Dictionary<string, List<Script>> items; // null = ainda não lido: só quando alguém precisa, para não pesar na abertura
    List<Script> newest;
    public CatalogState State = new CatalogState();
    public int[] Waits = { 1000, 2000, 4000 }; // entre as 4 tentativas; o teste encurta

    string RemotePath { get { return Path.Combine(folder, "remoto.json"); } }
    string StatePath { get { return Path.Combine(folder, "state.json"); } }

    public static string EmbeddedSeed()
    {
        using (var s = typeof(Catalog).Assembly.GetManifestResourceStream("catalog.seed.json"))
        {
            if (s == null) return "{\"schema\":1,\"generatedAt\":\"2026-01-01\",\"channel\":\"seed\",\"entries\":[]}";
            using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }
    }

    // seed: null = o que veio no programa
    public Catalog(string folder, string seed = null)
    {
        this.folder = folder; this.seed = seed;
        try { if (File.Exists(StatePath)) State = Files.FromJson<CatalogState>(File.ReadAllText(StatePath)) ?? State; }
        catch (Exception e) { Log.Write("catálogo: estado ilegível, recomeçando: " + e.Message); try { File.Copy(StatePath, StatePath + ".invalido", true); } catch (IOException) { } }
        State.Itens = State.Itens ?? new Dictionary<string, ItemState>();
        State.Url = State.Url ?? ""; State.Para = State.Para ?? "";
        State.Armas = State.Armas ?? new Dictionary<string, string>(); State.RegrasVistas = State.RegrasVistas ?? new List<string>();
    }

    public void SaveState()
    {
        try { Files.WriteAtomic(StatePath, Files.ToJson(State)); }
        catch (Exception e) { Log.Write("catálogo: não consegui salvar o estado: " + e.Message); }
    }

    public ItemState Of(string id)
    {
        ItemState s;
        if (!State.Itens.TryGetValue(id, out s) || s == null) State.Itens[id] = s = new ItemState();
        s.Anteriores = s.Anteriores ?? new List<string>();
        return s;
    }

    static List<Script> Try(string what, string text, bool remote)
    {
        var problems = new List<string>();
        var ok = new List<Script>();
        DateTime when;
        try { ok = Parse(text, remote, problems, out when); }
        catch (InvalidDataException e) { problems.Add(e.Message); }
        foreach (var p in problems) Log.Write("catálogo " + what + ", item oculto: " + p);
        return ok;
    }

    public void Load()
    {
        var all = Try("nativo", seed ?? EmbeddedSeed(), false);
        try { if (State.Url != "" && File.Exists(RemotePath)) all.AddRange(Try("remoto", File.ReadAllText(RemotePath), true)); }
        catch (IOException e) { Log.Write("catálogo remoto: " + e.Message); }
        foreach (var json in State.Itens.Values.Where(i => i != null && i.Instalado != null).Select(i => i.Instalado))
        {
            var errors = new List<string>();
            Script s = null;
            try { s = Read(Files.FromJson<object>(json), true, errors); } catch (Exception e) { errors.Add(e.Message); }
            if (s != null) all.Add(s); else Log.Write("catálogo instalado, item oculto: " + string.Join("; ", errors));
        }
        // o nativo nunca sai; o remoto só soma versões. Na mesma versão vale o nativo.
        var merged = all.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.GroupBy(s => s.Version).Select(v => v.First()).OrderByDescending(s => s.Version).ToList());
        lock (gate) { items = merged; newest = merged.Values.Select(v => v[0]).ToList(); }
    }

    Dictionary<string, List<Script>> Read_() { lock (gate) { if (items == null) Load(); return items; } }
    public List<Script> Items() { lock (gate) { Read_(); return newest; } } // a versão mais nova de cada um; lista nova só quando algo mudou
    public Script Find(string id) { var all = Read_(); return all.ContainsKey(id) ? all[id][0] : null; }

    // versão anterior à informada: a que já foi aplicada aqui ou outra ainda no catálogo
    public Script Previous(string id, Version current)
    {
        foreach (var json in Enumerable.Reverse(Of(id).Anteriores))
        {
            Script s = null;
            try { s = Read(Files.FromJson<object>(json), false, new List<string>()); } catch (Exception) { }
            if (s != null && s.Id == id && s.Version < current) return s;
        }
        var all = Read_();
        return all.ContainsKey(id) ? all[id].FirstOrDefault(s => s.Version < current) : null;
    }

    public void Remember(Script s)
    {
        var list = Of(s.Id).Anteriores;
        string json = Files.ToJson(s.Raw);
        list.Remove(json); list.Add(json);
        while (list.Count > 2) list.RemoveAt(0);
        if (s.Remote) Of(s.Id).Instalado = json;
    }

    public static string UrlProblem(string url)
    {
        Uri u;
        if (url == "") return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" && !(u.Scheme == "http" && u.IsLoopback)) return "O endereço precisa começar com https://";
        return null;
    }

    public bool Fresh
    {
        get
        {
            DateTime at;
            return State.UrlDoETag == State.Url && DateTime.TryParse(State.SincronizadoEm, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at)
                && at <= DateTime.UtcNow && DateTime.UtcNow - at < TimeSpan.FromHours(6);
        }
    }

    // Bloqueia: chamar fora da janela. Sem endereço, nenhuma requisição. O que já existe só é trocado depois de conferido.
    public string Sync()
    {
        string url = State.Url;
        if (url == "") return T.OnlineOff;
        if (UrlProblem(url) != null) return UrlProblem(url);
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
        for (int i = 0; ; i++)
        {
            try { return Fetch(url); }
            catch (InvalidDataException e) { Log.Write("catálogo remoto recusado: " + e.Message); return "O catálogo da internet foi recusado: " + e.Message; }
            catch (Exception e)
            {
                if (!(e is WebException || e is IOException || e is UnauthorizedAccessException)) throw;
                if (i < Waits.Length) { Thread.Sleep(Waits[i]); continue; }
                Log.Write("catálogo remoto: " + e.Message);
                return "Não consegui buscar os scripts. Continuo com os que já estão aqui.";
            }
        }
    }

    string Fetch(string url)
    {
        bool same = State.UrlDoETag == url && File.Exists(RemotePath);
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.UserAgent = "Mousero"; request.Timeout = request.ReadWriteTimeout = 8000;
        request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        if (same && State.ETag != null) request.Headers["If-None-Match"] = State.ETag;
        string text, tag;
        try
        {
            using (var answer = (HttpWebResponse)request.GetResponse())
            using (var from = answer.GetResponseStream())
            using (var all = new MemoryStream())
            {
                var buffer = new byte[16384];
                for (int n; (n = from.Read(buffer, 0, buffer.Length)) > 0; ) { all.Write(buffer, 0, n); if (all.Length > MaxBytes) throw new InvalidDataException("catálogo maior que 1 MiB"); }
                text = Encoding.UTF8.GetString(all.ToArray()).TrimStart('\uFEFF');
                tag = answer.Headers["ETag"];
            }
        }
        catch (WebException e)
        {
            var answer = e.Response as HttpWebResponse;
            if (answer == null || answer.StatusCode != HttpStatusCode.NotModified) throw;
            answer.Close();
            Done(url, State.ETag);
            return "Catálogo já estava atualizado.";
        }
        var problems = new List<string>();
        DateTime now, before;
        var ok = Parse(text, true, problems, out now);
        if (same)
        {
            try { Parse(File.ReadAllText(RemotePath), true, new List<string>(), out before); }
            catch (InvalidDataException) { before = DateTime.MinValue; } // o que havia aqui estava estragado
            if (now < before) throw new InvalidDataException("é mais antigo que o já baixado");
        }
        Files.WriteAtomic(RemotePath, text);
        Done(url, tag);
        Load();
        return "Sincronizado: " + ok.Count + " itens" + (problems.Count > 0 ? ", " + problems.Count + " ocultos por erro (veja o log)" : "") + ".";
    }

    void Done(string url, string tag) { State.UrlDoETag = url; State.ETag = tag; State.SincronizadoEm = DateTime.UtcNow.ToString("o"); }

    // ---- item -> perfil ----

    public static Profile Build(Script s, Profile look)
    {
        bool only = s.Kind == "crosshair" && look != null; // a mira do catálogo não mexe no resto do perfil
        var p = only ? Files.FromJson<Profile>(Files.ToJson(look)).Own() : new Profile { Disparo = FireMode.Nenhum };
        p.Nome = s.Name; p.SoMira = only && !look.Ligado; p.Item = T.ScriptName(s);
        if (look != null) // a mira na tela continua a que a pessoa já usa
        {
            p.UseCrosshair(look.MiraCodigo);
            p.MiraLigada = look.MiraLigada; p.MiraDx = look.MiraDx; p.MiraDy = look.MiraDy; p.MiraAutoOcultar = look.MiraAutoOcultar;
        }
        switch (s.Kind)
        {
            case "cycle":
                if (s.Id == "fast-melee") // o golpe vem depois de pegar a faca
                    Record(p, PlayMode.Toque, s.N("cycle"), Press(Slot(s, "slotA"), 0, ShotCycle.KEY_HOLD), Press(Keys.LButton, s.N("t1"), s.N("lmbHold")), Press(Slot(s, "slotB"), s.N("t1") + s.N("t3"), ShotCycle.KEY_HOLD));
                else
                {
                    p.CicloClasse = s.Class == "sniper" ? ShotClass.Ferrolho : ShotClass.Qualquer;
                    p.CicloClique = s.N("lmbHold"); p.CicloT1 = s.N("t1"); p.CicloT3 = s.N("t3"); p.CicloT5 = s.N("t5"); p.CicloMs = s.N("cycle");
                    p.CicloSlotA = s.N("slotA"); p.CicloSlotB = s.N("slotB");
                    p.CicloRemira = s.Yes("rescore"); p.CicloSemMira = !p.CicloRemira;
                    if (p.CicloRemira) p.MiraLigada = true;
                }
                break;
            case "burst":
                int gap = s.N("gap"), intra = s.N("intraGap"), hold = s.N("hold"), shots = s.N("shots");
                if (s.Class == "shotgun") // cada tiro vem depois da troca faca-primária
                    Record(p, PlayMode.Toque, s.N("cycle"), Enumerable.Range(0, shots).SelectMany(i => {
                        int at = i * (gap + intra + hold + ShotCycle.KEY_HOLD);
                        return new[] { Press(Keys.D3, at, ShotCycle.KEY_HOLD), Press(Keys.D1, at + gap, ShotCycle.KEY_HOLD), Press(Keys.LButton, at + gap + intra, hold) }; }).ToArray());
                else Record(p, PlayMode.Segurar, Math.Max(s.N("cycle"), (shots - 1) * gap + hold + intra), Enumerable.Range(0, shots).Select(i => Press(Keys.LButton, i * gap, hold)).ToArray());
                break;
            case "cadence":
                CadenceApplier.Apply(new Cadence { Interval = s.N("interval"), Hold = s.N("hold"), TrimDy = s.Has("trimDy") ? s.N("trimDy") : 0, JitterPct = s.Has("jitterPct") ? s.N("jitterPct") : 0 }, p);
                break;
            case "movement":
                var keys = ((IList)s.Params["keys"]).Cast<Dictionary<string, object>>().Select(k => Press(KeyOf((string)k["k"]), Convert.ToInt32(k["atMs"]), Convert.ToInt32(k["holdMs"])));
                if (s.Has("lmbHold")) keys = keys.Concat(new[] { Press(Keys.LButton, 0, s.N("lmbHold")) });
                Record(p, s.Has("cycle") ? PlayMode.Automatico : PlayMode.Toque, s.Has("cycle") ? s.N("cycle") : 0, keys.ToArray());
                break;
        }
        if (s.Kind == "recoil" || s.Kind == "hybrid")
        {
            // cada passo começa no seu t e se espalha, de tick em tick, até o próximo passo ou o próximo tiro
            double by = Convert.ToDouble(s.Params["amplitude"], CultureInfo.InvariantCulture), x = 0, y = 0;
            int gap = s.N("gap"), tick = s.N("tick");
            var steps = ((IList)s.Params["steps"]).Cast<IList>().Select(v => v.Cast<object>().Select(o => Convert.ToInt32(o)).ToArray()).ToList();
            for (int i = 0; i < steps.Count; i++)
            {
                int t = steps[i][0], end = (t / gap + 1) * gap;
                if (steps[i][2] == 0) continue; // dy 0: passo sem evento
                if (i + 1 < steps.Count) end = Math.Min(end, steps[i + 1][0]);
                double dx = steps[i][1] * by, dy = steps[i][2] * by;
                int slots = Math.Max(1, (end - t) / tick), parts = Math.Max(1, Math.Min(slots, (int)Math.Ceiling(Math.Max(Math.Abs(dx), dy) - 1e-9))); // 1 px ou mais por evento
                for (int k = 0; k < parts; k++) p.Traco.Add(new KeyPoint { T = t + k * slots / parts * tick, X = x + dx * (k + 1) / parts, Y = y + dy * (k + 1) / parts });
                x += dx; y += dy;
            }
            p.Traco.Add(new KeyPoint { T = s.N("shots") * gap, X = x, Y = y }); // só marca o fim
            p.Degraus = true;
            p.Modo = PlayMode.Segurar; p.Disparo = FireMode.Cadencia; p.SegurarMs = s.N("hold"); p.CadenciaRpm = 60000.0 / s.N("gap");
            p.UmaVez = s.N("shots") > 1; // pente cheio: no fim do padrão, espera soltar
        }
        if (s.Kind == "crosshair" || s.Kind == "hybrid")
        {
            p.MiraEstilo = CrosshairStyle.X; p.MiraT = p.MiraPonto = false;
            p.MiraBraco = s.N("arm"); p.MiraVao = s.N("gapPx"); p.MiraEspessura = s.N("thickness"); p.MiraOpacidade = s.N("opacity");
            p.MiraCor = ColorTranslator.FromHtml((string)s.Params["color"]); p.MiraDx = s.N("dx"); p.MiraDy = s.N("dy"); p.MiraLigada = s.Yes("enabled");
        }
        p.Normalize();
        p.Fonte = s.Source;
        p.Selo = SealOf(p);
        return p;
    }

    static Keys Slot(Script s, string name) { return ShotCycle.SLOT_KEYS[s.N(name)]; }
    static ButtonEvent[] Press(Keys k, int at, int hold) { return new[] { new ButtonEvent { T = at, Key = k, Down = true }, new ButtonEvent { T = at + hold, Key = k } }; }

    static void Record(Profile p, PlayMode mode, int length, params ButtonEvent[][] presses)
    {
        p.Modo = mode; p.Disparo = FireMode.Gravado;
        p.Eventos = presses.SelectMany(e => e).OrderBy(e => e.T).ToList();
        int end = Math.Max(length, (int)p.Eventos.Last().T + Trace.Tick);
        p.Traco = new List<KeyPoint> { new KeyPoint(), new KeyPoint { T = (end + Trace.Tick - 1) / Trace.Tick * Trace.Tick } }; // parado: só marca a duração
    }

    // tudo o que o motor injeta; a mira na tela fica de fora porque a pessoa pode ajustá-la
    static string SealOf(Profile p)
    {
        var c = CultureInfo.InvariantCulture;
        var text = new StringBuilder(string.Join("|", p.Fonte, p.Modo, p.Disparo, p.BotaoDisparo, p.Gatilho, p.CadenciaRpm.ToString("R", c), p.SegurarMs, p.SoltarMs, p.Tiros, p.Ciclos, p.IntervaloMs, p.UmaVez,
            p.Velocidade.ToString("R", c), p.MultX.ToString("R", c), p.MultY.ToString("R", c), p.CalX.ToString("R", c), p.CalY.ToString("R", c), p.GravX.ToString("R", c), p.GravY.ToString("R", c), p.Humanizar, p.Semente,
            p.CicloClasse, p.CicloClique, p.CicloT1, p.CicloT3, p.CicloT5, p.CicloMs, p.CicloRemira, p.CicloSemMira, p.CicloSlotA, p.CicloSlotB));
        // só quando existem: o selo dos perfis de versões anteriores continua valendo
        if (p.Disparo == FireMode.Pulsos) text.Append('|').Append(string.Join(",", p.PulsoIntervalo, p.PulsoSegurar, p.PulsoTrimDy, p.PulsoJitter));
        if (p.Degraus) text.Append("|degraus");
        foreach (var k in p.Traco) text.Append('|').Append(k.T).Append(',').Append(k.X.ToString("0.###", c)).Append(',').Append(k.Y.ToString("0.###", c));
        foreach (var e in p.Eventos) text.Append('|').Append(e.T.ToString("0.###", c)).Append(',').Append(e.Key).Append(e.Down ? '+' : '-');
        return Hash(text.ToString());
    }

    public static bool Broken(Profile p) { return p.Fonte != null && p.Selo != SealOf(p); }

    // Um acionamento, sem enviar nada: tempo, ação e posição da mira. Vazio = só muda o desenho da mira.
    public static List<string[]> Timeline(Script s)
    {
        var all = new List<string[]>();
        Action<double, string, string> line = (ms, what, where) => all.Add(new[] { ms.ToString("0") + " ms", what, where });
        if (s.Macro != null)
        {
            var m = s.Macro; double t = 0;
            if (m.Tipo == Config.Mouse) { line(0, "Aperta " + m.Botao, ""); line(m.Segurar, "Solta " + m.Botao, ""); line(m.Intervalo, "Repete", ""); return all; }
            foreach (var x in m.Passos)
            {
                string when = m.Modo == Config.ByPhase ? x.Fase : "";
                if (x.Acao == Config.Click || x.Acao == Config.Down) line(t, "Aperta " + x.Tecla, when);
                if (x.Acao == Config.Click) t += x.Segurar;
                if (x.Acao == Config.Click || x.Acao == Config.Up) line(t, "Solta " + x.Tecla, when);
                t += x.Esperar;
            }
            line(t, m.Modo == Config.WhileHeld || m.Modo == Config.Toggle ? "Repete" : "Fim", "");
            return all;
        }
        var p = Build(s, null);
        if (UsesCycle(p))
        {
            int gun = p.CicloT1 + p.CicloT3;
            line(0, "Seu clique é o tiro" + (p.CicloSemMira ? "" : ", com o botão direito seguro"), "");
            line(p.CicloClique, "Solta Mouse esquerdo", "");
            foreach (var k in new[] { new[] { p.CicloT1, p.CicloSlotA }, new[] { gun, p.CicloSlotB } }) { line(k[0], "Aperta " + k[1], ""); line(k[0] + ShotCycle.KEY_HOLD, "Solta " + k[1], ""); }
            if (p.CicloRemira) { line(gun + p.CicloT5, "Solta Mouse direito", ""); line(gun + p.CicloT5 + ShotCycle.RESCOPE_UP, "Aperta Mouse direito, se ainda estiver seguro", ""); }
            line(p.CicloMs, "Repete se o esquerdo continuar seguro", "");
        }
        else if (s.Kind != "crosshair")
        {
            long x = 0, y = 0;
            bool pulse = p.Disparo == FireMode.Pulsos;
            Func<string> place = () => x == 0 && y == 0 ? "" : x + ", " + y;
            foreach (var i in Plan.Build(p, pulse ? 5 : 1))
            {
                x += i.Dx; y += i.Dy;
                if (p.Degraus && (i.Dx != 0 || i.Dy != 0)) line(i.Ms, "Move " + i.Dx + ", " + i.Dy + " px", place());
                if (i.Key != Keys.None) line(i.Ms, (i.Down ? "Aperta " : "Solta ") + Config.KeyMap.First(k => k.Value == i.Key).Key, place());
            }
            if (pulse) line(5 * p.PulsoIntervalo, "Continua enquanto o botão estiver seguro", place()); else line(p.Traco.Last().T, "Fim", place());
        }
        return all;
    }

    public static string DryRun(Script s)
    {
        return "SEQUÊNCIA: " + s.Name + "\r\n\r\n" + (s.Kind == "crosshair" ? "Só muda o desenho da mira na tela.\r\n" : string.Concat(Timeline(s).Select(r => r[0].PadLeft(9) + "  " + r[1] + (r[2] == "" ? "" : "   mira (" + r[2] + ") px") + "\r\n")));
    }

    public static bool UsesCycle(Profile p) { return p.CicloSemMira || p.CicloRemira; }
}
