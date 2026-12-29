using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;

enum Area { Macros, Moves, Look, Catalog, Options }

// Um uso de tecla: o que faz, onde é editado e para quê serve.
class KeyUse
{
    public string Key, Function, For, Set = Config.AllLayers; // For: "para gravar"; Set: conjunto da macro
    public Area Area;
    public bool Live;                                          // gatilho valendo agora
    public bool Trigger;                                       // dispara a ação, em vez de ligar ou desligar
    public object Owner;                                       // DataRow da macro, ou null
    public string Field;                                       // propriedade editada
    public string Tap = Config.TapNormal;                      // como a tecla é apertada
}

// Todas as teclas do programa num lugar só. Avisa, não bloqueia.
static class KeyUses
{
    public static List<KeyUse> All(MacroHost host)
    {
        var all = new List<KeyUse>();
        var s = host.Aim.Settings;
        foreach (var p in T.Shortcuts) all.Add(new KeyUse { Key = (string)typeof(AimSettings).GetProperty(p.Field).GetValue(s, null), Function = p.Name, For = p.For, Area = p.Area, Field = p.Field });
        foreach (var l in Config.Layers) all.Add(new KeyUse { Key = (string)host.Settings["Atalho" + l], Function = T.UseSet(l), For = T.ForSet(l), Area = Area.Macros, Field = "Atalho" + l });
        foreach (var m in host.Rows)
        {
            string name = (string)m["Nome"], set = (string)m["Camada"], tap = MacroHost.TapOf(m);
            bool alone = (string)m["Tipo"] == Config.Sequence && (string)m["Gatilho"] == Config.None; // o próprio atalho começa
            all.Add(new KeyUse { Key = (string)m["Ligar"], Function = T.TurnsOn(name), For = T.ForTurnOn(name), Area = Area.Macros, Owner = m, Field = "Ligar", Set = set, Tap = alone ? tap : Config.TapNormal });
            if ((string)m["Tipo"] == Config.Mouse) all.Add(new KeyUse { Key = (string)m["Desligar"], Function = T.TurnsOff(name), For = T.ForTurnOff(name), Area = Area.Macros, Owner = m, Field = "Desligar", Set = set });
            all.Add(new KeyUse { Key = (string)m["Gatilho"], Function = T.Starts(name), For = T.ForStart(name), Area = Area.Macros, Owner = m, Field = "Gatilho", Set = set, Tap = tap, Trigger = true, Live = host.Enabled(m) });
        }
        var profile = host.Aim.Current;
        // o ciclo e o perfil só disputam o botão quando atiram
        if (host.Aim.CycleOn || Catalog.UsesCycle(profile)) all.Add(new KeyUse { Key = "Mouse esquerdo", Function = T.CycleTitle, For = T.ForCycle, Area = Area.Moves, Trigger = true, Live = host.Aim.CycleOn || profile.Ligado });
        else if (AimHost.FireTrigger(profile) != Keys.None) all.Add(new KeyUse { Key = profile.Gatilho, Function = T.HoldToPlay, For = T.ForPlay, Area = Area.Moves, Field = "Gatilho", Trigger = true, Live = profile.Ligado || host.Aim.PlayerState != PlayState.Parado });
        return all;
    }

    static bool Clash(KeyUse a, KeyUse b)
    {
        if (a.Key == Config.None || a.Key != b.Key || a == b) return false;
        if (a.Owner != null && a.Owner == b.Owner) return a.Trigger != b.Trigger; // ligar e desligar na mesma tecla é de propósito
        if (a.Tap != b.Tap && a.Tap != Config.TapNormal && b.Tap != Config.TapNormal) return false; // toque duplo e toque longo convivem na mesma tecla
        if (a.Trigger && b.Trigger && !(a.Live && b.Live)) return false; // o mesmo botão pode servir a dois, um de cada vez
        if (a.Area == Area.Moves && b.Area == Area.Moves && a.Trigger && b.Trigger) return false;
        if (a.Owner != null && b.Owner != null) // conjuntos diferentes nunca valem juntos; duas macros podem dividir o gatilho
            return !(a.Trigger && b.Trigger) && (a.Set == Config.AllLayers || b.Set == Config.AllLayers || a.Set == b.Set);
        return true;
    }

    public static KeyUse Rival(List<KeyUse> all, KeyUse mine) { return all.FirstOrDefault(o => Clash(mine, o)); }

    // "F9 já é usado em Movimentos, para gravar." ou null
    public static string Problem(List<KeyUse> all, object owner, string field)
    {
        var mine = all.FirstOrDefault(u => u.Owner == owner && u.Field == field);
        var other = mine == null ? null : Rival(all, mine);
        return other == null ? null : T.UsedIn(mine.Key, T.AreaName(other.Area), other.For);
    }

    // resumo curto da macro: "F9 repetido em Movimentos"
    public static string Short(List<KeyUse> all, DataRow m)
    {
        foreach (var mine in all.Where(u => u.Owner == m)) { var other = Rival(all, mine); if (other != null) return T.RepeatedIn(mine.Key, T.AreaName(other.Area)); }
        return null;
    }
}
