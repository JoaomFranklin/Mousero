using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

enum PlayMode { Toque, Rajada, Automatico, Segurar }
enum FireMode { Nenhum, Gravado, Cadencia, Pulsos } // a ordem vai para o arquivo: novos só no fim
enum CrosshairStyle { X, Cruz }

class KeyPoint { public int T; public double X, Y; } // ms e contagens acumuladas desde o início
class ButtonEvent { public double T; public Keys Key; public bool Down; }

// Gravação crua, em colunas: fica num arquivo ao lado do perfil para recomprimir sem regravar
class RawTrace
{
    public List<double> T = new List<double>();
    public List<int> Dx = new List<int>(), Dy = new List<int>();
    public List<ButtonEvent> Eventos = new List<ButtonEvent>();
}

class KeyNames : StringConverter
{
    public override bool GetStandardValuesSupported(ITypeDescriptorContext c) { return true; }
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext c) { return true; }
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext c) { return new StandardValuesCollection(Config.KeyMap.Keys.Where(k => k != "Esc").ToArray()); }
}

class ShortcutNames : KeyNames
{
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext c) { return new StandardValuesCollection(Config.Shortcuts); }
}

class Profile
{
    const string Weapon = "1. Arma", Play = "2. Reprodução", Human = "3. Humanização", Cal = "4. Calibração e compressão", Shot = "5. Ciclo de disparo";

    [Category(Weapon), DisplayName("Nome")] public string Nome { get; set; }
    [Category(Weapon), DisplayName("Cadência (tiros/min)")] public double CadenciaRpm { get; set; }
    [Category(Weapon), DisplayName("Disparo"), Description("Nenhum: você atira, o Mousero só move. Gravado: repete os botões e teclas da gravação. Cadencia: clica no ritmo da arma. Pulsos: reclica no intervalo abaixo enquanto o gatilho estiver apertado.")]
    public FireMode Disparo { get; set; }
    [Category(Weapon), DisplayName("Botão de disparo"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(KeyNames))] public string BotaoDisparo { get; set; }
    [Category(Weapon), DisplayName("Segurar o clique (ms)")] public int SegurarMs { get; set; }
    [Category(Weapon), DisplayName("Soltar o clique (ms)"), Description("0 = o que sobrar da cadência.")] public int SoltarMs { get; set; }

    [Category(Weapon), DisplayName("Pulso: intervalo (ms)"), Description("De um clique ao próximo, 40 a 250. Só com Disparo em Pulsos.")] public int PulsoIntervalo { get; set; }
    [Category(Weapon), DisplayName("Pulso: segurar (ms)"), Description("8 a 25.")] public int PulsoSegurar { get; set; }
    [Category(Weapon), DisplayName("Pulso: ajuste vertical"), Description("Movimento em cada pulso, -6 a 6. Positivo desce a mira.")] public int PulsoTrimDy { get; set; }
    [Category(Weapon), DisplayName("Pulso: variação (%)"), Description("0 a 15, para mais e para menos no intervalo.")] public int PulsoJitter { get; set; }

    [Category(Play), DisplayName("Modo"), Description("Toque: o traço uma vez. Rajada: N tiros. Automatico: até parar. Segurar: enquanto o gatilho estiver apertado.")]
    public PlayMode Modo { get; set; }
    [Category(Play), DisplayName("Gatilho do modo Segurar"), Editor(typeof(KeyEditor), typeof(System.Drawing.Design.UITypeEditor)), TypeConverter(typeof(KeyNames))] public string Gatilho { get; set; }
    [Category(Play), DisplayName("Tiros da rajada")] public int Tiros { get; set; }
    [Category(Play), DisplayName("Ciclos"), Description("Quantas vezes repetir em Toque e Rajada.")] public int Ciclos { get; set; }
    [Category(Play), DisplayName("Parar no fim do traço"), Description("No modo Segurar: toca uma vez e espera um novo aperto, em vez de recomeçar.")] public bool UmaVez { get; set; }
    [Category(Play), DisplayName("Intervalo entre ciclos (ms)")] public int IntervaloMs { get; set; }
    [Category(Play), DisplayName("Velocidade"), Description("0,25 a 2. Muda só o tempo, não o caminho.")] public double Velocidade { get; set; }
    [Category(Play), DisplayName("Multiplicador X"), Description("Força horizontal do traço.")] public double MultX { get; set; }
    [Category(Play), DisplayName("Multiplicador Y"), Description("Força vertical do traço.")] public double MultY { get; set; }
    [Category(Play), DisplayName("Clique inicial"), Description("Se o ponteiro ainda não estiver travado, clica uma vez no jogo antes de começar.")] public bool CliqueInicial { get; set; }

    [Category(Human), DisplayName("Ligada"), Description("Varia ±3% no tempo e ±1 no movimento, sem acumular desvio.")] public bool Humanizar { get; set; }
    [Category(Human), DisplayName("Semente"), Description("0 = diferente a cada vez.")] public int Semente { get; set; }

    [Category(Cal), DisplayName("px por contagem X"), Description("0 = não calibrado.")] public double CalX { get; set; }
    [Category(Cal), DisplayName("px por contagem Y"), Description("0 = não calibrado.")] public double CalY { get; set; }
    [Category(Cal), DisplayName("Calibração X da gravação"), ReadOnly(true)] public double GravX { get; set; }
    [Category(Cal), DisplayName("Calibração Y da gravação"), ReadOnly(true)] public double GravY { get; set; }
    [Category(Cal), DisplayName("Tolerância (px)"), Description("Desvio aceito ao comprimir. Menor = mais fiel.")] public double Tolerancia { get; set; }
    [Category(Cal), DisplayName("Começar no tiro"), Description("Descarta o que veio antes do primeiro clique da gravação.")] public bool ComecarNoTiro { get; set; }

    [Category(Shot), DisplayName("Classe da arma"), Description("Cada classe guarda os próprios tempos. F1, F2 e F3 trocam no jogo."), RefreshProperties(RefreshProperties.All)]
    public ShotClass CicloClasse { get; set; }
    [Category(Shot), DisplayName("T1: tiro até a faca (ms)"), Description("Da classe escolhida. Útil 70 a 140; nunca abaixo de 70."), ScriptIgnore]
    public int CicloT1 { get { return CicloClasses[(int)CicloClasse].T1; } set { CicloClasses[(int)CicloClasse].T1 = value; } }
    [Category(Shot), DisplayName("T3: faca até a primária (ms)"), Description("Útil 40 a 80.")] public int CicloT3 { get; set; }
    [Category(Shot), DisplayName("T5: primária até a mira (ms)"), Description("Da classe escolhida. Útil 200 a 500. Só com a re-mira ligada."), ScriptIgnore]
    public int CicloT5 { get { return CicloClasses[(int)CicloClasse].T5; } set { CicloClasses[(int)CicloClasse].T5 = value; } }
    [Category(Shot), DisplayName("Ciclo completo (ms)"), Description("Da classe escolhida. De um tiro ao próximo, com o botão segurado."), ScriptIgnore]
    public int CicloMs { get { return CicloClasses[(int)CicloClasse].Ciclo; } set { CicloClasses[(int)CicloClasse].Ciclo = value; } }
    [Category(Shot), DisplayName("Duração do clique (ms)"), Description("Útil 25 a 45.")] public int CicloClique { get; set; }
    [Category(Shot), DisplayName("Re-mira automática"), Description("Abre a mira de novo depois da troca, se o botão direito ainda estiver apertado.")] public bool CicloRemira { get; set; }
    [Category(Shot), DisplayName("Valer sem a mira aberta"), Description("O ciclo roda mesmo sem o botão direito apertado.")] public bool CicloSemMira { get; set; }
    [Category(Shot), DisplayName("Tecla da troca (1 a 5)")] public int CicloSlotA { get; set; }
    [Category(Shot), DisplayName("Tecla da arma (1 a 5)")] public int CicloSlotB { get; set; }
    [Browsable(false)] public List<ShotTimes> CicloClasses { get; set; }

    // mira na tela: editada na janela dela, em ConfigMira.cs
    [Browsable(false)] public bool MiraLigada { get; set; }
    [Browsable(false)] public int MiraDx { get; set; } // px a partir do centro do jogo
    [Browsable(false)] public int MiraDy { get; set; }
    [Browsable(false)] public CrosshairStyle MiraEstilo { get; set; }
    [Browsable(false)] public int MiraBraco { get; set; }
    [Browsable(false)] public int MiraVao { get; set; } // de uma ponta à outra
    [Browsable(false)] public int MiraEspessura { get; set; }
    [Browsable(false)] public int MiraContorno { get; set; } // 0 = sem
    [Browsable(false)] public bool MiraPonto { get; set; }
    [Browsable(false)] public bool MiraT { get; set; }
    [Browsable(false)] public int MiraOpacidade { get; set; }
    [Browsable(false)] public bool MiraAutoOcultar { get; set; }
    [Browsable(false), ScriptIgnore] public Color MiraCor { get; set; }
    [Browsable(false)] public string MiraCorHex // a cor no arquivo
    {
        get { return "#" + (MiraCor.ToArgb() & 0xFFFFFF).ToString("X6"); }
        set
        {
            int rgb;
            MiraCor = value != null && value.Length == 7 && int.TryParse(value.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out rgb)
                ? Color.FromArgb(255, Color.FromArgb(rgb)) : Color.Red;
        }
    }

    // vindo do catálogo: id@versão e o selo do conteúdo; null = perfil da pessoa, editável
    [Browsable(false)] public string Fonte { get; set; }
    [Browsable(false)] public string Selo { get; set; }

    [Browsable(false)] public List<KeyPoint> Traco { get; set; }
    [Browsable(false)] public bool Degraus { get; set; } // cada ponto do traço é um evento no próprio instante, sem curva entre eles
    [Browsable(false)] public List<ButtonEvent> Eventos { get; set; }

    public Profile()
    {
        Nome = "Nova arma"; CadenciaRpm = 600; BotaoDisparo = Gatilho = "Mouse esquerdo"; SegurarMs = 30; PulsoIntervalo = 88; PulsoSegurar = 10;
        Modo = PlayMode.Segurar; Tiros = 5; Ciclos = 1; IntervaloMs = 0; Velocidade = MultX = MultY = 1;
        Tolerancia = 1; ComecarNoTiro = true;
        MiraBraco = 7; MiraVao = 4; MiraEspessura = MiraContorno = 1; MiraOpacidade = 100; MiraCor = Color.Red;
        CicloClasses = ShotCycle.Defaults(); CicloT3 = ShotCycle.T3_GAP; CicloClique = ShotCycle.LMB_HOLD; CicloSlotA = 3; CicloSlotB = 1;
        Traco = new List<KeyPoint>(); Eventos = new List<ButtonEvent>();
    }

    static double Clamp(double v, double min, double max, double bad) { return double.IsNaN(v) || double.IsInfinity(v) ? bad : Math.Max(min, Math.Min(max, v)); }

    // vale para o que foi digitado e para perfil importado de fora
    public Profile Normalize()
    {
        Nome = CleanName(Nome);
        CadenciaRpm = Clamp(CadenciaRpm, 10, 3000, 600);
        Velocidade = Clamp(Velocidade, 0.25, 2, 1);
        MultX = Clamp(MultX, -20, 20, 1); MultY = Clamp(MultY, -20, 20, 1);
        CalX = Clamp(CalX, 0, 1000, 0); CalY = Clamp(CalY, 0, 1000, 0); GravX = Clamp(GravX, 0, 1000, 0); GravY = Clamp(GravY, 0, 1000, 0);
        Tolerancia = Clamp(Tolerancia, 0.1, 50, 1);
        SegurarMs = (int)Clamp(SegurarMs, 1, 5000, 30); SoltarMs = (int)Clamp(SoltarMs, 0, 60000, 0);
        PulsoIntervalo = (int)Clamp(PulsoIntervalo, CadenceCalibrator.MinInterval, CadenceCalibrator.MaxInterval, 88); PulsoSegurar = (int)Clamp(PulsoSegurar, CadenceCalibrator.MinHold, CadenceCalibrator.MaxHold, 10);
        PulsoTrimDy = (int)Clamp(PulsoTrimDy, -CadenceCalibrator.MaxTrim, CadenceCalibrator.MaxTrim, 0); PulsoJitter = (int)Clamp(PulsoJitter, 0, 15, 0);
        Tiros = (int)Clamp(Tiros, 1, 1000, 5); Ciclos = (int)Clamp(Ciclos, 1, 100000, 1); IntervaloMs = (int)Clamp(IntervaloMs, 0, 600000, 0);
        MiraDx = (int)Clamp(MiraDx, -20000, 20000, 0); MiraDy = (int)Clamp(MiraDy, -20000, 20000, 0);
        MiraBraco = (int)Clamp(MiraBraco, 0, 30, 7); MiraVao = (int)Clamp(MiraVao, 0, 20, 4); MiraEspessura = (int)Clamp(MiraEspessura, 1, 6, 1);
        MiraContorno = (int)Clamp(MiraContorno, 0, 3, 1); if (!Enum.IsDefined(typeof(CrosshairStyle), MiraEstilo)) MiraEstilo = CrosshairStyle.X;
        MiraOpacidade = (int)Clamp(MiraOpacidade, 30, 100, 100); MiraCor = Color.FromArgb(255, MiraCor);
        if (BotaoDisparo == null || BotaoDisparo == "Esc" || !Config.KeyMap.ContainsKey(BotaoDisparo)) BotaoDisparo = "Mouse esquerdo";
        if (Gatilho == null || Gatilho == "Esc" || !Config.KeyMap.ContainsKey(Gatilho)) Gatilho = "Mouse esquerdo";
        if (!Enum.IsDefined(typeof(PlayMode), Modo)) Modo = PlayMode.Segurar;
        if (!Enum.IsDefined(typeof(FireMode), Disparo)) Disparo = FireMode.Nenhum;
        if (!Enum.IsDefined(typeof(ShotClass), CicloClasse)) CicloClasse = ShotClass.Ferrolho;
        CicloT3 = (int)Clamp(CicloT3, ShotCycle.KEY_HOLD + 5, 500, ShotCycle.T3_GAP); CicloClique = (int)Clamp(CicloClique, 10, 80, ShotCycle.LMB_HOLD); CicloSlotA = (int)Clamp(CicloSlotA, 1, 5, 3); CicloSlotB = (int)Clamp(CicloSlotB, 1, 5, 1);
        var usual = ShotCycle.Defaults();
        CicloClasses = usual.Select((d, i) => CicloClasses != null && i < CicloClasses.Count && CicloClasses[i] != null ? CicloClasses[i] : d).ToList();
        foreach (var c in CicloClasses)
        {
            c.T1 = (int)Clamp(c.T1, ShotCycle.T1_FLOOR, 1000, 90); c.T5 = (int)Clamp(c.T5, 50, 2000, 400);
            c.Ciclo = (int)Clamp(c.Ciclo, c.T1 + CicloT3 + c.T5 + ShotCycle.RESCOPE_UP + 50, 10000, 1100); // a sequência precisa caber nele
        }
        // pontos fora de ordem ou absurdos travariam a reprodução
        Traco = (Traco ?? new List<KeyPoint>()).Where(p => p != null && p.T >= 0 && p.T <= 3600000 && Math.Abs(p.X) < 1e7 && Math.Abs(p.Y) < 1e7)
            .GroupBy(p => p.T).Select(g => g.Last()).OrderBy(p => p.T).ToList();
        Eventos = (Eventos ?? new List<ButtonEvent>()).Where(e => e != null && e.T >= 0 && e.T <= 3600000 && e.Key != Keys.Escape && Config.KeyMap.ContainsValue(e.Key))
            .OrderBy(e => e.T).ToList();
        return this;
    }

    // aparência inteira num texto, para mandar a alguém
    [Browsable(false), ScriptIgnore] public string MiraCodigo
    {
        get
        {
            return string.Join("-", "MIRA1", (int)MiraEstilo, MiraBraco, MiraVao, MiraEspessura, MiraContorno, MiraPonto ? 1 : 0, MiraT ? 1 : 0, MiraOpacidade, MiraCorHex.Substring(1));
        }
    }

    public bool UseCrosshair(string code)
    {
        var part = (code ?? "").Trim().Split('-');
        var n = new int[8];
        if (part.Length != 10 || part[0] != "MIRA1" || part[9].Length != 6) return false;
        for (int i = 0; i < n.Length; i++) if (!int.TryParse(part[i + 1], out n[i])) return false;
        MiraEstilo = (CrosshairStyle)n[0]; MiraBraco = n[1]; MiraVao = n[2]; MiraEspessura = n[3]; MiraContorno = n[4];
        MiraPonto = n[5] != 0; MiraT = n[6] != 0; MiraOpacidade = n[7]; MiraCorHex = "#" + part[9];
        Normalize();
        return true;
    }

    public ShotCycle.Settings ShotSettings() { return new ShotCycle.Settings { Hold = CicloClique, T1 = CicloT1, T3 = CicloT3, T5 = CicloT5, Cycle = CicloMs, Rescope = CicloRemira, NoAim = CicloSemMira, SlotA = CicloSlotA, SlotB = CicloSlotB }; }

    static string CleanName(string name)
    {
        name = new string((name ?? "").Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim(' ', '.');
        return name == "" ? "Sem nome" : name.Length > 60 ? name.Substring(0, 60).Trim(' ', '.') : name;
    }

    // recalibrar depois de mudar a sensibilidade do jogo reescala o traço antigo
    [Browsable(false), ScriptIgnore] public double ScaleX { get { return MultX * (GravX > 0 && CalX > 0 ? GravX / CalX : 1); } }
    [Browsable(false), ScriptIgnore] public double ScaleY { get { return MultY * (GravY > 0 && CalY > 0 ? GravY / CalY : 1); } }

    public void Calibrate(bool horizontal, double factor)
    {
        // primeira calibração: o traço que já existe foi gravado nesta mesma sensibilidade
        if (horizontal) { if (GravX <= 0 && Traco.Count > 0) GravX = factor; CalX = factor; }
        else { if (GravY <= 0 && Traco.Count > 0) GravY = factor; CalY = factor; }
    }

    // null = pode tocar
    public string Problem()
    {
        bool moves = Traco.Any(k => k.X != 0 || k.Y != 0);
        if (Disparo == FireMode.Cadencia || Disparo == FireMode.Pulsos) return null;
        if (!moves && (Disparo == FireMode.Nenhum || Eventos.Count == 0)) return "o perfil não tem traço gravado";
        return null;
    }
}

class ProfileStore
{
    readonly string folder;
    public ProfileStore(string folder) { this.folder = folder; Directory.CreateDirectory(folder); }

    string FilePath(string name) { return Path.Combine(folder, name + ".json"); }
    string RawPath(string name) { return Path.Combine(folder, name + ".bruto"); }

    public string[] Names() { return Directory.GetFiles(folder, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToArray(); }

    public string FreeName(string name)
    {
        string result = name;
        for (int i = 2; File.Exists(FilePath(result)); i++) result = name + " (" + i + ")";
        return result;
    }

    public Profile Load(string name)
    {
        var p = ReadFile(FilePath(name));
        p.Nome = name;
        return p;
    }

    public static Profile ReadFile(string path)
    {
        var p = Files.FromJson<Profile>(File.ReadAllText(path));
        if (p == null) throw new InvalidDataException("arquivo vazio");
        return p.Normalize();
    }

    public void Save(Profile p) { Files.WriteAtomic(FilePath(p.Normalize().Nome), Files.ToJson(p)); }

    // regravar guarda a versão anterior em .anterior
    public void SaveRecording(Profile p, RawTrace raw)
    {
        foreach (var f in new[] { FilePath(p.Nome), RawPath(p.Nome) }) if (File.Exists(f)) File.Copy(f, f + ".anterior", true);
        Files.WriteAtomic(RawPath(p.Nome), Files.ToJson(raw));
        Save(p);
    }

    public RawTrace LoadRaw(string name) { return File.Exists(RawPath(name)) ? Files.FromJson<RawTrace>(File.ReadAllText(RawPath(name))) : null; }

    public void CopyRaw(string from, string to) { if (File.Exists(RawPath(from))) File.Copy(RawPath(from), RawPath(to), true); }

    public void Rename(string old, Profile p)
    {
        if (!string.Equals(old, p.Normalize().Nome, StringComparison.OrdinalIgnoreCase))
        {
            p.Nome = FreeName(p.Nome);
            CopyRaw(old, p.Nome);
            Save(p);
            Delete(old);
        }
        else { p.Nome = old; Save(p); }
    }

    public void Delete(string name) { File.Delete(FilePath(name)); File.Delete(RawPath(name)); }
}
