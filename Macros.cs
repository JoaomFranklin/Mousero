using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;

enum MacroState { Off, On, Running, Waiting, Broken }

// Macros, conjuntos e atalhos delas. Não tem tela: funciona igual com a janela fechada.
class MacroHost
{
    const int TapMs = 200; // aperto do mouse mais curto que isto é um clique normal, a macro não interfere
    readonly string path;
    public readonly DataSet Ds;
    public readonly DataRow Settings;
    public readonly AimHost Aim;
    readonly Timer timer = new Timer { Interval = 10 };
    readonly Dictionary<int, Runner> running = new Dictionary<int, Runner>();
    readonly HashSet<int> armed = new HashSet<int>(); // ligadas: de mouse com gatilho, ou de passos em Liga/desliga
    readonly Dictionary<int, System.Diagnostics.Stopwatch> pressing = new Dictionary<int, System.Diagnostics.Stopwatch>();
    readonly List<InputEvent> recorded = new List<InputEvent>();
    System.Diagnostics.Stopwatch recordClock;
    bool programOk = true, loading;
    int[] rearm = new int[0]; // ligadas antes de gravar passos; voltam no fim
    public readonly string StartWarning;
    public DataRow RecordingTo { get; private set; }
    volatile Dictionary<Keys, Keys[]> instead = new Dictionary<Keys, Keys[]>(); // botão trocado -> outras teclas dos passos; lido na thread do hook
    public Func<bool> InGame, OwnWindow = Input.OverOwnWindow; // trocáveis no teste

    public event Action Changed = () => { };                 // dados mudaram
    public event Action<Tone, string> Said = (t, s) => { };
    public Func<bool> Editing = () => false;                 // digitando num campo: só F1 a F12 valem como atalho

    public MacroHost(string configPath)
    {
        path = configPath;
        Ds = Config.Load(path, out StartWarning);
        Settings = Ds.Tables["ajuste"].Rows[0];
        Aim = new AimHost(Path.GetDirectoryName(path), MacroKeys, StopAll);
        InGame = () => Foreground.Game(Aim.Settings.Titulo) != IntPtr.Zero && Foreground.PointerLocked();
        Input.Replace = Replaces;
        Armed.Sources.Add(Arms);
        foreach (DataTable t in Ds.Tables) { t.RowChanged += (s, e) => Save(); t.RowDeleted += (s, e) => Save(); }
        timer.Tick += (s, e) => Poll();
    }

    public void Start() { Input.Start(); timer.Start(); }

    public IEnumerable<DataRow> Rows { get { return Ds.Tables["macro"].Rows.Cast<DataRow>().Where(r => r.RowState != DataRowState.Deleted && r.RowState != DataRowState.Detached); } }
    static bool Alive(DataRow m) { return m != null && m.RowState != DataRowState.Detached && m.RowState != DataRowState.Deleted; }

    void Save()
    {
        if (loading) return;
        try { Config.Save(Ds, path); }
        catch (Exception e) { Said(Tone.Error, T.Failed(T.SaveSettings, e.Message)); }
        Changed();
    }

    // várias mudanças, uma gravação
    void Together(Action change) { loading = true; try { change(); } finally { loading = false; } Save(); }

    // ---- edição ----

    public DataRow Add(string type)
    {
        DataRow m = null;
        Together(() =>
        {
            m = Config.AddMacro(Ds, type, FreeName(type == Config.Mouse ? T.NewRepeat : T.NewSequence));
            if (type == Config.Mouse) m["Gatilho"] = "Mouse esquerdo";
            else Config.AddStep(Ds, m["id"], "Mouse esquerdo", Config.Click, 30, 100);
        });
        return m;
    }

    string FreeName(string name)
    {
        string result = name;
        for (int i = 2; Rows.Any(r => (string)r["Nome"] == result); i++) result = name + " " + i;
        return result;
    }

    public void Set(DataRow m, string field, object value)
    {
        if (!Alive(m) || Equals(m[field], value)) return;
        if (field == "Gatilho" && (string)m["Tipo"] == Config.Mouse) armed.Remove((int)m["id"]); // sem tecla de segurar ela clicaria sozinha: pede para ligar de novo
        // mesma tecla para ligar e desligar continua assim
        Together(() => { if (field == "Ligar" && (string)m["Tipo"] == Config.Mouse && Equals(m["Desligar"], m["Ligar"])) m["Desligar"] = value; m[field] = value; });
    }

    public DataRow Duplicate(DataRow m)
    {
        DataRow copy = null;
        Together(() =>
        {
            if ((string)m["Tipo"] == Config.Sequence) { copy = Config.Duplicate(Ds, m); copy["Gatilho"] = m["Gatilho"]; return; }
            copy = Config.AddMacro(Ds, Config.Mouse, m["Nome"] + T.CopySuffix);
            foreach (var c in new[] { "Gatilho", "Botao", "Intervalo", "Segurar", "Camada" }) copy[c] = m[c]; // sem atalho, para não ligar junto com a original
        });
        return copy;
    }

    // de arquivo ou do catálogo, já conferido; entra desligada
    public DataRow Insert(MacroModel x)
    {
        DataRow m = null;
        Together(() => m = x.AddTo(Ds, FreeName(x.Nome)));
        return m;
    }

    public void Remove(DataRow m)
    {
        if (!Alive(m)) return;
        if (RecordingTo == m) StopRecording();
        int id = (int)m["id"];
        armed.Remove(id); StopRunner(id);
        var row = m.ItemArray;
        var children = Config.StepRows(m).Select(s => s.ItemArray).ToList();
        string name = (string)m["Nome"];
        Together(() => { foreach (var s in Config.StepRows(m).ToList()) s.Delete(); m.Delete(); });
        Undo.Push(T.RemovedShe(name), () => Together(() => { Ds.Tables["macro"].Rows.Add(row); foreach (var s in children) Ds.Tables["passo"].Rows.Add(s); }));
    }

    public DataRow AddStep(DataRow m)
    {
        DataRow s = null;
        Together(() => s = Config.AddStep(Ds, m["id"], "Mouse esquerdo", Config.Click, 30, 100));
        return s;
    }

    public void SetStep(DataRow s, string field, object value) { if (Alive(s) && !Equals(s[field], value)) Together(() => s[field] = value); }

    public void RemoveStep(DataRow s) { RemoveSteps(new[] { s }); }

    public void RemoveSteps(IEnumerable<DataRow> passos)
    {
        var gone = passos.Where(Alive).ToList();
        if (gone.Count == 0) return;
        var rows = gone.Select(s => s.ItemArray).ToList();
        string what = gone.Count == 1 ? T.StepRemoved(Config.StepRows(gone[0].GetParentRow("passos")).ToList().IndexOf(gone[0]) + 1) : T.StepsRemoved(gone.Count);
        Together(() => { foreach (var s in gone) s.Delete(); });
        int macro = Ds.Tables["passo"].Columns["macro"].Ordinal;
        Undo.Push(what, () => Together(() => { foreach (var row in rows) if (Rows.Any(r => Equals(r["id"], row[macro]))) Ds.Tables["passo"].Rows.Add(row); }));
    }

    // o mesmo valor em vários passos: uma gravação, um Desfazer
    public void SetSteps(IEnumerable<DataRow> passos, string campo, object valor)
    {
        var old = passos.Where(s => Alive(s) && !Equals(s[campo], valor)).ToDictionary(s => (int)s["id"], s => s[campo]);
        if (old.Count == 0) return;
        Action<Func<int, object>> put = value => Together(() => { foreach (int id in old.Keys) { var s = Ds.Tables["passo"].Rows.Find(id); if (s != null) s[campo] = value(id); } });
        put(id => valor);
        Undo.Push(T.StepsChanged(old.Count), () => put(id => old[id]));
    }

    public bool MoveStep(DataRow m, int from, int delta) { return MoveSteps(m, new[] { from }, delta > 0 ? from + delta + 1 : from + delta); }

    // para: antes de qual passo da lista de agora o bloco entra, de 0 ao total de passos (no fim); fase: o momento que os levados passam a ter. false = nada mudou
    public bool MoveSteps(DataRow macro, int[] de, int para, string fase = null)
    {
        var steps = Config.StepRows(macro).ToList();
        if (para < 0 || para > steps.Count || de.Any(i => i < 0 || i >= steps.Count)) return false;
        var all = Enumerable.Range(0, steps.Count);
        var order = all.Where(i => i < para && !de.Contains(i)).Concat(all.Where(de.Contains)).Concat(all.Where(i => i >= para && !de.Contains(i))).ToArray(); // quem fica em cada lugar
        if (order.SequenceEqual(all) && (fase == null || de.All(i => (string)steps[i]["Fase"] == fase))) return false;
        var ids = steps.Select(s => (int)s["id"]).ToArray(); // a ordem é a do id: troca-se o conteúdo, não a linha
        var before = all.Select(i => fase != null && de.Contains(i) ? (string)steps[i]["Fase"] : null).ToArray();
        Shuffle(ids, order, order.Select(i => de.Contains(i) ? fase : null).ToArray());
        Undo.Push(T.StepsMoved(de.Distinct().Count()), () => Shuffle(ids, all.Select(i => Array.IndexOf(order, i)).ToArray(), before));
        return true;
    }

    // fases: o momento de cada lugar depois da troca; null = o que o passo já tinha
    void Shuffle(int[] ids, int[] order, string[] fases)
    {
        var t = Ds.Tables["passo"];
        var rows = ids.Select(id => t.Rows.Find(id)).ToArray();
        if (rows.Contains(null)) return; // a macro já não existe
        var fields = t.Columns.Cast<DataColumn>().Where(c => c.ColumnName != "id" && c.ColumnName != "macro").ToList();
        var old = rows.Select(r => fields.Select(f => r[f]).ToArray()).ToArray();
        Together(() =>
        {
            for (int i = 0; i < rows.Length; i++)
            {
                for (int f = 0; f < fields.Count; f++) rows[i][fields[f]] = old[order[i]][f];
                if (fases[i] != null) rows[i]["Fase"] = fases[i];
            }
        });
    }

    // ---- gravação de passos ----

    public long RecordingMs { get { return recordClock == null ? 0 : recordClock.ElapsedMilliseconds; } }
    public int RecordedSteps { get { lock (recorded) return Config.FromRecording(recorded).Count; } }

    public void StartRecording(DataRow m)
    {
        rearm = armed.ToArray();
        StopAll(); Aim.Paused = false; // gravar passos não é pedir para parar o que está ligado
        RecordingTo = m;
        recorded.Clear();
        var clock = recordClock = System.Diagnostics.Stopwatch.StartNew();
        Input.Listener = (k, down) => { if (k != Keys.F12) lock (recorded) recorded.Add(new InputEvent { Key = k, Down = down, Ms = clock.ElapsedMilliseconds }); };
        Changed();
    }

    // acrescenta no fim: gravar de novo não apaga o que já existe
    public void StopRecording()
    {
        if (RecordingTo == null) return;
        Input.Listener = null;
        List<Step> result;
        lock (recorded) result = Config.FromRecording(recorded);
        var to = RecordingTo;
        RecordingTo = null;
        foreach (var m in Rows.Where(m => rearm.Contains((int)m["id"]))) armed.Add((int)m["id"]);
        Together(() => { foreach (var s in result) Config.AddStep(Ds, to["id"], Config.KeyMap.First(k => k.Value == s.Key).Key, s.Action, s.Hold, s.Wait); });
        Aim.Flash(T.StepsRecorded(result.Count));
    }

    // ---- estado para a tela ----

    // A sequência que começa direto pelo atalho não tem o que desligar: responde sempre.
    public static bool Direct(DataRow m) { return (string)m["Tipo"] == Config.Sequence && (string)m["Gatilho"] == Config.None && (string)m["Modo"] != Config.Toggle; }

    // Trocar o clique, ou atirar ao soltar, fora do jogo atrapalharia o uso normal do mouse.
    static bool InGameOnly(DataRow m) { return (string)m["Tipo"] == Config.Sequence && ((string)m["Modo"] == Config.Instead || (string)m["Modo"] == Config.Release); }

    // Vezes só conta em quem dispara uma vez: os outros modos já repetem sozinhos.
    public static bool UsesTimes(DataRow m) { return (string)m["Tipo"] == Config.Sequence && new[] { Config.Once, Config.Instead, Config.Release }.Contains((string)m["Modo"]); }

    // Em No lugar do clique, o aperto seria engolido antes de se saber se o toque é duplo ou longo. Clique repetido sem tecla de segurar não tem o que tocar.
    public static bool UsesTap(DataRow m) { return (string)m["Tipo"] == Config.Sequence ? (string)m["Modo"] != Config.Instead : (string)m["Gatilho"] != Config.None; }
    public static string TapOf(DataRow m) { return UsesTap(m) ? (string)m["Toque"] : Config.TapNormal; }

    // null = pronta para ligar
    public static string Missing(DataRow m)
    {
        if ((string)m["Ligar"] == Config.None) return T.NeedsShortcut;
        var hold = (string)m["Gatilho"];
        if (hold != Config.None && (hold == (string)m["Ligar"] || hold == (string)m["Desligar"])) return T.SameKeyTwice;
        if (InGameOnly(m) && !(Config.KeyMap.ContainsKey(hold) && Config.KeyMap[hold] <= Keys.XButton2)) return T.NeedsMouseButton;
        if (Direct(m) && (string)m["Modo"] == Config.WhileHeld && !Config.KeyMap.ContainsKey((string)m["Ligar"])) return T.NeedsSingleKey; // segurar só faz sentido com uma tecla
        return (string)m["Tipo"] == Config.Sequence && m.GetChildRows("passos").Length == 0 ? T.NeedsStep : null;
    }

    public bool Enabled(DataRow m) { return Direct(m) ? Missing(m) == null : IsOn(m); }

    public MacroState StateOf(DataRow m, out string why)
    {
        why = null;
        bool on = Enabled(m);
        if (IsAlive((int)m["id"])) return MacroState.Running;
        if (on && !InLayer(m)) { why = T.OtherSet((string)m["Camada"]); return MacroState.Waiting; }
        if (on) return MacroState.On;
        why = Missing(m);
        return why == null ? MacroState.Off : MacroState.Broken;
    }

    public int OnCount { get { return Rows.Count(Enabled); } }
    public bool Any { get { return armed.Count > 0 || running.Values.Any(r => r.Alive); } }

    // tecla que dispara a macro; None = roda sozinha depois de ligada
    public static Keys TriggerOf(DataRow m)
    {
        var fire = (string)m["Gatilho"];
        if (fire == Config.None && (string)m["Tipo"] == Config.Sequence && (string)m["Modo"] != Config.Toggle) fire = (string)m["Ligar"];
        Keys k;
        return Config.KeyMap.TryGetValue(fire, out k) ? k : Keys.None;
    }

    IEnumerable<Arm> Arms()
    {
        return Rows.Where(m => armed.Contains((int)m["id"])).Select(m => new Arm { Group = Armed.Macros, Name = T.theMacro((string)m["Nome"]), Trigger = TriggerOf(m), Off = () => Switch(m, false) });
    }

    public ICollection<string> MacroKeys()
    {
        return new HashSet<string>(Rows.SelectMany(m => new[] { (string)m["Ligar"], (string)m["Desligar"], (string)m["Gatilho"] })
            .Concat(Config.Layers.Select(l => (string)Settings["Atalho" + l])).Where(k => k != Config.None));
    }

    // ---- execução ----

    public void Poll()
    {
        if (KeyDialog.Active) return; // a tecla apertada é a resposta da janela, não um comando
        bool editing = RecordingTo == null && Editing();
        var pressed = new HashSet<string>();
        foreach (var k in Config.KeyMap)
            if (Input.TakePress(k.Value) && (!editing || (k.Value >= Keys.F1 && k.Value <= Keys.F12)))
                pressed.Add(k.Key);

        programOk = Foreground.Matches((string)Settings["Programa"], (string)Settings["Titulo"]);
        if (RecordingTo != null) { if (pressed.Contains("F12")) StopRecording(); return; }
        ApplyModifiers(pressed);
        Aim.Pressed(pressed);
        if (Any && pressed.Contains(Aim.Settings.Panico)) { StopAll(); Said(Tone.Info, T.AllStopped); Aim.Flash(T.AllStopped); } // as macros agem em qualquer programa; parar também
        foreach (var layer in Config.Layers) if (pressed.Contains((string)Settings["Atalho" + layer])) { Settings["Camada"] = layer; Aim.Flash(T.InUse(T.SetName(layer))); }
        foreach (var m in Rows.ToList())
            if (!InLayer(m)) { pressing.Remove((int)m["id"]); StopRunner((int)m["id"]); }
            else if ((string)m["Tipo"] == Config.Mouse) PollMouse(m, pressed); else PollSequence(m, pressed);
        if (!programOk) foreach (var r in running.Values.Where(r => r.Alive)) r.Stop();
        instead = programOk ? Rows.Where(m => InGameOnly(m) && (string)m["Modo"] == Config.Instead && armed.Contains((int)m["id"]) && InLayer(m) && Missing(m) == null)
            .GroupBy(TriggerOf).ToDictionary(g => g.Key, g => g.SelectMany(Config.Steps).Select(s => s.Key).Where(k => k != g.Key).Distinct().ToArray()) : new Dictionary<Keys, Keys[]>();
    }

    // Na thread do hook. Com o dedo num botão que os passos usam (mira aberta à mão), o clique segue normal.
    bool Replaces(Keys k)
    {
        Keys[] others;
        return instead.TryGetValue(k, out others) && !others.Any(Input.IsDown) && InGame();
    }

    // Ctrl+1 em uso vale só como Ctrl+1; sem ninguém usando a combinação, a tecla vale sozinha mesmo com Ctrl apertado
    void ApplyModifiers(HashSet<string> pressed)
    {
        if (pressed.Count == 0) return;
        var used = new HashSet<string>(MacroKeys().Concat(Aim.UsedKeys()));
        foreach (var mod in Config.Modifiers.Where(m => Input.IsDown(Config.KeyMap[m])))
            foreach (var key in pressed.ToList())
                if (used.Contains(mod + "+" + key)) { pressed.Remove(key); pressed.Add(mod + "+" + key); }
    }

    bool InLayer(DataRow m) { return (string)m["Camada"] == Config.AllLayers || Equals(m["Camada"], Settings["Camada"]); }

    // não dispara com esta janela em uso, nem fora do programa escolhido
    bool Blocked() { return !programOk || OwnWindow(); }

    void PollMouse(DataRow m, HashSet<string> pressed)
    {
        int id = (int)m["id"];
        string on = (string)m["Ligar"], off = (string)m["Desligar"], hold = (string)m["Gatilho"];
        if (off == Config.None) off = on;
        bool isOn = IsOn(m);
        if (pressed.Contains(isOn ? off : on)) Switch(m, !isOn);
        if (hold != Config.None) PollHold(m, hold, IsOn(m), pressed); else KeepRunning(m, id);
    }

    void PollSequence(DataRow m, HashSet<string> pressed)
    {
        int id = (int)m["id"];
        string key = (string)m["Ligar"], mode = (string)m["Modo"];
        string fire = (string)m["Gatilho"];
        if (fire != Config.None) // "Ligar" só arma; quem dispara os passos é a outra tecla
        {
            if (pressed.Contains(key)) Switch(m, !armed.Contains(id));
            if (!armed.Contains(id)) { pressing.Remove(id); StopRunner(id); return; }
            key = fire;
        }
        else if (mode != Config.Toggle) armed.Remove(id);

        if (mode == Config.Instead) { if (Input.TakeReplaced(Config.KeyMap[key]) && !Busy) StartRunner(m, Keys.None); return; }
        if (mode == Config.Release) { PollRelease(m, key, pressed); return; }
        bool fired = pressed.Contains(key) && !Blocked();
        if (mode == Config.WhileHeld) PollHold(m, key, key != Config.None, pressed);
        else if (mode == Config.Once) { if (fired && !IsAlive(id)) StartRunner(m, Config.KeyMap.ContainsKey(key) ? Config.KeyMap[key] : Keys.None); }
        else if (fire != Config.None)
        {
            if (fired && IsAlive(id)) StopRunner(id);
            else if (fired) StartRunner(m, Keys.None);
        }
        else
        {
            if (pressed.Contains(key)) Switch(m, !armed.Contains(id));
            KeepRunning(m, id);
        }
    }

    // ligada e sem tecla de segurar: faz pausa enquanto esta janela está em uso, para não clicar nos próprios botões, e fora do programa escolhido
    void KeepRunning(DataRow m, int id)
    {
        if (!armed.Contains(id) || Blocked()) StopRunner(id);
        else if (!IsAlive(id) && !StartRunner(m, Keys.None)) armed.Remove(id);
    }

    void PollHold(DataRow m, string holdName, bool on, HashSet<string> pressed)
    {
        int id = (int)m["id"];
        Keys key;
        bool down = Config.KeyMap.TryGetValue(holdName, out key) && Input.IsDown(key);
        if (!on || !down) { pressing.Remove(id); StopRunner(id); return; }
        if (pressed.Contains(holdName) && !Blocked()) pressing[id] = System.Diagnostics.Stopwatch.StartNew();
        bool isMouse = key <= Keys.XButton2;
        if (!IsAlive(id) && pressing.ContainsKey(id) && pressing[id].ElapsedMilliseconds >= (isMouse ? TapMs : 0))
        {
            pressing.Remove(id);
            StartRunner(m, key);
        }
    }

    // Um clique curto continua sendo só um clique; segurado, os passos saem quando o dedo solta.
    void PollRelease(DataRow m, string key, HashSet<string> pressed)
    {
        int id = (int)m["id"];
        if (pressed.Contains(key)) { pressing.Remove(id); if (!Busy && InGame()) pressing[id] = System.Diagnostics.Stopwatch.StartNew(); }
        if (Input.IsDown(Config.KeyMap[key]) || !pressing.ContainsKey(id)) return;
        bool held = pressing[id].ElapsedMilliseconds >= TapMs;
        pressing.Remove(id);
        if (held && !Busy && InGame()) StartRunner(m, Keys.None);
    }

    // uma sequência por vez: duas juntas embaralhariam mira e troca de arma
    bool Busy { get { return running.Values.Any(r => r.Alive); } }

    bool IsAlive(int id) { Runner r; return running.TryGetValue(id, out r) && r.Alive; }
    void StopRunner(int id) { if (IsAlive(id)) running[id].Stop(); }

    // ligada (mesmo esperando segurar, ou em pausa) ou rodando
    bool IsOn(DataRow m)
    {
        int id = (int)m["id"];
        return armed.Contains(id) || (string)m["Gatilho"] == Config.None && IsAlive(id);
    }

    public void Switch(DataRow m, bool on)
    {
        if (!Alive(m)) return;
        int id = (int)m["id"];
        var missing = Missing(m);
        if (on && missing != null) Refuse(m, missing);
        else if (Direct(m)) Said(Tone.Info, T.DirectSequence((string)m["Nome"], (string)m["Ligar"]));
        else if (!on) { armed.Remove(id); StopRunner(id); Aim.Flash(T.MacroIs((string)m["Nome"], false)); }
        else Armed.Start(new Arm { Group = Armed.Macros, Name = T.TheMacro((string)m["Nome"]), Trigger = TriggerOf(m) }, Aim.Toast, () => { if (Alive(m)) { Input.TakeReplaced(TriggerOf(m)); armed.Add(id); Aim.Flash(T.MacroIs((string)m["Nome"], true)); } });
    }

    void Refuse(DataRow m, string why)
    {
        var text = T.CannotTurnOn((string)m["Nome"], why);
        Said(Tone.Error, text); Aim.Flash(text, Tone.Error);
    }

    bool StartRunner(DataRow m, Keys trigger)
    {
        var error = Config.Check(m);
        if (error != null) { Refuse(m, Missing(m) ?? error); return false; }
        var rival = Armed.Against(Armed.Macros, TriggerOf(m)).FirstOrDefault(); // o gatilho mudou depois de ligar, ou a macro não tem liga/desliga
        if (rival != null) { Aim.Toast(T.DidNotFire((string)m["Nome"], rival.Name, Armed.KeyName(rival.Trigger))); return false; }
        bool once = (string)m["Tipo"] == Config.Sequence && (string)m["Modo"] != Config.WhileHeld && (string)m["Modo"] != Config.Toggle;
        var steps = Config.Steps(m);
        if (once && steps[0].Key == trigger && steps[0].Action == Config.Click)
        {
            // o primeiro passo é o clique que o usuário acabou de dar: não clica de novo, só espera o tempo dele
            steps[0] = new Step { Action = Config.Pause, Wait = steps[0].Hold + steps[0].Wait };
        }
        running[(int)m["id"]] = new Runner(steps, once, once ? Keys.None : trigger);
        return true;
    }

    public void StopAll()
    {
        armed.Clear(); pressing.Clear(); instead = new Dictionary<Keys, Keys[]>();
        foreach (var r in running.Values) r.Stop();
        Aim.StopByHand();
    }

    public void Shutdown()
    {
        rearm = new int[0]; StopRecording();
        timer.Stop();
        Save();
        StopAll();
        Aim.Shutdown();
    }
}

// Última remoção primeiro; vale até o programa fechar
static class Undo
{
    class Entry { public string Text; public Action Back; }
    static readonly Stack<Entry> all = new Stack<Entry>();
    static Entry last;
    public static Action<string> Pushed = t => { };
    public static Action<string> Done = t => { };

    public static void Push(string text, Action back) { all.Push(last = new Entry { Text = text, Back = back }); Pushed(text); }
    public static bool Any { get { return all.Count > 0; } }
    public static void Back() { if (all.Count == 0) return; var e = all.Pop(); e.Back(); Done(e.Text); }
    public static void Clear() { all.Clear(); }
}

// O que é só da janela: tamanho, lugar, área, blocos abertos. Fica à parte dos arquivos da 1.1.
static class Prefs
{
    public class Data
    {
        public int X, Y, Largura, Altura, Area;
        public bool Maximizada, Chuva = true, AvisouBandeja;
        public List<string> Abertos = new List<string>();
    }

    static string file;
    public static Data Now = new Data();

    public static void Load(string folder)
    {
        file = Path.Combine(folder, "interface.json");
        Now = new Data();
        try { if (File.Exists(file)) Now = Files.FromJson<Data>(File.ReadAllText(file)) ?? Now; }
        catch (Exception e) { Log.Write("interface: " + e.Message); } // volta ao tamanho inicial
        if (Now.Abertos == null) Now.Abertos = new List<string>();
        if (!File.Exists(file)) Keep(folder);
    }

    // primeira vez desta versão: guarda uma cópia do que a anterior gravou
    static void Keep(string folder)
    {
        var old = new[] { "config.xml", "mira.json", @"catalog\state.json" }.Select(f => Path.Combine(folder, f)).Where(File.Exists).ToList();
        var profiles = Path.Combine(folder, "profiles");
        if (Directory.Exists(profiles)) old.AddRange(Directory.GetFiles(profiles));
        var to = Path.Combine(folder, "copia-da-versao-anterior");
        if (old.Count == 0 || Directory.Exists(to)) return;
        foreach (var f in old)
        {
            var target = Path.Combine(to, f.Substring(folder.TrimEnd('\\').Length + 1));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(f, target);
        }
    }

    public static void Save()
    {
        if (file == null) return;
        try { Files.WriteAtomic(file, Files.ToJson(Now)); }
        catch (Exception e) { Log.Write("interface: " + e.Message); } // o tamanho da janela não pode atrapalhar a macro
    }

    public static bool IsOpen(string id) { return Now.Abertos.Contains(id); }
    public static void SetOpen(string id, bool open) { Now.Abertos.Remove(id); if (open) Now.Abertos.Add(id); Save(); }
}
