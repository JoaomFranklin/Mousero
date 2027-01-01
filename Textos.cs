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
        AlreadyOpen = "O Mousero já está aberto. Procure o ícone dele perto do relógio.", ReopenElevated = "Reabrir como administrador";
    public static string Elevated(string program) { return program + " está aberto como administrador. O Windows só deixa o Mousero agir nele se também for aberto assim."; }
    public static string Changed(int n) { return n == 1 ? "1 alterada" : n + " alteradas"; }
    public static string Removed(string name) { return "Perfil " + Q(name) + " removido."; }
    public static string RemovedShe(string name) { return "Macro " + Q(name) + " removida."; }
    public static string StepRemoved(int n) { return "Passo " + n + " removido."; }
    public static string StepsRemoved(int n) { return n + " passos removidos."; }
    public static string StepsChanged(int n) { return Many(n, "passo alterado", "passos alterados") + "."; }
    public static string StepsMoved(int n) { return Many(n, "passo mudou", "passos mudaram") + " de lugar."; }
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
    public static string StateName(MacroState s) { return new[] { "Desligada", "Ligada", "Executando", "Em espera", "Incompleta" }[(int)s]; }

    // ---- macros ----
    public const string Repeat = "Clique repetido", Sequence = "Sequência", RepeatHelp = "Aperta a mesma tecla várias vezes enquanto você segura outra.", SequenceHelp = "Aperta várias teclas em ordem.",
        NewMacro = "Nova macro", NewRepeat = "Clique repetido", NewSequence = "Sequência", CopySuffix = " (cópia)", MacroListName = "Macros", NoMacros = "Nenhuma macro ainda", NoMacrosHelp = "Uma macro aperta teclas por você quando recebe um atalho.",
        Set = "Conjunto", AllSets = "Todos", SetShortcuts = "Atalhos e programas", SetShortcutsHelp = "Um conjunto é um grupo de macros. Só as do conjunto em uso, e as de Todos, respondem. O atalho troca de conjunto.",
        SwitchAlone = "Trocar sozinho", SwitchAloneHelp = "Quando você entra no programa de um conjunto, esse conjunto passa a valer. Ao sair, volta o de antes.", SwitchAloneHow = "Escolha o programa de cada conjunto. Se ele não está na lista, abra-o antes. O título é opcional: serve para um site ou arquivo só. Se mais de um servir, vale o primeiro, do 1 ao 4.", NoProgram = "Nenhum programa",
        ShortcutsGroup = "Atalhos", TurnOn = "Ligar", TurnOff = "Desligar", WhatItDoes = "O que ela faz", WhileHolding = "Enquanto seguro", WhileHoldingHelp = "Sem tecla, ela repete sozinha depois de ligada.", Press = "Apertar",
        KeepPressed = "Manter apertado", WaitBetween = "Esperar entre apertos", WaitBetweenHelp = "Conta de um aperto ao outro.", WhereItWorks = "Onde vale",
        StartWith = "Começar com", Repeat_ = "Repetir", StepsTitle = "Passos", Step = "Passo", Record = "Gravar", RecordTip = "F12 encerra a gravação e não pode ser gravado.", Number = "Nº", KeyOrButton = "Tecla ou botão", Action = "Ação", HoldMs = "Manter (ms)", WaitMs = "Esperar (ms)",
        NoSteps = "Nenhum passo. Adicione um ou grave.", StepsHelp = "Arraste um passo para mudar a ordem. Para escolher vários, clique com Ctrl ou Shift.",
        HowMany = "Quantas vezes", TimeOne = "vez", Tap = "Toque", StartHelp = "Sem tecla aqui, o próprio atalho dispara.", PhaseField = "Quando sai", Keep = "Manter", Wait = "Esperar", Recording_ = "Gravando",
        NeedsShortcut = "falta definir o atalho", NeedsStep = "falta adicionar um passo", NeedsSingleKey = "use uma tecla sem Ctrl, Shift ou Alt", NeedsMouseButton = "em Começar com, escolha um botão do mouse", NeedsHold = "a roda do mouse não fica apertada; escolha outra tecla", SameKeyTwice = "a tecla que dispara precisa ser outra, diferente da que liga",
        WorksInTitle = "Onde as macros funcionam", WorksInHelp = "Vazio vale para qualquer janela. Sem marcar um programa, as macros agem em todos.", Program = "Programa", WindowTitle = "Título contém", AnyProgram = "Qualquer programa", AnyTitle = "Qualquer título", OpenPrograms = "Programas abertos";
    public static readonly string[] Modes = { "Uma ou mais vezes", "Enquanto seguro", "Até apertar de novo", "No lugar do clique", "Quando eu soltar", "Apertar, segurar e soltar" }, // na ordem de Config.Once, WhileHeld, Toggle, Instead, Release, ByPhase
        Taps = { "Normal", "Duplo", "Longo" }; // na ordem de Config.Taps
    public static string ModeHelp(string mode)
    {
        return mode == Config.Once ? "Faz todos os passos e para." : mode == Config.WhileHeld ? "Repete os passos até você soltar a tecla." : mode == Config.Toggle ? "Repete os passos até você apertar de novo."
            : mode == Config.Instead ? "No jogo, os passos saem em vez do clique." : mode == Config.Release ? "No jogo, segure o botão: os passos saem quando você solta." : "Cada passo sai num momento: quando você aperta, enquanto segura ou quando solta.";
    }
    public static string TapHelp(string tap) { return tap == Config.TapDouble ? "Só responde a dois toques seguidos." : tap == Config.TapLong ? "Só responde se você segurar por meio segundo." : "Um toque comum."; }
    public static string StopTimes(string key) { return "Para interromper: " + StopAll + (key == Config.None ? "" : " (" + key + ")") + "."; } // apertar o atalho de novo no meio não faz nada
    public static string PhaseName(string phase) { return phase; } // os de Config já são a frase da tela
    public static string PhaseTitle(string phase, int steps) { return PhaseName(phase) + ": " + (steps == 0 ? "nenhum passo" : phase == Config.PhaseHold ? "repete até você soltar" : "sai uma vez"); }
    public static string PickedSteps(int n) { return n == 1 ? "1 escolhido" : n + " escolhidos"; }
    public static string ForPicked(string what) { return what + ", nos passos escolhidos"; }
    public static string ProgramOf(string set) { return "Programa do conjunto " + set; }
    public static string TitleOf(string set) { return "Título do conjunto " + set; }
    public static string Incomplete(string why) { return "Incompleta: " + why; }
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
    public static string ActionName(string a) { return a == Config.Click ? "Apertar e soltar" : a == Config.Down ? "Só apertar" : a == Config.Pause ? "Só esperar" : "Só soltar"; }
    public static string ActionHelp(string a) { return a == Config.Click || a == Config.Pause ? null : a == Config.Down ? "Fica apertada até um passo soltar." : "Solta o que um passo anterior apertou."; }
    public static string CannotTurnOn(string name, string why) { return Q(name) + " não ligou: " + why.TrimEnd('.') + "."; }
    public static string DirectSequence(string name, string key) { return Q(name) + " sempre responde a " + key + ". Para poder desligar, defina Começar com."; }
    public static string DidNotFire(string name, string other, string key) { return Q(name) + " não disparou: " + other + " já usa " + key + "."; }
    public static string TheMacro(string name) { return "A macro " + Q(name); }
    public static string theMacro(string name) { return "a macro " + Q(name); }

    // ---- captura de tecla ----
    public const string PressKey = "Aperte a tecla", OrMouse = "ou clique aqui com um botão do mouse", OrWheel = "ou clique aqui com um botão do mouse, ou gire a roda", Now = "Agora:", FromList = "Escolher da lista", ByPressing = "Apertar a tecla", NoShortcut = "Sem tecla", FindKey = "Buscar tecla", UseKey = "Usar esta tecla", NoSuchKey = "Nenhuma tecla com esse nome.",
        KeyUnknown = "O Mousero não reconhece essa tecla. Aperte outra.";
    public static string KeyRefused(string key) { return Config.IsWheel(Config.KeyOf(key)) ? "A roda do mouse não fica apertada. Escolha outra tecla." : key + " não pode ser usada aqui. Aperte outra."; }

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
    public const string RecordingOn = "Gravação iniciada", MeasuringNow = "Medindo a sensibilidade", NextRound = "A mudança entra quando esta volta do movimento terminar.";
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
    public static string RecordedOver(string name) { return "Gravação nova no lugar da anterior em " + Q(name) + "."; }
    public static string Recorded(int points) { return "Gravado: " + Many(points, "ponto", "pontos") + "."; }
    public static string Redone(int points) { return "Refeito a partir da gravação: " + Many(points, "ponto", "pontos") + "."; }
    // sensibilidade igual à do CS2
    public const string SensTitle = "Sensibilidade do CS2", SensOptionHelp = "Deixa outro jogo com a mira na velocidade do CS2.", SensOpen = "Igualar",
        SensIntro = "Deixa a mira do outro jogo andando na tela igual à do CS2. Um guia aparece por cima do jogo: são dois apertos de tecla e um movimento curto.",
        SensCs = "Sensibilidade do CS2", SensStretch = "CS2 enche o monitor", SensStretchHelp = "Desligue se o CS2 aparece com faixas pretas dos lados.",
        SensWindow = "Janela do outro jogo", SensWindowHelp = "No Chrome ou Brave, deixe a aba do jogo na frente: a lista mostra a aba aberta em cada janela.",
        SensNow = "Sensibilidade nele hoje", SensNowHelp = "O número que está agora nas opções do outro jogo.",
        SensKey = "Tecla para marcar", SensKeyHelp = "Escolha uma que o jogo não use.",
        SensMeasure = "Mostrar no jogo", SensCopy = "Copiar valor", SensCopied = "Copiado. Coloque nas opções do jogo.",
        SensReady = "Entre em uma sala e clique em Mostrar no jogo", SensReadyHelp = "O jogo vem para a frente com um círculo no centro e as instruções no alto.",
        SensNeedValue = "Digite a sensibilidade que está hoje no outro jogo", SensNeedWindow = "Escolha a janela do outro jogo",
        SensWaiting = "Siga o guia que está por cima do jogo", SensWaitingHelp = "Se o jogo não veio para a frente, clique nele.",
        GuideAim = "1 de 2: quina no círculo", GuideMove = "2 de 2: leve a quina até a linha verde",
        SensCanceled = "Medição cancelada", SensNoCs = "Não achei o CS2 neste computador. Digite o seu valor.",
        SensTooShort = "O mouse quase não andou", SensEqual = "Igual ao CS2", SensEqualHelp = "A mira anda na tela na mesma velocidade. Pode fechar o Mousero e jogar.",
        SensSame = "O jogo continua na mesma velocidade";
    public static string SensRead(int w, int h) { return "Lida do CS2, que está em " + w + " x " + h + "."; }
    public static string GuideAimHelp(string key) { return "Fique parado. Coloque a quina de uma parede dentro do círculo, na altura dos olhos, sem abrir a mira, e aperte " + key + "."; }
    public static string GuideMoveHelp(string key) { return "Mova o mouse devagar para a esquerda. Quando a mesma quina chegar na linha verde, aperte " + key + "."; }
    public static string SensPut(string now, string value) { return "Troque " + now + " por " + value + " nas opções do jogo"; }
    public static string SensOff(double rate) { return "A mira está " + (rate > 1 ? rate : 1 / rate).ToString("0.00", Br) + " vezes mais " + (rate > 1 ? "rápida" : "lenta") + " que no CS2."; }
    public static string SensAgain(string key) { return "Depois, para conferir, coloque a quina no círculo e aperte " + key + "."; }
    public static string SensSameHelp(string value, string key) { return "Veja se " + value + " ficou salvo nas opções. " + SensAgain(key); }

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
    public const string FindScript = "Nome, jogo ou arma", AllKinds = "Todos os tipos", AllTargets = "Jogos e programas", AllGames = "Todos os jogos", AllPrograms = "Programas e sites", Access = "Acessibilidade", AnyGame = "Qualquer jogo", OnlyAnyGame = "Só os de qualquer jogo", TargetTitle = "Para", AllWeapons = "Todas", Filters_ = "Filtros", KindTitle = "Tipo de macro", WeaponTitle = "Arma", NoScripts = "Nenhum modelo encontrado", ClearFilters = "Limpar filtros",
        WhatHappens = "O que acontece no jogo", WhenToUse = "Quando usar", WhatNot = "O que não faz", HowToUse = "Como usar", TimesOf = "Tempos e configuração", AuthorAndVersion = "Autor, versão e mudanças", AnyWeapon = "Qualquer arma", Download = "Baixar e usar", TurnAllOff = "Desligar tudo", AllTurnedOff = "Tudo do catálogo desligado.", ReplaceTitle = "Antes de ligar", Select = "Selecionar", OpenInMoves = "Abrir em Movimentos", OpenInLook = "Abrir em Mira fixa", Update = "Atualizar", Redo = "Refazer",
        DuplicateWhat = "O que é duplicar", DuplicateHelp = "Cria uma cópia sua em Movimentos, desligada, para renomear e editar à vontade.\nO modelo continua no catálogo, sem mudar. Atualizações do catálogo não mexem na cópia.\nAtalho: Ctrl+D", OpenCopy = "Abrir a cópia", FlipFirst = "Ligue na chave ao lado do nome, na lista.",
        SeeSequence = "Ver a sequência", Favorite = "Favorito", Unfavorite = "Tirar dos favoritos", Worked = "Marcar que funcionou", DidNotWork = "Marcar que não funcionou", StayHere = "Manter nesta versão", FollowAgain = "Voltar a atualizar", OldVersion = "Voltar versão", MakeDiagnosis = "Gerar diagnóstico",
        Back = "Voltar", Time = "Tempo", What = "Ação", Place = "Posição", DiagnosisFilter = "Diagnóstico|*.zip", DiagnosisSaved = "Diagnóstico salvo.", CatalogFailed = "Não consegui concluir", LooksOnly = "Só muda o desenho da mira.",
        AimOnToo = "A mira fixa liga junto.", ClassInterval = "Pode usar assim. O intervalo entre cliques é o padrão da classe e pode variar de arma para arma. Para achar o da sua, use Medir cadência em Movimentos.", UsualTimes = "Pode usar assim. Os tempos são um padrão. Se alguma ação falhar no jogo, duplique e mude os tempos na cópia.", AlteredHelp = "O perfil foi alterado fora do programa. Refazer volta ao original.",
        Author = "Autor", License = "Licença", Version = "Versão", TestedAt = "Revisado em", InProfileRow = "Perfil", Uses = "Vezes ligado", YourMark = "Sua marca", YourWorked = "funcionou", YourFailed = "não funcionou", Changes = "Mudanças", Kept = "Mantido nesta versão", Yes = "sim", No = "não", SortBy = "Ordenar por", ShowOnly = "Mostrar", NewScript = "novo";
    // macro pronta
    public const string AddMine = "Adicionar às minhas macros", WhatFor = "O que faz", Needs = "Precisa de", NotTested = "Ainda não testado", GameRule = "Regra do jogo", ProgramRule = "Regra de uso", Sources = "Fontes", NoRule = "Não achamos regra sobre macros. Confira antes de usar.", OpenFailed = "Não consegui abrir a página",
        UseWeapon = "Usar esta arma", SearchAll = "Buscar em todos", SilentAsk = "Não perguntar de novo", SilentAskHelp = "Dá para voltar a perguntar nos três pontos do catálogo.", AskAgain = "Voltar a perguntar antes de trocar o perfil",
        WhenAdding = "Ao adicionar", ShortcutField = "Atalho", WithoutShortcut = "Sem atalho",
        EverywhereNote = "O atalho vale em todos os programas, até no jogo. Só fica restrito se a macro estiver num conjunto ligado a um programa.", TypesGame = "Digita na janela que estiver na frente; use só com o jogo aberto.", TypesProgram = "Digita na janela que estiver na frente; use só com o programa aberto.", SideNote = "O botão lateral continua voltando ou avançando a página no navegador e no Explorador de Arquivos.";
    public static readonly Dictionary<string, string> Verdicts = new Dictionary<string, string> { { "permitido", "Permitido." }, { "permitido com limite", "Permitido, com limite." }, { "sem regra encontrada", "Não achamos regra sobre macros." } };
    public static readonly Dictionary<string, string> SureMacro = new Dictionary<string, string> { { "confirmado", "Teclas confirmadas nas fontes." }, { "provavel", "As fontes indicam, mas não confirmam tudo." }, { "suposicao", "Ainda sem fonte que confirme." } };
    public static string ReadAt(string iso) { return "Lido em " + DateOf(iso); }
    public static string OpenPage(string host) { return "Abrir " + host; }
    public static string InProgram(string process) { return "Nome provável do programa no Windows, ainda não conferido: " + process + "."; }
    public static string OnWith(string arm) { return "Ligado com " + arm; }
    public static string MoreSteps(int n) { return "E mais " + Many(n, "passo", "passos") + "."; }
    // o que ligar faz com o perfil em uso
    public static string TurningOn(string profile, bool look) { return look ? "Ao ligar, a mira do perfil " + Q(profile) + " passa a ser esta. Desligar devolve a sua." : "Ao ligar, o perfil " + Q(profile) + " passa a fazer isto no lugar do que faz hoje. Desligar devolve o perfil como estava."; }
    public static string TurningOver(string profile, string old) { return "Ao ligar, entra no lugar de " + Q(old) + " no perfil " + Q(profile) + ". Desligar devolve o perfil como era antes dos modelos."; }
    public static string ReplaceMine(string profile, string now, bool look) { return (look ? "O perfil " + Q(profile) + " já tem uma mira sua ligada. " : "O perfil " + Q(profile) + " tem ajustes seus. ") + "Enquanto " + Q(now) + " estiver ligado, vale o modelo. Ao desligar, o seu volta como estava."; }
    public static string UseThis(string key) { return "Usar " + key; }
    public static string SetOf(string set, string program) { return SetName(set) + " (" + program + ")"; }
    // o que passa a valer assim que ela entra. live: responde ao atalho sem precisar ligar
    public static string MacroEnters(string key, bool live, string set) { return key == Config.None ? "Entra em Macros sem atalho: não faz nada até você definir um." : (live ? "Assim que entrar, responde a {" + key + "}" : "Entra desligada; {" + key + "} liga e desliga") + (set == null ? " em todos os programas." : ", só com o " + SetName(set).ToLower() + " em uso."); }
    public static string AlreadyUsed(string key, string area, string what) { return key + " já é usado em " + area + ", " + what + "."; }
    public static string MacroAdded(string name, string key, bool live) { return Q(name) + (key == Config.None ? " está em Macros, sem tecla. Defina uma em Ligar." : live ? " está em Macros e já responde a " + key + "." : " está em Macros, desligada. " + key + " liga e desliga."); }

    // passos de uma macro em frases; Ctrl, V e soltar Ctrl viram uma linha só
    public static List<string> MacroSteps(MacroModel m)
    {
        var all = new List<string>();
        if (m.Tipo == Config.Mouse) { all.Add("Aperta {" + m.Botao + "} a cada " + m.Intervalo + " ms."); return all; }
        for (int i = 0; i < m.Passos.Count; i++)
        {
            var p = m.Passos[i]; string say; var last = p;
            int n = m.Passos.Skip(i).TakeWhile(x => x.Acao == Config.Down && x.Fase == p.Fase && (x.Tecla == "Win" || Config.Modifiers.Contains(x.Tecla))).Count();
            var down = m.Passos.Skip(i).Take(n).Select(x => x.Tecla).ToList(); var rest = m.Passos.Skip(i + n).Take(n + 1).ToList();
            if (n > 0 && rest.Count == n + 1 && rest[0].Acao == Config.Click && rest.All(x => x.Fase == p.Fase) && rest.Skip(1).All(x => x.Acao == Config.Up) && rest.Skip(1).Select(x => x.Tecla).OrderBy(x => x).SequenceEqual(down.OrderBy(x => x)))
            { say = "Aperta " + string.Join(" + ", down.Concat(new[] { rest[0].Tecla }).Select(k => "{" + k + "}")); last = rest[n]; i += 2 * n; }
            else say = p.Acao == Config.Pause ? "Espera" : (p.Acao == Config.Click ? "Aperta" : p.Acao == Config.Down ? "Segura" : "Solta") + " {" + p.Tecla + "}" + (p.Acao == Config.Click && p.Segurar >= 200 ? " por " + p.Segurar + " ms" : "");
            if (p.Acao == Config.Pause) say += " " + p.Esperar + " ms"; else if (last.Esperar >= 100 && i + 1 < m.Passos.Count) say += " e espera " + last.Esperar + " ms";
            all.Add((m.Modo == Config.ByPhase ? p.Fase + ": " + char.ToLower(say[0]) + say.Substring(1) : say) + ".");
        }
        return all;
    }

    // como a macro começa, tirado do que o motor faz em cada modo
    public static List<string> MacroUse(MacroModel m, string key)
    {
        var all = new List<string>(); bool own = m.Gatilho != Config.None; string k = own ? m.Gatilho : key;
        if (k == Config.None && m.Tipo == Config.Sequence) return new List<string> { "Defina a tecla em Macros." };
        if (m.Tipo == Config.Mouse) { all.Add((key == Config.None ? "Ligue em Macros" : "Aperte {" + key + "} para ligar") + (own ? "." : "; ela repete sozinha até você desligar.")); if (own) all.Add("Segure {" + k + "}: repete até você soltar."); return all; }
        if (own) all.Add(key == Config.None ? "Ligue em Macros." : "Aperte {" + key + "} para ligar.");
        string press = m.Toque == Config.TapDouble ? "Aperte {" + k + "} duas vezes seguidas" : m.Toque == Config.TapLong ? "Segure {" + k + "} por um instante" : "Aperte {" + k + "}";
        all.Add(m.Modo == Config.WhileHeld ? "Segure {" + k + "}: repete até você soltar." : m.Modo == Config.Toggle ? press + " para começar e de novo para parar." : m.Modo == Config.Instead ? "No jogo, os passos saem no lugar do clique de {" + k + "}."
            : m.Modo == Config.Release ? "No jogo, segure {" + k + "}; os passos saem quando você soltar." : m.Modo == Config.ByPhase ? "Aperte, segure e solte {" + k + "}: cada momento tem os seus passos." : press + ". Os passos saem " + (m.Vezes == 1 ? "uma vez" : m.Vezes + " vezes") + ".");
        var stay = Catalog.Leaves(m);
        if (stay.Count > 0) all.Add("Trava: {" + string.Join("} e {", stay) + "} fica apertada até você apertar {" + k + "} de novo ou usar " + StopAll + ".");
        return all;
    }

    public static readonly string[] Shows = { "Todos", "Podem precisar de ajuste", "Funcionam nesta versão", "Ligados", "Favoritos" }, Orders = { "Mais parecidos", "Usados há pouco", "Revisados há pouco", "Mais usados" };
    public static string Filters(int n) { return n == 0 ? Filters_ : Filters_ + " · " + n; }
    public static string Scripts(int n) { return Many(n, "modelo", "modelos"); }
    public static readonly string[] States = { "Pronto para usar", "Pronto, pode precisar de ajuste", "Ligado em outro perfil", "Ligado", "Atualização disponível", "Alterado fora do programa", "Exige versão mais nova" }; // na ordem de ScriptState
    public static string NeedsVersion(string v) { return "Exige um Mousero mais novo, com o motor " + v + "."; }
    public static string AppliedBanner(string how) { return "Ligado. " + how; }
    public static string OnNow(int n) { return Many(n, "ligado", "ligados"); }
    public static string WasApplied(string n) { return Q(n) + " ligado."; }
    public static string WasTurnedOff(string n) { return Q(n) + " desligado."; }
    public static string Replace(string old, string now) { return "Este perfil já usa " + Q(old) + ". Substituir por " + Q(now) + "? O anterior volta com Ctrl+Z."; }
    static readonly Dictionary<string, string> rules = new Dictionary<string, string> { { "Point Blank", "Point Blank: a Zepetto proíbe macros no jogo inteiro, não só em torneios. A punição prevista é suspensão de 30 dias, ou de 120 ou 240 dias com a conta zerada." } };
    // endereço da regra e quando foi lida; null = só o aviso geral
    public static string[] RulePage(string game) { return game == "Point Blank" ? new[] { "https://pointblank-latam.zepetto.com/br/member/policy/penalty", "2026-12-29" } : null; }
    public static string GameRules(string game) { string t; return rules.TryGetValue(game, out t) ? t : (game == "" ? "" : game + ": ") + (game == "" ? "Muitos" : "muitos") + " jogos online proíbem macros e punem a conta. Leia as regras antes de usar."; }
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

    public static readonly Dictionary<string, string> Kinds = new Dictionary<string, string> { { "recoil", "Tiro que move a mira" }, { "cycle", "Troca de arma" }, { "burst", "Rajada (burst)" }, { "movement", "Pular, agachar..." }, { "crosshair", "Mira na tela" }, { "hybrid", "Tiro e mira na tela" }, { "cadence", "Rapid fire" }, { "macro", "Atalhos e sequências" } };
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

    // O que cada tipo de macro faz, tirado do que o motor executa; vale também para os itens da internet.
    // em poucas palavras|passos, separados por ;|quando usar|o que não faz      #campo vem dos params
    const string Swap = "O Mousero troca para #slotA e volta para #slotB.", Held = "Se você continuar segurando, tudo se repete.", EveryClick = " Enquanto estiver ligado, vale para todo clique seu no jogo.";
    static readonly Dictionary<string, string> macros = new Dictionary<string, string> {
        { "rapid", "Clica sem parar enquanto você segura|Você segura {Mouse esquerdo}.;O Mousero solta e clica de novo a cada #interval ms.;Você solta o botão e os cliques param.|Em arma que dá um tiro por clique, ou para dar tiros soltos e seguidos em vez de segurar o gatilho.|Não puxa a mira, não controla o recuo e não faz a arma passar do limite de tiros do jogo." },
        { "burst", "Rajadas de #shots tiros enquanto você segura|Você segura {Mouse esquerdo}.;Saem #shots cliques seguidos.;Vem uma pausa, e a rajada se repete até você soltar.|Para atirar em rajadas curtas sem contar os tiros.|Não puxa a mira e não controla o recuo." },
        { "scope", "Depois do quickscope: faca, arma e mira de novo|Você abre a mira com {Mouse direito} e atira com {Mouse esquerdo}.;" + Swap + ";A mira abre de novo, se o botão direito ainda estiver seguro.;" + Held + "|Para jogar de quickscope com sniper de ferrolho: a troca corta a animação entre um tiro e outro.|Não faz o quickscope por você: abrir a mira, apontar e dar o tiro continua na sua mão. Se você soltar o botão direito no meio, a mira não abre de novo." },
        { "bolt", "Depois do tiro sem mira: faca e arma de volta|Você atira com {Mouse esquerdo}, sem abrir a mira.;" + Swap + ";" + Held + "|Para tiro sem mira (no-scope) com sniper de ferrolho: a troca corta a animação entre um tiro e outro.|Não aponta e não abre a mira." + EveryClick },
        { "pump", "Depois do tiro: faca e arma de volta|Você atira com {Mouse esquerdo}.;" + Swap + ";" + Held + "|Com escopeta de bombear ou de alavanca: a troca corta a animação que vem depois do tiro.|Não aponta e não recarrega a munição. Em escopeta que atira sem bombear, não ganha tempo." + EveryClick },
        { "pump2", "Dá #shots tiros, com troca para a faca antes de cada um|O Mousero troca para a faca {3} e volta para a arma principal {1}.;Dá um tiro.;Faz de novo até completar #shots tiros.|Logo depois de um tiro seu, para dar os próximos sem esperar a animação de bombear.|Não aponta e não recarrega a munição." },
        { "switch", "Depois do tiro: faca e arma de volta|Você atira com {Mouse esquerdo}.;" + Swap + ";" + Held + "|Em arma que demora entre um tiro e outro: a troca encurta a espera.|Não aponta e não recarrega a munição." + EveryClick },
        { "fast-melee", "Faca, um golpe e arma de volta|O Mousero troca para #slotA.;Dá um golpe com {Mouse esquerdo}.;Volta para #slotB.|Para um golpe de perto sem ficar com a faca na mão.|Não aponta e não chega perto do alvo. É um golpe por aperto." },
        { "reload-cancel", "Recarrega e corta o fim da animação|O Mousero recarrega com {R}.;Espera 1,5 s, para a munição entrar.;Troca para a faca {3} e volta para a arma principal {1}.|Para voltar a atirar antes de a animação de recarga acabar.|Não faz a munição entrar mais rápido: se a troca vier antes dela, a recarga se perde." },
        { "bunny-hop", "Pula sem parar até você apertar de novo|Você aperta a tecla uma vez.;O Mousero aperta {Espaço} a cada #cycle ms.;Você aperta a tecla de novo e ele para.|Para pular em sequência sem martelar o Espaço.|Não anda e não vira a câmera. O ritmo é fixo: ele não sabe quando você tocou o chão." },
        { "drop-shot", "Dá um tiro e agacha por um instante|O Mousero dá um tiro com {Mouse esquerdo}.;Logo depois segura {Ctrl} por 260 ms.;Solta, e o personagem levanta.|Para sair da linha de tiro logo depois de atirar.|Não é o drop shot, que é deitar atirando: aqui o personagem só agacha, e só em jogo que agacha com Ctrl." },
        { "cross", "Desenha uma mira em X no centro da tela|Um X aparece no centro da tela.;Ele fica por cima do jogo até você esconder.|Para saber onde é o centro quando a arma não mostra mira.|Não clica, não aponta e não mexe no jogo." },
        { "path", "Atira e move a mira por um caminho fixo|Você segura {Mouse esquerdo}.;Sai um clique a cada #gap ms, e a mira anda um caminho sempre igual.;No fim do caminho, ele espera você soltar.|Só com a arma e a sensibilidade para as quais o caminho foi feito.|Não enxerga o recuo da arma: o caminho é sempre o mesmo." } };

    static string[] Explain(Script s)
    {
        if (s.Macro != null) return new[] { s.Mechanism, string.Join(";", MacroSteps(s.Macro)), s.About.When, s.About.Not };
        string k = s.Kind, what;
        // nos tipos em que o item decide as teclas, só os que vieram com o programa têm explicação própria
        k = k == "cadence" ? "rapid" : k == "crosshair" ? "cross" : k == "recoil" || k == "hybrid" ? "path" : k == "burst" ? s.Class == "shotgun" ? "pump2" : "burst" : s.Id == "fast-melee" ? s.Id
            : k == "cycle" ? s.Yes("rescore") ? "scope" : s.Class == "sniper" ? "bolt" : s.Class == "shotgun" ? "pump" : "switch" : s.Remote ? "" : s.Id;
        if (!macros.TryGetValue(k, out what)) return new[] { Kinds[s.Kind], Sentence(s.Mechanism.TrimEnd('.')), "", "" };
        foreach (var p in s.Params.Keys.OrderByDescending(p => p.Length)) what = what.Replace("#" + p, p.StartsWith("slot") ? Slots[s.N(p)] : Convert.ToString(s.Params[p], Br));
        return what.Split('|');
    }
    static readonly string[] Slots = { "", "a arma principal {1}", "a pistola {2}", "a faca {3}", "o espaço {4}", "o espaço {5}" };

    // Nome e cuidado dos itens que vêm com o programa: primeiro o macro, depois a arma. Só exibição: o conteúdo do item continua o mesmo.
    const string Generic = "Para armas que não têm um modelo próprio.", PumpCare = "O tempo até a primeira troca costuma ficar entre 70 e 110 ms.";
    static readonly Dictionary<string, string> scripts = new Dictionary<string, string> {
        { "aug-a3", "Rapid fire · AUG A3|" }, { "sc-2010", "Rapid fire · SC-2010|" }, { "pindad-ss2", "Rapid fire · Pindad SS2|" }, { "k2", "Rapid fire · K-2|" },
        { "t77", "Rapid fire · T77|" }, { "kriss", "Rapid fire · Kriss S.V|" }, { "p90", "Rapid fire · P90|" }, { "apc9", "Rapid fire · APC9|" }, { "mp7", "Rapid fire · MP7|" }, { "mp5k", "Rapid fire · MP5K|" },
        { "mg-mk46", "Rapid fire · MK46|" }, { "deagle-tap", "Rapid fire · Desert Eagle|" }, { "python-tap", "Rapid fire · C. Python|" },
        { "generic-ar", "Rapid fire · Qualquer fuzil|" + Generic }, { "generic-smg", "Rapid fire · Qualquer submetralhadora|" + Generic }, { "generic-pistol", "Rapid fire · Qualquer pistola|" + Generic }, { "generic-mg", "Rapid fire · Qualquer metralhadora|" + Generic },
        { "mg-tap", "Burst · Metralhadoras|Se faltar tiro, aumente o tempo entre um e outro." },
        { "quick-scope-cheytac", "Quick switch com mira · Cheytac M200|" }, { "quick-scope-l115a1", "Quick switch com mira · L115A1|É a arma que muitos chamam de AWP." }, { "quick-scope-tactilite", "Quick switch com mira · Tactilite T2|" },
        { "quick-scope-svd", "Quick switch com mira · Dragunov|A Dragunov é semiautomática: não há ferrolho para pular. A troca só fecha e abre a mira de novo." }, { "generic-sniper", "Quick switch com mira · Qualquer sniper|" + Generic },
        { "bolt-cancel", "Quick switch sem mira · Snipers de ferrolho|Os tempos que mais mudam são até a primeira troca e entre as trocas." }, { "rb-454", "Quick switch · R.B 454|A pistola precisa estar no espaço 2." },
        { "pump-cancel-m1887", "Pump cancel · M1887|" + PumpCare }, { "pump-cancel-12", "Pump cancel · 870MCS|" + PumpCare }, { "pump-cancel-ksg", "Pump cancel · Kel-Tec KSG-15|" + PumpCare },
        { "generic-shotgun", "Pump cancel · Qualquer escopeta|" + Generic + " SPAS-15 e Saiga-12 atiram sem bombear: nelas a troca não ganha tempo." }, { "pump-double-12", "Pump cancel duplo · Escopetas|Se o segundo tiro não sair, aumente o tempo antes dele." },
        { "fast-melee", "Quick melee|" }, { "reload-cancel", "Reload cancel|Se a munição não subir, aumente o começo das teclas 3 e 1." }, { "bunny-hop", "Bunny hop|O intervalo certo é o tempo de um pulo no jogo." },
        { "drop-shot", "Crouch shot|No navegador, Ctrl com W apertado fecha a aba: pare de andar antes de usar." }, { "crosshair-x-sniper", "Mira X · Snipers|" } };
    static string Of(Script s, int part, string own) { string t; return !s.Remote && scripts.TryGetValue(s.Id, out t) ? t.Split('|')[part] : own; }
    public static string ScriptName(Script s) { return Of(s, 0, s.Name); }
    // "Rapid fire · AUG A3": o macro e a arma. Sem arma, o nome inteiro é o macro
    public static string ScriptFamily(Script s) { var n = ScriptName(s); int i = s.Macro != null ? -1 : n.IndexOf(" · "); return i < 1 ? n : n.Substring(0, i); }
    public static string ScriptArm(Script s) { var n = ScriptName(s); int i = s.Macro != null ? -1 : n.IndexOf(" · "); return i < 1 ? "" : n.Substring(i + 3); }
    public static string ScriptCare(Script s) { return Of(s, 1, s.Notes); }
    public static string ScriptShort(Script s) { return Explain(s)[0]; }
    public static string[] ScriptSteps(Script s) { return Explain(s)[1].Split(';'); }
    public static string ScriptWhen(Script s) { return Explain(s)[2]; }
    public static string ScriptNot(Script s) { return Explain(s)[3]; }
    public static string ScriptChange(string c) { return c.Replace("versao inicial", "versão inicial").Replace("mecanismo e arma conferidos, motor 2.6.0", "mecanismo e arma conferidos"); }

    // ---- opções ----
    public const string ProgramGroup = "Programa", StartHidden = "Abrir minimizado", StartHiddenHelp = "Começa perto do relógio, sem abrir a janela.", RainHelp = "A chuva de caracteres no topo da janela.", InGame = "No jogo", Notice = "Avisos no jogo", NoticeHelp = "Por alguns segundos, o que você ligou ou trocou. Desligado, só o que falhar.",
        NoticeKey = "Tecla dos avisos", NoticeKeyHelp = "Liga ou desliga os avisos durante o jogo.", Resume = "Retomar sozinho", ResumeHelp = "Continua quando o jogo volta para a frente.", GamePage = "Página do jogo", GamePageHelp = "Só age na aba do navegador com este título. Vazio: qualquer aba.", AnyTab = "Qualquer aba", GameProgram = "Jogo instalado", GameProgramHelp = "Mostra a mira fixa também neste programa. Exemplo: PointBlank.", NoGame = "Nenhum",
        StopAllHelp = "Para macros, movimentos e o ciclo na hora.", OnlineCatalog = "Catálogo na internet", OnlineHelp = "Endereço https de uma lista de modelos. Vazio, o programa usa só os que já vieram com ele.", OnlineAddress = "Endereço do catálogo na internet", FetchScripts = "Buscar scripts", Fetching = "Buscando scripts...",
        OnlineOff = "Sem endereço: o catálogo usa só os modelos que vieram com o programa.", About = "Sobre", AllShortcuts = "Todos os atalhos", Function = "Função", Key = "Tecla", AreaTitle = "Área", General = "Geral";
    public static string RepeatedCount(int n) { return n == 0 ? "" : Many(n, "repetido", "repetidos"); }

    // ---- importar e exportar ----
    public const string SendTitle = "Conferir envio", SendOptionHelp = "Mostra se cada tecla e clique das macros chegou ao Windows.", OpenIt = "Abrir", SeeSending = "Conferir envio", SaveCsv = "Salvar CSV", Clear_ = "Limpar",
        SendHelp = "Deixe esta janela aberta, vá ao outro programa e use a macro pelo atalho. Aqui aparece o que o Mousero enviou e se o Windows entregou. O programa na frente ainda pode ignorar. Movimentos da mira não entram na lista. Teclas do teclado que não vieram do Mousero aparecem sem dizer qual foi.",
        Pressed = "Apertou", Released = "Soltou", DidArrive = "Chegou?", DelayMs = "Atraso (ms)", CsvFilter = "Planilha CSV|*.csv", SaveCsvFailed = "Não consegui salvar", DiagnosisFailed = "Não consegui conferir o envio",
        CloseDiagnosis = "Feche a janela Conferir envio antes de gravar.", SendCsvHead = "numero;tempo_ms;tecla;acao;chegou;atraso_ms;erro_do_windows;injetado", Injected = "Injetado", SomeKey = "(tecla)";
    public static string RefusedCode(int code) { return "Recusado (erro " + code + ")"; }
    public static string ArrivedText(SendLog.Entry e, double now) { return e.From != Origin.Mousero ? "" : e.Error != 0 ? RefusedCode(e.Error) : e.Delay >= 0 ? "Sim" : SendLog.Lost(e, now) ? "Não" : "Esperando"; }
    public static string InjectedText(Origin o) { return o == Origin.Mousero ? "Mousero" : o == Origin.OtherProgram ? "Outro programa" : "Não (físico)"; }
    public static string SendSum(SendLog.Totals t) { return t.Sent == 0 ? "Nada enviado ainda." : "Enviados: " + t.Sent + "   Chegaram: " + t.Arrived + "   Não chegaram: " + t.Missing + "   Recusados: " + t.Refused + "   Atraso médio: " + t.Mean.ToString("0.0") + " ms   Maior: " + t.Worst.ToString("0.0") + " ms"; }
    public static string SendRefused(int code) { return code == 5 ? "O Windows recusou uma tecla ou um clique da macro: acesso negado. Pode ser a tela de bloqueio ou um programa de administrador." : "O Windows recusou uma tecla ou um clique da macro" + (code > 0 ? " (erro " + code + ")." : "."); }

    public const string YourData = "Seus dados", ExportAll = "Exportar tudo", ExportAllHelp = "Guarda suas macros e seus perfis num arquivo, como cópia de segurança.", ImportFile = "Importar de um arquivo", ImportFileHelp = "Mostra o que há num arquivo .mousero antes de entrar.", ExportMacro = "Exportar...",
        BundleFilter = "Arquivo do Mousero|*.mousero", ExportTitle = "Exportar", ImportTitle = "Importar", BundleItems = "Itens do arquivo", KindColumn = "O que é", HowItEnters = "Como entra", Marked = "Marcado", Unmarked = "Desmarcado", MarkAll = "Marcar todos", UnmarkAll = "Desmarcar todos",
        ExportIntro = "Marque o que vai para o arquivo. Vão os nomes que você deu, as teclas, os tempos e os movimentos. Não vão as opções, os programas, os títulos de janela nem a gravação original dos movimentos.",
        ImportIntro = "Escolha uma linha para ver o que ela faz e desmarque o que não quiser.", BareKeys = "Importar sem atalhos", BareKeysHelp = "As macros ficam paradas até você escolher um atalho para cada uma.",
        FileTooBig = "o arquivo é grande demais", NotOurs = "o arquivo está incompleto ou não é do Mousero", FromNewer = "o arquivo é de uma versão mais nova do Mousero", NothingInside = "o arquivo está vazio", Unreadable = "não deu para ler", BadName = "o nome tem um caractere inválido";
    public static readonly string[] Enters = { "Não entra", "Fica de fora", "Guardado", "Já responde", "Sem atalho", "Desligada" };
    public static string TooManyItems(int max) { return "o arquivo passa de " + max + " itens"; }
    public static string TooManySteps(int n, int max) { return "tem " + n + " passos e o limite é " + max; }
    public static string StepTooLong(int step, int max) { return "o passo " + step + " passa de " + max / 60000 + " minutos"; }
    public static string WrongField(string field) { return "o campo " + field + " tem um valor de tipo errado"; }
    public static string MacroNumber(int n) { return "Macro " + n; }
    public static string ProfileNumber(int n) { return "Perfil " + n; }
    public static string WithCount(string verb, int n) { return n == 0 ? verb : verb + " " + n; }
    static string Moved(int macros, int profiles, string verb)
    {
        var parts = new[] { macros > 0 ? Many(macros, "macro", "macros") : null, profiles > 0 ? Many(profiles, "perfil", "perfis") : null }.Where(x => x != null);
        return string.Join(And, parts) + " " + verb + (profiles > 0 ? "o" : "a") + (macros + profiles == 1 ? "." : "s.");
    }
    public static string Imported(int macros, int profiles) { return Moved(macros, profiles, "importad"); }
    public static string Exported(int macros, int profiles) { return Moved(macros, profiles, "exportad"); }
    public static string BundleKind(Bundle.Item i) { return i.Moves != null ? "Perfil de Movimentos" : i.Macro == null ? "Com defeito" : i.Macro.Tipo == Config.Mouse ? Repeat : Sequence + " · " + Steps(i.Macro.Passos.Count); }
    public static string ImportNote(int answers, int clashes, int bad)
    {
        var parts = new List<string>();
        if (answers > 0) parts.Add(answers == 1 ? "1 macro responde ao atalho assim que entra, sem precisar ligar." : answers + " macros respondem ao atalho assim que entram, sem precisar ligar.");
        if (clashes > 0) parts.Add(clashes == 1 ? "1 entra sem atalho, porque a tecla já é usada." : clashes + " entram sem atalho, porque a tecla já é usada.");
        if (bad > 0) parts.Add(bad == 1 ? "1 item tem defeito e não entra." : bad + " itens têm defeito e não entram.");
        return string.Join(" ", parts);
    }
    public static string ExportNote(int bad) { return (bad == 1 ? "1 item não pode ir para o arquivo." : bad + " itens não podem ir para o arquivo.") + " Escolha a linha para ver por quê."; }
    public static string LeftOut(string why, bool importing) { return (importing ? "Não entra: " : "Não pode ir: ") + why.TrimEnd('.') + "."; }
    public static string AnswersNow(string key) { return "Assim que entrar, já responde a " + key + ", sem precisar ligar."; }
    public static string EntersBare(string clash) { return clash + " Entra sem atalho."; }

    // o que a macro faz, em palavras
    public static string Tells(MacroModel x)
    {
        if (x.Tipo == Config.Mouse) return "Depois de ligada, aperta " + x.Botao + (x.Gatilho == Config.None ? " sem parar" : " enquanto você segura " + x.Gatilho) + ", um aperto a cada " + Math.Max(10, x.Intervalo) + " ms.";
        string key = x.Gatilho != Config.None ? x.Gatilho : x.Ligar != Config.None ? x.Ligar : "o atalho", tap = x.Toque == Config.TapDouble ? ", com toque duplo" : x.Toque == Config.TapLong ? ", com toque longo" : "", times = x.Vezes > 1 ? ", " + x.Vezes + " vezes" : "";
        Func<string, string> order = phase => { var some = x.Passos.Where(p => phase == null || p.Fase == phase).ToList(); return some.Count == 0 ? "nada" : string.Join(", ", some.Select(StepWords)); };
        if (x.Modo == Config.ByPhase) return "Ao apertar " + key + tap + ": " + order(Config.PhaseDown) + ". Enquanto segura: " + order(Config.PhaseHold) + ". Ao soltar: " + order(Config.PhaseUp) + ".";
        string start = x.Modo == Config.WhileHeld ? "Enquanto você segura " + key + ", repete" : x.Modo == Config.Toggle ? "Começa com " + key + " e repete até apertar de novo" : x.Modo == Config.Instead ? "No jogo, no lugar do clique de " + key + times : x.Modo == Config.Release ? "No jogo, quando você solta " + key + times : "Ao apertar " + key + times;
        return start + tap + ": " + order(null) + ".";
    }
    static string StepWords(MacroModel.Passo p) { return p.Acao == Config.Pause ? "espera " + p.Esperar + " ms" : p.Acao == Config.Down ? "aperta " + p.Tecla : p.Acao == Config.Up ? "solta " + p.Tecla : p.Tecla; }
    public static string TellsMore(MacroModel x)
    {
        long ms = x.Passos.Sum(p => (long)p.Esperar + (p.Acao == Config.Click ? p.Segurar : 0));
        return (x.Tipo == Config.Mouse ? "" : Duration((int)Math.Min(int.MaxValue, ms)) + ". ") + (x.Gatilho != Config.None && x.Ligar != Config.None ? "Liga com " + x.Ligar + ". " : "") + (x.Camada == Config.AllLayers ? "Vale em todos os conjuntos." : "Vale no conjunto " + x.Camada + ".");
    }
    public static string Tells(Profile p)
    {
        var parts = new List<string>();
        if (p.Traco.Count > 1) parts.Add("Move o mouse por " + (p.Traco.Last().T / 1000.0).ToString("0.0", Br) + " s.");
        if (p.Disparo != FireMode.Nenhum) parts.Add("Disparo: " + FireModes[(int)p.Disparo].ToLower() + ", com " + p.BotaoDisparo + ".");
        if (Catalog.UsesCycle(p)) parts.Add("Usa o ciclo de disparo.");
        if (p.MiraLigada) parts.Add("Mostra uma mira fixa na tela.");
        parts.Add("Fica guardado em Movimentos e só age quando você escolher.");
        return string.Join(" ", parts);
    }

    // ---- apoio ----
    public const string SupportTitle = "Apoiar o Mousero", SupportHead = "Este programa é gratuito.", SupportText = "Sem anúncios, sem assinatura e sem coleta de dados. Se ele te poupou tempo, o Pix ao lado é a forma mais direta de retribuir: qualquer valor, uma vez só, sem contrapartida.", SupportBank = "Funciona com qualquer banco.",
        CopyPix = "Copiar código Pix", Copied = "Copiado", TryAgain = "Tente de novo", Donated = "Já doei", CloseWindow = "Fechar a janela", QrName = "QR Code Pix para apoiar o projeto";
    public static string PixKey(string masked) { return "Chave: " + masked; }
}
