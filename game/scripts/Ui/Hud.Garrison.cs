using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>Shelter (Simulation.Garrison.cs): the alert keys, the button that lets the occupants out, their count.</summary>
public sealed partial class Hud
{
    /// <summary>The first slot of the bottom row, free on a building's grid: under the unit orders' attack-move.</summary>
    public const int UngarrisonSlot = CommandGrid.OrdersRow;
    public const Key AlertKey = Key.F7;
    public const Key AllClearKey = Key.F8;

    /// <summary>F7 and F8, wherever the selection: a raid is no time to look for the Centre de gouvernement.</summary>
    private bool TryAlertKey(InputEventKey key)
    {
        if (Watching || key.Echo) return false;
        if (key.Keycode == AlertKey) { _input.SoundAlert(); return true; }
        if (key.Keycode == AllClearKey) { _input.AllClear(); return true; }
        return false;
    }

    /// <summary>Own shelters of the selection: one button lets every occupant out.</summary>
    private void AddShelterButton(CommandButton?[] grid, List<Entity> buildings)
    {
        var shelters = buildings.Where(b => b.Owner == _player && _sim.BuildingDef(b).GarrisonSlots > 0).ToList();
        if (shelters.Count == 0 || grid[UngarrisonSlot] != null) return;
        var ids = shelters.Select(b => b.Id).ToArray();
        string key = CommandGrid.Label(UngarrisonSlot);
        grid[UngarrisonSlot] = new CommandButton(null, "⇱", UngarrisonSlot, UiTheme.Caption("sortir"),
            $"Faire sortir les abrités ({key}) : les ouvriers retournent au travail.\nClic droit d'un ouvrier ou d'un fantassin sur ce bâtiment : s'y abriter.\n"
            + $"{AlertKey} : alerte générale, tous les ouvriers aux abris   {AllClearKey} : fin d'alerte",
            _ => _input.Ungarrison(ids))
        {
            Blocker = () => shelters.All(b => b.Occupants.Count == 0) ? "Personne à l'abri" : null,
            Badge = () => shelters.Sum(b => b.Occupants.Count) is > 0 and var n ? n.ToString() : "",
        };
    }

    /// <summary>Occupants and what they add to the fire, for the info panel of an own shelter; null for any other building.</summary>
    private string? ShelterLine(Entity e)
    {
        var def = _sim.BuildingDef(e);
        if (def.GarrisonSlots <= 0 || e.Owner != _player || !e.IsComplete) return null;
        // The Centre de gouvernement's panel is already full: its shelter shows only while someone is inside.
        if (def.IsHeadquarters && e.Occupants.Count == 0) return null;
        int fire = _sim.GarrisonFire(e);
        return $"Abrités : {e.Occupants.Count} / {def.GarrisonSlots}" + (fire > 0 ? $"   tirs +{fire}" : "")
               + $"   ({AlertKey} : alerte, {AllClearKey} : fin d'alerte)";
    }
}
