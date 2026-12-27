using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

class Arm
{
    public string Group, Name;
    public Keys Trigger;
    public Action Off;
}

// Quem está armado agora e com que botão. As macros e os movimentos perguntam só aqui antes de iniciar. Usar na thread da janela.
static class Armed
{
    public const string Macros = "macros", Cycle = "ciclo", Playing = "reprodução";
    public const int Again = 6000; // ms para confirmar com a mesma tecla

    // cada lado informa o que está armado no momento: não há cópia para ficar desatualizada
    public static readonly List<Func<IEnumerable<Arm>>> Sources = new List<Func<IEnumerable<Arm>>>();

    // trocáveis no teste
    public static Func<string, bool> Ask = InWindow;
    public static Func<bool> OwnWindow = () => Form.ActiveForm != null;

    static string waiting;
    static double until;
    static bool asking;

    // o mesmo grupo não conflita consigo: duas macros podem dividir o gatilho em camadas diferentes
    public static List<Arm> Against(string group, Keys trigger)
    {
        return trigger == Keys.None ? new List<Arm>() : Sources.SelectMany(s => s()).Where(a => a.Group != group && a.Trigger == trigger).ToList();
    }

    public static string KeyName(Keys k) { return Config.KeyMap.First(p => p.Value == k).Key; }

    // Inicia só se ninguém usa o mesmo botão. No jogo não cabe uma janela: a mesma tecla de novo faz o papel do botão.
    public static void Start(Arm wanted, Action<string> say, Action start)
    {
        if (asking) return;
        var others = Against(wanted.Group, wanted.Trigger);
        if (others.Count == 0) { waiting = null; start(); return; }
        string names = string.Join(T.And, others.Select(o => o.Name)), id = wanted.Name + "|" + names;
        string text = T.Conflict(wanted.Name, names, KeyName(wanted.Trigger));
        bool yes;
        if (OwnWindow())
        {
            asking = true;
            try { yes = Ask(text); } finally { asking = false; }
        }
        else
        {
            yes = waiting == id && Clock.Now < until;
            if (!yes) { waiting = id; until = Clock.Now + Again; say(text + T.ConflictAgain); }
        }
        if (!yes) return;
        waiting = null;
        foreach (var o in Against(wanted.Group, wanted.Trigger)) o.Off();
        start();
    }

    static bool InWindow(string text) { return Dialog.Ask(Form.ActiveForm, T.ConflictTitle, text, T.TurnOffOther); }
}
