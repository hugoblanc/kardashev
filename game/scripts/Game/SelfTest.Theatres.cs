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
/// Several maps (lots 5a and 5b of plan-technique-age2.md): an age-1 match has no switch; in a sandbox with the orbit of
/// lot 3 (--theatre orbit-test), then with a test map drawn as terrain (--theatre test), F6 and the tabs switch maps, each
/// map keeps its camera and selection, orders reach only the units of the map shown, the fog and picking follow the map,
/// and no order sent mixes two maps. Then a real age 2 match (--theatre orbit, <see cref="Age2Match"/>).
/// </summary>
public sealed partial class SelfTest
{
    private readonly List<Command> _sent = new();

    private async Task Theatres()
    {
        ModelsComplete();
        if (Wants(Age1) && !_match.TheatreSandbox && Sim.Setup.MaxAge == Kardashev.Sim.MatchSetup.FirstAge)
        {
            Check(!_match.Views.Several && Hud.Tabs == null, "partie d'âge 1 : une seule carte, pas d'onglets de carte");
            Key(MatchScene.SwitchKey);
            await Frames(3);
            Check(!_match.Switching && _match.Views.Current == Kardashev.Sim.Simulation.Ground, "partie d'âge 1 : F6 ne fait rien");
        }
        // The real orbit of lot 3 first, then the test map drawn as terrain (two Earth-like maps side by side).
        // Read once: each run restarts the match with its own --theatre.
        string? only = _match.Options.Theatre;
        bool age2 = only != null || Wants(Age2), age3 = only != null || Wants(Age3), age4 = only != null || Wants(Age4);
        if (only is null && age2) Section(Age2);
        if (age2)
        foreach (var theatre in new[] { MatchScene.OrbitSandbox, MatchScene.TestTheatre })
            if (only is null || only == theatre)
                await SwitchMaps(theatre);
        if (age3 && (only is null || only == MatchScene.SolarSandbox))
        {
            if (only is null) Section(Age3);
            try { await Age3Maps(); }
            catch (System.Exception e) { Check(false, $"trois cartes : exception {e.GetType().Name} : {e.Message}"); }
            try { await Age3SystemStart(); }
            catch (System.Exception e) { Check(false, $"départ systeme : exception {e.GetType().Name} : {e.Message}"); }
            try { await GovernorCheck(); }
            catch (System.Exception e) { Check(false, $"gouverneur : exception {e.GetType().Name} : {e.Message}"); }
            // Last of the age 3 section: it plays a match to its victory.
            try { await Age3BeamVictory(); }
            catch (System.Exception e) { Check(false, $"victoire par le Grand Faisceau : exception {e.GetType().Name} : {e.Message}"); }
        }
        if (age4 && (only is null || only == MatchScene.GalaxySandbox))
        {
            if (only is null) Section(Age4);
            try { await Age4Maps(); }
            catch (System.Exception e) { Check(false, $"quatre cartes : exception {e.GetType().Name} : {e.Message}"); }
            try { await Age4GalaxyStart(); }
            catch (System.Exception e) { Check(false, $"départ galaxie : exception {e.GetType().Name} : {e.Message}"); }
            try { await Age4Economy(); }
            catch (System.Exception e) { Check(false, $"économie de la galaxie : exception {e.GetType().Name} : {e.Message}"); }
            try { await Age4Fleet(); }
            catch (System.Exception e) { Check(false, $"flotte de la galaxie : exception {e.GetType().Name} : {e.Message}"); }
            try { await Age4Portals(); }
            catch (System.Exception e) { Check(false, $"Portails : exception {e.GetType().Name} : {e.Message}"); }
            try { await Age4Techs(); }
            catch (System.Exception e) { Check(false, $"améliorations et Siphon : exception {e.GetType().Name} : {e.Message}"); }
            // Last of the age 4 section: it ends the match.
            try { await Age4ClientFollows(); }
            catch (System.Exception e) { Check(false, $"le client suit quatre cartes : exception {e.GetType().Name} : {e.Message}"); }
            // The galaxy's victories, after it: they end their own match too.
            try { await Age4Victory(); }
            catch (System.Exception e) { Check(false, $"victoires de la galaxie : exception {e.GetType().Name} : {e.Message}"); }
        }
        if (only is not null && only != MatchScene.OrbitTheatre || !age2) return;
        if (only is null) Section(Age2 + " (partie)");
        // A throw in a test task would hang the run without a word: report it as a failure instead.
        try { await Age2Match(); }
        catch (System.Exception e) { Check(false, $"partie d'âge 2 : exception {e.GetType().Name} : {e.Message}"); }
        try { await Age2OrbitStart(); }
        catch (System.Exception e) { Check(false, $"départ orbite et Pétale : exception {e.GetType().Name} : {e.Message}"); }
    }

    private async Task SwitchMaps(string key)
    {
        const int earth = Kardashev.Sim.Simulation.Ground;
        bool space = key == MatchScene.OrbitSandbox;
        string name = space ? "orbite" : "carte de test";
        await RestartWithTheatre(key);
        _sent.Clear();
        var views = _match.Views;
        int other = views.Current;
        var otherMap = Sim.Theatres[other].Map;
        var earthMap = Sim.Theatres[earth].Map;
        Check(views.Views.Count == 2 && other == 1 && Sim.IsSandbox && Hud.Tabs is { Visible: true } tabs && tabs.StateOf(other) == "affichée" && _match.World.Space == space,
              $"--theatre {key} : deux cartes, {name} affichée, un onglet par carte");
        if (space)
        {
            Check(_match.ShownEnvironment != null && _match.Camera.Camera.Far >= 1000f, "orbite : ciel et caméra de l'espace");
            Check(Sim.Theatres[other].Def.Key == MatchScene.OrbitTheatre && Kardashev.Client.Render.SpaceBoard.Bodies(otherMap).Count == 1 + Sim.Players.Count,
                  "orbite : la carte tirée de la graine, le globe et une Lune par écart entre deux joueurs trouvés sur la carte");
        }
        LayoutCheck(space ? "plateau spatial" : "avec deux cartes");
        await MinimapOnThisMap(name);
        Check(Visuals(views.View).All(id => Sim.Get(id) is not { } e || e.Theatre == other), $"la vue de l'{name} ne dessine que ses entités");

        var watcher = WatchProbe(other);
        var fleet = Own(e => e.Kind == EntityKind.Unit && e.Theatre == other && e != watcher).ToList();
        var troops = Own(e => e.Kind == EntityKind.Unit && e.Theatre == earth).ToList();
        var soldiers = troops.Where(In.IsMilitary).ToList();
        var centre = fleet.Aggregate(Vector3.Zero, (a, u) => a + SimBridge.ToWorld(u.Position)) / fleet.Count;
        var groundFoe = GroundFoeNear(watcher, centre);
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
        if (space) await AnchorFires(other);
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

        // The tab: back to the other map, its camera and selection as they were left.
        Click(Hud.Tabs!.TabButton(other).GetGlobalRect().GetCenter());
        await Until(() => views.Current == other, 20);
        Check(views.Current == other && _match.Camera.MapSize == new Vector2(otherMap.Width, otherMap.Height) && _match.World.Space == space,
              $"onglet : retour sur l'{name}, caméra à sa taille");
        Check(In.Selection.SequenceEqual(otherSelection), $"retour : la sélection de l'{name} est retrouvée");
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
    /// No default cube anywhere (Hugo's feedback, lot C): every unit, building and resource of the content has a model,
    /// its own or a stand-in (ModelFactory), and every model drawn in Blender reads its .glb. Each model is built once,
    /// then freed. Runs in every section.
    /// </summary>
    private void ModelsComplete()
    {
        var missing = Sim.Content.Units.All.Select(u => u.Key).Concat(Sim.Content.Buildings.All.Select(b => b.Key))
            .Concat(Sim.Content.Nodes.All.Select(n => n.Key))
            .Where(k => Kardashev.Client.Render.Models.ModelRegistry.Find(Kardashev.Client.Render.ModelFactory.ModelKey(k)) == null).ToList();
        Check(missing.Count == 0, "un modèle 3D pour chaque unité, bâtiment et ressource" + (missing.Count > 0 ? $" (sans modèle : {string.Join(", ", missing)})" : ""));
        foreach (var spec in Kardashev.Client.Render.Models.ModelRegistry.All) spec.Create(0, 0).Root.Free();
        var unreadable = Kardashev.Client.Render.Models.GlbModel.Unreadable;
        Check(unreadable.Count == 0, "chaque modèle Blender se charge" + (unreadable.Count > 0 ? $" (illisibles : {string.Join(", ", unreadable)})" : ""));
    }

    /// <summary>
    /// The orbit's content in the client: a model for each of its keys, the Cargo's build menu (the Dock, no Earth
    /// building), and the placement ghost refused in the other player's start zone, on tiles that are free and seen.
    /// </summary>
    private async Task OrbitContent(int orbit)
    {
        string[] keys = ["orbital_dock", "cargo", "fighter", "frigate", "regolith", "asteroid", "constellation", "launch_pad", "station_module", "return_capsule"];
        Check(keys.All(k => Kardashev.Client.Render.Models.ModelRegistry.Find(k) != null), "orbite : un modèle pour chaque clé de son contenu");

        var cargo = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == "cargo").First();
        In.Select([cargo.Id]);
        await Frames(2);
        int dock = Sim.Content.Buildings.IndexOf("orbital_dock");
        Slot(Kardashev.Client.Ui.CommandGrid.SlotOf["orbital_dock"])?.OnUse(false);
        bool dockOffered = In.BuildDef == dock;
        In.CancelMode();
        // An Earth building's key that the Cargo's grid leaves empty (W is its Habitat orbital, lot E2) builds nothing.
        Slot(Kardashev.Client.Ui.CommandGrid.SlotOf["thermal"])?.OnUse(false);
        Check(dockOffered && In.BuildDef < 0 && Hud.Buttons.Count(b => b.Slot >= 0 && b.Slot < Kardashev.Client.Ui.CommandGrid.OrdersRow) == OrbitBuildings() && Slot(0) != null,
              "orbite : le Cargo propose le Dock, sur la première touche, l'Habitat, la Plateforme et le Pétale, sans bâtiment de la Terre");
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
        await Petal(orbit);
    }

    /// <summary>The Cargo's build buttons: the orbit's buildings that have a slot (the Dock, the First Petal of lot 6c).</summary>
    private int OrbitBuildings() =>
        Sim.Content.Buildings.All.Count(d => d.Theatre == Kardashev.Sim.Content.GameContent.OrbitTheatre && Kardashev.Client.Ui.CommandGrid.SlotOf.ContainsKey(d.Key));

    /// <summary>After a switch: the cut has faded and the camera has settled, so a capture shows the new map only.</summary>
    private async Task Settled()
    {
        await Frames(5);
    }

    private Task RestartWithTheatre(string theatre) =>
        Restart(_match.Options with { Theatre = theatre, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Default, MaxAge = Kardashev.Sim.MatchSetup.FirstAge });

    private static IEnumerable<int> Visuals(WorldView view) => view.Visuals.Keys;

    /// <summary>Every live entity an order names (its units and its target) stands on the same map.</summary>
    private bool SingleTheatre(Command c)
    {
        var ids = c.TargetId > 0 ? c.Units.Append(c.TargetId) : c.Units;
        return ids.Select(id => Sim.Get(id)).Where(e => e != null).Select(e => e!.Theatre).Distinct().Count() <= 1;
    }

    /// <summary>Drags a selection box around these units, as the player would.</summary>
    /// <summary>
    /// Decision 79: our Dock shoots an enemy ship that comes in reach, on its own. A Chasseur of the opponent appears
    /// beside it, is hit within a second and a half, and dies.
    /// </summary>
    private async Task AnchorFires(int theatre)
    {
        var dock = Own(e => e.Theatre == theatre && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == Sim.Theatres[theatre].Def.AnchorBuilding).First();
        var at = new Kardashev.Sim.Math.FixVec2(dock.Position.X + Kardashev.Sim.Math.Fix.FromInt(6), dock.Position.Y);
        var raider = Sim.SandboxSpawnUnit(Kardashev.Sim.Content.GameContent.FighterKey, 1, at, theatre);
        _match.Camera.LookAtPoint(SimBridge.ToWorld(dock.Position) + new Vector3(3, 0, 0));
        await Ticks(30);
        bool hit = raider.Hp < Sim.MaxHp(raider);
        Save(Shot("orbite-dock-tire"));
        await Until(() => !raider.Alive, 600, "le Dock abat le Chasseur ennemi");
        Check(hit && !raider.Alive, $"orbite : le Dock tire seul sur un Chasseur ennemi à portée et l'abat (touché : {hit})");
    }

    /// <summary>Our probe that watches, on a space map of the sandbox, the tile where an enemy stands on the Earth (MatchScene.WatchTile).</summary>
    private Entity? WatchProbe(int theatre)
    {
        if (Sim.Theatres[theatre].Def.Generator == Kardashev.Sim.Content.TheatreGenerator.Ground) return null;
        var key = MatchScene.SandboxProbe(Sim, theatre);
        return Own(e => e.Kind == EntityKind.Unit && e.Theatre == theatre && Sim.UnitDef(e).Key == key).FirstOrDefault();
    }

    /// <summary>The Earth's enemy on the watched tile, or with no probe the one nearest the fleet.</summary>
    private Entity GroundFoeNear(Entity? watcher, Vector3 centre)
    {
        var at = watcher != null ? SimBridge.ToWorld(watcher.Position) : centre;
        return Sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && e.Theatre == Kardashev.Sim.Simulation.Ground)
            .OrderBy(e => SimBridge.ToWorld(e.Position).DistanceTo(at)).First();
    }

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
