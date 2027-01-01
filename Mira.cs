using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

class AimSettings
{
    [TypeConverter(typeof(ShortcutNames))] public string Iniciar { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string Pausar { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string Panico { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string Gravar { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string Calibrar { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string TrocarPerfil { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string AlternarHud { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string MiraNaTela { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string AjustarMira { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string CicloLigar { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string CicloRemira { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string Classe1 { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string Classe2 { get; set; }
    [TypeConverter(typeof(ShortcutNames))] public string Classe3 { get; set; }
    public string Titulo { get; set; }
    public string ProgramaDoJogo { get; set; } // jogo instalado onde a mira também aparece
    public bool RetomarSozinho { get; set; }
    public bool HudVisivel { get; set; }
    public string MarcarVolta { get; set; } // tecla da medição da sensibilidade; só vale durante ela
    public double SensOutro { get; set; } // sensibilidade que está no outro jogo
    public string JanelaVolta { get; set; } // título da última janela medida
    public double DistanciaPx { get; set; }
    public int CiclosTeste { get; set; }
    public double LimiteDesvio { get; set; }
    public string PerfilAtivo { get; set; }
    public int[] Municao { get; set; } // x, y, largura e altura na tela; null = não marcado
    public int[] Alvo { get; set; }
    public int Pente { get; set; }

    public AimSettings()
    {
        Iniciar = Pausar = Panico = Gravar = Calibrar = TrocarPerfil = AlternarHud = Config.None;
        Titulo = ProgramaDoJogo = PerfilAtivo = ""; RetomarSozinho = HudVisivel = true; DistanciaPx = 500; CiclosTeste = 1000; LimiteDesvio = 3; Pente = 30;
    }

    // F6 a F10; se uma macro já usa a tecla, vai com Ctrl
    public void DefaultKeys(ICollection<string> used)
    {
        Func<string, string> pick = k => !used.Contains(k) ? k : !used.Contains("Ctrl+" + k) ? "Ctrl+" + k : Config.None;
        Iniciar = pick("F6"); Pausar = pick("F7"); Panico = pick("F8"); Gravar = pick("F9");
        CrosshairKeys(used);
        Calibrar = MiraNaTela != "F10" ? pick("F10") : used.Contains("Ctrl+F10") ? Config.None : "Ctrl+F10";
        CycleKeys(used);
    }

    // arquivo de antes da mira na tela: ela fica com F10, e o Calibrar que estava lá vai para Ctrl+F10
    public void CrosshairKeys(ICollection<string> used)
    {
        var taken = new HashSet<string>(used.Concat(Shortcuts().Where(p => p.Name != "Calibrar").Select(p => (string)p.GetValue(this))));
        Func<string, string> pick = k => !taken.Contains(k) ? k : !taken.Contains("Ctrl+" + k) ? "Ctrl+" + k : Config.None;
        MiraNaTela = pick("F10"); AjustarMira = pick("F11");
        if (Calibrar == MiraNaTela) Calibrar = MiraNaTela == "F10" && !taken.Contains("Ctrl+F10") ? "Ctrl+F10" : Config.None;
    }

    public void CycleKeys(ICollection<string> used)
    {
        var taken = new HashSet<string>(used.Concat(Shortcuts().Select(p => (string)p.GetValue(this))));
        Func<string, string> pick = k => !taken.Contains(k) ? k : !taken.Contains("Ctrl+" + k) ? "Ctrl+" + k : Config.None;
        Classe1 = pick("F1"); Classe2 = pick("F2"); Classe3 = pick("F3"); CicloRemira = pick("F4"); CicloLigar = pick("F5");
    }

    // são teclas úteis do navegador (F5 recarrega): só valem com o ponteiro travado no jogo
    public bool ForCrosshair(string key) { return key == MiraNaTela || key == AjustarMira || key == Panico || key == TrocarPerfil || key == AlternarHud; }
    public bool OnlyInGame(string key) { return key == CicloLigar || key == CicloRemira || key == Classe1 || key == Classe2 || key == Classe3; }

    public AimSettings Normalize()
    {
        foreach (var p in Shortcuts()) if (!Config.Shortcuts.Contains((string)p.GetValue(this))) p.SetValue(this, Config.None);
        if (Config.IsWheel(Config.KeyOf(Calibrar))) Calibrar = Config.None; // mede enquanto a tecla está segura
        Titulo = (Titulo ?? "").Trim(); ProgramaDoJogo = (ProgramaDoJogo ?? "").Trim(); PerfilAtivo = PerfilAtivo ?? "";
        if (!(DistanciaPx >= 1 && DistanciaPx <= 100000)) DistanciaPx = 500;
        if (!(LimiteDesvio > 0)) LimiteDesvio = 3;
        Keys mark; if (!Config.KeyMap.TryGetValue(MarcarVolta ?? "", out mark)) MarcarVolta = "Insert";
        if (!(SensOutro >= 0 && SensOutro <= 1000)) SensOutro = 0;
        CiclosTeste = Math.Max(1, Math.Min(10000, CiclosTeste));
        Pente = Math.Max(0, Math.Min(200, Pente)); Municao = Area(Municao); Alvo = Area(Alvo);
        return this;
    }

    static int[] Area(int[] a) { return a != null && a.Length == 4 && a[2] > 3 && a[3] > 3 && a[2] <= 600 && a[3] <= 600 ? a : null; }

    public static IEnumerable<PropertyDescriptor> Shortcuts()
    {
        return TypeDescriptor.GetProperties(typeof(AimSettings)).Cast<PropertyDescriptor>().Where(p => p.Converter is ShortcutNames);
    }
}

// Perfis de movimento, gravação, reprodução, ciclo e mira fixa. Não tem tela: funciona igual com qualquer área aberta.
class AimHost : Control
{
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);

    readonly string settingsPath;
    readonly Func<ICollection<string>> macroKeys;
    readonly Action panic;
    readonly ProfileStore store;
    readonly AimSettings settings;
    readonly Player player = new Player();
    readonly Hud hud = new Hud();
    readonly Crosshair crosshair;
    readonly ShotCycle cycle = new ShotCycle();
    readonly System.Windows.Forms.Timer saveLook = new System.Windows.Forms.Timer { Interval = 500 }; // arrastar a barra não grava a cada passo
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
    readonly CalibratorForm calibrator;
    Profile playing;
    const string Recenter = "voltar ao centro"; // Ctrl+Shift+tecla de ajuste
    readonly Dictionary<int, string> hotkeys = new Dictionary<int, string>(); // id -> atalho registrado
    Profile profile;
    RawCapture capture;
    RawTrace raw;
    Keys calibrating;
    long countX, countY;
    bool active, nudging, nudgeKeys, gameKeys, installed; // installed: jogo instalado na frente, só valem as teclas da mira
    bool paused; // ligado, mas parado pela pessoa ou por outro que usa o mesmo botão: só a tecla ou religar retoma
    double recordingSince;
    double waiting; // desde quando uma mudança espera a volta terminar; -1 = já avisou
    string notice, refusal = ""; // aviso no jogo; último motivo de não ter começado, para não repetir
    Color noticeColor;
    DateTime noticeUntil;
    bool asked; // a tecla pediu para iniciar e a resposta ainda não apareceu
    readonly HashSet<string> takenTold = new HashSet<string>(); // os atalhos são registrados a cada volta ao jogo

    public AimHost(string folder, Func<ICollection<string>> macroKeys, Action panic)
    {
        this.macroKeys = macroKeys; this.panic = panic;
        settingsPath = Path.Combine(folder, "mira.json");
        Log.Folder = Path.Combine(folder, "logs");
        store = new ProfileStore(Path.Combine(folder, "profiles"));
        settings = LoadSettings();
        player.Window = () => Foreground.BrowserProblem(settings.Titulo);
        crosshair = new Crosshair(() => { var page = Foreground.Game(settings.Titulo); return page != IntPtr.Zero ? page : Foreground.Installed(settings.ProgramaDoJogo); }) { CanSample = () => Foreground.Installed(settings.ProgramaDoJogo) == IntPtr.Zero, Lost = EndNudge };
        cycle.Problem = () => Foreground.Game(settings.Titulo) == IntPtr.Zero ? T.GameNotFront : Foreground.PointerLocked() ? null : T.PointerFree;
        Input.LeftDown = cycle.Fire;
        calibrator = new CalibratorForm(this, settings, SaveSettings, cycle.Problem);
        Armed.Sources.Add(Arms);
        saveLook.Tick += (s, e) => FlushLook();

        var names = store.Names();
        foreach (var n in new[] { settings.PerfilAtivo }.Concat(names)) if (names.Contains(n) && Select(n)) break;
        if (profile == null) AddProfile(new Profile());
        if (Native.MouseAcceleration()) startNote = T.PointerPrecision;

        if (!IsHandleCreated) CreateHandle(); // os atalhos precisam da janela criada, mesmo escondida
        timer.Tick += (s, e) => Tick();
        timer.Start();
    }

    public void SettingsChanged()
    {
        settings.Normalize(); SaveSettings(); takenTold.Clear(); Unregister(); crosshair.Follow();
        Changed();
    }

    // ---- para as telas ----

    public event Action Changed = () => { };            // perfil ou ajuste mudou
    public event Action<Tone, string> Said = (t, s) => { };
    public Func<bool> OwnArea = () => false;             // a área aberta é de movimentos ou da mira: os atalhos valem nela também
    readonly string startNote;
    public string StartNote { get { return startNote; } }
    public AimSettings Settings { get { return settings; } }
    public bool Turning { get; private set; } // medindo a sensibilidade do outro jogo
    public bool Recording { get { return capture != null && calibrating == Keys.None && !Turning && !diagnosing; } }
    public double RecordingMs { get { return Clock.Now - recordingSince; } }
    public int Recorded { get { return raw == null ? 0 : raw.T.Count; } }
    public bool CycleOn { get { return cycle.On; } }
    public PlayState PlayerState { get { return player.State; } }
    public Player Player { get { return player; } }
    public ShotCycle Cycle { get { return cycle; } }
    SensForm sens;
    public void OpenSens(Icon icon) { if (sens == null) sens = new SensForm(this); sens.Icon = icon; sens.Open(); }

    public bool StartTurns(TurnCounter c)
    {
        if (capture != null) { Say(T.StopRecordingFirst, Tone.Warn); return false; }
        StopPlaying();
        Guarded(T.MeasureFailed, () => capture = RawCapture.Start(c.Move, c.Key));
        return Turning = capture != null;
    }

    public void StopTurns() { if (!Turning) return; Turning = false; EndCapture(); }

    bool diagnosing; // a janela que confere o envio está aberta

    public bool StartDiagnosis(SendLog log)
    {
        if (capture != null) { Say(T.StopRecordingFirst, Tone.Warn); return false; }
        Guarded(T.DiagnosisFailed, () => capture = RawCapture.Start((t, x, y) => { }, (t, k, d) => { }, log.Arrived));
        if (capture == null) return false;
        diagnosing = true; Native.Watch = log;
        return true;
    }

    public void StopDiagnosis() { Native.Watch = null; diagnosing = false; EndCapture(); }

    public void OpenCalibrator(Icon icon) { calibrator.Icon = icon; calibrator.Open(); }

    // Uma palavra para cada estado, com o marcador e o motivo
    public string StateText(out Mark mark, out Color color)
    {
        mark = Mark.Empty; color = Theme.Dim;
        if (player.State == PlayState.Rodando || cycle.Running) { mark = Mark.Full; color = Theme.Signal; return T.Running; }
        if (player.State == PlayState.Pausado) { color = Theme.Wait; return T.Waiting(player.Reason == "" ? T.PausedByYou : player.Reason); }
        if (Paused) { color = Theme.Wait; return T.Waiting(T.PausedByYou); }
        if (player.Busy || cycle.On || profile.Ligado) { color = Theme.Signal; return T.OnHe; }
        return T.Stopped;
    }

    public void Shutdown()
    {
        timer.Stop();
        StopPlaying();
        Unregister();
        Input.LeftDown = null;
        crosshair.Dispose();
        saveLook.Dispose();
        calibrator.Shutdown();
        if (sens != null) sens.Shutdown();
        hud.Dispose();
        store.EmptyTrash();
        Dispose();
    }

    void Say(string text, Tone tone = Tone.Info) { Flash(text, tone); Said(tone, text); }

    void Guarded(string what, Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Write(what + ": " + e); Say(T.Failed(what, e.Message), Tone.Error); }
    }

    // ---- ajustes e atalhos ----

    AimSettings LoadSettings()
    {
        try
        {
            if (File.Exists(settingsPath))
            {
                var saved = Files.FromJson<AimSettings>(File.ReadAllText(settingsPath)) ?? new AimSettings();
                if (saved.MiraNaTela == null) saved.CrosshairKeys(macroKeys());
                if (saved.CicloLigar == null) saved.CycleKeys(macroKeys());
                return saved.Normalize();
            }
        }
        catch (Exception e)
        {
            if (e is IOException || e is UnauthorizedAccessException) throw;
            File.Copy(settingsPath, settingsPath + ".invalida", true);
        }
        var s = new AimSettings();
        s.DefaultKeys(macroKeys());
        return s;
    }

    void SaveSettings() { Guarded(T.SaveSettings, () => Files.WriteAtomic(settingsPath, Files.ToJson(settings))); }

    public IEnumerable<string> UsedKeys() { return AimSettings.Shortcuts().Select(p => (string)p.GetValue(settings)).Where(k => k != Config.None); }

    static Keys BaseKey(string shortcut) { Keys k; return Config.KeyMap.TryGetValue(shortcut.Substring(shortcut.IndexOf('+', Math.Min(1, shortcut.Length - 1)) + 1), out k) ? k : Keys.None; }

    // Só com o jogo em foco (ou tocando/gravando): fora dele, F6 a F10 continuam dos outros programas.
    void Register()
    {
        if (Native.Isolated) return;
        var taken = new HashSet<string>(macroKeys());
        gameKeys = Foreground.PointerLocked();
        nudgeKeys = profile.MiraLigada; // com a mira desligada, F11 continua sendo a tela cheia do navegador
        var adjust = BaseKey(settings.AjustarMira);
        if (nudgeKeys && !Config.IsMouse(adjust) && RegisterHotKey(Handle, 1, 6 | 0x4000, (uint)adjust)) hotkeys.Add(1, Recenter);
        // combinações primeiro; depois a tecla sozinha, que também vale com Shift/Ctrl/Alt apertados no jogo
        foreach (var name in UsedKeys().Distinct().OrderBy(k => Modifier(k) == 0))
        {
            if (name == settings.AjustarMira && !nudgeKeys || settings.OnlyInGame(name) && !gameKeys || installed && !settings.ForCrosshair(name)) continue;
            var key = BaseKey(name);
            if (Config.IsMouse(key) || taken.Contains(name)) continue; // botão e roda do mouse chegam por Pressed
            bool any = false;
            for (uint m = 0; m < 8; m++)
            {
                if (Modifier(name) != 0 ? m != Modifier(name) : m != 0 && taken.Any(t => Modifier(t) == m && BaseKey(t) == key)) continue;
                if (key == Keys.F4 && (m & 1) != 0 && Modifier(name) == 0) continue; // Alt+F4 continua fechando
                int id = hotkeys.Count + 1;
                if (!RegisterHotKey(Handle, id, m | 0x4000, (uint)key)) continue;
                hotkeys.Add(id, name);
                any = true;
            }
            if (!any && takenTold.Add(name)) Say(T.TakenByOther(name), Tone.Warn);
        }
    }

    static uint Modifier(string s) { return s.StartsWith("Alt+") ? 1u : s.StartsWith("Ctrl+") ? 2u : s.StartsWith("Shift+") ? 4u : 0u; }

    void Unregister()
    {
        foreach (var id in hotkeys.Keys) UnregisterHotKey(Handle, id);
        hotkeys.Clear();
        active = false;
    }

    protected override void WndProc(ref Message m)
    {
        string name;
        if (m.Msg == 0x312 && hotkeys.TryGetValue((int)m.WParam, out name)) Act(name);
        base.WndProc(ref m);
    }

    // teclas vistas pela janela principal: serve aos botões do mouse e ao que o Windows não deixou registrar
    public void Pressed(IEnumerable<string> names)
    {
        if (active) foreach (var n in names.Where(n => !hotkeys.ContainsValue(n)).ToList()) Act(n);
    }

    // ---- perfis do catálogo ----

    public Profile Current { get { return profile; } }
    public bool InGame { get { return Turning || player.State == PlayState.Rodando || player.State == PlayState.Pausado || cycle.Running || Foreground.Game(settings.Titulo) != IntPtr.Zero && Foreground.PointerLocked(); } }
    public string KeyFor(Profile p) { return p.CicloRemira || p.CicloSemMira ? settings.CicloLigar : p.Disparo == FireMode.Nenhum ? settings.MiraNaTela : settings.Iniciar; }

    // os que vieram do catálogo e os que estão ligados
    public List<Profile> Marked()
    {
        var all = new List<Profile>();
        foreach (var n in store.Names())
            try { var p = store.Load(n); if (p.Fonte != null || p.Ligado) all.Add(p); }
            catch (Exception e) { Log.Write("perfil " + n + " ilegível: " + e.Message); }
        return all;
    }

    // replace: nome do perfil que esta versão substitui, ou null
    public void UseCatalog(Profile p, string replace, bool select)
    {
        if (replace == null) p.Nome = store.FreeName(p.Normalize().Nome); else p.Nome = replace;
        select |= profile.Nome == p.Nome;
        if (select) StopPlaying();
        store.Save(p);
        if (select) Select(p.Nome); else { ShowProfile(); }
    }

    public void SelectProfile(string name) { StopPlaying(); Select(name); }

    // ---- ligar e desligar ----

    // segurar um botão ou atirar já basta; os outros modos esperam a tecla
    static bool StartsAlone(Profile p) { return p.Ligado && !p.SoMira && (Catalog.UsesCycle(p) || FireTrigger(p) != Keys.None); }
    public bool Paused { get { return paused && StartsAlone(profile); } set { paused = value; } }

    public string TextOf(string name) { FlushLook(); return store.Text(name); }

    // grava retratos de volta, letra por letra
    public void PutBack(IEnumerable<KeyValuePair<string, string>> texts)
    {
        foreach (var t in texts)
        {
            bool mine = string.Equals(profile.Nome, t.Key, StringComparison.OrdinalIgnoreCase);
            if (mine) StopPlaying(); // antes de gravar: ele ainda pode salvar o perfil de agora
            store.Put(t.Key, t.Value);
            if (mine) Select(t.Key);
        }
        ShowProfile();
    }

    public void SetOn(bool on)
    {
        if (!on) StopPlaying();
        profile.Ligado = on;
        SaveProfile();
        if (on) Claim();
        ShowProfile();
    }

    // pergunta já na janela se outra macro usa o mesmo botão, em vez de deixar para o meio do jogo
    public void Claim()
    {
        paused = false;
        if (!StartsAlone(profile)) return;
        bool shots = Catalog.UsesCycle(profile);
        paused = true;
        Armed.Start(new Arm { Group = shots ? Armed.Cycle : Armed.Playing, Name = T.TheProfile(profile.Label), Trigger = shots ? Keys.LButton : FireTrigger(profile) }, Toast, () => paused = false);
    }

    // O que está ligado começa quando o jogo está em uso e para quando ele sai da frente.
    public Func<bool> Ready; // jogo na frente e ponteiro travado; o teste troca
    void KeepOn()
    {
        if (!StartsAlone(profile)) return;
        bool ready = Ready == null ? Foreground.BrowserProblem(settings.Titulo) == null && Foreground.PointerLocked() : Ready();
        if (!ready) { if (player.State == PlayState.Armado) StopPlayer(); return; }
        if (paused || calibrator.Busy || capture != null || KeyDialog.Active || Catalog.Broken(profile)) return;
        bool shots = Catalog.UsesCycle(profile);
        if (shots ? cycle.On : player.Busy) return;
        string empty = shots ? null : profile.Problem();
        if (empty != null) { if (empty != refusal) Flash(T.ProfileStopped(profile.Nome, empty, true), Tone.Warn); refusal = empty; return; } // senão tentaria a cada Tick
        paused = true; // se algo impedir, fala uma vez só; a tecla tenta de novo
        if (shots) ToggleCycle(true); else Play();
    }

    public void StopByHand() { StopPlaying(); paused = profile.Ligado; }

    // a cópia assume o lugar do item, e o perfil onde ele estava volta ao que era
    void AddOwn(Profile p, string suffix)
    {
        var old = profile;
        bool item = old.Fonte != null && old.Ligado;
        p.Own(); p.Nome = (item && old.Item != null ? old.Item : old.Nome) + suffix; p.Ligado = item && !old.SoMira;
        AddProfile(p);
        if (!item || profile == old || profile.Nome == old.Nome) return;
        Guarded(T.SaveProfile, () => { if (old.Antes != null) store.Put(old.Nome, old.Antes); else { old.Ligado = false; store.Save(old); } });
        Changed();
    }

    // o perfil ativo fica, sem o vínculo; os outros são apagados
    public void DropCatalog(string name)
    {
        if (profile.Nome == name)
        {
            string before = TextOf(name);
            StopPlaying(); profile.Own(); SaveProfile();
            Undo.Push(T.Removed(name), () => Guarded(T.RestoreFailed, () => PutBack(new Dictionary<string, string> { { name, before } })));
        }
        else
        {
            string kept = store.Trash(name);
            Undo.Push(T.Removed(name), () => Guarded(T.RestoreFailed, () => { store.Restore(kept, name); ShowProfile(); }));
        }
        ShowProfile();
    }

    bool Locked()
    {
        if (profile.Fonte == null) return false;
        Toast(T.CatalogLocked);
        return true;
    }

    bool Broken()
    {
        if (!Catalog.Broken(profile)) return false;
        Toast(T.BrokenProfile);
        return true;
    }

    void Act(string name)
    {
        if (name == Config.None || KeyDialog.Active || settings.OnlyInGame(name) && !gameKeys || installed && name != Recenter && !settings.ForCrosshair(name)) return;
        if (calibrator.Busy && name != settings.Panico) { Toast(T.MeasuringBusy(settings.Panico)); return; }
        if (name == settings.Panico) { panic(); Say(T.AllStopped); }
        else if (name == settings.CicloLigar) ToggleCycle();
        else if (name == settings.CicloRemira) { if (Locked()) return; profile.CicloRemira = !profile.CicloRemira; CycleChanged(T.Rescope(profile.CicloRemira)); }
        else if (name == settings.Classe1) SetClass(ShotClass.Ferrolho);
        else if (name == settings.Classe2) SetClass(ShotClass.SemiAutomatica);
        else if (name == settings.Classe3) SetClass(ShotClass.Qualquer);
        else if (name == settings.Iniciar)
        {
            if (player.Busy) { string was = playing.Nome; StopByHand(); Flash(T.ProfileStopped(was, "", false)); }
            else { refusal = ""; Play(() => asked = true); }
        }
        else if (name == settings.Pausar)
        {
            if (!player.Busy) return;
            bool was = player.State == PlayState.Pausado && (player.Reason == "" || player.Reason == "pausado"); // parado pela tecla, não pelo jogo
            player.TogglePause();
            Flash(was ? T.ProfileResumed(playing.Nome) : T.ProfilePaused(playing.Nome));
        }
        else if (name == settings.Gravar) ToggleRecording();
        else if (name == settings.Calibrar) StartCalibration(BaseKey(name));
        else if (name == settings.TrocarPerfil) { if (NextProfile()) Flash(T.InUse(profile.Label)); }
        else if (name == Recenter) MoveCrosshair(0, 0);
        else if (name == settings.MiraNaTela) ToggleCrosshair();
        else if (name == settings.AjustarMira) { if (nudging) EndNudge(); else StartNudge(); }
        else if (name == settings.AlternarHud)
        {
            bool on = !settings.HudVisivel;
            settings.HudVisivel = true; Flash(T.NoticeIs(on)); // a própria troca sempre aparece
            settings.HudVisivel = on; SettingsChanged();
        }
    }

    void Tick()
    {
        if (Native.Isolated) return;
        bool target = Foreground.BrowserProblem(settings.Titulo) == null;
        bool front = Foreground.Installed(settings.ProgramaDoJogo) != IntPtr.Zero;
        if (front != installed) { Unregister(); installed = front; }
        bool wanted = !KeyDialog.Active && (target || front || player.Busy || capture != null || OwnArea());
        if (wanted && !active) { active = true; Register(); }
        else if (!wanted && active) Unregister();
        else if (active && gameKeys != Foreground.PointerLocked()) { Unregister(); active = true; Register(); }
        if (calibrating != Keys.None && !Input.IsDown(calibrating)) FinishCalibration();
        KeepOn();
        TellPlayer(target);
        TellPending();
        ShowHud();
    }

    void ShowHud()
    {
        if (nudging)
        {
            hud.Display(T.Nudging, "X: " + profile.MiraDx.ToString("+0;-0;0") + " Y: " + profile.MiraDy.ToString("+0;-0;0"), Theme.Signal, Foreground.MonitorBounds(), profile);
            return;
        }
        var text = Armed.OwnWindow() ? null : Notice;
        if (text == null) hud.Hide(); else hud.Display("", text, noticeColor, Foreground.MonitorBounds());
    }

    // Só no jogo. Com o aviso desligado, passa só o que não funcionou; na janela, a faixa e a lista já mostram.
    public void Flash(string text, Tone tone = Tone.Info)
    {
        if (Armed.OwnWindow() || tone == Tone.Info && !settings.HudVisivel) return;
        notice = text; noticeColor = tone == Tone.Info ? Theme.Signal : tone == Tone.Warn ? Theme.Wait : Theme.Error;
        noticeUntil = DateTime.Now.AddSeconds(tone == Tone.Info ? 2.5 : 6);
    }

    public string Notice { get { return DateTime.Now < noticeUntil ? notice : null; } } // null = nada na tela

    // Iniciar só pede: quem sabe se começou, e por que não, é a reprodução
    void TellPlayer(bool target)
    {
        if (player.State != PlayState.Parado) { if (asked) Flash(T.ProfileStarted(playing.Nome)); asked = false; refusal = ""; return; }
        if (player.Busy) return; // ainda abrindo
        if (player.Reason != "") { if (player.Reason != refusal && (asked || target)) Flash(T.ProfileStopped(playing.Nome, player.Reason, asked), Tone.Warn); refusal = player.Reason; }
        else if (asked) Flash(T.ProfileStarted(playing.Nome)); // curto demais para ser visto rodando
        asked = false;
    }

    // volta curta troca sem ninguém notar; só a longa precisa de explicação
    void TellPending()
    {
        if (!player.Pending || player.State != PlayState.Rodando) waiting = 0;
        else if (waiting == 0) waiting = Clock.Now;
        else if (waiting > 0 && Clock.Now - waiting > 1000) { waiting = -1; Say(T.NextRound); }
    }

    // ---- ciclo de disparo ----

    public void Toast(string text) { Say(text, Tone.Warn); }

    // alone: começou porque o jogo entrou na frente; não é novidade para quem joga
    public void ToggleCycle(bool alone = false)
    {
        if (cycle.On) { cycle.On = false; paused = profile.Ligado; Say(T.CycleOff); Changed(); }
        else if (!Broken()) Armed.Start(new Arm { Group = Armed.Cycle, Name = T.TheCycle, Trigger = Keys.LButton }, Toast, () => { cycle.On = true; paused = false; if (!alone) Say(T.CycleOn_); Changed(); });
    }

    public static Keys FireTrigger(Profile p) { return p.Disparo != FireMode.Nenhum && p.Modo == PlayMode.Segurar ? Config.KeyMap[p.Gatilho] : Keys.None; } // só mover a mira não dá tiro duplo

    IEnumerable<Arm> Arms()
    {
        if (cycle.On) yield return new Arm { Group = Armed.Cycle, Name = T.theCycle, Trigger = Keys.LButton, Off = () => cycle.On = false };
        if (player.Busy && playing != null) yield return new Arm { Group = Armed.Playing, Name = T.theProfile(playing.Nome), Trigger = FireTrigger(playing), Off = StopPlayer };
    }

    public string[] Names() { return store.Names(); }

    // Perfil do catálogo ou de outro tipo vira cópia: o original continua igual. Devolve o nome gravado.
    public string SaveCadence(Cadence c)
    {
        var p = Copy(profile);
        bool copy = p.Fonte != null || p.Disparo != FireMode.Pulsos;
        CadenceApplier.Apply(c, p);
        if (copy) AddOwn(p, T.CalibratedSuffix);
        else { StopPlaying(); profile = p; SaveProfile(); ShowProfile(); }
        return profile.Nome;
    }

    public void SetClass(ShotClass c) { if (Locked()) return; profile.CicloClasse = c; CycleChanged(T.ClassIs(c)); }

    void CycleChanged(string text)
    {
        cycle.Current = profile.ShotSettings();
        Say(text);
        SaveProfile();
        Changed();
    }

    // ---- mira na tela ----

    // a tela mudou a aparência: aparece na hora, vai para o disco quando a mão para
    public void LookEdited() { ShowCrosshair(); saveLook.Stop(); saveLook.Start(); }

    void FlushLook() { if (saveLook.Enabled) { saveLook.Stop(); SaveProfile(); } }

    void ShowCrosshair()
    {
        crosshair.Configure(profile);
        if (active && nudgeKeys != profile.MiraLigada) { Unregister(); active = true; Register(); }
    }

    public void ToggleCrosshair()
    {
        EndNudge();
        profile.MiraLigada = !profile.MiraLigada;
        ShowCrosshair(); // antes do disco: a mira aparece na hora
        SaveProfile();
        Changed();
    }

    void StartNudge()
    {
        if (!profile.MiraLigada) return;
        if (!crosshair.OverGame) { Say(T.NudgeInGame, Tone.Warn); return; }
        nudging = crosshair.Adjusting = true;
        Input.Arrows = k =>
        {
            int step = Input.IsDown(Keys.ShiftKey) ? 10 : 1;
            int x = k == Keys.Left ? -step : k == Keys.Right ? step : 0, y = k == Keys.Up ? -step : k == Keys.Down ? step : 0;
            BeginInvoke((Action)(() => Nudge(x, y)));
        };
        ShowHud();
    }

    void Nudge(int x, int y)
    {
        if (!nudging) return;
        profile.MiraDx += x; profile.MiraDy += y;
        crosshair.Follow();
        ShowHud();
    }

    void EndNudge()
    {
        if (!nudging) return;
        Input.Arrows = null;
        nudging = crosshair.Adjusting = false;
        SaveProfile();
        Changed();
    }

    public void MoveCrosshair(int x, int y)
    {
        profile.MiraDx = x; profile.MiraDy = y;
        crosshair.Follow();
        SaveProfile();
        Changed();
    }

    // ---- reprodução ----

    public void Play(Action started = null)
    {
        if (capture != null) { Say(T.StopRecordingFirst, Tone.Warn); return; }
        if (Broken()) return;
        var p = Copy(profile);
        Armed.Start(new Arm { Group = Armed.Playing, Name = T.TheProfile(p.Nome), Trigger = FireTrigger(p) }, Toast, () =>
        {
            player.AutoResume = settings.RetomarSozinho;
            playing = p; paused = false;
            player.Start(p);
            if (started != null) started();
        });
    }

    // O perfil em uso mudou: o que está tocando recebe uma cópia nova, sem parar. Para só quando não há o que continuar.
    void Follow()
    {
        if (!player.Busy) return;
        var p = Copy(profile);
        if (p.Problem() != null || p.Ligado && (Catalog.UsesCycle(p) || !StartsAlone(p))) { StopPlayer(); return; }
        // o novo gatilho é de outro que está ligado: pergunta como em qualquer início
        if (FireTrigger(p) != FireTrigger(playing) && Armed.Against(Armed.Playing, FireTrigger(p)).Count > 0) { StopPlayer(); if (p.Ligado) Claim(); else Play(); return; }
        playing = p;
        player.Change(p);
    }

    static Profile Copy(Profile p) { return Files.FromJson<Profile>(Files.ToJson(p)).Normalize(); }

    public bool Playing { get { return player.State == PlayState.Rodando || cycle.Running; } }

    // parada pedida: o motivo que sobrou de antes não é notícia
    void StopPlayer() { player.Stop(); refusal = player.Reason; asked = false; }

    public void StopPlaying()
    {
        calibrator.Cancel(); StopTurns();
        cycle.On = false;
        EndNudge();
        FlushLook();
        StopPlayer();
        if (calibrating != Keys.None) { calibrating = Keys.None; EndCapture(); }
        else if (capture != null) ToggleRecording();
    }

    // ---- gravação e calibração ----

    void EndCapture() { var c = capture; capture = null; if (c != null) Guarded(T.Capture_, c.Stop); }

    public void ToggleRecording()
    {
        if (calibrating != Keys.None || Turning) return;
        if (diagnosing) { Say(T.CloseDiagnosis, Tone.Warn); return; }
        if (capture == null)
        {
            if (Locked()) return;
            StopPlayer();
            recordingSince = Clock.Now;
            var data = raw = new RawTrace();
            var ignored = new HashSet<Keys>(UsedKeys().Select(BaseKey));
            Guarded(T.RecordFailed, () => capture = RawCapture.Start(
                (t, x, y) => { data.T.Add(Math.Round(t, 3)); data.Dx.Add(x); data.Dy.Add(y); },
                (t, k, d) => { if (!ignored.Contains(k)) data.Eventos.Add(new ButtonEvent { T = Math.Round(t, 3), Key = k, Down = d }); }));
            if (capture != null) Flash(T.RecordingOn);
        }
        else
        {
            EndCapture();
            KeepRecording(raw);
        }
        Changed();
    }

    public void KeepRecording(RawTrace raw)
    {
        var result = Copy(profile);
        Trace.Compress(raw, result);
        if (raw.T.Count == 0 && result.Eventos.Count == 0) Say(T.NothingRecorded, Tone.Warn);
        else Guarded(T.SaveRecording, () =>
        {
            string name = profile.Nome, before = Files.ToJson(profile);
            var rawBefore = store.LoadRaw(name);
            bool had = profile.Traco.Count + profile.Eventos.Count > 0;
            store.SaveRecording(result, raw);
            profile = result;
            Say(T.Recorded(profile.Traco.Count));
            if (had) Undo.Push(T.RecordedOver(name), () => Guarded(T.RestoreFailed, () => { if (rawBefore != null) store.PutRaw(name, rawBefore); PutBack(new Dictionary<string, string> { { name, before } }); }));
        });
        ShowProfile();
    }

    public void Recompress()
    {
        if (Locked()) return;
        Guarded(T.RedoFailed, () =>
        {
            var data = store.LoadRaw(profile.Nome);
            if (data == null) { Say(T.NoRecording, Tone.Warn); return; }
            var result = Copy(profile);
            double gx = result.GravX, gy = result.GravY;
            Trace.Compress(data, result);
            result.GravX = gx; result.GravY = gy; // a gravação continua sendo a mesma
            store.Save(result);
            profile = result;
            Say(T.Redone(profile.Traco.Count));
        });
        ShowProfile();
        Follow();
    }

    void StartCalibration(Keys key)
    {
        if (capture != null || Locked()) return;
        StopPlayer();
        countX = countY = 0;
        Guarded(T.MeasureFailed, () => capture = RawCapture.Start(
            (t, x, y) => { if (Input.IsDown(key)) { countX += x; countY += y; } }, (t, k, d) => { }));
        if (capture != null) { calibrating = key; Flash(T.MeasuringNow); }
    }

    void FinishCalibration()
    {
        calibrating = Keys.None;
        EndCapture();
        bool horizontal = Math.Abs(countX) >= Math.Abs(countY); // o eixo é o que mais andou
        long counts = Math.Abs(horizontal ? countX : countY);
        if (counts < 20) { Say(T.MeasureIgnored, Tone.Warn); return; }
        double factor = settings.DistanciaPx / counts;
        profile.Calibrate(horizontal, factor);
        SaveProfile();
        Say(T.Measured(horizontal, factor));
        ShowProfile();
    }

    // resultado para a tela; falso = passou do limite
    public bool TestDrift(out string text)
    {
        var r = DriftReport.Run(profile, settings.CiclosTeste);
        bool ok = r.Drift < settings.LimiteDesvio;
        text = T.Drift(ok, settings.CiclosTeste, r.Drift, settings.LimiteDesvio);
        Log.Write("teste de desvio \"" + profile.Nome + "\" " + text);
        return ok;
    }

    // atraso medido na última reprodução ou no último ciclo, em ms; -1 = ainda não houve
    public double Delay(out int count)
    {
        var s = player.Busy ? null : player.Stats; count = 0;
        if (s != null && s.Count > 0) { count = s.Count; return s.Percentile(0.95); }
        if (!cycle.Running && cycle.Stats.Count > 0) { count = cycle.Stats.Count; return cycle.Stats.Percentile(0.95); }
        return -1;
    }

    // ---- perfis ----

    void SaveProfile() { Guarded(T.SaveProfile, () => store.Save(profile)); }

    void ShowProfile()
    {
        cycle.Current = profile.ShotSettings();
        ShowCrosshair();
        Changed();
    }

    bool Select(string name)
    {
        bool manual = profile == null || !profile.Ligado, wasPlaying = player.Busy && manual, wasOn = cycle.On && manual;
        StopPlaying();
        bool ok = false;
        Guarded(T.OpenProfile(name), () => { profile = store.Load(name); ok = true; });
        if (profile == null) return false;
        ShowProfile();
        if (!ok) return false;
        paused = false;
        settings.PerfilAtivo = profile.Nome;
        SaveSettings();
        cycle.On = wasOn && !profile.Ligado && !Catalog.Broken(profile);
        if (wasPlaying && !profile.Ligado) Play(); // o que está ligado começa por KeepOn
        return true;
    }

    bool NextProfile()
    {
        var names = store.Names();
        return Select(names[(Array.IndexOf(names, profile.Nome) + 1) % names.Length]);
    }

    public void AddProfile(Profile p)
    {
        p.Normalize();
        p.Nome = store.FreeName(p.Nome);
        bool ok = false;
        Guarded(T.CreateProfile, () => { store.Save(p); ok = true; });
        if (ok) Select(p.Nome);
        else if (profile == null) { profile = p; ShowProfile(); }
    }

    public void DuplicateProfile()
    {
        if (Broken()) return;
        string source = profile.Nome;
        AddOwn(Copy(profile), T.CopySuffix); // a cópia é da pessoa: editável e sem atualização do catálogo
        if (profile.Nome != source) Guarded(T.CopyRecording, () => store.CopyRaw(source, profile.Nome));
    }

    // age na hora; a gravação espera em "removidos" até o programa fechar
    public void RemoveProfile()
    {
        StopPlaying();
        string name = profile.Nome, kept = null;
        Guarded(T.RemoveFailed, () => kept = store.Trash(name));
        if (kept == null) return;
        var next = store.Names().FirstOrDefault();
        if (next == null || !Select(next)) AddProfile(new Profile());
        Undo.Push(T.Removed(name), () => Guarded(T.RestoreFailed, () => { StopPlaying(); Select(store.Restore(kept, name)); }));
    }

    // sai sem criar outro Desfazer: quem chama já está desfazendo
    public void Discard(string name)
    {
        if (!Names().Contains(name)) return;
        if (profile.Nome == name) { StopPlaying(); var next = Names().FirstOrDefault(n => n != name); if (next == null || !Select(next)) AddProfile(new Profile()); }
        Guarded(T.RemoveFailed, () => store.Trash(name));
        ShowProfile();
    }

    public void RenameProfile(string name)
    {
        string old = profile.Nome;
        profile.Nome = name;
        Guarded(T.RenameFailed, () => store.Rename(old, profile));
        settings.PerfilAtivo = profile.Nome;
        SaveSettings();
        ShowProfile();
        Follow();
    }

    // a tela já escreveu no perfil
    public void ProfileEdited() { profile.Normalize(); SaveProfile(); ShowProfile(); Follow(); }

    public void Import(string file) { Guarded(T.ImportFailed, () => { var p = ProfileStore.ReadFile(file); p.Antes = null; p.Ligado = p.SoMira = false; AddProfile(p); }); }
    public void Export(string file) { Guarded(T.ExportFailed, () => { var p = Copy(profile); p.Antes = null; p.Ligado = p.SoMira = false; Files.WriteAtomic(file, Files.ToJson(p)); }); }
}
