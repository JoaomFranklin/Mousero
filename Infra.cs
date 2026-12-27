using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class Files
{
    // grava ao lado e troca: uma queda no meio não perde o arquivo
    public static void WriteAtomic(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path + ".tmp", text, new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
        else File.Move(path + ".tmp", path);
    }

    // Sem isto, a tecla 1 (botão esquerdo) voltaria como a tecla "1" do teclado: o conversor do Windows lê o número como nome.
    class Events : JavaScriptConverter
    {
        public override IEnumerable<Type> SupportedTypes { get { return new[] { typeof(ButtonEvent) }; } }
        public override IDictionary<string, object> Serialize(object o, JavaScriptSerializer json) { var e = (ButtonEvent)o; return new Dictionary<string, object> { { "T", e.T }, { "Key", (int)e.Key }, { "Down", e.Down } }; }
        public override object Deserialize(IDictionary<string, object> d, Type type, JavaScriptSerializer json)
        {
            object t, k, down;
            d.TryGetValue("T", out t); d.TryGetValue("Key", out k); d.TryGetValue("Down", out down);
            return new ButtonEvent { T = Convert.ToDouble(t), Key = (Keys)Convert.ToInt32(k), Down = Convert.ToBoolean(down) };
        }
    }

    static JavaScriptSerializer Json() { var j = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; j.RegisterConverters(new[] { new Events() }); return j; }
    public static string ToJson(object o) { return Json().Serialize(o); }
    public static T FromJson<T>(string text) { return Json().Deserialize<T>(text); }
}

static class Log
{
    const long MaxBytes = 512 * 1024;
    static readonly object gate = new object();
    public static string Folder; // null = não grava

    public static void Write(string text)
    {
        lock (gate)
        {
            if (Folder == null) return;
            try
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, "mousero.log");
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    for (int i = 2; i >= 0; i--)
                    {
                        string from = i == 0 ? path : path + "." + i, to = path + "." + (i + 1);
                        if (!File.Exists(from)) continue;
                        File.Delete(to);
                        File.Move(from, to);
                    }
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + text + Environment.NewLine);
            }
            catch (IOException) { } // log não pode derrubar a macro
            catch (UnauthorizedAccessException) { }
        }
    }
}

// Percentis com memória fixa: caixas de 0,01 ms até 20 ms
class Jitter
{
    readonly int[] bins = new int[2001];
    public int Count;
    public double Last, Max;

    public void Add(double ms)
    {
        ms = Math.Abs(ms);
        Last = ms; Max = Math.Max(Max, ms); Count++;
        bins[(int)Math.Min(2000, ms * 100)]++;
    }

    public double Percentile(double p)
    {
        int left = (int)Math.Ceiling(Count * p);
        for (int i = 0; i < bins.Length; i++) if ((left -= bins[i]) <= 0) return Count == 0 ? 0 : (i + 1) / 100.0;
        return Max;
    }
}
