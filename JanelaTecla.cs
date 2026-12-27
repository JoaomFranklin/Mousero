using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Design;
using System.Linq;
using System.Windows.Forms;

// Janela aberta pelo "..." de qualquer campo de tecla: aperta-se a tecla em vez de procurar na lista.
class KeyDialog : Form
{
    public static volatile bool Active; // enquanto aberta, macros e atalhos não reagem

    static bool needFocus = true; // o teste roda com outra janela em uso
    readonly ICollection<string> allowed;
    readonly Timer timer = new Timer { Interval = 15 };
    string heldModifier;
    string result;

    KeyDialog(string field, ICollection<string> allowed)
    {
        this.allowed = allowed;
        SuspendLayout();
        Text = field; Font = new Font("Consolas", 10f); StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(420, 210);
        var area = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Consolas", 13f, FontStyle.Bold), BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(3, 3, 3, 8), Text = "Aperte a tecla\n" + (allowed.Contains("Mouse esquerdo") ? "ou clique aqui com o botão do mouse" : "") };
        area.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) Finish("Mouse esquerdo"); }; // os outros botões chegam pelo Input
        var bar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        if (allowed.Contains(Config.None)) bar.Controls.Add(Btn("Sem tecla", () => Finish(Config.None)));
        bar.Controls.Add(Btn("Cancelar (Esc)", Close));
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(10) };
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(area); page.Controls.Add(bar);
        Controls.Add(page);
        Matrix.Apply(this);
        area.ForeColor = Matrix.Bright;
        ResumeLayout(true);
        timer.Tick += (s, e) => Look();
    }

    static Button Btn(string text, Action click)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2), TabStop = false };
        b.Click += (s, e) => click();
        return b;
    }

    // null = cancelou
    public static string Ask(IWin32Window owner, string field, ICollection<string> allowed)
    {
        if (Active) return null;
        Active = true;
        try
        {
            foreach (var k in Config.KeyMap.Values) Input.TakePress(k); // o que foi apertado antes não é a resposta
            using (var d = new KeyDialog(field, allowed)) { d.timer.Start(); d.ShowDialog(owner); return d.result; }
        }
        finally
        {
            foreach (var k in Config.KeyMap.Values) Input.TakePress(k); // nem a resposta vira comando
            Active = false;
        }
    }

    void Finish(string key) { if (!allowed.Contains(key)) return; result = key; Close(); }

    void Look()
    {
        if (needFocus && ActiveForm != this) return; // tecla apertada em outro programa não conta
        var pressed = Config.KeyMap.Where(k => Input.TakePress(k.Value)).Select(k => k.Key).ToList();
        pressed.Remove("Mouse esquerdo"); // só vale dentro da área
        if (pressed.Contains("Esc")) { Close(); return; }
        var modifier = Config.Modifiers.FirstOrDefault(m => pressed.Contains(m) || Input.IsDown(Config.KeyMap[m]));
        var key = pressed.FirstOrDefault(k => !Config.Modifiers.Contains(k));
        if (key != null) Finish(allowed.Contains(modifier + "+" + key) ? modifier + "+" + key : key);
        else if (modifier != null) heldModifier = modifier;
        else if (heldModifier != null) { var m = heldModifier; heldModifier = null; Finish(m); } // apertou e soltou só o Ctrl/Shift/Alt
    }

    // nenhuma tecla mexe na janela: Enter, Tab e Alt+F4 também podem ser a escolha
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) { return true; }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Matrix.DarkTitle(Handle); }
    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
}

// põe o "..." nos campos de tecla das tabelas de propriedades
class KeyEditor : UITypeEditor
{
    public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext c) { return UITypeEditorEditStyle.Modal; }

    public override object EditValue(ITypeDescriptorContext c, IServiceProvider provider, object value)
    {
        var names = c.PropertyDescriptor.Converter.GetStandardValues(c).Cast<string>().ToArray();
        return KeyDialog.Ask(Form.ActiveForm, c.PropertyDescriptor.DisplayName, names) ?? value;
    }
}
