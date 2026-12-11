using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Client.Game;

/// <summary>
/// The third map in the client, first part (lot 5a of plan-technique-age3.md), in the sandbox of --theatre solar: the
/// Earth, the real orbit and the real solar system of lot 3. The system is drawn as its own board (Sun, ring, slots,
/// named planets, Earth as a landmark) with the space sky and camera, its minimap shows the Sun and the slots, its enemies
/// stay hidden out of sight, a Segment ghost is accepted on one of our slots only; F6 and the tabs go through the three
/// maps, each keeps its camera and selection, an order on each map moves only that map's units, and no order sent mixes
/// two maps. Captures of the three maps (age3-rendu-*).
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age3Maps()
    {
        const int earth = Kardashev.Sim.Simulation.Ground;
        await RestartWithTheatre(MatchScene.SolarSandbox);
        _sent.Clear();
        var views = _match.Views;
        int solar = views.Current, orbit = Sim.TheatreIndex(GameContent.OrbitTheatre);
        var map = Sim.Theatres[solar].Map;
        var tabs = Hud.Tabs!;
        Check(views.Views.Count == 3 && Sim.Theatres[solar].Def.Key == GameContent.SolarTheatre && orbit == 1 && solar == 2
              && tabs is { Visible: true } && tabs.StateOf(solar) == "affiché" && TabTitle(solar) == "Système solaire",
              $"--theatre solar : trois cartes, le système affiché, un troisième onglet « {TabTitle(solar)} »");
        Check(_match.World.Space && _match.ShownEnvironment != null && _match.Camera.Camera.Far >= 1000f && _match.Camera.MapSize == new Vector2(map.Width, map.Height),
              "système : ciel et caméra de l'espace, à la taille de la carte (240 cases)");
        SolarBoardChecks(solar);
        LayoutCheck("système solaire");
        await MinimapOnThisMap("système solaire");
        Check(Visuals(views.View).All(id => Sim.Get(id) is not { } e || e.Theatre == solar), "la vue du système ne dessine que ses entités");

        var watcher = WatchProbe(solar);
        var fleet = Own(e => e.Kind == EntityKind.Unit && e.Theatre == solar && !Sim.UnitDef(e).CanGather && e != watcher).ToList();
        var orbitFleet = Own(e => e.Kind == EntityKind.Unit && e.Theatre == orbit && In.IsMilitary(e)).ToList();
        var soldiers = Own(e => e.Kind == EntityKind.Unit && e.Theatre == earth && In.IsMilitary(e)).ToList();
        var centre = fleet.Aggregate(Vector3.Zero, (a, u) => a + SimBridge.ToWorld(u.Position)) / fleet.Count;
        var groundFoe = GroundFoeNear(watcher, centre);
        var solarFoes = Sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.Theatre == solar && e.Kind != EntityKind.ResourceNode).ToList();
        Check(views.View.Fog.IsVisible(groundFoe.Position.TileX, groundFoe.Position.TileY) && !views.View.Fog.CanSee(groundFoe) && !views.View.Visuals.ContainsKey(groundFoe.Id),
              "brouillard : un ennemi de la Terre posé sur une case vue du système n'y apparaît pas");
        Check(solarFoes.Count > 0 && solarFoes.All(e => !views.View.Fog.CanSee(e))
              && solarFoes.Where(e => views.View.Visuals.ContainsKey(e.Id)).All(e => !views.View.Visuals[e.Id].Root.Visible),
              $"brouillard : les vaisseaux et la Forge ennemis hors de vue restent cachés ({solarFoes.Count})");
        await Frames(10);
        Save(Shot("age3-rendu-systeme"));
        await WholeBoard(solar);

        await SegmentGhost(solar);
        await Age3Economy(solar);
        await SolarBridges(solar, orbit);
        await ArmedCatchUp(solar);

        // An order in the system: the fleet moves, nothing moves on the other maps.
        await BoxAround(fleet);
        Check(In.Selection.Count == fleet.Count && In.Selection.All(id => Sim.Get(id)?.Theatre == solar), $"système : sélection au cadre de la flotte ({In.Selection.Count}/{fleet.Count})");
        RightClick(Ground(centre.X + 6, centre.Z + 4));
        await Ticks(3);
        Check(fleet.All(u => u.Order == OrderKind.Move) && soldiers.All(u => u.Order == OrderKind.Idle) && orbitFleet.All(u => u.Order == OrderKind.Idle),
              "système : clic droit, la flotte part, rien ne bouge sur la Terre ni en orbite");
        var solarFocus = _match.Camera.Focus;
        var solarSelection = In.Selection.ToList();
        var fleetTargets = fleet.Select(u => u.TargetPos).ToList();

        // F6 from the system goes round to the Earth: its own camera, an empty selection, an order for its troops only.
        Key(MatchScene.SwitchKey);
        await Until(() => views.Current == earth, 20);
        Check(views.Current == earth && !_match.World.Space && !views.Views[solar].Visible && In.Selection.Count == 0,
              "F6 depuis le système : la Terre, sélection propre à la carte (vide)");
        await OrderOnShownMap(soldiers, fleet, new Vector3(6, 0, 14), "Terre");
        Check(fleet.Select(u => u.TargetPos).SequenceEqual(fleetTargets), "Terre : la flotte du système garde son ordre");
        await Settled();
        Save(Shot("age3-rendu-terre"));

        // F6 again: the orbit, drawn as the orbit's board and not the system's.
        Key(MatchScene.SwitchKey);
        await Until(() => views.Current == orbit, 20);
        Check(views.Current == orbit && _match.World.Space && _match.World.GetNodeOrNull("SpaceBoard") != null && _match.World.GetNodeOrNull("SolarBoard") == null,
              "F6 : l'orbite, dessinée par son propre plateau");
        var orbitAt = orbitFleet.Aggregate(Vector3.Zero, (a, u) => a + SimBridge.ToWorld(u.Position)) / orbitFleet.Count;
        await OrderOnShownMap(orbitFleet, fleet.Concat(soldiers).ToList(), orbitAt + new Vector3(6, 0, 0), "orbite");
        await Settled();
        Save(Shot("age3-rendu-orbite"));

        // The third tab: back to the system, its camera and selection as they were left.
        Click(tabs.TabButton(solar).GetGlobalRect().GetCenter());
        await Until(() => views.Current == solar, 20);
        await Until(() => !_match.Settling, 200);
        Check(views.Current == solar && _match.Camera.MapSize == new Vector2(map.Width, map.Height) && In.Selection.SequenceEqual(solarSelection)
              && _match.Camera.Focus.DistanceTo(solarFocus) < 0.01f,
              "onglet « Système solaire » : retour sur le système, sa caméra et sa sélection retrouvées");
        Check(_sent.Count >= 3 && _sent.All(SingleTheatre), $"trois cartes : aucun ordre envoyé ne mélange deux cartes ({_sent.Count} ordres)");
        await Age3Fleet(solar);
        // Last: it plays the sandbox to its end (lot 6c).
        await Age3GreatBeam(solar);
    }

    /// <summary>
    /// The system's board, read from the real map (lot E1): the Sun at the map's hub, the capture disk's two edges, and
    /// no name nor colour of a player anywhere, since the start zones lie under the fog; its minimap.
    /// </summary>
    private void SolarBoardChecks(int solar)
    {
        var world = _match.World;
        var board = world.GetNodeOrNull<Node3D>("SolarBoard");
        Check(board != null && world.GetNodeOrNull("SpaceBoard") == null && world.GetNodeOrNull("Terrain") == null,
              "système : dessiné par le plateau du système, ni en terrain ni en orbite");
        if (board == null) return;
        var t = Sim.Theatres[solar];
        var sun = board.GetNodeOrNull<Node3D>("Sun");
        Check(sun != null && sun.Position.IsEqualApprox(new Vector3(t.Hub.X, 0, t.Hub.Y)) && board.GetNodeOrNull("CaptureInner") != null && board.GetNodeOrNull("CaptureOuter") != null,
              "système : le Soleil au centre de la carte et les deux bords du disque de captage");
        var labels = board.FindChildren("*", "Label3D", true, false).Cast<Label3D>().Select(l => l.Text).ToList();
        Check(labels.Count == 0, $"système : ni nom de planète ni nom de joueur sur le plateau ({string.Join(", ", labels)})");

        var image = world.MinimapImage();
        var disk = t.Solar!;
        var core = image.GetPixel(t.Hub.X, t.Hub.Y);
        var near = image.GetPixel(t.Hub.X, t.Hub.Y - disk.CaptureInner - 1);
        var far = image.GetPixel(t.Hub.X, t.Hub.Y - disk.CaptureOuter + 1);
        Check(core.R > 0.9f && core.G > 0.6f && core.B < 0.5f && near.R > near.B && near.R > far.R,
              $"mini-carte du système : le Soleil au centre ({core}), le disque de captage plus doré près du Soleil ({near}) qu'au bord ({far})");
    }

    /// <summary>The widest zoom on the Sun takes in the whole capture disk, as on the mock-up; then back to the first framing.</summary>
    private async Task WholeBoard(int solar)
    {
        var cam = _match.Camera;
        var (focus, distance) = (cam.Focus, cam.Distance);
        var t = Sim.Theatres[solar];
        cam.LookAtPoint(new Vector3(t.Hub.X, 0, t.Hub.Y + 18));
        cam.SetZoom(cam.MaxDistance);
        await Frames(10);
        int r = t.Solar!.CaptureOuter;
        var edges = new[] { (r, 0), (-r, 0), (0, r), (0, -r) }.Select(d => cam.Camera.UnprojectPosition(new Vector3(t.Hub.X + d.Item1, 0, t.Hub.Y + d.Item2))).ToList();
        var rect = GetViewport().GetVisibleRect();
        Check(edges.All(rect.HasPoint), "système : le zoom le plus large montre tout le disque de captage");
        Save(Shot("age3-rendu-systeme-entier"));
        cam.LookAtPoint(focus);
        cam.SetZoom(distance);
        await Frames(5);
    }

    /// <summary>
    /// A Segment's ghost, with a Construction swarm selected: accepted in the capture disk on our side, refused beyond
    /// the disk and right beside a Segment already standing, though both spots are free: the rule's refusal, not the fog's.
    /// </summary>
    private async Task SegmentGhost(int solar)
    {
        var swarm = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ConstructionSwarmKey).First();
        In.Select([swarm.Id]);
        await Frames(2);
        int segment = Sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey);
        Slot(Kardashev.Client.Ui.CommandGrid.SlotOf[GameContent.SwarmSegmentKey])?.OnUse(false);
        bool offered = In.BuildDef == segment;
        var t = Sim.Theatres[solar];
        int me = MatchScene.LocalPlayer, size = Sim.Content.Buildings[segment].Size;
        var mine = CaptureSpot(solar, me, GameContent.SwarmSegmentKey);
        await Explore(solar, mine.X, mine.Y, size);
        bool own = In.CanPlaceHere(mine.X, mine.Y, size);
        // Beyond the disk, on the same ray from the Sun: open space all the same.
        var ray = new Vector2(mine.X + 1 - t.Hub.X, mine.Y + 1 - t.Hub.Y).Normalized() * (t.Solar!.CaptureOuter + 5);
        var (ox, oy) = ((int)(t.Hub.X + ray.X), (int)(t.Hub.Y + ray.Y));
        bool beyond = t.Map.CanPlace(ox, oy, size) && !Sim.CanBuildAt(me, solar, segment, ox, oy) && !In.CanPlaceHere(ox, oy, size);
        // Beside a Segment of the opponent's, closer than the spacing.
        var standing = Sim.SandboxSpawnBuilding(GameContent.SwarmSegmentKey, 1, mine.X, mine.Y, solar);
        bool crowded = standing != null && !Sim.CanBuildAt(me, solar, segment, mine.X + size + 1, mine.Y) && !In.CanPlaceHere(mine.X + size + 1, mine.Y, size);
        if (standing != null) Submit(Kardashev.Sim.Commands.Command.Delete(1, [standing.Id]));
        bool foe = !beyond, off = !crowded;
        In.CancelMode();
        In.Select([]);
        await Ticks(2);
        await Frames(2);
        Check(offered && own && !foe && !off, $"Segment : proposé par l'Essaim ({offered}), accepté dans le disque de captage ({own}), refusé au-delà du disque ({!foe}) et collé à un autre Segment ({!off})");
    }

    /// <summary>
    /// The fog starts black (decision 78) and one builds only on explored tiles: our sandbox probe flies over this
    /// square first, as a player scouts the capture disk before laying a Segment there.
    /// </summary>
    private async Task Explore(int theatre, int x, int y, int size)
    {
        var fog = _match.Views.Views[theatre].Fog;
        bool Seen() => Enumerable.Range(0, size * size).All(i => fog.IsExplored(x + i % size, y + i / size));
        if (Seen() || WatchProbe(theatre) is not { } probe) return;
        Submit(Kardashev.Sim.Commands.Command.Move(MatchScene.LocalPlayer, [probe.Id], Kardashev.Sim.Math.FixVec2.TileCenter(x, y)));
        await Until(Seen, 900, "la sonde explore le disque de captage");
    }

    /// <summary>
    /// On the map shown, these units obey a move order, even when the selection still names units of another map
    /// (stale ids, forced here): those keep their own orders.
    /// </summary>
    private async Task OrderOnShownMap(List<Entity> units, List<Entity> others, Vector3 to, string name)
    {
        In.Select(units.Select(u => u.Id));
        In.Select(others.Select(u => u.Id), add: true);
        Check(In.Selection.Count == units.Count, $"{name} : une sélection ne garde jamais d'entité d'une autre carte");
        var before = others.Select(u => u.TargetPos).ToList();
        foreach (var u in others) In.Selection.Add(u.Id);
        In.OrderAt(to, false);
        await Ticks(3);
        Check(units.All(u => u.Order == OrderKind.Move) && others.Select(u => u.TargetPos).SequenceEqual(before),
              $"{name} : un ordre part, ses {units.Count(u => u.Order == OrderKind.Move)}/{units.Count} unités bougent, celles des autres cartes gardent leur destination");
    }

    /// <summary>The map's name on its tab.</summary>
    private string TabTitle(int theatre) =>
        Hud.Tabs!.TabButton(theatre).FindChildren("*", "Label", true, false).Cast<Label>().FirstOrDefault()?.Text ?? "";
}
