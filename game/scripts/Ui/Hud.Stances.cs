using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The four stances of an army (Simulation.Units.cs, UnitStance) in the command panel, on E R T Y: row 1 is free on a
/// selection without workers, and none of these keys pans the camera, on QWERTY or AZERTY. The stance every selected
/// fighter shares carries a mark.
/// </summary>
public partial class Hud
{
    public static readonly (UnitStance Stance, int Slot, string Glyph, string Caption, string Tip)[] StanceButtons =
    [
        (UnitStance.Aggressive, CommandGrid.AggressiveSlot, "⚔", "agressif", "Agressif : poursuit tout ennemi qu'il voit, sans limite"),
        (UnitStance.Defensive, CommandGrid.DefensiveSlot, "⛨", "défensif",
            $"Défensif : poursuit un ennemi jusqu'à {Kardashev.Sim.Simulation.DefensiveLeashTiles} cases de son poste, puis y revient"),
        (UnitStance.StandGround, CommandGrid.StandGroundSlot, "⚓", "tenir", "Tenir la position : ne bouge pas, tire sur ce qui est à portée"),
        (UnitStance.Passive, CommandGrid.PassiveSlot, "☮", "passif", "Passif : ne tire pas et ne riposte pas, sauf sur ordre"),
    ];

    /// <summary>On a selection of fighters without workers: the stance buttons, on slots the build menu leaves free.</summary>
    private void AddStanceButtons(CommandButton?[] grid, List<Entity> units, bool hasBuilder)
    {
        var fighters = units.Where(u => u.Owner == _player && _sim.UnitDef(u).Damage > 0 && !_sim.UnitDef(u).CanGather).ToList();
        if (hasBuilder || fighters.Count == 0) return;
        foreach (var (stance, slot, glyph, caption, tip) in StanceButtons)
        {
            if (grid[slot] != null) continue;
            grid[slot] = new CommandButton(null, glyph, slot, UiTheme.Caption(caption), $"{tip} ({CommandGrid.Label(slot)})\nLe poste est l'endroit où l'unité s'arrête.",
                _ => _input.SetStance(stance))
            {
                Badge = () => fighters.All(f => !f.Alive || f.Stance == stance) ? "●" : "",
            };
        }
    }
}
