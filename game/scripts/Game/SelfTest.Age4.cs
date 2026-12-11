using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The fourth map in the client, first part (lot 5a of plan-technique-age4.md), in the sandbox of --theatre galaxy: the
/// Earth, the real orbit and system, and the real galaxy of lot 3 opened to both players. The galaxy is drawn as its own
/// board (black hole, stars, dead stars, nebulae, ruins; no name, no zone, no grid) with the space sky and camera, under a
/// black fog that hides the scenery not yet explored and the opponent; its minimap; a fourth tab. Replicators are
/// selected with a box and moved, a Stellar collector is offered by their grid, accepted in the disk of our home star and
/// refused beyond it, then built; F6 and the tab come back to the galaxy, and no order sent mixes two maps.
/// Capture age4-rendu-galaxie.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age4Maps()
    {
        await RestartWithTheatre(MatchScene.GalaxySandbox);
        _sent.Clear();
        var views = _match.Views;
        int galaxy = views.Current;
        var t = Sim.Theatres[galaxy];
        var tabs = Hud.Tabs!;
        Check(views.Views.Count == 4 && t.Def.Key == GameContent.GalaxyTheatre && galaxy == 3
              && tabs is { Visible: true } && tabs.StateOf(galaxy) == "affiché" && TabTitle(galaxy) == "Bras galactique",
              $"--theatre galaxy : quatre cartes, la galaxie affichée, un quatrième onglet « {TabTitle(galaxy)} »");
        Check(_match.World.Space && _match.ShownEnvironment != null && _match.Camera.Camera.Far >= 1000f && _match.Camera.MapSize == new Vector2(t.Map.Width, t.Map.Height),
              $"galaxie : ciel et caméra de l'espace, à la taille de la carte ({t.Map.Width} cases)");
        GalaxyBoardChecks(galaxy);
        LayoutCheck("bras galactique");
        Check(Visuals(views.View).All(id => Sim.Get(id) is not { } e || e.Theatre == galaxy), "la vue de la galaxie ne dessine que ses entités");
        GalaxyFogChecks(galaxy);
        await Frames(10);
        Save(Shot("age4-rendu-galaxie"));

        // Select the Replicators with a box and move them: nothing moves on the other maps.
        var replicators = Own(e => e.Kind == EntityKind.Unit && e.Theatre == galaxy && Sim.UnitDef(e).Key == GameContent.ReplicatorKey).ToList();
        var fleets = Own(e => e.Kind == EntityKind.Unit && e.Theatre != galaxy && In.IsMilitary(e)).ToList();
        var centre = replicators.Aggregate(Vector3.Zero, (a, u) => a + SimBridge.ToWorld(u.Position)) / replicators.Count;
        await BoxAround(replicators);
        Check(replicators.Count == 2 && In.Selection.Count == 2 && In.Selection.All(id => Sim.Get(id)?.Theatre == galaxy),
              $"galaxie : sélection au cadre des deux Réplicateurs ({In.Selection.Count})");
        RightClick(Ground(centre.X + 4, centre.Z + 3));
        await Ticks(3);
        Check(replicators.All(u => u.Order == OrderKind.Move) && fleets.All(u => u.Order == OrderKind.Idle),
              "galaxie : clic droit, les Réplicateurs partent, rien ne bouge sur les autres cartes");

        await CollectorNearStar(galaxy, replicators);

        // F6 from the galaxy goes round to the Earth; the fourth tab brings the galaxy back with its camera.
        var focus = _match.Camera.Focus;
        Key(MatchScene.SwitchKey);
        await Until(() => views.Current == Kardashev.Sim.Simulation.Ground, 20);
        Check(views.Current == Kardashev.Sim.Simulation.Ground && !views.Views[galaxy].Visible && In.Selection.Count == 0,
              "F6 depuis la galaxie : la Terre, sélection propre à la carte (vide)");
        var soldiers = Own(e => e.Kind == EntityKind.Unit && e.Theatre == Kardashev.Sim.Simulation.Ground && In.IsMilitary(e)).ToList();
        await OrderOnShownMap(soldiers, replicators, new Vector3(6, 0, 14), "Terre (partie à quatre cartes)");
        Click(tabs.TabButton(galaxy).GetGlobalRect().GetCenter());
        await Until(() => views.Current == galaxy, 20);
        await Until(() => !_match.Settling, 200);
        Check(views.Current == galaxy && _match.World.GetNodeOrNull("GalaxyBoard") != null && _match.Camera.Focus.DistanceTo(focus) < 0.01f,
              "onglet « Bras galactique » : retour sur la galaxie et sa caméra");
        Check(_sent.Count >= 3 && _sent.All(SingleTheatre) && _sent.Select(c => (c.Units.Length > 0 ? Sim.Get(c.Units[0])?.Theatre : null)).Distinct().Count() >= 2, $"quatre cartes : aucun ordre envoyé ne mélange deux cartes ({_sent.Count} ordres, sur {_sent.Select(c => (c.Units.Length > 0 ? Sim.Get(c.Units[0])?.Theatre : null)).Distinct().Count()} cartes)");
    }

    /// <summary>
    /// The galaxy's board, read from the real map: the black hole at the map's hub, one node per star of the map, no
    /// name, no grid on the plate; its minimap shows the black hole, the stars in their colours, and no grid line.
    /// </summary>
    private void GalaxyBoardChecks(int galaxy)
    {
        var world = _match.World;
        var board = world.GetNodeOrNull<Node3D>("GalaxyBoard");
        Check(board != null && world.GetNodeOrNull("SpaceBoard") == null && world.GetNodeOrNull("SolarBoard") == null && world.GetNodeOrNull("Terrain") == null,
              "galaxie : dessinée par son propre plateau, ni en terrain, ni en orbite, ni en système");
        if (board == null) return;
        var t = Sim.Theatres[galaxy];
        var hole = board.GetNodeOrNull<Node3D>("BlackHoleGroup/BlackHole");
        int stars = board.GetChildren().Count(n => n.Name.ToString().StartsWith("Star"));
        Check(hole != null && hole.Position.IsEqualApprox(new Vector3(t.Hub.X, 0, t.Hub.Y)) && stars == t.Stars.Count && stars >= 4 * Sim.Players.Count,
              $"galaxie : le trou noir au centre de la carte, une étoile dessinée par étoile de la carte ({stars}/{t.Stars.Count})");
        var labels = board.FindChildren("*", "Label3D", true, false).Cast<Label3D>().Select(l => l.Text).ToList();
        var plate = board.GetNodeOrNull<MeshInstance3D>("Plate")?.MaterialOverride as ShaderMaterial;
        Check(labels.Count == 0 && plate != null && plate.GetShaderParameter("line_alpha").AsSingle() == 0f,
              $"galaxie : ni nom ni quadrillage sur le plateau ({string.Join(", ", labels)})");

        var image = world.MinimapImage();
        var core = image.GetPixel(t.Hub.X, t.Hub.Y);
        var home = t.Stars.First(s => s.Seat == MatchScene.LocalPlayer);
        var (sx, sy) = (home.Centre.TileX, home.Centre.TileY);
        var star = image.GetPixel(sx, sy);
        Check(core.R < 0.1f && core.G < 0.1f && Close(star, GalaxyBoard.StarColour(home.Kind)),
              $"mini-carte de la galaxie : trou noir au centre ({core}), notre étoile dans sa couleur ({star})");
    }

    /// <summary>Two colours equal to the 8 bits of an image.</summary>
    private static bool Close(Color a, Color b) => Mathf.Abs(a.R - b.R) < 0.01f && Mathf.Abs(a.G - b.G) < 0.01f && Mathf.Abs(a.B - b.B) < 0.01f;

    /// <summary>
    /// Black at the start (decision 78): the opponent's Citadel and Replicators stay hidden, and so does its home star,
    /// drawn only once explored; ours shows, our Citadel seeing it.
    /// </summary>
    private void GalaxyFogChecks(int galaxy)
    {
        var view = _match.Views.View;
        var t = Sim.Theatres[galaxy];
        var foes = Sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.Theatre == galaxy && e.Kind != EntityKind.ResourceNode).ToList();
        Check(foes.Count >= 3 && foes.All(e => !view.Fog.CanSee(e)) && foes.Where(e => view.Visuals.ContainsKey(e.Id)).All(e => !view.Visuals[e.Id].Root.Visible),
              $"brouillard de la galaxie : la Citadelle et les Réplicateurs ennemis restent cachés ({foes.Count})");
        var board = _match.World.GetNode<Node3D>("GalaxyBoard");
        Node3D StarNode(int seat) => board.GetNode<Node3D>($"Star{t.Stars.Select((s, i) => (s, i)).First(p => p.s.Seat == seat && p.s.Kind == Kardashev.Sim.World.StarKind.YellowDwarf).i}");
        var foeStar = t.Stars.First(s => s.Seat == 1);
        Check(!view.Fog.IsExplored(foeStar.Centre.TileX, foeStar.Centre.TileY) && !StarNode(1).Visible && StarNode(MatchScene.LocalPlayer).Visible,
              "brouillard de la galaxie : l'étoile du foyer adverse n'est pas dessinée, la nôtre l'est");
        int hidden = board.GetChildren().OfType<Node3D>().Count(n => n.HasMeta(GalaxyBoard.SeenWithin) && !n.Visible);
        Check(hidden > board.GetChildren().Count(n => n.HasMeta(GalaxyBoard.SeenWithin)) / 2,
              $"brouillard de la galaxie : la plus grande part du décor reste à découvrir ({hidden} pièces cachées)");
        // Decision 84: our wormhole stands open beside our Citadel, the opponent's is not drawn, and there are more exits than players.
        var wormholes = _match.World.GetNodeOrNull<Node3D>("Wormholes");
        Node3D? Hole(int player) => wormholes?.GetNodeOrNull<Node3D>($"Wormhole{t.ExitOf(player)}");
        float Strength(Node3D? hole) => (hole?.GetNodeOrNull<MeshInstance3D>("Spiral")?.MaterialOverride as ShaderMaterial)?.GetShaderParameter("strength").AsSingle() ?? 0f;
        Check(wormholes != null && t.Exits.Count > Sim.Players.Count && Hole(MatchScene.LocalPlayer) is { Visible: true } own && Strength(own) >= 1f
              && Hole(1) is { Visible: false } && Strength(Hole(1)) < 1f,
              $"trou de ver : le nôtre ouvert près de la Citadelle, celui de l'adversaire non dessiné ({t.Exits.Count} sorties pour {Sim.Players.Count} joueurs)");
    }

    /// <summary>
    /// A Stellar collector by the player's path: offered by the Replicators' grid, accepted in the disk of our home star,
    /// refused just beyond its outer edge though the spot is open and seen, then built there.
    /// </summary>
    private async Task CollectorNearStar(int galaxy, System.Collections.Generic.List<Entity> replicators)
    {
        int me = MatchScene.LocalPlayer;
        var t = Sim.Theatres[galaxy];
        int def = Sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey), size = Sim.Content.Buildings[def].Size;
        var star = t.Stars.First(s => s.Seat == me && s.Kind == Kardashev.Sim.World.StarKind.YellowDwarf);
        var anchor = t.StartZones[me];
        int cx = star.Centre.TileX, cy = star.Centre.TileY, r = star.Outer + 1;
        var spot = Enumerable.Range(0, (2 * r + 1) * (2 * r + 1)).Select(i => (X: cx - r + i % (2 * r + 1), Y: cy - r + i / (2 * r + 1)))
            .Where(p => Sim.CanBuildAt(me, galaxy, def, p.X, p.Y))
            .OrderBy(p => (p.X - anchor.AnchorX) * (p.X - anchor.AnchorX) + (p.Y - anchor.AnchorY) * (p.Y - anchor.AnchorY)).First();
        _match.Driver.Speed = 8;
        await Explore(galaxy, spot.X, spot.Y, size);
        _match.Driver.Speed = 1;
        In.Select(replicators.Select(u => u.Id));
        await Frames(2);
        Slot(Ui.CommandGrid.SlotOf[GameContent.StellarCollectorKey])?.OnUse(false);
        bool offered = In.BuildDef == def, inside = In.CanPlaceHere(spot.X, spot.Y, size);
        // Beyond the outer edge, on the ray from the star through the spot: open space, explored, but out of the disk.
        var ray = new Vector2(spot.X - cx, spot.Y - cy).Normalized() * (star.Outer + 3);
        var (ox, oy) = (cx + (int)ray.X, cy + (int)ray.Y);
        await Explore(galaxy, ox, oy, size);
        // Open, explored, outside the other seats' start zones: the only reason left to refuse it is the disk.
        bool open = t.Map.CanPlace(ox, oy, size) && !t.StartZones.Where((_, seat) => seat != me).Any(z => z.Overlaps(ox, oy, size))
            && Enumerable.Range(0, size * size).All(i => _match.Views.View.Fog.IsExplored(ox + i % size, oy + i / size));
        bool beyond = open && !Sim.CanBuildAt(me, galaxy, def, ox, oy) && !In.CanPlaceHere(ox, oy, size);
        In.CancelMode();
        Check(offered && inside && beyond, $"Collecteur stellaire : proposé par les Réplicateurs ({offered}), accepté dans le disque de notre étoile ({inside}), refusé au-delà ({beyond})");

        Submit(Command.Build(me, replicators.Select(u => u.Id).ToArray(), def, spot.X, spot.Y));
        _match.Driver.Speed = 20;
        await Until(() => Own(e => e.Kind == EntityKind.Building && e.DefIndex == def && e.IsComplete).Any(), 3000, "Collecteur stellaire achevé");
        _match.Driver.Speed = 1;
        await Frames(5);
        var collector = Own(e => e.Kind == EntityKind.Building && e.DefIndex == def).FirstOrDefault();
        Check(collector is { IsComplete: true } && _match.Views.View.Visuals.ContainsKey(collector.Id) && Sim.StarsHeldBy(Sim.Players[me].Team, galaxy) >= 1,
              $"Collecteur stellaire achevé près de notre étoile, dessiné, l'étoile tenue ({Sim.StarsHeldBy(Sim.Players[me].Team, galaxy)})");
        _match.Camera.LookAtPoint(SimBridge.ToWorld(collector?.Position ?? star.Centre));
        await Frames(10);
        Save(Shot("age4-rendu-collecteur"));
        In.Select([]);
    }
}
