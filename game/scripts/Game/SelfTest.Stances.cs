using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The stances of the combat lot (Hud.Stances.cs): the fighters trained by <see cref="GroundUnits"/> show the four
/// buttons on E R T Y, each key gives its stance to the whole selection, and the shared stance carries the mark.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Stances()
    {
        var fighters = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).Damage > 0 && !Sim.UnitDef(e).CanGather).ToList();
        Check(fighters.Count > 0, "des unités de combat pour les postures");
        if (fighters.Count == 0) return;
        In.Select(fighters.Select(e => e.Id));
        await Frames(4);
        Check(Hud.StanceButtons.All(b => Slot(b.Slot) != null), "unités de combat sélectionnées : les quatre postures dans la grille");
        foreach (var (stance, slot, _, caption, _) in Hud.StanceButtons.Reverse())
        {
            Key(CommandGrid.PhysicalKeys[slot]);
            await Ticks(2);
            await Frames(2);
            Check(fighters.Where(e => e.Alive).All(e => e.Stance == stance) && Slot(slot)?.Badge?.Invoke() == "●",
                  $"{CommandGrid.Label(slot)} : posture « {caption} » pour toute la sélection, marquée dans la grille");
        }
        Key(Godot.Key.Escape);
        await Frames(2);
    }
}
