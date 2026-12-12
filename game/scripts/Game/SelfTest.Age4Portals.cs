using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

/// <summary>
/// The Portals in the real client (lot 6d of plan-technique-age4.md, decision 111), on the "galaxie" start: the Replicator
/// offers the Portal with its price in Exotic matter; a group of Sentinelles sent past a far Portal by a plain right click
/// goes through the network by itself, its order line shows the jump, it stays selected while in transit (no visual, no
/// death) and comes out at the far end. The Portals and the ships are staged with the Sandbox helpers (bench).
/// Captures: age4-portails-ordre (the order line through the jump), age4-portails-reseau (a selected Portal's links).
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age4Portals()
    {
        try { await Age4PortalsStaged(); }
        // The sections after this one restart from these options: none of them may keep the Sandbox helpers.
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private async Task Age4PortalsStaged()
    {
        await Restart(_match.Options with { Theatre = MatchScene.GalaxySandbox, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, Bench = true });
        int galaxy = Sim.TheatreIndex(GameContent.GalaxyTheatre), me = MatchScene.LocalPlayer;
        await ShowMap(galaxy);
        var replicator = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ReplicatorKey).FirstOrDefault();
        if (replicator == null) { Check(false, "Portails : un Réplicateur"); return; }
        In.Select([replicator.Id]);
        await Frames(4);
        var def = Sim.Content.Buildings[GameContent.PortalKey];
        var button = Slot(CommandGrid.SlotOf[GameContent.PortalKey]);
        Check(button != null && button.TooltipText.Contains(def.Name) && button.TooltipText.Contains($"{Sim.BuildingCost(me, def).ExoticMatter} {StockStyle.Lower(ResourceKind.ExoticMatter)}"),
              $"Réplicateur : le Portail en {CommandGrid.Label(CommandGrid.SlotOf[GameContent.PortalKey])}, son prix en Matière exotique en infobulle");

        // One Portal beside the Citadel, one far out on the same row: the network of two.
        var citadel = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.CitadelKey).First();
        Entity? near = null, far = null;
        for (int dy = 6; dy < 20 && near == null; dy++) near = Sim.SandboxSpawnBuilding(GameContent.PortalKey, me, citadel.TileX, citadel.TileY + dy, galaxy);
        int side = citadel.TileX < Sim.Theatres[galaxy].Map.Width / 2 ? 1 : -1;
        for (int d = 40; d < 80 && near != null && far == null; d += 2)
            far = Sim.SandboxSpawnBuilding(GameContent.PortalKey, me, near.TileX + side * d, near.TileY, galaxy);
        if (near == null || far == null) { Check(false, "Portails : deux posés loin l'un de l'autre"); return; }
        var fleet = Enumerable.Range(0, 4).Select(i => Sim.SandboxSpawnUnit(GameContent.SentinelKey, me,
            Kardashev.Sim.Math.FixVec2.TileCenter(near.TileX + i, near.TileY + 5), galaxy)).ToList();
        var ids = fleet.Select(u => u.Id).ToList();

        var (focus, distance) = (_match.Camera.Focus, _match.Camera.Distance);
        In.Select(ids);
        _match.Camera.LookAtPoint(SimBridge.ToWorld(near.Position));
        _match.Camera.SetZoom(_match.Camera.MinDistance + 14);
        await Frames(6);
        // A plain right click past the far Portal: the group goes through the network by itself.
        var beyond = SimBridge.ToWorld(far.Position) + new Godot.Vector3(side * 4, 0, 3);
        In.OrderAt(beyond, false);
        await Ticks(3);
        Check(fleet.All(u => u.PortalEntry == near.Id && u.PortalExit == far.Id && Sim.RouteOf(u) != null),
              $"Portails : un ordre lointain passe par le réseau tout seul ({fleet.Count(u => u.PortalEntry == near.Id)}/{fleet.Count} par le Portail proche)");
        await Frames(4);
        LayoutCheck("Portails : ordre");
        Save(Shot("age4-portails-ordre"));

        await Until(() => Sim.InTransit.Count > 0, 900, "Portails : un vaisseau entre dans le Portail");
        var inside = Sim.InTransit.Where(u => ids.Contains(u.Id)).Select(u => u.Id).ToList();
        await Frames(3);
        Check(inside.Count > 0 && inside.All(id => In.Selection.Contains(id) && !_match.Views.View.Visuals.ContainsKey(id)),
              $"Portails : en transit, un vaisseau n'est plus dessiné mais reste sélectionné ({inside.Count})");
        await Until(() => fleet.All(u => Sim.Get(u.Id) != null && u.PortalEntry == 0), 1800, "Portails : la flotte ressort");
        var farEnd = SimBridge.ToWorld(far.Position);
        Check(fleet.All(u => Sim.Get(u.Id) != null && SimBridge.ToWorld(u.Position).DistanceTo(farEnd) < 14f) && ids.All(In.Selection.Contains),
              "Portails : la flotte ressort à l'autre bout, toujours sélectionnée");

        In.Select([near.Id]);
        _match.Camera.LookAtPoint((SimBridge.ToWorld(near.Position) + farEnd) / 2);
        _match.Camera.SetZoom(_match.Camera.MinDistance + 40);
        await Frames(6);
        Check(Sim.OpenPortals(me, galaxy).Count == 2, "Portails : un Portail sélectionné montre son réseau (deux Portails ouverts)");
        LayoutCheck("Portails : réseau");
        Save(Shot("age4-portails-reseau"));
        In.Select([]);
        _match.Camera.LookAtPoint(focus);
        _match.Camera.SetZoom(distance);
        await Frames(5);
    }
}
