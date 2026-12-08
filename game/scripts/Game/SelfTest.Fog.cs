using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

public sealed partial class SelfTest
{
    /// <summary>
    /// An enemy building seen once, then destroyed out of sight, stays drawn (map and minimap) until the player looks again:
    /// its disappearance would reveal a destruction nobody witnessed.
    /// </summary>
    private async Task RememberedRuins()
    {
        var fog = _match.World.Fog;
        var target = Sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Building
            && !fog.InSight(e) && Sim.BuildingDef(e).Key is not ("hq" or "spaceport"));
        if (target == null) { Check(false, "brouillard : un bâtiment adverse hors de vue pour le test de mémoire"); return; }
        int id = target.Id, size = Sim.BuildingDef(target).Size;
        var (tx, ty) = (target.TileX, target.TileY);
        fog.Remember(target);
        await Frames(3);
        bool drawn = _match.World.Visuals.TryGetValue(id, out var visual) && visual.Root.Visible;
        Submit(Kardashev.Sim.Commands.Command.Delete(1, [id]));
        await Frames(20);
        bool kept = Sim.Get(id) is not { Alive: true } && visual != null && GodotObject.IsInstanceValid(visual.Root)
            && visual.Root.Visible && _match.World.Remembered.Contains(visual);
        Check(drawn && kept, "brouillard : un bâtiment adverse détruit hors de vue reste affiché tel que vu la dernière fois");
        Check(_match.World.RememberedOverlaps(tx, ty, size) && !_match.World.RememberedOverlaps(tx + size, ty, 1),
              "brouillard : on ne peut pas construire sur ce bâtiment mémorisé (le placement vert trahirait sa disparition)");
    }
}
