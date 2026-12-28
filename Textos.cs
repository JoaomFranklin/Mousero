using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

// Todos os textos da interface. Nenhum deles é gravado em arquivo: chaves e valores salvos continuam os de Config.
static class T
{
    static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    static string Q(string name) { return "“" + name + "”"; }
    static string Many(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
    public static string Up(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1); }
    public static string Sentence(string s) { return Up(s) + "."; }

    // ---- gerais ----
    public const string Cancel = "Cancelar", Close = "Fechar", Save = "Salvar", Remove = "Remover", Rename = "Renomear", Duplicate = "Duplicar", Name = "Nome", RenameTitle = "Renomear", Understood = "Entendi",
        MoreActions = "Mais ações", MoreOptions = "Mais opções", CloseMessage = "Fechar mensagem", NoKey = "Nenhuma", ChosenTab = "Selecionada", UndoAction = "Desfazer", Stop = "Parar",
        AlreadyOpen = "O Mousero já está aberto. Procure o ícone dele perto do relógio.";
    public static string Changed(int n) { return n == 1 ? "1 alterada" : n + " alteradas"; }
    public static string Removed(string name) { return "Perfil " + Q(name) + " removido."; }
    public static string RemovedShe(string name) { return "Macro " + Q(name) + " removida."; }
    public static string StepRemoved(int n) { return "Passo " + n + " removido."; }
    public static string Undone(string what) { return "Desfeito: " + char.ToLower(what[0]) + what.Substring(1); }
    public const string UseWhole = "Use um número inteiro, como 100.", UseNumber = "Use um número, como 1,5.", UseColor = "Use um código como #00FF41.";
    public static string UseBetween(string a, string b) { return "Use um número entre " + a + " e " + b + "."; }
    public static string Failed(string what, string why) { return what + ": " + why.TrimEnd('.') + "."; }

    static readonly string[] areas = { "Macros", "Movimentos", "Mira fixa", "Catálogo", "Opções" };
    public static string AreaName(Area a) { return areas[(int)a]; }

    // ---- janela e bandeja ----
    public const string RainName = "Animação da faixa", StopAll = "Parar tudo", AllStopped = "Tudo parado.", OpenApp = "Abrir o Mousero", Donate = "Apoiar o Mousero", Quit = "Sair",
        TrayIdle = "Mousero", TrayOn = "Mousero: ligado", StillHere = "O Mousero continua aberto aqui, perto do relógio. Para fechar, use Sair neste ícone.", LookOn = "Mira fixa ligada", LookOff = "Mira fixa desligada", BadSnapshot = "a cópia de antes está ilegível";
    public static string TrayWith(string profile) { var t = TrayOn + ", " + profile; return t.Length > 63 ? t.Substring(0, 62) + "…" : t; } // o Windows aceita 63
    public static string ProfileGone(string n) { return "o perfil " + Q(n) + " não existe mais"; }
    public static string MacrosOn(int n) { return n == 0 ? "Nenhuma macro ligada" : Many(n, "macro ligada", "macros ligadas"); }
    public static string SetName(string s) { return "Conjunto " + s; }
    public static string ProfileState(string name, string state) { return "Perfil: " + name + ", " + state; }

    // ---- estados ----
    public const string Running = "executando", OnHe = "ligado", Stopped = "parado", PausedByYou = "pausado por você", OnShe = "Ligada", OffShe = "Desligada", GameNotFront = "jogo fora da frente", PointerFree = "ponteiro solto no jogo";
    public static string Waiting(string why) { return "em espera: " + why; }
    public static string OtherSet(string set) { return "conjunto " + set; }
    public static string StateName(MacroState s) { return new[] { "Desligada", "Ligada", "Executando", "Em espera", "Com erro" }[(int)s]; }

    // ---- macros ----
    public const string Repeat = "Clique repetido", Sequence = "Sequência", RepeatHelp = "Aperta a mesma tecla várias vezes enquanto você segura outra.", SequenceHelp = "Aperta várias teclas em ordem.",
        NewMacro = "Nova macro", NewRepeat = "Clique repetido", NewSequence = "Sequência", CopySuffix = " (cópia)", MacroListName = "Macros", NoMacros = "Nenhuma macro ainda", NoMacrosHelp = "Uma macro aperta teclas por você quando recebe um atalho.",
        Set = "Conjunto", AllSets = "Todos", SetShortcuts = "Atalhos dos conjuntos", SetShortcutsHelp = "Cada conjunto liga um grupo de macros. O atalho troca de conjunto no jogo.",
        ShortcutsGroup = "Atalhos", TurnOn = "Ligar", TurnOff = "Desligar", WhatItDoes = "O que ela faz", WhileHolding = "Enquanto seguro", WhileHoldingHelp = "Sem tecla, ela repete sozinha depois de ligada.", Press = "Apertar",
        KeepPressed = "Manter apertado", WaitBetween = "Esperar entre apertos", WaitBetweenHelp = "Conta de um aperto ao outro.", WhereItWorks = "Onde vale",
        StartWith = "Começar com", Repeat_ = "Repetir", StepsTitle = "Passos", Step = "Passo", Record = "Gravar", RecordTip = "F12 encerra a gravação e não pode ser gravado.", Number = "Nº", KeyOrButton = "Tecla ou botão", Action = "Ação", HoldMs = "Manter (ms)", WaitMs = "Esperar (ms)",
        NoSteps = "Nenhum passo. Adicione um ou grave.", Recording_ = "Gravando",
        NeedsShortcut = "falta definir o atalho", NeedsStep = "falta adicionar um passo", NeedsSingleKey = "use uma tecla sem Ctrl, Shift ou Alt", NeedsMouseButton = "em Começar com, escolha um botão do mouse", SameKeyTwice = "a tecla que dispara precisa ser outra, diferente da que liga",
        WorksInTitle = "Onde as macros funcionam", WorksInHelp = "Vazio vale para qualquer janela. Sem marcar um programa, as macros agem em todos.", Program = "Programa", WindowTitle = "Título contém", AnyProgram = "Qualquer programa", AnyTitle = "Qualquer título", OpenPrograms = "Programas abertos";
    public static readonly string[] Modes = { "Uma vez", "Enquanto seguro", "Até apertar de novo", "No lugar do clique", "Quando eu soltar" }; // na ordem de Config.Once, WhileHeld, Toggle, Instead, Release
    public static string WorksIn(string program, string title) { return "Funciona em: " + (program == "" && title == "" ? "qualquer programa" : program == "" ? Q(title) : program + (title == "" ? "" : ", " + Q(title))); }
    public static string RepeatInfo(string set, int hold, int interval) { return Repeat + " · " + (set ?? hold + " / " + interval + " ms"); }
    public static string SequenceInfo(string set, int steps) { return Sequence + " · " + (set ?? Many(steps, "passo", "passos")); }
    public static string Rate(double perSecond) { return perSecond >= 0.95 ? "Cerca de " + Many((int)Math.Round(perSecond), "aperto", "apertos") + " por segundo" : "Um aperto a cada " + (1 / perSecond).ToString("0.#", Br) + " s"; }
    public static string HoldAuto(int hold) { return "Automático: " + hold + " ms por aperto, repetindo enquanto você segura."; }
    public static string HoldLimited(int hold) { return "Fica em " + hold + " ms: não passa da metade do intervalo."; }
    public static string Duration(int ms) { return "Duração: " + (ms < 10000 ? ms + " ms" : (ms / 1000.0).ToString("0.0", Br) + " s"); }
    public static string Clock(long ms) { return (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + "," + ms / 100 % 10; }
    public static string Steps(int n) { return Many(n, "passo", "passos"); }
    public static string StepWrong(int row, string text) { return "Passo " + row + ": " + Q(text) + " não vale. " + UseWhole; }
    public static string ActionName(string a) { return a == Config.Click ? "Apertar e soltar" : a == Config.Down ? "Só apertar" : "Só soltar"; }
    public static string ActionHelp(string a) { return a == Config.Click ? null : a == Config.Down ? "Fica apertada até um passo soltar." : "Solta o que um passo anterior apertou."; }
    public static string CannotTurnOn(string name, string why) { return Q(name) + " não ligou: " + why.TrimEnd('.') + "."; }
    public static string DirectSequence(string name, string key) { return Q(name) + " sempre responde a " + key + ". Para poder desligar, defina Começar com."; }
    public static string DidNotFire(string name, string other, string key) { return Q(name) + " não disparou: " + other + " já usa " + key + "."; }
    public static string TheMacro(string name) { return "A macro " + Q(name); }
    public static string theMacro(string name) { return "a macro " + Q(name); }

    // ---- captura de tecla ----
    public const string PressKey = "Aperte a tecla", OrMouse = "ou clique aqui com um botão do mouse", Now = "Agora:", FromList = "Escolher da lista", ByPressing = "Apertar a tecla", NoShortcut = "Sem tecla", FindKey = "Buscar tecla", UseKey = "Usar esta tecla", NoSuchKey = "Nenhuma tecla com esse nome.",
        KeyUnknown = "O Mousero não reconhece essa tecla. Aperte outra.";
    public static string KeyRefused(string key) { return key + " não pode ser usada aqui. Aperte outra."; }

    // ---- conflitos ----
    public const string ConflictTitle = "Mesmo botão em dois lugares", TurnOffOther = "Desligar o outro e iniciar";
    public static string Conflict(string wanted, string others, string key) { return wanted + " não ligou: " + others + " já dispara com " + key + ".\nDesligue " + others + " para não sair tiro duplo."; }
    public const string ConflictAgain = "\nA mesma tecla de novo: desligar o outro e iniciar.", And = " e ";
    public static string UsedIn(string key, string area, string what) { return key + " já é usado em " + area + ", " + what + "."; }
    public static string RepeatedIn(string key, string area) { return key + " repetido em " + area; }

    public class ShortcutText { public string Field, Name, For; public Area Area; }
    static ShortcutText S(string field, string name, string what, Area area) { return new ShortcutText { Field = field, Name = name, For = what, Area = area }; }
    public static readonly ShortcutText[] Shortcuts = {
        S("Panico", StopAll, "para parar tudo", Area.Options), S("AlternarHud", "Ligar e desligar os avisos", "para os avisos no jogo", Area.Options),
        S("Iniciar", "Iniciar e parar", "para iniciar e parar", Area.Moves), S("Pausar", "Pausar", "para pausar", Area.Moves), S("Gravar", "Gravar", "para gravar", Area.Moves), S("Calibrar", "Medir sensibilidade", "para medir a sensibilidade", Area.Moves),
        S("TrocarPerfil", "Trocar perfil", "para trocar de perfil", Area.Moves), S("CicloLigar", "Ligar o ciclo de disparo", "para o ciclo de disparo", Area.Moves), S("CicloRemira", "Abrir a mira de novo", "para abrir a mira de novo", Area.Moves),
        S("Classe1", "Usar tempos de ferrolho", "para os tempos de ferrolho", Area.Moves), S("Classe2", "Usar tempos de semiautomática", "para os tempos de semiautomática", Area.Moves), S("Classe3", "Usar tempos de qualquer arma", "para os tempos de qualquer arma", Area.Moves),
        S("MiraNaTela", "Ligar e desligar a mira", "para ligar a mira", Area.Look), S("AjustarMira", "Ajustar a posição da mira", "para ajustar a mira", Area.Look) };
    public static string UseSet(string s) { return "Usar conjunto " + s; }
    public static string ForSet(string s) { return "para o conjunto " + s; }
    public static string TurnsOn(string n) { return n + ", ligar"; }
    public static string TurnsOff(string n) { return n + ", desligar"; }
    public static string Starts(string n) { return n + ", começar"; }
    public static string ForTurnOn(string n) { return "para ligar " + Q(n); }
    public static string ForTurnOff(string n) { return "para desligar " + Q(n); }
    public static string ForStart(string n) { return "para começar " + Q(n); }
    public const string ForCycle = "pelo ciclo de disparo", HoldToPlay = "Reproduzir enquanto seguro", ForPlay = "para reproduzir";

    // ---- movimentos ----
    public const string Profile = "Perfil", New = "Novo", PlainProfile = "Perfil", ScopeProfile = "Perfil para luneta", ScopeName = "Luneta", Import = "Importar", Export = "Exportar", ProfileFilter = "Perfil do Mousero|*.json",
        GraphName = "Gráfico do movimento", LegendName = "Legenda do gráfico", NoMovement = "Nenhum movimento gravado", RecordNoKey = "Defina a tecla de gravar em Movimentos.", CycleProfile = "Este perfil usa o ciclo de disparo.",
        LockedProfile = "Este perfil veio do catálogo e não pode ser alterado.", CopyToEdit = "Duplicar para editar",
        StartStop = "Iniciar e parar", Pause = "Pausar", Playback = "Reprodução", Mode = "Modo", Rhythm = "Cadência", PerMinute = "tiros/min", Repeats = "Repetições", Times = "vezes", Speed = "Velocidade",
        PulseGroup = "Cliques repetidos", PulseInterval = "De um clique ao outro", PulseHold = "Manter o clique", PulseTrim = "Ajuste vertical", PulseTrimHelp = "Opcional. Move a mira em cada clique; 0 só clica.", PulseVary = "Variação",
        TimesTitle = "Tempos", StartsAt = "Começa (ms)", WholeTime = "Duração total", WholeTimeHelp = "Conta até a sequência recomeçar.", StillPressed = "Essa tecla ainda estaria apertada nesse momento. Escolha outro tempo.",
        NextProfile = "Trocar perfil", Fire = "Disparo", FireButton = "Botão de disparo", HoldClick = "Manter o clique", ReleaseClick = "Soltar o clique", ReleaseHelp = "0 usa o que sobrar da cadência.", BurstShots = "Tiros da rajada", Shots = "tiros",
        StopAtEnd = "Parar no fim", StopAtEndHelp = "Faz o movimento uma vez e espera um novo aperto.", BetweenRepeats = "Entre repetições", FirstClick = "Clique inicial", FirstClickHelp = "Clica uma vez no jogo, se o ponteiro ainda estiver livre.", MeasureRhythm = "Medir cadência",
        OnlyRescope = "Só com Abrir a mira de novo.", OnlyVary = "Só com a variação ligada.", NotPulses = "Não vale com cliques repetidos.", PulseHasInterval = "Aqui vale o tempo de um clique ao outro.", HoldPlusRelease = "Vale a soma de manter e soltar o clique.", RepeatsUntilStop = "Neste modo repete até você parar.",
        CycleTitle = "Ciclo de disparo", CycleHelp = "Depois do seu tiro, troca de arma e volta, para encurtar a espera.", TurnedOn = "Ciclo", AloneOn = "Ligado", AloneHelp = "Começa sozinho quando o jogo está na frente.", TurnOnOff = "Ligar e desligar", WeaponClass = "Classe da arma", CycleTimes = "Tempos desta classe",
        ToFirstSwap = "Até a primeira troca", BetweenSwaps = "Entre as trocas", GunToAim = "Da arma até a mira", WholeCycle = "Ciclo completo", WholeCycleHelp = "De um tiro ao outro, com o botão seguro.",
        AimAgain = "Abrir a mira de novo", AimAgainHelp = "Depois da troca, se o botão direito ainda estiver seguro.", AimAgainKey = "Tecla para isso", WithoutAim = "Valer sem a mira", WithoutAimHelp = "Funciona sem segurar o botão direito.", SlotAway = "Trocar para a arma", SlotBack = "Voltar para a arma",
        Sensitivity = "Sensibilidade", SensX = "Horizontal", SensY = "Vertical", SensHelp = "Quanto o jogo anda para cada movimento do mouse. 0 é sem medida.", MeasureSens = "Medir sensibilidade", MeasureSensHelp = "No jogo, segure a tecla e ande a distância conhecida.",
        Recorded_ = "Gravação", Fidelity = "Fidelidade", FidelityHelp = "Desvio aceito do que você gravou. Menor é mais fiel.", RedoFromRecording = "Refazer a partir da gravação", CheckPrecision = "Conferir precisão",
        ScaleX = "Ampliar na horizontal", ScaleY = "Ampliar na vertical", ScaleHelp = "1 mantém o tamanho gravado.", Vary = "Variação", VaryHelp = "Muda um pouco cada repetição.", VaryNumber = "Número da variação", VaryNumberHelp = "O mesmo número repete a mesma variação. 0 muda sempre.",
        StartAtShot = "Começar no tiro", StartAtShotHelp = "Descarta o que veio antes do primeiro clique.", UsedX = "Horizontal gravada", UsedY = "Vertical gravada", NotMeasured = "sem medida",
        KnownDistance = "Distância conhecida", KnownDistanceHelp = "Quanto você anda ao medir a sensibilidade.", TestRepeats = "Repetições do teste", DriftLimit = "Limite de desvio", DelayName = "Atraso medido", NoDelay = "ainda não medido";
    public static readonly string[] MoveTabs = { "Uso", "Ciclo de disparo", "Ajuste fino" }, Legend = { "Reproduzido", "Gravado", "Cliques" },
        PlayModes = { "Uma vez", "Rajada", "Automático", "Segurar" }, FireModes = { "Só move a mira", "Como gravado", "Na cadência", "Cliques repetidos" }, Classes = { "Ferrolho", "Semiautomática", "Qualquer" };
    public static string OnlyMode(PlayMode m) { return "Só no modo " + PlayModes[(int)m] + "."; }
    public static string OnlyFire(FireMode f) { return "Só com o disparo em " + FireModes[(int)f] + "."; }
    public static string ClassName(ShotClass c) { return Classes[(int)c]; }
    public static string ClassKey(int i) { return "Tecla: " + Classes[i].ToLower(); }
    public static string TraceSummary(double ms, int clicks) { return (ms / 1000).ToString("0.0", Br) + " s · " + Many(clicks, "clique", "cliques"); }
    public static string RecordHint(string key) { return "No jogo, aperte " + key + " para gravar"; }
    public static string Moves(int n) { return Many(n, "movimento", "movimentos"); }
    public static string Delay(double ms, int n) { return ms.ToString("0.00", Br) + " ms"; }

    // avisos do serviço de movimentos
    public const string PointerPrecision = "“Aprimorar precisão do ponteiro” está ligado no Windows e muda os movimentos. Desligue em Configurações, Mouse.", SaveSettings = "Não consegui salvar as opções", SaveProfile = "Não consegui salvar o perfil", CreateProfile = "Não consegui criar o perfil",
        CatalogLocked = "Este perfil veio do catálogo. Duplique para alterar.", BrokenProfile = "Este perfil foi alterado fora do programa. No Catálogo, use Refazer.", Nudging = "Ajustando a mira",
        CycleOff = "Ciclo de disparo desligado", CycleOn_ = "Ciclo de disparo ligado", TheCycle = "O ciclo de disparo", theCycle = "o ciclo de disparo", CalibratedSuffix = " (calibrado)",
        NudgeInGame = "A posição da mira se ajusta com o jogo na frente.", StopRecordingFirst = "Pare a gravação antes de iniciar.", RecordFailed = "Não consegui gravar", NothingRecorded = "Nada foi gravado. Mova o mouse ou aperte teclas durante a gravação.", SaveRecording = "Não consegui salvar a gravação",
        RedoFailed = "Não consegui refazer", NoRecording = "Este perfil não tem gravação para refazer.", MeasureFailed = "Não consegui medir", MeasureIgnored = "O mouse quase não se moveu. Segure a tecla e ande a distância conhecida.", Capture_ = "Não consegui encerrar a captura",
        CopyRecording = "A cópia ficou sem a gravação original", RemoveFailed = "Não consegui remover", RestoreFailed = "Não consegui desfazer", RenameFailed = "Não consegui renomear", ImportFailed = "Não consegui importar", ExportFailed = "Não consegui exportar";
    // aviso no jogo: aparece e some
    public const string RecordingOn = "Gravação iniciada", MeasuringNow = "Medindo a sensibilidade";
    public static string MacroIs(string name, bool on) { return Q(name) + (on ? " ligada" : " desligada"); }
    public static string ProfileStarted(string name) { return Q(name) + " iniciado"; }
    public static string ProfileStopped(string name, string why, bool neverStarted) { return Q(name) + (neverStarted ? " não começou" : " parado") + (why == "" ? "" : ": " + why); }
    public static string ProfilePaused(string name) { return Q(name) + " pausado"; }
    public static string ProfileResumed(string name) { return Q(name) + " retomado"; }
    public static string InUse(string what) { return what + " em uso"; }
    public static string StepsRecorded(int n) { return "Gravação encerrada: " + Steps(n); }
    public static string NoticeIs(bool on) { return on ? "Avisos no jogo ligados" : "Avisos no jogo desligados"; }
    public static string TakenByOther(string key) { return key + " já é de outro programa. Escolha outra tecla."; }
    public static string MeasuringBusy(string key) { return "Medindo a cadência. " + (key == Config.None ? "Use Cancelar na janela." : key + " cancela."); }
    public static string Rescope(bool on) { return "Abrir a mira de novo: " + (on ? "ligado" : "desligado"); }
    public static string ClassIs(ShotClass c) { return "Tempos de " + (c == ShotClass.Qualquer ? "qualquer arma" : ClassName(c).ToLower()); }
    public static string TheProfile(string n) { return "O perfil " + Q(n); }
    public static string theProfile(string n) { return "o perfil " + Q(n); }
    public static string OpenProfile(string n) { return "Não consegui abrir " + Q(n); }
    public static string Recorded(int points) { return "Gravado: " + Many(points, "ponto", "pontos") + "."; }
    public static string Redone(int points) { return "Refeito a partir da gravação: " + Many(points, "ponto", "pontos") + "."; }
    public static string Measured(bool horizontal, double factor) { return "Sensibilidade " + (horizontal ? "horizontal" : "vertical") + ": " + factor.ToString("0.####", Br) + " px."; }
    public static string Drift(bool ok, int times, double drift, double limit) { return (ok ? "Preciso" : "Passou do limite") + ": depois de " + times + " ciclos, desvio de " + drift.ToString("0.00", Br) + " px. O limite é " + limit.ToString("0.##", Br) + " px."; }

    // ---- medir cadência ----
    public const string MeterHelp = "Na sala de treino, com o pente cheio, aponte para uma parede lisa. Marque o contador de munição, clique em Começar e volte ao jogo. Não mexa no mouse até terminar, em até 90 s.",
        Weapon = "Perfil", Magazine = "Tiros no pente", MagazineHelp = "0 é munição sem fim.", AmmoArea = "Munição", WallArea = "Parede", Mark = "Marcar", Clear = "Limpar", NoAmmo = "Sem marcar, só o ajuste vertical é medido.", WallMiddle = "Centro da tela, 240 × 240 px.",
        MeasureTrim = "Ajuste vertical", MeasureTrimHelp = "Mede também, com 3 rajadas de 10 tiros.", StartMeter = "Começar", ReportName = "Relatório", MarkAmmo = "Arraste em volta do número de munição, bem justo.", MarkWall = "Arraste em volta da parede, com a mira no centro.", EscCancels = "   Esc cancela",
        TooBig = "Área grande demais. Marque até 600 × 600 px.", BackToGame = "Volte ao jogo. Começa 1 s depois de o ponteiro travar.", MeterSaved = "Gravado.", MeterNotSaved = "Não gravado.", MeterNotSavedHud = "Cadência não gravada. Veja o relatório.";
    public static string AreaSize(Rectangle r) { return r.Width + " × " + r.Height + " px, em " + r.X + " e " + r.Y; }
    public static string MeterStep(string step, int percent) { return "Medindo: " + step + " (" + percent + "%)"; }
    public static string MeterSavedIn(string name) { return "Cadência gravada em " + name; }
    public static string InProfile(string name) { return "Gravado no perfil " + Q(name) + "."; }

    // ---- mira fixa ----
    public const string CopyCode = "Copiar código", PasteCode = "Colar código", RestoreLook = "Restaurar padrão", Backdrop = "Fundo", RealSize = "Tamanho real", PreviewName = "Prévia da mira", Shape = "Forma", Format = "Formato", Length = "Comprimento", Thickness = "Espessura", CenterGap = "Vão central", Outline = "Contorno",
        CenterDot = "Ponto central", TeeStyle = "Estilo T", TeeHelp = "Tira o braço de cima.", Color = "Cor", ReadyColors = "Pronta", ColorCode = "Código da cor", Opacity = "Opacidade", RedGreenBlue = "Vermelho, verde e azul", Red = "Vermelho", Green = "Verde", Blue = "Azul",
        PlaceAndScope = "Posição e luneta", Sideways = "Horizontal", Upright = "Vertical", Center = "Centralizar", HideInScope = "Ocultar na luneta", HideInScopeHelp = "Some enquanto o centro da tela estiver preto.", MoveAim = "Ajustar posição", MoveAimHelp = "No jogo: setas movem 1 px, com Shift 10. Com Ctrl e Shift, volta ao centro.",
        CodeCopied = "Código da mira copiado.", ClipboardBusy = "Outro programa está usando a área de transferência. Tente de novo.", NotACode = "O texto copiado não é um código de mira. Copie um código que começa com MIRA1.", LookPasted = "Mira colada.", LookRestored = "Mira padrão restaurada.";
    public static readonly string[] Shapes = { "X", "Cruz (+)" }, Backdrops = { "Cinza neutro", "Cenário", "Claro", "Escuro" };
    public static readonly KeyValuePair<string, Color>[] Colors = {
        Tint("Vermelho", 255, 0, 0), Tint("Verde", 0, 255, 0), Tint("Amarelo", 255, 255, 0), Tint("Azul", 0, 90, 255), Tint("Ciano", 0, 255, 255), Tint("Rosa", 255, 0, 255), Tint("Branco", 255, 255, 255) };
    static KeyValuePair<string, Color> Tint(string name, int r, int g, int b) { return new KeyValuePair<string, Color>(name, System.Drawing.Color.FromArgb(r, g, b)); }
    public static string Zoomed(int n) { return "Ampliada " + n + "×"; }
    public static string BelongsTo(string profile) { return "Pertence ao perfil " + profile; }

    // ---- catálogo ----
    public const string FindScript = "Buscar nome ou arma", AllKinds = "Todos os tipos", AllWeapons = "Todas as armas", Filters_ = "Filtros", KindTitle = "Tipo", WeaponTitle = "Arma", StateTitle = "Estado", NoScripts = "Nenhum script encontrado", ClearFilters = "Limpar filtros",
        HowToUse = "Como usar", TimesOf = "Tempos", AuthorAndVersion = "Autor, versão e mudanças", AnyWeapon = "Qualquer arma", Download = "Baixar e usar", TurnAllOff = "Desligar tudo", AllTurnedOff = "Tudo do catálogo desligado.", ReplaceTitle = "Trocar o script do perfil", ReplaceVerb = "Substituir", Select = "Selecionar", OpenInMoves = "Abrir em Movimentos", OpenInLook = "Abrir em Mira fixa", Update = "Atualizar", Redo = "Refazer",
        DuplicateWhat = "O que é duplicar", DuplicateHelp = "Cria uma cópia sua em Movimentos, desligada, para renomear e editar à vontade.\nO modelo continua no catálogo, sem mudar. Atualizações do catálogo não mexem na cópia.\nAtalho: Ctrl+D", OpenCopy = "Abrir a cópia", FlipFirst = "Ligue na chave ao lado do nome, na lista.",
        SeeSequence = "Ver a sequência", Favorite = "Favorito", Unfavorite = "Tirar dos favoritos", Worked = "Marcar que funcionou", DidNotWork = "Marcar que não funcionou", StayHere = "Manter nesta versão", FollowAgain = "Voltar a atualizar", OldVersion = "Voltar versão", MakeDiagnosis = "Gerar diagnóstico",
        Back = "Voltar", Time = "Tempo", What = "Ação", Place = "Posição", DiagnosisFilter = "Diagnóstico|*.zip", DiagnosisSaved = "Diagnóstico salvo.", CatalogFailed = "Não consegui concluir", LooksOnly = "Só muda o desenho da mira.",
        AimOnToo = "A mira fixa liga junto.", ClassInterval = "Pode usar assim. O intervalo entre cliques é o padrão da classe e pode variar de arma para arma. Para achar o da sua, use Medir cadência em Movimentos.", UsualTimes = "Pode usar assim. Os tempos são um padrão. Se alguma ação falhar no jogo, duplique e mude os tempos na cópia.", AlteredHelp = "O perfil foi alterado fora do programa. Refazer volta ao original.",
        Author = "Autor", License = "Licença", Version = "Versão", TestedAt = "Revisado em", InProfileRow = "Perfil", Uses = "Vezes ligado", YourMark = "Sua marca", YourWorked = "funcionou", YourFailed = "não funcionou", Changes = "Mudanças", Kept = "Mantido nesta versão", Yes = "sim", No = "não", SortBy = "Ordenar por", ShowOnly = "Mostrar", NewScript = "novo";
    public static readonly string[] Shows = { "Todos", "Com tempos padrão", "Funciona nesta versão", "Ligados", "Favoritos" }, Orders = { "Mais parecidos", "Usados há pouco", "Revisados há pouco", "Mais usados" };
    public static string Filters(int n) { return n == 0 ? Filters_ : Filters_ + " · " + n; }
    public static string Scripts(int n) { return Many(n, "script", "scripts"); }
    public static readonly string[] States = { "Pronto para usar", "Pronto · tempos padrão", "Ligado em outro perfil", "Ligado", "Atualização disponível", "Alterado fora do programa", "Exige versão mais nova" }; // na ordem de ScriptState
    public static string NeedsVersion(string v) { return "Exige um Mousero mais novo, com o motor " + v + "."; }
    public static string AppliedBanner(string how) { return "Ligado. " + how; }
    public static string OnNow(int n) { return Many(n, "ligado", "ligados"); }
    public static string WasApplied(string n) { return Q(n) + " ligado."; }
    public static string WasTurnedOff(string n) { return Q(n) + " desligado."; }
    public static string Replace(string old, string now) { return "Este perfil já usa " + Q(old) + ". Substituir por " + Q(now) + "? O anterior volta com Ctrl+Z."; }
    public static readonly Dictionary<string, string> Sure = new Dictionary<string, string> { { "confirmado", "Mecanismo confirmado em mais de uma fonte." }, { "provavel", "Mecanismo citado em uma fonte só." }, { "suposicao", "Ainda sem fonte que confirme o ganho." } };
    public static string QueuedFor(string what) { return what + " fica para depois do jogo. Faço assim que você sair dele."; }
    public static string QueuedInstead(string now, string before) { return now + " entrou no lugar de " + before + ". Faço assim que você sair do jogo."; }
    public static string Doing(string verb, string script) { return verb + " " + Q(script); }
    public static string CopyMade(string name) { return "Cópia criada em Movimentos: " + name + "."; }
    public static string Updated(string name, string version, string change) { return name + " atualizado para " + version + (change == null ? "" : ": " + change) + "."; }
    public static string WentBack(string name, string version) { return name + " voltou para " + version + " e fica nela."; }
    public static string KeyAt(string at, string hold) { return "em " + at + " ms, por " + hold + " ms"; }
    public static string TheKey(string k) { return "Tecla " + k; }
    public static string DateOf(string iso) { DateTime d; return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.ToString("dd/MM/yyyy") : iso; }

    public static readonly Dictionary<string, string> Kinds = new Dictionary<string, string> { { "recoil", "Cliques com movimento" }, { "cycle", "Ciclo" }, { "burst", "Rajada" }, { "movement", "Movimento" }, { "crosshair", "Mira" }, { "hybrid", "Híbrido" }, { "cadence", "Cadência" } };
    public static readonly Dictionary<string, string> WeaponKinds = new Dictionary<string, string> { { "any", "Qualquer" }, { "ar", "Fuzil" }, { "mg", "Metralhadora" }, { "smg", "Submetralhadora" }, { "pistol", "Pistola" }, { "sniper", "Sniper" }, { "shotgun", "Escopeta" } };
    // nome|unidade
    public static readonly Dictionary<string, string> Params = new Dictionary<string, string> {
        { "lmbHold", "Manter o clique|ms" }, { "t1", "Até a primeira troca|ms" }, { "t3", "Entre as trocas|ms" }, { "t5", "Da arma até a mira|ms" }, { "cycle", "Ciclo completo|ms" }, { "slotA", "Trocar para a arma|" }, { "slotB", "Voltar para a arma|" }, { "rescore", "Abrir a mira de novo|" },
        { "shots", "Tiros|" }, { "hold", "Manter o clique|ms" }, { "gap", "Entre um e outro|ms" }, { "intraGap", "Pausa|ms" }, { "amplitude", "Força do movimento|×" }, { "interval", "De um clique ao outro|ms" }, { "trimDy", "Ajuste vertical|px" }, { "jitterPct", "Variação|%" },
        { "arm", "Comprimento|px" }, { "gapPx", "Vão central|px" }, { "thickness", "Espessura|px" }, { "color", "Cor|" }, { "opacity", "Opacidade|%" }, { "dx", "Horizontal|px" }, { "dy", "Vertical|px" }, { "enabled", "Mira ligada|" } };

    // sequência pronta: os mesmos campos marcam outra coisa
    public static string ParamName(Script s, string field, string usual)
    {
        return s.Id != "fast-melee" ? usual : field == "t1" ? "Até o golpe" : field == "t3" ? "Do golpe até a arma" : usual;
    }

    // passos de uso: {tecla} vira tecla desenhada
    static string[] PauseWith(string key, params string[] steps) { return key == Config.None ? steps : steps.Concat(new[] { "Para pausar ou voltar, aperte {" + key + "}." }).ToArray(); }
    public static string[] UseCycle(string key, bool aim) { return aim ? PauseWith(key, "No jogo, segure {Mouse direito}", "Atire com {Mouse esquerdo}") : PauseWith(key, "No jogo, atire com {Mouse esquerdo}"); }
    public static string[] UseLook(string key) { return key == Config.None ? new[] { "Aparece no jogo sozinha." } : new[] { "Aparece no jogo sozinha.", "Para esconder ou mostrar, aperte {" + key + "}." }; }
    public static string[] UseHold(string key, string hold) { return PauseWith(key, "No jogo, segure {" + hold + "}"); }
    public static string[] UseAuto(string key) { return new[] { "No jogo, aperte {" + key + "} para começar.", "Aperte {" + key + "} de novo para parar." }; }
    public static string[] UseOnce(string key) { return new[] { "No jogo, aperte {" + key + "}. A sequência sai uma vez." }; }
    public static string[] UseNoKey(bool look) { return new[] { "Defina a tecla em " + (look ? "Mira fixa" : "Movimentos") + "." }; }

    // Descrições em português simples dos itens que vêm com o programa. Só exibição: o conteúdo do item continua o mesmo.
    // nome|o que faz|cuidado
    const string Again = "Repete cliques simples no botão esquerdo enquanto você o segura. Só clica: não mexe na mira.", Generic = "Para armas que não têm um item próprio.", Scope = "Atira, troca de arma e abre a mira de novo, para pular a animação do ferrolho.", LetGo = "Se você soltar o botão direito no meio, a mira não abre de novo.", Pump = "Atira, troca para a faca e volta, para pular a animação de recarregar o cartucho.", PumpCare = "O tempo até a primeira troca costuma ficar entre 70 e 110 ms.";
    static readonly Dictionary<string, string> scripts = new Dictionary<string, string> {
        { "aug-a3", "AUG A3|" + Again + "|" }, { "sc-2010", "SC-2010|" + Again + "|" }, { "pindad-ss2", "Pindad SS2|" + Again + "|" }, { "k2", "K-2|" + Again + "|" },
        { "t77", "T77|" + Again + "|" }, { "kriss", "Kriss S.V|" + Again + "|" }, { "p90", "P90|" + Again + "|" }, { "apc9", "APC9|" + Again + "|" }, { "mp7", "MP7|" + Again + "|" }, { "mp5k", "MP5K|" + Again + "|" },
        { "mg-mk46", "MK46|" + Again + "|" }, { "mg-tap", "Rajada de 5 (metralhadora)|Dá cinco tiros, faz uma pausa e repete enquanto você segura o botão.|Se faltar tiro, aumente o tempo entre um e outro." },
        { "deagle-tap", "Desert Eagle|" + Again + "|" }, { "python-tap", "C. Python|" + Again + "|" }, { "rb-454", "R.B 454|Atira, troca para a faca e volta para a pistola, para encurtar a espera do próximo tiro.|A pistola precisa estar no espaço 2." },
        { "quick-scope-cheytac", "Quick Scope Cheytac M200|" + Scope + "|" + LetGo }, { "quick-scope-l115a1", "Quick Scope L115A1|" + Scope + "|É a arma que muitos chamam de AWP. " + LetGo }, { "quick-scope-tactilite", "Quick Scope Tactilite T2|" + Scope + "|" + LetGo },
        { "quick-scope-svd", "Quick Scope Dragunov|Atira, troca de arma e abre a mira de novo.|A Dragunov é semiautomática: não há ferrolho para pular, o ganho é só fechar e reabrir a mira. " + LetGo },
        { "bolt-cancel", "Cancelamento de ferrolho|Atira sem a mira, troca de arma e volta, para pular a animação do ferrolho.|Os tempos que mais mudam são até a primeira troca e entre as trocas." },
        { "pump-cancel-m1887", "Cancelamento M1887|" + Pump + "|" + PumpCare }, { "pump-cancel-12", "Cancelamento 870MCS|" + Pump + "|" + PumpCare }, { "pump-cancel-ksg", "Cancelamento KSG-15|" + Pump + "|" + PumpCare },
        { "pump-double-12", "Dois tiros com cancelamento|Dá dois tiros, trocando de arma antes de cada um.|Se o segundo tiro não sair, aumente o tempo antes dele." },
        { "fast-melee", "Golpe rápido|Troca para a faca, dá um golpe e volta para a arma principal.|" }, { "reload-cancel", "Cancelamento de recarga|Recarrega, espera a munição entrar, troca para a faca e volta, para cortar o fim da animação.|Se a munição não subir, aumente o começo das teclas 3 e 1." },
        { "bunny-hop", "Pulo contínuo|Aperta Espaço no ritmo do pulo até você parar.|O intervalo certo é o tempo de um pulo no jogo." }, { "drop-shot", "Agachar atirando|Atira e agacha logo em seguida.|No navegador, Ctrl com W apertado fecha a aba: pare de andar antes de usar." },
        { "crosshair-x-sniper", "Mira X para luneta|Desenha um X fino e vermelho no centro da tela.|" },
        { "generic-ar", "Fuzil (genérico)|" + Again + "|" + Generic }, { "generic-smg", "Submetralhadora (genérico)|" + Again + "|" + Generic }, { "generic-pistol", "Pistola (genérico)|" + Again + "|" + Generic }, { "generic-mg", "Metralhadora (genérico)|" + Again + "|" + Generic },
        { "generic-sniper", "Sniper (genérico)|" + Scope + "|" + Generic + " " + LetGo }, { "generic-shotgun", "Escopeta (genérico)|" + Pump + "|" + Generic + " SPAS-15 e Saiga-12 atiram sem bombear: nelas a troca não ganha tempo." } };
    static string Of(Script s, int part, string own) { string t; return !s.Remote && scripts.TryGetValue(s.Id, out t) ? t.Split('|')[part] : own; }
    public static string ScriptName(Script s) { return Of(s, 0, s.Name); }
    public static string ScriptText(Script s) { return Of(s, 1, Sentence(s.Mechanism.TrimEnd('.'))); }
    public static string ScriptCare(Script s) { return Of(s, 2, s.Notes); }
    public static string ScriptChange(string c) { return c.Replace("versao inicial", "versão inicial").Replace("mecanismo e arma conferidos, motor 2.6.0", "mecanismo e arma conferidos"); }

    // ---- opções ----
    public const string ProgramGroup = "Programa", StartHidden = "Abrir minimizado", StartHiddenHelp = "Começa perto do relógio, sem abrir a janela.", RainHelp = "A chuva de caracteres no topo da janela.", InGame = "No jogo", Notice = "Avisos no jogo", NoticeHelp = "Por alguns segundos, o que você ligou ou trocou. Desligado, só o que falhar.",
        NoticeKey = "Tecla dos avisos", NoticeKeyHelp = "Liga ou desliga os avisos durante o jogo.", Resume = "Retomar sozinho", ResumeHelp = "Continua quando o jogo volta para a frente.", GamePage = "Página do jogo", GamePageHelp = "Só age na aba do navegador com este título. Vazio: qualquer aba.", AnyTab = "Qualquer aba",
        StopAllHelp = "Para macros, movimentos e o ciclo na hora.", OnlineCatalog = "Catálogo na internet", OnlineHelp = "Endereço https de uma lista de scripts. Vazio, o programa usa só os que já vieram com ele.", OnlineAddress = "Endereço do catálogo na internet", FetchScripts = "Buscar scripts", Fetching = "Buscando scripts...",
        OnlineOff = "Sem endereço: o catálogo usa só os scripts que vieram com o programa.", About = "Sobre", AllShortcuts = "Todos os atalhos", Function = "Função", Key = "Tecla", AreaTitle = "Área", General = "Geral";
    public static string RepeatedCount(int n) { return n == 0 ? "" : Many(n, "repetido", "repetidos"); }

    // ---- apoio ----
    public const string SupportTitle = "Apoiar o Mousero", SupportHead = "Este programa é gratuito.", SupportText = "Sem anúncios, sem assinatura e sem coleta de dados. Se ele te poupou tempo, o Pix ao lado é a forma mais direta de retribuir: qualquer valor, uma vez só, sem contrapartida.", SupportBank = "Funciona com qualquer banco.",
        CopyPix = "Copiar código Pix", Copied = "Copiado", TryAgain = "Tente de novo", Donated = "Já doei", CloseWindow = "Fechar a janela", QrName = "QR Code Pix para apoiar o projeto";
    public static string PixKey(string masked) { return "Chave: " + masked; }
}
