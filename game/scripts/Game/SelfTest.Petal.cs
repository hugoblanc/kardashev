using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The First Petal in the client (lot 6c), in the orbit sandbox: the Cargo's button says what is missing, then sends
/// the Cargos to the L1 slot in one click; an enemy Petal shows through the fog with its red countdown.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Petal(int orbit)
    {
        const int foe = 1;
        int me = MatchScene.LocalPlayer;
        var def = Sim.Content.Buildings[GameContent.PetalKey];
        var cargos = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.CargoKey).Select(e => e.Id).ToArray();
        In.Select(cargos);
        await Frames(3);
        var button = Slot(CommandGrid.SlotOf[GameContent.PetalKey]);
        string? before = button?.Blocker?.Invoke();
        Check(before == "Projet planétaire achevé requis", $"Premier Pétale : bouton du Cargo en case {CommandGrid.Label(CommandGrid.SlotOf[GameContent.PetalKey])}, bloqué avant le Projet planétaire ({before})");

        Sim.SandboxCompletePlanetary(me);
        Sim.SandboxCompletePlanetary(foe);
        Sim.SandboxGive(me, def.Cost);
        await Frames(3);
        button = Slot(CommandGrid.SlotOf[GameContent.PetalKey]);
        Check(button != null && button.Blocker?.Invoke() == null, $"Premier Pétale : bouton actif une fois l'âge 2 ouvert ({button?.Blocker?.Invoke()})");
        button?.OnUse(false);
        await Ticks(3);
        var site = Sim.PetalSite(me)!.Value;
        var petal = Sim.FindPetal(me);
        Check(petal != null && petal.TileX == site.TileX && petal.TileY == site.TileY && cargos.All(id => Sim.Get(id)?.Order == OrderKind.Build),
              "un clic : chantier du Pétale posé sur notre emplacement de L1, les Cargos y partent");
        if (petal == null) return;

        _match.Driver.Speed = 20;
        await Until(() => petal.BuildProgress.ToIntFloor() * 2 >= def.BuildTicks, 3000, "Pétale à moitié bâti");
        _match.Driver.Speed = 1;
        var theirSite = Sim.PetalSite(foe)!.Value;
        var theirs = Sim.SandboxSpawnBuilding(GameContent.PetalKey, foe, theirSite.TileX, theirSite.TileY, orbit);
        await Ticks(3);
        await Frames(10);
        Check(theirs != null && Sim.Players[foe].PetalActive && Hud.PetalBannersShown.Contains(foe),
              $"Pétale adverse achevé : alerte rouge et décompte en haut ({string.Join(",", Hud.PetalBannersShown)})");
        Check(theirs != null && _match.World.Fog.CanSee(theirs) && _match.World.Fog.InSight(theirs), "brouillard : le Pétale adverse se voit de partout, en direct");

        In.Select([petal.Id]);
        _match.Camera.JumpTo(SimBridge.ToWorld(petal.Position));
        Move(new Vector2(700, 300));
        await Frames(30);
        LayoutCheck("Pétale en chantier");
        Save(Shot("petale-chantier"));
        if (theirs != null)
        {
            In.Select([theirs.Id]);
            _match.Camera.JumpTo(SimBridge.ToWorld(theirs.Position));
            await Frames(30);
            Save(Shot("petale-adverse"));
        }
        In.Select([]);
        await Frames(2);
    }
}
