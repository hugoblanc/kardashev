using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The HUD of a match with several maps (lot 5b of plan-technique-age2.md): the map tabs under the Government button,
/// clickable alerts from a hidden map that show it and frame the spot, the messages of the maps opened, lost and
/// regained, and the top bar's population and energy, which are those of the map shown.
/// </summary>
public sealed partial class Hud
{
    /// <summary>The map tabs, null in a match with a single map (age 1 looks as before).</summary>
    public TheatreTabs? Tabs { get; private set; }

    /// <summary>Shows a map, framed on a point when given; false when it cannot be shown. Set with the tabs.</summary>
    private Func<int, Vector3?, bool>? _showMap;

    /// <summary>Adds the tabs under the Government button.</summary>
    public TheatreTabs AddTheatreTabs(Func<int, bool> canShow, Action<int> show, Func<int, Vector3?, bool> showAt)
    {
        _showMap = showAt;
        var tabs = Tabs = new TheatreTabs();
        tabs.Init(_sim, _player, () => _input.Theatre, canShow, show);
        // A loaded save: every map the player's age opens was entered once already.
        if (_sim.Tick > 0)
            for (int t = 0; t < _sim.Theatres.Count; t++)
                if (_sim.Players[_player].Age >= _sim.Theatres[t].Def.Age) _everEntered[t] = true;
        _leftColumn.AddChild(tabs);
        _leftColumn.MoveChild(tabs, _govButton.GetIndex() + 1);
        return tabs;
    }

    private string MapName(int theatre) => _sim.Theatres[theatre].Def.Name;

    /// <summary>
    /// The late arrival's catch-up (lot E2, decision 83): the map and the minutes late, then what came with the anchor on a
    /// second line, each unit by the first word of its name so that the line holds in 1280 x 720.
    /// </summary>
    private string CatchUpText(int theatre, int late)
    {
        var (stock, units, housing, rooms) = _sim.CatchUpGift(_sim.Theatres[theatre].Def, late);
        var parts = units.Select(u => $"{u.Unit.Name.Split(' ')[0]} ×{u.Count}").ToList();
        if (housing != null && rooms > 0) parts.Add($"{housing.Name.Split(' ')[0]} ×{rooms}");
        if (stock != default) parts.Add(Texts.CostText(stock));
        return OnMap(theatre, $"arrivée {late} min après l'adversaire, rattrapage livré :\n{string.Join(", ", parts)}");
    }

    /// <summary>A message about another map: the map's name leads, so that three maps' alerts read apart at a glance.</summary>
    private string OnMap(int theatre, string text) => $"{MapName(theatre)} : {text}";

    /// <summary>Maps the player entered before (the Earth from the start): a second entry is a return.</summary>
    private readonly Dictionary<int, bool> _everEntered = new() { [Simulation.Ground] = true };

    /// <summary>Shows the entity's map and frames it: the click of an alert from another map.</summary>
    private void GoTo(Entity e) => GoTo(e.Theatre, SimBridge.ToWorld(e.Position));

    private void GoTo(int theatre, Vector3 at)
    {
        if (theatre == _input.Theatre) { _input.LastAlert = at; _input.JumpToLastAlert(); return; }
        _showMap?.Invoke(theatre, at);
    }

    private readonly Dictionary<int, Vector3> _hiddenAlertAt = new();

    /// <summary>An attack on one of ours: on the map shown, the usual alert; elsewhere, a clickable message naming the map.</summary>
    private void RaiseAlert(Entity target)
    {
        if (_input.OnShownMap(target)) { RaiseAlert(SimBridge.ToWorld(target.Position), Tabs == null ? null : MapName(target.Theatre)); return; }
        Tabs?.NoteHit(target.Theatre);
        int theatre = target.Theatre;
        // The message repeats at most every 20 s: its click goes to the latest attack on that map.
        _hiddenAlertAt[theatre] = SimBridge.ToWorld(target.Position);
        ShowMessage(OnMap(theatre, "nous sommes attaqués !  Clic : y aller"), 20, () => GoTo(theatre, _hiddenAlertAt[theatre]), UiTheme.Warning,
            key: AttackKey(MapName(theatre)));
    }

    /// <summary>A building of ours is done: on another map, the message says which and leads there.</summary>
    private void BuildingDone(Entity b)
    {
        // A wonder's countdown banner says it is complete, with what to do next: a toast would only repeat it.
        if (_sim.BuildingDef(b).Key is GameContent.PetalKey or GameContent.GreatBeamKey or GameContent.LayeredBrainKey) return;
        string name = _sim.BuildingDef(b).Name;
        // Twenty Segments finish within minutes: one message counts them instead of a stack of identical ones.
        string key = $"fini:{b.Theatre}:{name}";
        int n = OnScreen(key) + 1;
        string what = n > 1 ? $"{name} (x{n})" : name;
        if (_input.OnShownMap(b)) ShowMessage($"Construction terminée : {what}", 0, key: key, count: n);
        else ShowMessage(OnMap(b.Theatre, $"construction terminée, {what}.  Clic : y aller"), 0, () => GoTo(b), key: key, count: n);
    }

    /// <summary>Maps opened, lost and regained, ours and the others' (the rules announce every entry).</summary>
    private void HandleTheatreEvent(SimEvent ev)
    {
        bool mine = ev.B == _player;
        switch (ev.Type)
        {
            case SimEventType.TheatreOpened:
                int theatre = ev.C;
                string map = MapName(theatre);
                if (!mine)
                {
                    // At tick 0 (start "orbite") everyone enters at once: nothing to announce.
                    if (_sim.AreEnemies(_player, ev.B) && ev.Tick > 0) ShowMessage($"{Texts.PlayerName(_sim, ev.B, _player)} entre sur la carte « {map} »", 0, null, UiTheme.Warning);
                    break;
                }
                var anchor = _sim.Get(ev.A);
                // The first entry comes with the Project or the Petal; a later one is a return.
                bool again = _everEntered.GetValueOrDefault(theatre);
                string what = _sim.Theatres[theatre].Def.Key switch
                {
                    GameContent.OrbitTheatre when again => "Retour en orbite : votre nouveau Dock orbital est en service",
                    GameContent.OrbitTheatre => "Orbite ouverte : votre Dock orbital et deux Cargos vous attendent",
                    GameContent.SolarTheatre when again => "Retour dans le système solaire : votre nouvelle Forge stellaire est en service",
                    GameContent.SolarTheatre => "Système solaire ouvert : votre Forge stellaire et deux Essaims de construction vous attendent",
                    GameContent.GalaxyTheatre when again => "Retour dans le bras galactique : votre nouvelle Citadelle est en service",
                    GameContent.GalaxyTheatre => "Bras galactique ouvert : votre Citadelle et deux Réplicateurs vous attendent",
                    GameContent.GroundTheatre => "Retour sur Terre : vos ouvriers bâtissent un Centre de gouvernement",
                    // A map without its own words yet.
                    _ => $"Carte « {map} » ouverte",
                };
                _everEntered[theatre] = true;
                // At tick 0 the maps a start ("orbite", "systeme") opens are the starting position, not news.
                if (ev.Tick == 0) break;
                if (anchor == null || theatre == _input.Theatre) ShowMessage(what, 0, anchor == null ? null : () => GoTo(anchor), UiTheme.Good);
                else ShowMessage($"{what}.  Clic ou F6 : y aller", 0, () => GoTo(anchor), UiTheme.Good);
                break;
            case SimEventType.TheatreLost:
                string lost = MapName(ev.C);
                if (mine)
                    ShowMessage($"Carte « {lost} » perdue : tout ce que vous y aviez est détruit.\n{TheatreTabs.ReturnHint(_sim, _player, _sim.Theatres[ev.C].Def.Key)}", 0, null, UiTheme.Warning);
                else if (_sim.AreEnemies(_player, ev.B))
                    ShowMessage($"{Texts.PlayerName(_sim, ev.B, _player)} perd la carte « {lost} »", 0, null, UiTheme.Good);
                break;
            case SimEventType.DeliveryFailed when mine:
                var failed = _sim.Content.Units[ev.C];
                ShowMessage(Simulation.IsSupply(failed) ? $"{failed.Name} : la carte d'arrivée est perdue, remboursé" : $"{failed.Name} : aucune place pour arriver, remboursé", 0, null, UiTheme.Warning);
                break;
            case SimEventType.SupplyLanded when mine:
                var supply = _sim.Content.Units[ev.C];
                string landed = $"{supply.Name} arrivé : {SupplyUnits(supply)} et {Texts.CostText(supply.SupplyStock)}";
                if (_sim.Get(ev.A) is not { } at || _input.OnShownMap(at)) ShowMessage(landed, 0, key: "supply");
                else ShowMessage(OnMap(at.Theatre, landed + ".  Clic : y aller"), 0, () => GoTo(at), key: "supply");
                break;
            case SimEventType.CatchUpGranted when mine:
                ShowMessage(CatchUpText(ev.Theatre, ev.C), 0, null, UiTheme.Good);
                break;
        }
    }

    /// <summary>Each map has its own grid: a deficit on a hidden map names it and leads there.</summary>
    private void EnergyDeficits()
    {
        var me = _sim.Players[_player];
        for (int t = 0; t < _sim.Theatres.Count; t++)
        {
            var eco = me.EconomyIn(t);
            if (!me.InTheatre(t) || eco.EnergyConsumed <= eco.EnergyProduced) continue;
            int theatre = t;
            if (t == _input.Theatre) ShowMessage("Déficit d'énergie : la production ralentit", 30);
            else ShowMessage(OnMap(t, "déficit d'énergie, la production y ralentit.  Clic : y aller"), 30, () => _showMap?.Invoke(theatre, null), UiTheme.Warning);
        }
    }

    /// <summary>Each map has its own housing (lot E2): the message names the map and what to build there.</summary>
    private void PopulationCapped(Entity? building)
    {
        if (building == null || building.Theatre == Simulation.Ground) { ShowMessage("Population maximale : construisez des logements", 6); return; }
        string housing = _sim.Theatres[building.Theatre].Def.Key switch
        {
            GameContent.SolarTheatre => "un Anneau d'habitat",
            GameContent.OrbitTheatre => "un Habitat orbital",
            GameContent.GalaxyTheatre => GalaxyHousing(),
            _ => "des logements",
        };
        ShowMessage(OnMap(building.Theatre, $"population maximale, bâtissez {housing}"), 6);
    }

    /// <summary>
    /// What a supply lands, "Essaim de construction" or "2 Réplicateurs". The plural adds an s: right for a one-word name
    /// only, the Réplicateur being the one supply of several units today.
    /// </summary>
    private string SupplyUnits(UnitDef supply)
    {
        string name = _sim.Content.Units[supply.SupplyUnit!].Name;
        return supply.SupplyUnitCount > 1 ? $"{supply.SupplyUnitCount} {name}s" : name;
    }

    /// <summary>Hover text of a return to another map: what it brings, where, and why it is refused now.</summary>
    private string DeliveryTooltip(UnitDef u, int slot)
    {
        string arrival = Simulation.ArrivalText(u);
        var sb = new System.Text.StringBuilder();
        sb.Append(u.Name).Append("   (touche ").Append(CommandGrid.Label(slot)).Append(")\n");
        if (Texts.BlurbOf(_sim.Content, u.Key) is { } blurb) sb.Append(blurb).Append('\n');
        sb.Append("Coût : ").Append(Texts.CostText(_sim.UnitCost(_player, u))).Append("   Durée : ").Append(SystemsInfo.Seconds(u.TrainTicks)).Append('\n');
        sb.Append(arrival).Append('\n');
        sb.Append(Simulation.IsSupply(u)
            ? "Un lancement à la fois par bâtiment ; attend si la population de l'arrivée est pleine, remboursé si la carte est perdue."
            : "Une seule à la fois ; remboursé s'il n'y a plus de place à l'arrivée.");
        if (_sim.DeliveryBlocker(_player, u) is { } why) sb.Append("\nImpossible : ").Append(why);
        return sb.ToString();
    }

    /// <summary>Population and power grid of the map shown (section 3.6): the stocks above stay national.</summary>
    private MapEconomy ShownEconomy => _sim.Players[_player].EconomyIn(_input.Theatre);

    /// <summary>The top bar's population and energy tooltips name the map when the match has several.</summary>
    private Func<string> MapTip(Func<string> tip, bool energy) => () =>
    {
        if (Tabs == null) return tip();
        if (energy && NoGrid(_input.Theatre))
            return $"{Texts.Capitalized(Texts.MapWithArticle(_sim.Theatres[_input.Theatre].Def))} n'a pas de réseau électrique : la case montre celui de la Terre, {EnergyShown.EnergyProduced} / {EnergyShown.EnergyConsumed} MW.\n\n" + tip();
        var eco = ShownEconomy;
        string figures = energy ? $"{eco.EnergyProduced} / {eco.EnergyConsumed} MW" : $"{eco.PopUsed} / {eco.PopCap}";
        string head = $"Carte affichée : {MapName(_input.Theatre)}, {figures}. Chaque carte a sa {(energy ? "production d'énergie" : "population")} ; les stocks sont nationaux.";
        return _input.Theatre == Simulation.Ground ? head + "\n\n" + tip() : head;
    };

    /// <summary>
    /// One attack message per map, whether the map is shown or not: switching maps during a fight replaces the "shown"
    /// wording of the alert by the "elsewhere" one instead of stacking both.
    /// </summary>
    private static string AttackKey(string? map) => "attaque:" + map;

    /// <summary>The message of this key still on screen, if any.</summary>
    private Node? Keyed(string key)
    {
        foreach (var m in _messages.GetChildren())
            if (!m.IsQueuedForDeletion() && m.HasMeta("key") && (string)m.GetMeta("key") == key) return m;
        return null;
    }

    /// <summary>How many events the message of this key still on screen stands for (0 if none): repeats are counted, not stacked.</summary>
    private int OnScreen(string key) => Keyed(key) is { } m ? (int)m.GetMeta("count") : 0;
}
