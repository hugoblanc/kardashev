using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Client.Game;

/// <summary>
/// Finitions de l'âge 3 (lot 10 of plan-technique-age3.md): a real match from the "systeme" start, as the menu launches
/// it, won by the Grand Faisceau from the guide's click to the end screen. The start announces nothing (the maps and
/// the genius it gives are the starting position); a system well under way (its chain of buildings, a ship, a Segment
/// on every slot) is played at high speed with real orders, then the player clicks "Prochaine étape"; at the end of the build one message
/// says it, the countdown banner, and no toast repeats it. The opponent is passive in the selftest. Captures
/// age3-faisceau-a-batir, -chantier, -decompte and age3-fin-faisceau. Last of its section: it ends the match.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age3BeamVictory()
    {
        int me = MatchScene.LocalPlayer;
        await Restart(_match.Options with { Theatre = null, MaxAge = 3, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.SolarSystem.Key });
        int solar = Sim.TheatreIndex(GameContent.SolarTheatre);
        var tabs = Hud.Tabs;
        if (solar < 0 || tabs == null) { Check(false, "départ « systeme » : le système et ses onglets"); return; }
        await Frames(10);
        Check(Message("ouvert") == null && Message("rejoint votre pays") == null,
              "départ « systeme » : ni l'orbite, ni le système, ni le génie du départ ne sont annoncés comme des nouvelles");

        if (!await SystemUnderWay(me, solar)) return;
        Click(tabs.TabButton(solar).GetGlobalRect().GetCenter());
        await Until(() => _match.Views.Current == solar, 20, "onglet du système");
        await Settled();
        await Until(() => Hud.GuideShown is { Action: Ui.GuideAction.Build, Key: GameContent.GreatBeamKey }, 120, "guide : bâtir le Grand Faisceau");
        Check(Hud.GuideShown is { Action: Ui.GuideAction.Build, Key: GameContent.GreatBeamKey } g && g.Text == "Bâtissez le Grand Faisceau",
              $"système en place, tous les Segments debout : le guide mène au Grand Faisceau ({Hud.GuideShown?.Text})");
        LayoutCheck("âge 3, Grand Faisceau à bâtir");
        // The capture serves the guide: the build-up's messages fade first.
        await Until(() => Message("terminée") == null, 600, "messages de chantier effacés");
        Save(Shot("age3-faisceau-a-batir"));

        Click(Hud.GuideCard.GetGlobalRect().GetCenter());
        await Frames(3);
        var def = Sim.Content.Buildings[GameContent.GreatBeamKey];
        Check(In.Mode == InputMode.Build && In.BuildDef == def.Index, $"clic sur le guide : l'empreinte du Grand Faisceau à poser ({In.Mode})");
        // Anywhere in the capture disk (lot E1): on our side of the Sun.
        var site = CaptureSpot(solar, me, GameContent.GreatBeamKey);
        float centre = def.Size / 2f;
        _match.Camera.JumpTo(new Godot.Vector3(site.X + centre, 0, site.Y + centre));
        await Frames(5);
        var at = Ground(site.X + centre, site.Y + centre);
        Move(at);
        await Frames(5);
        Click(at);
        await Until(() => Sim.FindGreatBeam(me) != null, 120, "clic dans le disque : chantier du Grand Faisceau");
        var beam = Sim.FindGreatBeam(me);
        Check(beam != null && System.Math.Abs(beam.TileX - site.X) <= 1 && System.Math.Abs(beam.TileY - site.Y) <= 1
              && Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).Any(e => e.Order == OrderKind.Build),
              "clic dans le disque de captage : un Essaim part bâtir le Grand Faisceau là où on l'a posé");
        if (beam == null) return;
        _match.Driver.Speed = 10;
        await Until(() => beam.BuildProgress.ToIntFloor() * 3 > def.BuildTicks, 3000, "Grand Faisceau au tiers");
        _match.Driver.Speed = 1;
        In.Select([beam.Id]);
        _match.Camera.JumpTo(SimBridge.ToWorld(beam.Position));
        await Frames(20);
        Save(Shot("age3-faisceau-chantier"));

        _match.Driver.Speed = 30;
        await Until(() => Me.GreatBeamActive, 6000, "Grand Faisceau achevé");
        _match.Driver.Speed = 1;
        await Frames(10);
        Check(Hud.GreatBeamBannersShown.Contains(me) && Hud.GreatBeamBannerText(me).StartsWith("Grand Faisceau achevé"),
              $"Grand Faisceau achevé : le bandeau du décompte le dit ({Hud.GreatBeamBannerText(me)})");
        Check(Message("Grand Faisceau achevé") == null && Message("terminée : Grand Faisceau") == null,
              $"Grand Faisceau achevé : aucun message ne répète le bandeau ({(Message("Grand Faisceau")?.GetChild(0) as Label)?.Text})");
        In.Select([beam.Id]);
        _match.Camera.JumpTo(SimBridge.ToWorld(beam.Position));
        await Frames(20);
        LayoutCheck("âge 3, Grand Faisceau en décompte");
        Save(Shot("age3-faisceau-decompte"));

        _match.Driver.Speed = 30;
        await Until(() => _match.EndScreen != null, 12000, "victoire par le Grand Faisceau");
        _match.Driver.Speed = 1;
        await Frames(10);
        var end = _match.EndScreen;
        Check(Sim.IsOver && Sim.Victory == Kardashev.Sim.VictoryKind.GreatBeam && Sim.WinningTeam == Me.Team && end != null
              && FindControl(end, c => c is Label l && l.Text == "Votre Grand Faisceau a tenu : la première sonde part vers une autre étoile.") != null,
              "partie depuis le départ « systeme » gagnée par le Grand Faisceau : l'écran de fin dit que la sonde part");
        Save(Shot("age3-fin-faisceau"));
    }

    /// <summary>
    /// What a long game would have built, played with real orders at high speed (the Sandbox helpers refuse a real
    /// match): four more Essaims, the system's chain next to the Forge, a Segment on each of our slots, a Corvette at the
    /// Chantier, the Grand Faisceau's Flux; then the Essaims gather, so that the guide skips "idle Essaims".
    /// </summary>
    private async Task<bool> SystemUnderWay(int me, int solar)
    {
        var forge = Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).First();
        int[] Swarms() => Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanGather).Select(e => e.Id).ToArray();
        for (int i = 0; i < 4; i++) Submit(Command.Train(me, forge.Id, Sim.Content.Units[GameContent.ConstructionSwarmKey].Index));
        _match.Driver.Speed = 30;
        await Until(() => Swarms().Length >= 6, 3000, "quatre Essaims de plus à la Forge");
        var swarms = Swarms();

        // The twenty Segments first, in the capture disk on our side of the Sun (Advanced materials only); their Flux then
        // pays the chain, laid on free ground beside the Forge, each footprint clear of the ones already chosen.
        int segment = Sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey);
        var slots = CaptureSpots(solar, me, GameContent.SwarmSegmentKey, Sim.Content.GreatBeamSegments);
        for (int i = 0; i < slots.Count; i++)
        {
            var order = Command.Build(me, swarms, segment, slots[i].X, slots[i].Y);
            Submit(i == 0 ? order : order.AsQueued());
        }
        await Until(() => Sim.StandingSegments(me) >= Sim.Content.GreatBeamSegments, 3000, "les vingt Segments dans le disque de captage");
        var chain = Ui.ProgressionGuide.SystemChain.Where(c => Sim.Content.Buildings.Contains(c.Key)).Select(c => Sim.Content.Buildings[c.Key]).ToList();
        int chainFlux = chain.Sum(d => Sim.BuildingCost(me, d).Flux);
        await Until(() => Me.Flux.ToIntFloor() >= chainFlux, 3000, "le Flux de la chaîne du système");
        var taken = new List<Rect2I>();
        foreach (var def in chain)
        {
            var spot = Enumerable.Range(8, 40).SelectMany(d => new[] { new Vector2I(forge.TileX + d, forge.TileY + d / 3), new Vector2I(forge.TileX - d, forge.TileY + d / 3) })
                .Select(t => (Vector2I?)t).FirstOrDefault(t => Sim.CanBuildAt(me, solar, def.Index, t!.Value.X, t.Value.Y)
                    && !taken.Any(r => r.Grow(1).Intersects(new Rect2I(t.Value, def.Size, def.Size))));
            if (spot is not { } at) { Check(false, $"système en place : une place pour {def.Name} près de la Forge"); return false; }
            taken.Add(new Rect2I(at, def.Size, def.Size));
            var order = Command.Build(me, swarms, def.Index, at.X, at.Y);
            Submit(taken.Count == 1 ? order : order.AsQueued());
        }
        bool Built(string key) => Ui.SystemsInfo.OwnBuilding(Sim, me, key, complete: true) != null;
        await Until(() => chain.All(d => Built(d.Key)), 3000, "la chaîne du système");

        var yard = Ui.SystemsInfo.OwnBuilding(Sim, me, GameContent.StellarYardKey, complete: true);
        if (yard != null) Submit(Command.Train(me, yard.Id, Sim.Content.Units[GameContent.CorvetteKey].Index));
        var beamCost = Sim.BuildingCost(me, Sim.Content.Buildings[GameContent.GreatBeamKey]);
        await Until(() => Me.CanAfford(beamCost) && Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.CorvetteKey).Any(),
            3000, "une Corvette et le prix du Grand Faisceau");
        _match.Driver.Speed = 1;
        // Two Essaims to each of the nearest deposits, within what a deposit takes.
        var nodes = Sim.Entities.Where(e => e.Alive && e.Theatre == solar && e.Kind == EntityKind.ResourceNode)
            .OrderBy(e => (e.Position - forge.Position).LengthSquared().Raw).ToList();
        var workers = Swarms();
        for (int i = 0; i < workers.Length && i / 2 < nodes.Count; i++) Submit(Command.Interact(me, [workers[i]], nodes[i / 2].Id));
        await Ticks(3);
        Check(Sim.StandingSegments(me) >= Sim.Content.GreatBeamSegments && Sim.GreatBeamBlocker(me) == null && Me.CanAfford(beamCost),
              $"système en place : {Sim.StandingSegments(me)} Segments debout, le prix réuni, rien ne bloque le Grand Faisceau ({Sim.GreatBeamBlocker(me)})");
        return true;
    }
}
