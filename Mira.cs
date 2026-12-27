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
    const string Keys_ = "1. Atalhos", Target = "2. Jogo", Test = "3. Calibração e teste", Shot_ = "4. Atalhos do ciclo de disparo";
    [Category(Keys_), DisplayName("Iniciar / parar"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Iniciar { get; set; }
    [Category(Keys_), DisplayName("Pausar"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Pausar { get; set; }
    [Category(Keys_), DisplayName("Pânico (para tudo)"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Panico { get; set; }
    [Category(Keys_), DisplayName("Gravar"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Gravar { get; set; }
    [Category(Keys_), DisplayName("Calibrar (segurar)"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Calibrar { get; set; }
    [Category(Keys_), DisplayName("Trocar perfil"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string TrocarPerfil { get; set; }
    [Category(Keys_), DisplayName("Mostrar aviso na tela"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string AlternarHud { get; set; }
    [Category(Keys_), DisplayName("Mira na tela"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string MiraNaTela { get; set; }
    [Category(Keys_), DisplayName("Ajustar mira na tela"), Description("Setas movem 1 px, Shift+seta 10 px. Com Ctrl+Shift junto, volta ao centro. Só vale com a mira na tela ligada."), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))]
    public string AjustarMira { get; set; }
    [Category(Shot_), DisplayName("Ligar / desligar"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string CicloLigar { get; set; }
    [Category(Shot_), DisplayName("Re-mira automática"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string CicloRemira { get; set; }
    [Category(Shot_), DisplayName("Classe: ferrolho"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Classe1 { get; set; }
    [Category(Shot_), DisplayName("Classe: semiautomática"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Classe2 { get; set; }
    [Category(Shot_), DisplayName("Classe: qualquer"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(ShortcutNames))] public string Classe3 { get; set; }
    [Category(Target), DisplayName("Título da aba contém"), Description("Vazio = qualquer aba do navegador.")] public string Titulo { get; set; }
    [Category(Target), DisplayName("Retomar sozinho"), Description("Continua quando o jogo volta ao foco.")] public bool RetomarSozinho { get; set; }
    [Category(Target), DisplayName("Aviso na tela")] public bool HudVisivel { get; set; }
    [Category(Test), DisplayName("Distância conhecida (px)"), Description("Quanto a mira andou enquanto você segurava o atalho de calibrar.")] public double DistanciaPx { get; set; }
    [Category(Test), DisplayName("Ciclos do teste")] public int CiclosTeste { get; set; }
    [Category(Test), DisplayName("Limite de desvio (px)")] public double LimiteDesvio { get; set; }
    [Browsable(false)] public string PerfilAtivo { get; set; }
    [Browsable(false)] public int[] Municao { get; set; } // x, y, largura e altura na tela; null = não marcado
    [Browsable(false)] public int[] Alvo { get; set; }
    [Browsable(false)] public int Pente { get; set; }

    public AimSettings()
    {
        Iniciar = Pausar = Panico = Gravar = Calibrar = TrocarPerfil = AlternarHud = Config.None;
        Titulo = PerfilAtivo = ""; RetomarSozinho = HudVisivel = true; DistanciaPx = 500; CiclosTeste = 1000; LimiteDesvio = 3; Pente = 30;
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
    public bool OnlyInGame(string key) { return key == CicloLigar || key == CicloRemira || key == Classe1 || key == Classe2 || key == Classe3; }

    public AimSettings Normalize()
    {
        foreach (var p in Shortcuts()) if (!Config.Shortcuts.Contains((string)p.GetValue(this))) p.SetValue(this, Config.None);
        Titulo = (Titulo ?? "").Trim(); PerfilAtivo = PerfilAtivo ?? "";
        if (!(DistanciaPx >= 1 && DistanciaPx <= 100000)) DistanciaPx = 500;
        if (!(LimiteDesvio > 0)) LimiteDesvio = 3;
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

// Janela "Mira": perfis por arma, gravação do movimento relativo, calibração e teste.
class AimForm : Form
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
    readonly CrosshairForm look;
    readonly ShotCycle cycle = new ShotCycle();
    readonly System.Windows.Forms.Timer saveLook = new System.Windows.Forms.Timer { Interval = 500 }; // arrastar a barra não grava a cada passo
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
    readonly ComboBox list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 220, Margin = new Padding(3, 6, 3, 3) };
    readonly PropertyGrid profileGrid = Props(), settingsGrid = Props();
    readonly TraceCanvas canvas = new TraceCanvas { Dock = DockStyle.Fill };
    readonly Label status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, Padding = new Padding(4, 4, 0, 0) }; // até 3 linhas; o texto inteiro fica em full
    readonly TextBox full = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Height = 130, BorderStyle = BorderStyle.FixedSingle, Visible = false, AccessibleName = "Atalhos e última mensagem" };
    readonly Button more;
    readonly CalibratorForm calibrator;
    Profile playing;
    readonly Button record, led;
    const string Recenter = "voltar ao centro"; // Ctrl+Shift+tecla de ajuste
    readonly Dictionary<int, string> hotkeys = new Dictionary<int, string>(); // id -> atalho registrado
    Profile profile;
    RawCapture capture;
    RawTrace raw;
    Keys calibrating;
    long countX, countY;
    bool active, loading, quitting, nudging, nudgeKeys, gameKeys;
    DateTime toastUntil; // aviso que aparece mesmo com o HUD escondido
    string message = "";
    DateTime messageUntil;

    public AimForm(string folder, Func<ICollection<string>> macroKeys, Action panic)
    {
        this.macroKeys = macroKeys; this.panic = panic;
        settingsPath = Path.Combine(folder, "mira.json");
        Log.Folder = Path.Combine(folder, "logs");
        store = new ProfileStore(Path.Combine(folder, "profiles"));
        settings = LoadSettings();
        player.Window = () => Foreground.BrowserProblem(settings.Titulo);
        crosshair = new Crosshair(() => Foreground.Game(settings.Titulo)) { Lost = EndNudge };
        cycle.Problem = () => Foreground.Game(settings.Titulo) == IntPtr.Zero ? "o jogo não está em foco" : Foreground.PointerLocked() ? null : "o ponteiro não está travado";
        Input.LeftDown = cycle.Fire;
        look = new CrosshairForm(() => profile, () => { ShowCrosshair(); saveLook.Stop(); saveLook.Start(); }, () => MoveCrosshair(0, 0), settings, () => SettingsChanged());
        calibrator = new CalibratorForm(this, settings, SaveSettings, cycle.Problem);
        Armed.Sources.Add(Arms);
        saveLook.Tick += (s, e) => FlushLook();

        SuspendLayout();
        Text = "Mousero: mira"; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Consolas", 9f);
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1120, 760); MinimumSize = new Size(640, 400);
        record = Btn("● Gravar", ToggleRecording);
        led = Btn("", ToggleCrosshair);
        var bar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        bar.Controls.AddRange(new Control[] { list, Btn("+ Novo", () => AddProfile(new Profile())), Btn("+ Luneta", () => AddProfile(new Profile { Nome = "Luneta", MiraLigada = true })), Btn("Duplicar", DuplicateProfile), Btn("Remover", RemoveProfile),
            Btn("Importar", Import), Btn("Exportar", Export), record, Btn("Recomprimir", Recompress), Btn("Testar desvio", TestDrift), Btn("Medir cadência", () => { calibrator.Icon = Icon; calibrator.Open(); }), led, Btn("Configurar mira na tela", OpenCrosshair) });
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 58)); left.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        left.Controls.Add(profileGrid); left.Controls.Add(settingsGrid);
        var middle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42)); middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        middle.Controls.Add(left, 0, 0); middle.Controls.Add(canvas, 1, 0);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // sem isto um texto comprido alargaria a página
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        more = Btn("Ver tudo ▾", () => { full.Visible = !full.Visible; more.Text = full.Visible ? "Recolher ▴" : "Ver tudo ▾"; });
        var foot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foot.Controls.Add(status, 0, 0); foot.Controls.Add(more, 1, 0);
        layout.Controls.Add(bar); layout.Controls.Add(middle); layout.Controls.Add(foot); layout.Controls.Add(full);
        var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, AutoScrollMinSize = new Size(560, 520) }; // menor que isso, rola
        page.Controls.Add(layout);
        Controls.Add(page);
        Matrix.Apply(this);
        ResumeLayout(true);
        foreach (var g in new[] { profileGrid, settingsGrid }) Theme(g);

        settingsGrid.SelectedObject = settings;
        settingsGrid.PropertyValueChanged += (s, e) => SettingsChanged();
        profileGrid.PropertyValueChanged += (s, e) => ProfileChanged(e.ChangedItem.PropertyDescriptor.Name, e.OldValue);
        list.SelectedIndexChanged += (s, e) => { if (!loading) Select((string)list.SelectedItem); };

        var names = store.Names();
        foreach (var n in new[] { settings.PerfilAtivo }.Concat(names)) if (names.Contains(n) && Select(n)) break;
        if (profile == null) AddProfile(new Profile());
        if (Native.MouseAcceleration()) Say("\"Aprimorar precisão do ponteiro\" está ligado no Windows: desligue para o traço sair igual ao gravado.");
        else ShowConflicts();

        if (!IsHandleCreated) CreateHandle(); // os atalhos precisam da janela criada, mesmo escondida
        timer.Tick += (s, e) => Tick();
        timer.Start();
    }

    void SettingsChanged()
    {
        settings.Normalize(); SaveSettings(); Unregister(); crosshair.Follow(); ShowConflicts();
        settingsGrid.Refresh(); look.Reload(); ShowLed();
    }

    // ---- janela ----

    static PropertyGrid Props() { return new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, PropertySort = PropertySort.Categorized }; }

    static void Theme(PropertyGrid g)
    {
        g.BackColor = Matrix.Panel; g.ViewBackColor = Matrix.Back; g.ViewForeColor = Matrix.Text; g.LineColor = Matrix.Pick;
        g.CategoryForeColor = Matrix.Bright; g.HelpBackColor = Matrix.Back; g.HelpForeColor = Matrix.Text;
    }

    static Button Btn(string text, Action click)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2) };
        b.Click += (s, e) => click();
        return b;
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Matrix.DarkTitle(Handle); }

    public void Open() { if (!Visible) Matrix.Fit(this, Screen.FromPoint(Cursor.Position).WorkingArea); Show(); WindowState = FormWindowState.Normal; Activate(); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !quitting) { e.Cancel = true; Hide(); return; }
        base.OnFormClosing(e);
    }

    public void Shutdown()
    {
        quitting = true;
        timer.Stop();
        StopPlaying();
        Unregister();
        Input.LeftDown = null;
        crosshair.Dispose();
        saveLook.Dispose();
        look.Shutdown();
        calibrator.Shutdown();
        hud.Dispose();
        Dispose();
    }

    void Say(string text) { message = text; messageUntil = DateTime.Now.AddSeconds(6); status.Text = text; ShowFull(); }

    static string Short(string name, string key) { return key == Config.None ? "" : name + ": " + key + "   "; }

    void ShowFull()
    {
        full.Text = (message == "" ? "" : message.Replace("\n", "\r\n") + "\r\n\r\n")
            + string.Join("\r\n", AimSettings.Shortcuts().Where(p => (string)p.GetValue(settings) != Config.None).Select(p => p.DisplayName + ": " + p.GetValue(settings)));
    }

    void Guarded(string what, Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Write(what + ": " + e); Say(what + ": " + e.Message); }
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

    void SaveSettings() { Guarded("Não consegui salvar os ajustes", () => Files.WriteAtomic(settingsPath, Files.ToJson(settings))); }

    public IEnumerable<string> UsedKeys() { return AimSettings.Shortcuts().Select(p => (string)p.GetValue(settings)).Where(k => k != Config.None); }

    void ShowConflicts()
    {
        var mine = UsedKeys().ToList();
        var twice = mine.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).Concat(mine.Intersect(macroKeys())).Distinct().ToList();
        if (twice.Count > 0) Say("Atalho repetido: " + string.Join(", ", twice) + ". Escolha outro.");
        else status.Text = Short("Iniciar", settings.Iniciar) + Short("Pânico", settings.Panico) + Short("Gravar", settings.Gravar) + Short("Ciclo", settings.CicloLigar) + Short("Mira na tela", settings.MiraNaTela);
        ShowFull();
    }

    static Keys BaseKey(string shortcut) { Keys k; return Config.KeyMap.TryGetValue(shortcut.Substring(shortcut.IndexOf('+', Math.Min(1, shortcut.Length - 1)) + 1), out k) ? k : Keys.None; }

    // Só com o jogo em foco (ou tocando/gravando): fora dele, F6 a F10 continuam dos outros programas.
    void Register()
    {
        var taken = new HashSet<string>(macroKeys());
        gameKeys = Foreground.PointerLocked();
        nudgeKeys = profile.MiraLigada; // com a mira desligada, F11 continua sendo a tela cheia do navegador
        var adjust = BaseKey(settings.AjustarMira);
        if (nudgeKeys && adjust > Keys.XButton2 && RegisterHotKey(Handle, 1, 6 | 0x4000, (uint)adjust)) hotkeys.Add(1, Recenter);
        // combinações primeiro; depois a tecla sozinha, que também vale com Shift/Ctrl/Alt apertados no jogo
        foreach (var name in UsedKeys().Distinct().OrderBy(k => Modifier(k) == 0))
        {
            if (name == settings.AjustarMira && !nudgeKeys || settings.OnlyInGame(name) && !gameKeys) continue;
            var key = BaseKey(name);
            if (key <= Keys.XButton2 || taken.Contains(name)) continue; // botão do mouse chega por Pressed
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
            if (!any) Say(name + " já é usado por outro programa: pode agir nos dois.");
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

    public event Action ProfilesChanged = () => { };
    public Profile Current { get { return profile; } }
    public bool InGame { get { return player.Busy || cycle.Running || Foreground.Game(settings.Titulo) != IntPtr.Zero && Foreground.PointerLocked(); } }
    public string KeyFor(Profile p) { return p.CicloRemira || p.CicloSemMira ? settings.CicloLigar : p.Disparo == FireMode.Nenhum ? settings.MiraNaTela : settings.Iniciar; }

    public List<Profile> FromCatalog()
    {
        var all = new List<Profile>();
        foreach (var n in store.Names())
            try { var p = store.Load(n); if (p.Fonte != null) all.Add(p); }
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

    // o perfil ativo fica, sem o vínculo; os outros são apagados
    public void DropCatalog(string name)
    {
        if (profile.Nome == name) { profile.Fonte = profile.Selo = null; SaveProfile(); }
        else store.Delete(name);
        ShowProfile();
    }

    bool Locked()
    {
        if (profile.Fonte == null) return false;
        Toast("Perfil do catálogo: use Duplicar para ter uma cópia editável.");
        return true;
    }

    bool Broken()
    {
        if (!Catalog.Broken(profile)) return false;
        Toast("Perfil corrompido: aplique de novo pelo Catálogo.");
        return true;
    }

    void Act(string name)
    {
        if (name == Config.None || KeyDialog.Active || settings.OnlyInGame(name) && !gameKeys) return;
        if (calibrator.Busy && name != settings.Panico) { Toast("Medindo a cadência" + (settings.Panico == Config.None ? "" : ": " + settings.Panico + " cancela") + "."); return; }
        if (name == settings.Panico) { panic(); Say("PARADO"); }
        else if (name == settings.CicloLigar) ToggleCycle();
        else if (name == settings.CicloRemira) { if (Locked()) return; profile.CicloRemira = !profile.CicloRemira; CycleChanged("Re-mira " + (profile.CicloRemira ? "LIGADA" : "DESLIGADA")); }
        else if (name == settings.Classe1) SetClass(ShotClass.Ferrolho);
        else if (name == settings.Classe2) SetClass(ShotClass.SemiAutomatica);
        else if (name == settings.Classe3) SetClass(ShotClass.Qualquer);
        else if (name == settings.Iniciar) { if (player.Busy) StopPlaying(); else Play(); }
        else if (name == settings.Pausar) player.TogglePause();
        else if (name == settings.Gravar) ToggleRecording();
        else if (name == settings.Calibrar) StartCalibration(BaseKey(name));
        else if (name == settings.TrocarPerfil) NextProfile();
        else if (name == Recenter) MoveCrosshair(0, 0);
        else if (name == settings.MiraNaTela) ToggleCrosshair();
        else if (name == settings.AjustarMira) { if (nudging) EndNudge(); else StartNudge(); }
        else if (name == settings.AlternarHud) { settings.HudVisivel = !settings.HudVisivel; SaveSettings(); settingsGrid.Refresh(); }
    }

    void Tick()
    {
        bool target = Foreground.BrowserProblem(settings.Titulo) == null;
        bool wanted = !KeyDialog.Active && (target || player.Busy || capture != null || Form.ActiveForm == this || Form.ActiveForm == look);
        if (wanted && !active) { active = true; Register(); }
        else if (!wanted && active) Unregister();
        else if (active && gameKeys != Foreground.PointerLocked()) { Unregister(); active = true; Register(); }
        if (calibrating != Keys.None && !Input.IsDown(calibrating)) FinishCalibration();

        ShowHud(target);
    }

    void ShowHud(bool target)
    {
        if (nudging)
        {
            hud.Display("Ajuste da mira\nX: " + profile.MiraDx.ToString("+0;-0;0") + " Y: " + profile.MiraDy.ToString("+0;-0;0"), Matrix.Bright, Foreground.MonitorBounds(), profile);
            return;
        }
        bool fresh = DateTime.Now < messageUntil;
        if (DateTime.Now >= toastUntil && (!settings.HudVisivel || !(target || player.Busy || capture != null || fresh && !Visible))) { hud.Hide(); return; }
        string what = calibrating != Keys.None ? "Calibrando" : capture != null ? "● Gravando" : player.State.ToString();
        string text = profile.Nome + "\n" + what + "   ciclos " + player.Cycles + "   jitter " + player.LastJitter.ToString("0.00") + " ms";
        if (cycle.On) text += "\nCiclo: " + (profile.Fonte == null ? ClassName(profile.CicloClasse) : "do catálogo") + ", re-mira " + (profile.CicloRemira ? "ligada" : "desligada") + (cycle.Reason != "" ? " (" + cycle.Reason + ")" : "");
        string note = player.Reason != "" ? player.Reason : fresh ? message : "";
        if (note != "") text += "\n" + note;
        hud.Display(text, capture != null ? Matrix.Alert : player.State == PlayState.Pausado || note != "" ? Color.Gold : Matrix.Bright, Foreground.MonitorBounds());
    }

    // ---- ciclo de disparo ----

    static string ClassName(ShotClass c) { return c == ShotClass.Ferrolho ? "ferrolho" : c == ShotClass.SemiAutomatica ? "semiautomática" : "qualquer arma"; }

    public void Toast(string text) { Say(text); toastUntil = messageUntil; }
    void ToggleCycle()
    {
        if (cycle.On) { cycle.On = false; Toast("Ciclo de disparo DESLIGADO"); }
        else if (!Broken()) Armed.Start(new Arm { Group = Armed.Cycle, Name = "O ciclo de disparo", Trigger = Keys.LButton }, Toast, () => { cycle.On = true; Toast("Ciclo de disparo LIGADO"); });
    }

    static Keys FireTrigger(Profile p) { return p.Disparo != FireMode.Nenhum && p.Modo == PlayMode.Segurar ? Config.KeyMap[p.Gatilho] : Keys.None; } // só mover a mira não dá tiro duplo

    IEnumerable<Arm> Arms()
    {
        if (cycle.On) yield return new Arm { Group = Armed.Cycle, Name = "o ciclo de disparo", Trigger = Keys.LButton, Off = () => cycle.On = false };
        if (player.Busy && playing != null) yield return new Arm { Group = Armed.Playing, Name = "o perfil \"" + playing.Nome + "\"", Trigger = FireTrigger(playing), Off = player.Stop };
    }

    // aviso para a macro que usa a mesma tecla, ou null
    public string Fires(Keys k)
    {
        if (k == Keys.None) return null;
        if (k == Keys.LButton && (cycle.On || Catalog.UsesCycle(profile))) return "mesmo botão do ciclo de disparo; ligue só um dos dois";
        return !Catalog.UsesCycle(profile) && FireTrigger(profile) == k ? "mesmo botão do perfil " + profile.Nome + "; ligue só um dos dois" : null;
    }

    public string[] Names() { return store.Names(); }

    // Perfil do catálogo ou de outro tipo vira cópia: o original continua igual. Devolve o nome gravado.
    public string SaveCadence(Cadence c)
    {
        var p = Copy(profile);
        bool copy = p.Fonte != null || p.Disparo != FireMode.Pulsos;
        CadenceApplier.Apply(c, p);
        if (copy) { p.Fonte = p.Selo = null; p.Nome += " (calibrado)"; AddProfile(p); }
        else { StopPlaying(); profile = p; SaveProfile(); ShowProfile(); }
        return profile.Nome;
    }

    void SetClass(ShotClass c) { if (Locked()) return; profile.CicloClasse = c; CycleChanged("Classe: " + ClassName(c)); }

    void CycleChanged(string text)
    {
        cycle.Current = profile.ShotSettings();
        Toast(text);
        profileGrid.Refresh();
        SaveProfile();
    }

    // ---- mira na tela ----

    public void OpenCrosshair() { look.Icon = Icon; look.Open(); }

    void FlushLook() { if (saveLook.Enabled) { saveLook.Stop(); SaveProfile(); } }

    void ShowCrosshair()
    {
        crosshair.Configure(profile);
        ShowLed();
        if (active && nudgeKeys != profile.MiraLigada) { Unregister(); active = true; Register(); }
    }

    void ShowLed()
    {
        led.Text = "● Mira na tela: " + (profile.MiraLigada ? "ligada" : "desligada") + (settings.MiraNaTela == Config.None ? "" : " (" + settings.MiraNaTela + ")");
        led.ForeColor = profile.MiraLigada ? Matrix.Bright : Matrix.Alert;
    }

    void ToggleCrosshair()
    {
        EndNudge();
        profile.MiraLigada = !profile.MiraLigada;
        ShowCrosshair(); // antes do disco: a mira aparece na hora
        look.Reload();
        SaveProfile();
    }

    void StartNudge()
    {
        if (!profile.MiraLigada) return;
        if (!crosshair.OverGame) { Say("Ajuste a mira com o jogo em foco."); return; }
        nudging = crosshair.Adjusting = true;
        Input.Arrows = k =>
        {
            int step = Input.IsDown(Keys.ShiftKey) ? 10 : 1;
            int x = k == Keys.Left ? -step : k == Keys.Right ? step : 0, y = k == Keys.Up ? -step : k == Keys.Down ? step : 0;
            BeginInvoke((Action)(() => Nudge(x, y)));
        };
        ShowHud(true);
    }

    void Nudge(int x, int y)
    {
        if (!nudging) return;
        profile.MiraDx += x; profile.MiraDy += y;
        crosshair.Follow();
        ShowHud(true);
    }

    void EndNudge()
    {
        if (!nudging) return;
        Input.Arrows = null;
        nudging = crosshair.Adjusting = false;
        look.Reload();
        SaveProfile();
    }

    void MoveCrosshair(int x, int y)
    {
        profile.MiraDx = x; profile.MiraDy = y;
        crosshair.Follow();
        look.Reload();
        SaveProfile();
    }

    // ---- reprodução ----

    void Play()
    {
        if (capture != null) { Say("Pare a gravação primeiro."); return; }
        if (Broken()) return;
        var p = Copy(profile);
        Armed.Start(new Arm { Group = Armed.Playing, Name = "O perfil \"" + p.Nome + "\"", Trigger = FireTrigger(p) }, Toast, () =>
        {
            player.AutoResume = settings.RetomarSozinho;
            playing = p;
            player.Start(p);
        });
    }

    static Profile Copy(Profile p) { return Files.FromJson<Profile>(Files.ToJson(p)).Normalize(); }

    public bool Playing { get { return player.State == PlayState.Rodando || cycle.Running; } }

    public void StopPlaying()
    {
        calibrator.Cancel();
        cycle.On = false;
        EndNudge();
        FlushLook();
        player.Stop();
        if (calibrating != Keys.None) { calibrating = Keys.None; EndCapture(); }
        else if (capture != null) ToggleRecording();
    }

    // ---- gravação e calibração ----

    void EndCapture() { var c = capture; capture = null; if (c != null) Guarded("Captura", c.Stop); }

    void ToggleRecording()
    {
        if (calibrating != Keys.None) return;
        if (capture == null)
        {
            if (Locked()) return;
            player.Stop();
            var data = raw = new RawTrace();
            var ignored = new HashSet<Keys>(UsedKeys().Select(BaseKey));
            Guarded("Não consegui gravar", () => capture = RawCapture.Start(
                (t, x, y) => { data.T.Add(Math.Round(t, 3)); data.Dx.Add(x); data.Dy.Add(y); },
                (t, k, d) => { if (!ignored.Contains(k)) data.Eventos.Add(new ButtonEvent { T = Math.Round(t, 3), Key = k, Down = d }); }));
        }
        else
        {
            EndCapture();
            var result = Copy(profile);
            Trace.Compress(raw, result);
            if (raw.T.Count == 0 && result.Eventos.Count == 0) Say("Nada foi gravado; o traço anterior continua.");
            else Guarded("Não consegui salvar a gravação", () =>
            {
                store.SaveRecording(result, raw);
                profile = result;
                Say("Gravado: " + raw.T.Count + " leituras viraram " + profile.Traco.Count + " pontos.");
            });
            ShowProfile();
        }
        record.Text = capture != null ? "■ Parar gravação" : "● Gravar";
        record.ForeColor = capture != null ? Matrix.Alert : Matrix.Bright;
    }

    void Recompress()
    {
        if (Locked()) return;
        Guarded("Não consegui recomprimir", () =>
        {
            var data = store.LoadRaw(profile.Nome);
            if (data == null) { Say("Este perfil não tem gravação crua."); return; }
            var result = Copy(profile);
            double gx = result.GravX, gy = result.GravY;
            Trace.Compress(data, result);
            result.GravX = gx; result.GravY = gy; // a gravação continua sendo a mesma
            store.Save(result);
            profile = result;
            Say(data.T.Count + " leituras viraram " + profile.Traco.Count + " pontos.");
        });
        ShowProfile();
    }

    void StartCalibration(Keys key)
    {
        if (capture != null || Locked()) return;
        player.Stop();
        countX = countY = 0;
        Guarded("Não consegui calibrar", () => capture = RawCapture.Start(
            (t, x, y) => { if (Input.IsDown(key)) { countX += x; countY += y; } }, (t, k, d) => { }));
        if (capture != null) calibrating = key;
    }

    void FinishCalibration()
    {
        calibrating = Keys.None;
        EndCapture();
        bool horizontal = Math.Abs(countX) >= Math.Abs(countY); // o eixo é o que mais andou
        long counts = Math.Abs(horizontal ? countX : countY);
        if (counts < 20) { Say("Calibração ignorada: mova o mouse segurando o atalho."); return; }
        double factor = settings.DistanciaPx / counts;
        profile.Calibrate(horizontal, factor);
        SaveProfile();
        Say("Eixo " + (horizontal ? "X" : "Y") + ": " + settings.DistanciaPx + " px em " + counts + " contagens = " + factor.ToString("0.0000") + " px por contagem.");
        ShowProfile();
    }

    void TestDrift()
    {
        Cursor = Cursors.WaitCursor;
        var r = DriftReport.Run(profile, settings.CiclosTeste);
        Cursor = Cursors.Default;
        string verdict = r.Drift < settings.LimiteDesvio ? "APROVADO" : "REPROVADO";
        Say(string.Format("{0}: {1} ciclos, soma enviada ({2}, {3}), ideal ({4:0.0}, {5:0.0}), desvio {6:0.00} px (limite {7}).",
            verdict, settings.CiclosTeste, r.SumX, r.SumY, r.IdealX, r.IdealY, r.Drift, settings.LimiteDesvio));
        Log.Write("teste de desvio \"" + profile.Nome + "\" " + message);
    }

    // ---- perfis ----

    void SaveProfile() { Guarded("Não consegui salvar o perfil", () => store.Save(profile)); }

    void ShowProfile()
    {
        loading = true;
        list.Items.Clear();
        list.Items.AddRange(store.Names());
        list.SelectedItem = profile.Nome;
        loading = false;
        if (profile.Fonte != null) TypeDescriptor.AddAttributes(profile, new ReadOnlyAttribute(true)); // cinza: só a mira na tela muda
        else TypeDescriptor.AddAttributes(profile, new ReadOnlyAttribute(false));
        profileGrid.SelectedObject = profile;
        canvas.Display(profile);
        cycle.Current = profile.ShotSettings();
        ShowCrosshair();
        look.Reload();
        ProfilesChanged();
    }

    bool Select(string name)
    {
        bool wasPlaying = player.Busy, wasOn = cycle.On;
        StopPlaying();
        bool ok = false;
        Guarded("Não consegui abrir o perfil " + name, () => { profile = store.Load(name); ok = true; });
        if (profile == null) return false;
        ShowProfile();
        if (!ok) return false;
        settings.PerfilAtivo = profile.Nome;
        SaveSettings();
        cycle.On = wasOn && !Catalog.Broken(profile);
        if (wasPlaying) Play();
        return true;
    }

    void NextProfile()
    {
        var names = store.Names();
        Select(names[(Array.IndexOf(names, profile.Nome) + 1) % names.Length]);
    }

    void AddProfile(Profile p)
    {
        p.Normalize();
        p.Nome = store.FreeName(p.Nome);
        bool ok = false;
        Guarded("Não consegui criar o perfil", () => { store.Save(p); ok = true; });
        if (ok) Select(p.Nome);
        else if (profile == null) { profile = p; ShowProfile(); }
    }

    void DuplicateProfile()
    {
        if (Broken()) return;
        string source = profile.Nome;
        var p = Copy(profile);
        p.Fonte = p.Selo = null; // a cópia é da pessoa: editável e sem atualização do catálogo
        p.Nome += " (cópia)";
        AddProfile(p);
        if (profile.Nome != source) Guarded("Não consegui copiar a gravação crua", () => store.CopyRaw(source, profile.Nome));
    }

    void RemoveProfile()
    {
        if (MessageBox.Show(this, "Remover o perfil \"" + profile.Nome + "\" e a gravação dele?", "Mousero", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        StopPlaying();
        Guarded("Não consegui remover", () => store.Delete(profile.Nome));
        var next = store.Names().FirstOrDefault();
        if (next == null || !Select(next)) AddProfile(new Profile());
    }

    void ProfileChanged(string property, object old)
    {
        if (property == "Nome")
        {
            Guarded("Não consegui renomear", () => store.Rename((string)old, profile));
            settings.PerfilAtivo = profile.Nome;
            SaveSettings();
        }
        else SaveProfile();
        ShowProfile();
    }

    void Import()
    {
        using (var d = new OpenFileDialog { Filter = "Perfil do Mousero|*.json" })
            if (d.ShowDialog(this) == DialogResult.OK) Guarded("Não consegui importar", () => AddProfile(ProfileStore.ReadFile(d.FileName)));
    }

    void Export()
    {
        using (var d = new SaveFileDialog { Filter = "Perfil do Mousero|*.json", FileName = profile.Nome + ".json" })
            if (d.ShowDialog(this) == DialogResult.OK) Guarded("Não consegui exportar", () => Files.WriteAtomic(d.FileName, Files.ToJson(profile)));
    }
}
