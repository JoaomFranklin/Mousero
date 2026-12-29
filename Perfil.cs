using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    public string Nome { get; set; }
    public double CadenciaRpm { get; set; }
    public FireMode Disparo { get; set; }
    public string BotaoDisparo { get; set; }
    public int SegurarMs { get; set; }
    public int SoltarMs { get; set; }

    public int PulsoIntervalo { get; set; }
    public int PulsoSegurar { get; set; }
    public int PulsoTrimDy { get; set; }
    public int PulsoJitter { get; set; }

    public PlayMode Modo { get; set; }
    public string Gatilho { get; set; }
    public int Tiros { get; set; }
    public int Ciclos { get; set; }
    public bool UmaVez { get; set; }
    public int IntervaloMs { get; set; }
    public double Velocidade { get; set; }
    public double MultX { get; set; }
    public double MultY { get; set; }
    public bool CliqueInicial { get; set; }

    public bool Humanizar { get; set; }
    public int Semente { get; set; }

    public double CalX { get; set; }
    public double CalY { get; set; }
    public double GravX { get; set; }
    public double GravY { get; set; }
    public double Tolerancia { get; set; }
    public bool ComecarNoTiro { get; set; }

    public ShotClass CicloClasse { get; set; }
    [ScriptIgnore] 
    public int CicloT1 { get { return CicloClasses[(int)CicloClasse].T1; } set { CicloClasses[(int)CicloClasse].T1 = value; } }
    public int CicloT3 { get; set; }
    [ScriptIgnore] 
    public int CicloT5 { get { return CicloClasses[(int)CicloClasse].T5; } set { CicloClasses[(int)CicloClasse].T5 = value; } }
    [ScriptIgnore] 
    public int CicloMs { get { return CicloClasses[(int)CicloClasse].Ciclo; } set { CicloClasses[(int)CicloClasse].Ciclo = value; } }
    public int CicloClique { get; set; }
    public bool CicloRemira { get; set; }
    public bool CicloSemMira { get; set; }
    public int CicloSlotA { get; set; }
    public int CicloSlotB { get; set; }
    public List<ShotTimes> CicloClasses { get; set; }

    // mira na tela: editada na janela dela, em ConfigMira.cs
    public bool MiraLigada { get; set; }
    public int MiraDx { get; set; } // px a partir do centro do jogo
    public int MiraDy { get; set; }
    public CrosshairStyle MiraEstilo { get; set; }
    public int MiraBraco { get; set; }
    public int MiraVao { get; set; } // de uma ponta à outra
    public int MiraEspessura { get; set; }
    public int MiraContorno { get; set; } // 0 = sem
    public bool MiraPonto { get; set; }
    public bool MiraT { get; set; }
    public int MiraOpacidade { get; set; }
    public bool MiraAutoOcultar { get; set; }
    [ScriptIgnore] public Color MiraCor { get; set; }
    public string MiraCorHex // a cor no arquivo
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
    public string Fonte { get; set; }
    public string Selo { get; set; }
    public string Item { get; set; }   // nome do item aplicado, como aparece na tela
    public string Antes { get; set; }  // retrato: o arquivo do perfil, letra por letra, de antes do item
    public bool SoMira { get; set; }   // o item só trocou o desenho da mira: não começa nada sozinho
    public bool Ligado { get; set; }   // começa sozinho quando o jogo está na frente

    [ScriptIgnore] public string Label { get { return Fonte == null || Item == null || Item == Nome ? Nome : Nome + " · " + Item; } }

    // vira um perfil da pessoa: sem vínculo com o catálogo
    public Profile Own() { Fonte = Selo = Item = Antes = null; SoMira = Ligado = false; return this; }

    public List<KeyPoint> Traco { get; set; }
    public bool Degraus { get; set; } // cada ponto do traço é um evento no próprio instante, sem curva entre eles
    public List<ButtonEvent> Eventos { get; set; }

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
        if (Gatilho == null || Gatilho == "Esc" || !Config.KeyMap.ContainsKey(Gatilho) || Config.IsWheel(Config.KeyMap[Gatilho])) Gatilho = "Mouse esquerdo";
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
    [ScriptIgnore] public string MiraCodigo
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
        return name == "" ? "Sem nome" : Cut(name, MaxName);
    }

    public const int MaxName = 60;
    public static string Cut(string name, int max) { return name.Length > max ? name.Substring(0, max).Trim(' ', '.') : name; }

    // recalibrar depois de mudar a sensibilidade do jogo reescala o traço antigo
    [ScriptIgnore] public double ScaleX { get { return MultX * (GravX > 0 && CalX > 0 ? GravX / CalX : 1); } }
    [ScriptIgnore] public double ScaleY { get { return MultY * (GravY > 0 && CalY > 0 ? GravY / CalY : 1); } }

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
        if (!moves && (Disparo == FireMode.Nenhum || Eventos.Count == 0)) return T.NoMovement;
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

    // nomes que o Windows guarda para aparelhos, com ou sem extensão
    public static readonly Regex Reserved = new Regex(@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(COM|LPT)[0-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // cabe no limite já com o número: Save cortaria o que passa e gravaria por cima do outro
    public string FreeName(string name)
    {
        if (Reserved.IsMatch(name)) name = T.Profile + " " + name;
        string result = Profile.Cut(name, Profile.MaxName);
        for (int i = 2; File.Exists(FilePath(result)); i++) { string end = " (" + i + ")"; result = Profile.Cut(name, Profile.MaxName - end.Length) + end; }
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

    public string Text(string name) { return File.ReadAllText(FilePath(name)); }

    // devolve um retrato: confere antes de gravar e não recria perfil que não existe mais
    public void Put(string name, string text)
    {
        if (Files.FromJson<Profile>(text) == null) throw new InvalidDataException(T.BadSnapshot);
        if (!File.Exists(FilePath(name))) throw new InvalidOperationException(T.ProfileGone(name));
        Files.WriteAtomic(FilePath(name), text);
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

    public void PutRaw(string name, RawTrace raw) { Files.WriteAtomic(RawPath(name), Files.ToJson(raw)); }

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

    // removidos ficam aqui até o programa fechar, para o desfazer
    string Bin { get { return Path.Combine(folder, "removidos"); } }

    // devolve o nome com que ficou guardado: duas cópias de mesmo nome removidas em seguida não se apagam
    public string Trash(string name)
    {
        Directory.CreateDirectory(Bin);
        string kept = name;
        for (int i = 2; File.Exists(Path.Combine(Bin, kept + ".json")); i++) kept = name + " (" + i + ")";
        string raw = Path.Combine(Bin, kept + ".bruto");
        File.Delete(raw);
        if (File.Exists(RawPath(name))) File.Move(RawPath(name), raw);
        File.Move(FilePath(name), Path.Combine(Bin, kept + ".json"));
        return kept;
    }

    // devolve o nome com que voltou
    public string Restore(string kept, string name)
    {
        string free = FreeName(name);
        File.Move(Path.Combine(Bin, kept + ".json"), FilePath(free));
        if (File.Exists(Path.Combine(Bin, kept + ".bruto"))) { File.Delete(RawPath(free)); File.Move(Path.Combine(Bin, kept + ".bruto"), RawPath(free)); }
        return free;
    }

    public void EmptyTrash() { if (Directory.Exists(Bin)) foreach (var f in Directory.GetFiles(Bin)) File.Delete(f); }
}
