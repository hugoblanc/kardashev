using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The neutral objectives of the Earth (M18): a warning when an enemy starts taking one of ours and when it falls, a good
/// news when ours or an ally's team takes one. Enemy captures out of sight stay unknown, as on the map.
/// </summary>
public sealed partial class Hud
{
    /// <summary>The overlay drawing capture bars and the card under the pointer (self-test).</summary>
    public ObjectiveOverlay? Objectives { get; private set; }

    private void BuildObjectives(Kardashev.Client.Render.TheatreViews world, Kardashev.Client.Render.RtsCamera camera, Kardashev.Client.Game.PlayerInput input)
    {
        if (_sim.Objectives.Count == 0) return;
        Objectives = new ObjectiveOverlay { Name = "ObjectiveOverlay" };
        AddChild(Objectives);
        Objectives.Init(_sim, world, camera, input, _player);
    }

    private void OnObjectiveEvent(SimEvent ev)
    {
        if (ev.Type is not (SimEventType.ObjectiveCaptured or SimEventType.ObjectiveLost or SimEventType.ObjectiveThreatened)) return;
        if (ev.C < 0 || ev.C >= _sim.Objectives.Count || ev.B < 0 || _sim.AreEnemies(_player, ev.B)) return;
        var o = _sim.Objectives[ev.C];
        var def = _sim.ObjectiveDef(o);
        bool mine = ev.B == _player;
        // The Antenne relais is the feminine one: "prise", "tombée", "L'antenne".
        bool fem = o.Kind == ObjectiveKind.Relay;
        string e = fem ? "e" : "";
        string ally = mine ? "" : $" de {Texts.PlayerName(_sim, ev.B, _player)}";
        string by = mine ? "" : $" par {Texts.PlayerName(_sim, ev.B, _player)}";
        string name = mine ? $"Notre {Lower(def.Name)}" : fem ? $"L'{Lower(def.Name)}{ally}" : $"Le {Lower(def.Name)}{ally}";
        switch (ev.Type)
        {
            case SimEventType.ObjectiveThreatened:
                ObjectiveAlert(o, $"{name} est attaqué{e} : l'ennemi {(fem ? "la" : "le")} prend !  Clic ou Origine : y aller", 15);
                break;
            case SimEventType.ObjectiveLost:
                ObjectiveAlert(o, $"{name} est tombé{e} aux mains de l'ennemi.  Clic ou Origine : y aller", 0);
                break;
            case SimEventType.ObjectiveCaptured:
                ShowMessage(Captured(o, def, mine, by), 0, null, UiTheme.Good);
                break;
        }
    }

    private static string Captured(Objective o, ObjectiveDef def, bool mine, string by) => o.Kind switch
    {
        ObjectiveKind.Deposit => $"{def.Name} pris{by} : +{def.MaterialsPerMinute} matériaux par minute" + (mine ? "" : " pour lui"),
        ObjectiveKind.Relay => $"{def.Name} prise{by} : vous voyez loin autour",
        _ when o.Emptied && mine => $"{def.Name} fouillé : {StockStyle.Flow(def.Loot)} récupérés",
        _ => $"{def.Name} fouillé{by}",
    };

    private static string Lower(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    private void ObjectiveAlert(Objective o, string text, double throttle)
    {
        if (_input.Theatre != Simulation.Ground)
        {
            ShowMessage(text.Replace("  Clic ou Origine : y aller", ""), throttle, null, UiTheme.Warning);
            return;
        }
        var at = SimBridge.ToWorld(o.Centre);
        _minimap.Ping(at);
        _input.LastAlert = at;
        ShowMessage(text, throttle, () => _input.JumpToLastAlert(), UiTheme.Warning);
    }
}
