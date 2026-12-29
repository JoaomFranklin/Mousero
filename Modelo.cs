using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Xml;

// Uma macro fora do programa: arquivo exportado, item do catálogo, cópia. Só dados; quem recebe confere com Problem antes de usar.
class MacroModel
{
    public class Passo { public string Tecla = "Mouse esquerdo", Acao = Config.Click, Fase = Config.PhaseDown; public int Segurar = 30, Esperar = 100; }

    public const int MaxSteps = 500, MaxMs = 600000, MaxTimes = 9999;
    public string Nome = "", Tipo = Config.Sequence, Ligar = Config.None, Desligar = Config.None, Gatilho = Config.None, Botao = "Mouse esquerdo", Modo = Config.Once, Toque = Config.TapNormal, Camada = Config.AllLayers;
    public int Intervalo = 100, Segurar = 20, Vezes = 1;
    public List<Passo> Passos = new List<Passo>();

    static readonly string[] Texts = { "Nome", "Tipo", "Ligar", "Desligar", "Gatilho", "Botao", "Modo", "Toque", "Camada" }, Numbers = { "Intervalo", "Segurar", "Vezes" };

    public static MacroModel From(DataRow m)
    {
        var x = new MacroModel();
        foreach (var f in Texts.Concat(Numbers)) typeof(MacroModel).GetField(f).SetValue(x, m[f]);
        x.Passos = Config.StepRows(m).Select(s => new Passo { Tecla = (string)s["Tecla"], Acao = (string)s["Acao"], Fase = (string)s["Fase"], Segurar = (int)s["Segurar"], Esperar = (int)s["Esperar"] }).ToList();
        return x;
    }

    // já conferido; devolve a linha nova, sem ligar nada
    public DataRow AddTo(DataSet ds, string name)
    {
        var m = Config.AddMacro(ds, Tipo, name);
        // Desligar não existe na tela de uma sequência: entrar com ele criaria um conflito que ninguém vê
        foreach (var f in Texts.Concat(Numbers).Where(f => f != "Nome" && f != "Tipo" && !(f == "Desligar" && Tipo == Config.Sequence))) m[f] = typeof(MacroModel).GetField(f).GetValue(this);
        foreach (var p in Passos) Config.AddStep(ds, m["id"], p.Tecla, p.Acao, p.Segurar, p.Esperar)["Fase"] = p.Fase;
        return m;
    }

    // meio emoji ou U+FFFF fariam toda gravação do config.xml falhar dali em diante
    static bool Writable(string s) { try { XmlConvert.VerifyXmlChars(s); return true; } catch (XmlException) { return false; } }

    // null = pode entrar. Veio de fora: nada é presumido
    public string Problem()
    {
        if (Texts.Any(f => typeof(MacroModel).GetField(f).GetValue(this) == null) || Passos == null || Passos.Any(p => p == null || p.Tecla == null || p.Acao == null || p.Fase == null)) return "falta um campo";
        if (Nome.Trim() == "" || Nome.Length > 60 || Nome.Any(char.IsControl) || !Writable(Nome)) return "nome vazio, comprido ou com caractere inválido";
        if (Tipo != Config.Mouse && Tipo != Config.Sequence) return "tipo desconhecido: " + Tipo;
        foreach (var k in new[] { Ligar, Desligar }) if (!Config.Shortcuts.Contains(k)) return "atalho desconhecido: " + k;
        if (Gatilho != Config.None && !Config.KeyMap.ContainsKey(Gatilho)) return "tecla desconhecida: " + Gatilho;
        if (!Config.KeyMap.ContainsKey(Botao) || Botao == "Esc") return "botão desconhecido: " + Botao;
        if (!Config.Modes.Contains(Modo)) return "modo desconhecido: " + Modo;
        if (!Config.Taps.Contains(Toque)) return "toque desconhecido: " + Toque;
        if (Camada != Config.AllLayers && !Config.Layers.Contains(Camada)) return "conjunto desconhecido: " + Camada;
        if (Intervalo < 0 || Intervalo > MaxMs || Segurar < 0 || Segurar > MaxMs) return "tempo fora da faixa";
        if (Vezes < 1 || Vezes > MaxTimes) return "repetições fora da faixa";
        if (Tipo == Config.Mouse && Passos.Count > 0) return "clique repetido não tem passos";
        if (Passos.Count > MaxSteps) return "passos demais";
        foreach (var p in Passos)
        {
            if (!Config.KeyMap.ContainsKey(p.Tecla) || p.Tecla == "Esc") return "tecla desconhecida ou não permitida num passo: " + p.Tecla;
            if (!Config.Actions.Contains(p.Acao)) return "ação desconhecida: " + p.Acao;
            if (!Config.Phases.Contains(p.Fase)) return "momento desconhecido: " + p.Fase;
            if (p.Segurar < 0 || p.Segurar > MaxMs || p.Esperar < 0 || p.Esperar > MaxMs) return "tempo de passo fora da faixa";
        }
        return null;
    }
}
