using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

class Arm
{
    public string Group, Name;
    public Keys Trigger;
    public Action Off;
}

// Quem está armado agora e com que botão. As macros e a janela Mira perguntam só aqui antes de iniciar. Usar na thread da janela.
static class Armed
{
    public const string Macros = "macros", Cycle = "ciclo", Playing = "reprodução";
    public const int Again = 6000; // ms para confirmar com a mesma tecla

    // cada lado informa o que está armado no momento: não há cópia para ficar desatualizada
    public static readonly List<Func<IEnumerable<Arm>>> Sources = new List<Func<IEnumerable<Arm>>>();

    // trocáveis no teste
    public static Func<string, bool> Ask = Dialog;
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
        string names = string.Join(" e ", others.Select(o => o.Name)), id = wanted.Name + "|" + names;
        string text = wanted.Name + " não ligou: " + names + " já dispara com " + KeyName(wanted.Trigger) + ".\nDesligue " + names + " para não sair tiro duplo.";
        bool yes;
        if (OwnWindow())
        {
            asking = true;
            try { yes = Ask(text); } finally { asking = false; }
        }
        else
        {
            yes = waiting == id && Clock.Now < until;
            if (!yes) { waiting = id; until = Clock.Now + Again; say(text + "\nA mesma tecla de novo: desligar o outro e iniciar."); }
        }
        if (!yes) return;
        waiting = null;
        foreach (var o in Against(wanted.Group, wanted.Trigger)) o.Off();
        start();
    }

    static bool Dialog(string text)
    {
        using (var f = new Form { Text = "Mousero: conflito", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent, Font = new Font("Consolas", 9f), AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, TopMost = true })
        {
            var yes = new Button { Text = "Desligar o outro e iniciar", AutoSize = true, DialogResult = DialogResult.Yes, Padding = new Padding(6, 2, 6, 2) };
            var no = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel, Padding = new Padding(6, 2, 6, 2) };
            var all = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(12), WrapContents = false };
            var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) };
            buttons.Controls.Add(yes); buttons.Controls.Add(no);
            all.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(460, 0) }); all.Controls.Add(buttons);
            f.Controls.Add(all); f.AcceptButton = yes; f.CancelButton = no;
            Matrix.Apply(f);
            f.HandleCreated += (s, e) => Matrix.DarkTitle(f.Handle);
            return f.ShowDialog(Form.ActiveForm) == DialogResult.Yes;
        }
    }
}
