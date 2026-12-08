using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Several maps (lot 5a of plan-technique-age2.md): an age-1 match has no switch; in a sandbox with the orbit of lot 3
/// (--theatre orbit), then with a test map drawn as terrain (--theatre test), F6 and the button switch maps, each map keeps its camera and selection, orders reach only the
/// units of the map shown, the fog and picking follow the map, and no order sent mixes two maps.
/// </summary>
public sealed partial class SelfTest
{
    private readonly List<Command> _sent = new();

    private async Task Theatres()
    {
        if (!_match.TheatreSandbox)
        {
            Check(!_match.Views.Several && Hud.TheatreButton == null, "partie d'âge 1 : une seule carte, pas de bouton de carte");
            Key(MatchScene.SwitchKey);
            await Frames(3);
            Check(!_match.Switching && _match.Views.Current == Kardashev.Sim.Simulation.Ground, "partie d'âge 1 : F6 ne fait rien");
        }
        // The real orbit of lot 3 first, then the test map drawn as terrain (two Earth-like maps side by side).
        // Read once: each run restarts the match with its own --theatre.
        string? only = _match.Options.Theatre;
        foreach (var theatre in new[] { MatchScene.OrbitTheatre, MatchScene.TestTheatre })
            if (only is null || only == theatre)
                await SwitchMaps(theatre);
    }

    private async Task SwitchMaps(string key)
    {
        const int earth = Kardashev.Sim.Simulation.Ground;
        bool space = key == MatchScene.OrbitTheatre;
        string name = space ? "orbite" : "carte de test";
        await RestartWithTheatre(key);
        _sent.Clear();
        var views = _match.Views;
        int other = views.Current;
        var otherMap = Sim.Theatres[other].Map;
        var earthMap = Sim.Theatres[earth].Map;
        Check(views.Views.Count == 2 && other == 1 && Sim.IsSandbox && Hud.TheatreButton is { Visible: true } && _match.World.Space == space,
              $"--theatre {key} : deux cartes, {name} affichée, bouton « Changer de carte »");
        if (space)
        {
            Check(_match.ShownEnvironment != null && _match.Camera.Camera.Far >= 1000f, "orbite : ciel et caméra de l'espace");
            Check(Sim.Theatres[other].Def.Key == MatchScene.OrbitTheatre && Kardashev.Client.Render.SpaceBoard.Bodies(otherMap).Count == 2,
                  "orbite : la vraie carte du lot 3, le globe et la Lune trouvés sur la carte");
        }
        LayoutCheck(space ? "plateau spatial" : "avec deux cartes");
        Check(Visuals(views.View).All(id => Sim.Get(id) is not { } e || e.Theatre == other), $"la vue de l'{name} ne dessine que ses entités");

        var fleet = Own(e => e.Kind == EntityKind.Unit && e.Theatre == other).ToList();
        var troops = Own(e => e.Kind == EntityKind.Unit && e.Theatre == earth).ToList();
        var soldiers = troops.Where(In.IsMilitary).ToList();
        var centre = fleet.Aggregate(Vector3.Zero, (a, u) => a + SimBridge.ToWorld(u.Position)) / fleet.Count;
        var groundFoe = Sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && e.Theatre == earth)
            .OrderBy(e => SimBridge.ToWorld(e.Position).DistanceTo(centre)).First();
        var otherFoes = Sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.Theatre == other).ToList();
        Check(views.View.Fog.IsVisible(groundFoe.Position.TileX, groundFoe.Position.TileY) && !views.View.Fog.CanSee(groundFoe) && !views.View.Visuals.ContainsKey(groundFoe.Id),
              $"brouillard : un ennemi de la Terre posé sur une case vue de l'{name} n'y apparaît pas");
        Check(otherFoes.Count > 0 && otherFoes.All(e => !views.View.Fog.CanSee(e))
              && otherFoes.Where(e => views.View.Visuals.ContainsKey(e.Id)).All(e => !views.View.Visuals[e.Id].Root.Visible),
              $"brouillard : les ennemis hors de vue de l'{name} restent cachés");

        // Box selection and an order on the other map.
        await BoxAround(fleet);
        Check(In.Selection.Count == fleet.Count && In.Selection.All(id => Sim.Get(id)?.Theatre == other), $"{name} : sélection au cadre de la flotte ({In.Selection.Count}/{fleet.Count})");
        RightClick(Ground(centre.X + 6, centre.Z));
        await Ticks(3);
        Check(fleet.All(u => u.Order == OrderKind.Move) && troops.All(u => u.Order == OrderKind.Idle), $"{name} : clic droit, la flotte part, les troupes de la Terre ne bougent pas");
        await Frames(20);
        Save(Shot(space ? "carte-orbite" : "carte-test"));
        var otherFocus = _match.Camera.Focus;
        var otherSelection = In.Selection.ToList();

        // F6: the Earth, with its own camera, sky and an empty selection.
        Key(MatchScene.SwitchKey);
        await Until(() => views.Current == earth, 20);
        Check(views.Current == earth && _match.World.Theatre == earth && !_match.World.Space && !views.Views[other].Visible,
              $"F6 : la Terre est affichée, l'{name} est cachée");
        Check(_match.Camera.MapSize == new Vector2(earthMap.Width, earthMap.Height) && _match.Camera.Camera.Far < 1000f && In.Selection.Count == 0,
              "Terre : caméra et plan lointain de la Terre, sélection propre à la carte (vide)");
        Check(!_match.World.Fog.CanSee(groundFoe) && !_match.World.Visuals[groundFoe.Id].Root.Visible, "Terre : l'ennemi hors de vue reste caché");
        Key(Godot.Key.Comma, ctrl: true);
        await Frames(2);
        Check(In.Selection.Count == soldiers.Count && In.Selection.All(id => Sim.Get(id)?.Theatre == earth),
              $"Ctrl + virgule : les militaires inactifs de la carte affichée seulement ({In.Selection.Count})");
        // Units of the other map can never join the selection, and an order given while the selection still names
        // them (stale ids, forced here) carries only the units of the map shown.
        In.Select(fleet.Select(u => u.Id), add: true);
        Check(In.Selection.All(id => Sim.Get(id)?.Theatre == earth), "une sélection ne garde jamais d'entité d'une autre carte");
        var fleetTargets = fleet.Select(u => u.TargetPos).ToList();
        foreach (var u in fleet) In.Selection.Add(u.Id);
        In.OrderAt(new Vector3(6, 0, 14), false);
        await Ticks(3);
        Check(soldiers.All(u => u.Order == OrderKind.Move) && fleet.Select(u => u.TargetPos).SequenceEqual(fleetTargets),
              $"Terre : un ordre part, les troupes bougent, la flotte de l'{name} garde son ordre");
        await Settled();
        Save(Shot(space ? "carte-terre-orbite" : "carte-terre"));

        // The button: back to the other map, its camera and selection as they were left.
        Click(Hud.TheatreButton!.GetGlobalRect().GetCenter());
        await Until(() => views.Current == other, 20);
        Check(views.Current == other && _match.Camera.MapSize == new Vector2(otherMap.Width, otherMap.Height) && _match.World.Space == space,
              $"bouton : retour sur l'{name}, caméra à sa taille");
        Check(In.Selection.SequenceEqual(otherSelection), $"retour : la sélection de l'{name} est retrouvée");
        await Until(() => !_match.Settling, 200);
        Check(_match.Camera.Focus.DistanceTo(otherFocus) < 0.01f, "retour : la caméra reprend là où on l'avait laissée");
        Check(fleet.All(u => _match.World.Visuals.TryGetValue(u.Id, out var v) && new Vector2(v.Root.Position.X, v.Root.Position.Z).DistanceTo(new Vector2(SimBridge.ToWorld(u.Position).X, SimBridge.ToWorld(u.Position).Z)) < 0.6f),
              $"retour : les modèles de l'{name} ont rattrapé la simulation");
        Check(_sent.Count > 0 && _sent.All(SingleTheatre), $"aucun ordre envoyé ne mélange deux cartes ({_sent.Count} ordres)");
        if (space)
        {
            await OrbitContent(other);
            await OrbitWar(other);
        }
    }

    /// <summary>
    /// The orbit's content in the client: a model for each of its keys, the Cargo's build menu (the Dock, no Earth
    /// building), and the placement ghost refused in the other player's start zone, on tiles that are free and seen.
    /// </summary>
    private async Task OrbitContent(int orbit)
    {
        string[] keys = ["orbital_dock", "cargo", "fighter", "frigate", "regolith", "asteroid"];
        Check(keys.All(k => Kardashev.Client.Render.Models.ModelRegistry.Find(k) != null), "orbite : un modèle pour chaque clé de son contenu");

        var cargo = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == "cargo").First();
        In.Select([cargo.Id]);
        await Frames(2);
        int dock = Sim.Content.Buildings.IndexOf("orbital_dock");
        Slot(Kardashev.Client.Ui.CommandGrid.SlotOf["orbital_dock"])?.OnUse(false);
        bool dockOffered = In.BuildDef == dock;
        In.CancelMode();
        Slot(Kardashev.Client.Ui.CommandGrid.SlotOf["farm"])?.OnUse(false);
        Check(dockOffered && In.BuildDef < 0, "orbite : le Cargo propose le Dock, pas de bâtiment de la Terre");
        In.CancelMode();

        // A Cargo of ours on the edge of the enemy start zone: the tiles on both sides are seen and free, yet the ghost
        // refuses those inside the zone.
        var area = Sim.Theatres[orbit].StartZones[1].Area;
        int edge = area.X + area.Width;
        Sim.SandboxSpawnUnit("cargo", MatchScene.LocalPlayer, FixVec2.TileCenter(edge, area.Y + 3), orbit);
        await Ticks(20);
        In.StartBuild(dock);
        bool free = Sim.CanPlaceBuilding(orbit, dock, edge - 6, area.Y + 1);
        bool refused = !In.CanPlaceHere(edge - 6, area.Y + 1, 5);
        bool outside = In.CanPlaceHere(edge + 1, area.Y + 1, 5);
        In.CancelMode();
        Check(free && refused && outside, $"orbite : fantôme refusé dans la zone de départ adverse ({free}, {refused}), accepté juste à côté ({outside})");
        In.Select([]);
        await Frames(2);
    }

    /// <summary>After a switch: the cut has faded and the camera has settled, so a capture shows the new map only.</summary>
    private async Task Settled()
    {
        await Until(() => !_match.Settling, 200);
        await Frames(5);
    }

    private async Task RestartWithTheatre(string theatre)
    {
        var main = (Main)_match.GetParent();
        Reparent(main);
        _match = main.Restart(_match.Options with { Theatre = theatre, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Default });
        _match.Driver.Submitted += _sent.Add;
        await Frames(30);
        _match.Camera.EdgeScroll = false;
    }

    private static IEnumerable<int> Visuals(WorldView view) => view.Visuals.Keys;

    /// <summary>Every live entity an order names (its units and its target) stands on the same map.</summary>
    private bool SingleTheatre(Command c)
    {
        var ids = c.TargetId > 0 ? c.Units.Append(c.TargetId) : c.Units;
        return ids.Select(id => Sim.Get(id)).Where(e => e != null).Select(e => e!.Theatre).Distinct().Count() <= 1;
    }

    /// <summary>Drags a selection box around these units, as the player would.</summary>
    private async Task BoxAround(List<Entity> units)
    {
        var points = units.Select(Screen).ToList();
        var from = new Vector2(points.Min(p => p.X), points.Min(p => p.Y)) - new Vector2(30, 30);
        var to = new Vector2(points.Max(p => p.X), points.Max(p => p.Y)) + new Vector2(30, 30);
        Press(from);
        await Frames(1);
        Move(from.Lerp(to, 0.5f));
        await Frames(1);
        Move(to);
        await Frames(1);
        Release(to);
        await Frames(2);
    }
}
