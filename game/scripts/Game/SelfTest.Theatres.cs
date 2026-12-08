using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Several maps (lot 5a of plan-technique-age2.md): an age-1 match has no switch; in the sandbox with a test map
/// (--theatre test), F6 and the button switch maps, each map keeps its camera and selection, orders reach only the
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

        await RestartWithTheatre(MatchScene.TestTheatre);
        var views = _match.Views;
        int test = views.Current;
        Check(views.Views.Count == 2 && test == 1 && Sim.IsSandbox && Hud.TheatreButton is { Visible: true },
              "--theatre test : deux cartes, la carte de test affichée, bouton « Changer de carte »");
        LayoutCheck("avec deux cartes");
        Check(Visuals(views.View).All(id => Sim.Get(id) is not { } e || e.Theatre == test), "la vue de la carte de test ne dessine que ses entités");

        var fleet = Own(e => e.Kind == EntityKind.Unit && e.Theatre == test).ToList();
        var troops = Own(e => e.Kind == EntityKind.Unit && e.Theatre == Kardashev.Sim.Simulation.Ground).ToList();
        var soldiers = troops.Where(In.IsMilitary).ToList();
        var groundFoe = Sim.Entities.First(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && e.Theatre == Kardashev.Sim.Simulation.Ground && e.Position.TileX == 20);
        var testFoes = Sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.Theatre == test).ToList();
        Check(views.View.Fog.IsVisible(20, 20) && !views.View.Fog.CanSee(groundFoe) && !views.View.Visuals.ContainsKey(groundFoe.Id),
              "brouillard : un ennemi de la Terre posé sur une case vue de la carte de test n'y apparaît pas");
        Check(testFoes.Count > 0 && testFoes.All(e => !views.View.Fog.CanSee(e))
              && testFoes.Where(e => views.View.Visuals.ContainsKey(e.Id)).All(e => !views.View.Visuals[e.Id].Root.Visible),
              "brouillard : les ennemis hors de vue de la carte de test restent cachés");

        // Box selection and an order on the test map.
        await BoxAround(fleet);
        Check(In.Selection.Count == fleet.Count && In.Selection.All(id => Sim.Get(id)?.Theatre == test), $"carte de test : sélection au cadre de la flotte ({In.Selection.Count}/{fleet.Count})");
        RightClick(Ground(26, 20));
        await Ticks(3);
        Check(fleet.All(u => u.Order == OrderKind.Move) && troops.All(u => u.Order == OrderKind.Idle), "carte de test : clic droit, la flotte part, les troupes de la Terre ne bougent pas");
        Save(Shot("carte-test"));
        var testFocus = _match.Camera.Focus;
        var testSelection = In.Selection.ToList();

        // F6: the Earth, with its own camera and an empty selection.
        Key(MatchScene.SwitchKey);
        await Until(() => views.Current == Kardashev.Sim.Simulation.Ground, 20);
        Check(views.Current == Kardashev.Sim.Simulation.Ground && _match.World.Theatre == Kardashev.Sim.Simulation.Ground && !views.Views[test].Visible,
              "F6 : la Terre est affichée, la carte de test est cachée");
        Check(_match.Camera.MapSize == new Vector2(64, 64) && In.Selection.Count == 0, "Terre : caméra à la taille de la carte, sélection propre à la carte (vide)");
        Check(!_match.World.Fog.CanSee(groundFoe) && !_match.World.Visuals[groundFoe.Id].Root.Visible, "Terre : l'ennemi hors de vue reste caché");
        Key(Godot.Key.Comma, ctrl: true);
        await Frames(2);
        Check(In.Selection.Count == soldiers.Count && In.Selection.All(id => Sim.Get(id)?.Theatre == Kardashev.Sim.Simulation.Ground),
              $"Ctrl + virgule : les militaires inactifs de la carte affichée seulement ({In.Selection.Count})");
        // Units of the other map can never join the selection, and an order given while the selection still names
        // them (stale ids, forced here) carries only the units of the map shown.
        In.Select(fleet.Select(u => u.Id), add: true);
        Check(In.Selection.All(id => Sim.Get(id)?.Theatre == Kardashev.Sim.Simulation.Ground), "une sélection ne garde jamais d'entité d'une autre carte");
        var fleetTargets = fleet.Select(u => u.TargetPos).ToList();
        foreach (var u in fleet) In.Selection.Add(u.Id);
        In.OrderAt(new Vector3(6, 0, 14), false);
        await Ticks(3);
        Check(soldiers.All(u => u.Order == OrderKind.Move) && fleet.Select(u => u.TargetPos).SequenceEqual(fleetTargets),
              "Terre : clic droit, les troupes partent, la flotte de la carte de test garde son ordre");
        await Settled();
        Save(Shot("carte-terre"));

        // The button: back to the test map, its camera and selection as they were left.
        Click(Hud.TheatreButton!.GetGlobalRect().GetCenter());
        await Until(() => views.Current == test, 20);
        Check(views.Current == test && _match.Camera.MapSize == new Vector2(96, 80), "bouton : retour sur la carte de test, caméra à sa taille");
        Check(In.Selection.SequenceEqual(testSelection), "retour : la sélection de la carte de test est retrouvée");
        await Until(() => !_match.Settling, 200);
        Check(_match.Camera.Focus.DistanceTo(testFocus) < 0.01f, "retour : la caméra reprend là où on l'avait laissée");
        Check(fleet.All(u => _match.World.Visuals.TryGetValue(u.Id, out var v) && new Vector2(v.Root.Position.X, v.Root.Position.Z).DistanceTo(new Vector2(SimBridge.ToWorld(u.Position).X, SimBridge.ToWorld(u.Position).Z)) < 0.6f),
              "retour : les modèles de la carte de test ont rattrapé la simulation");
        Check(_sent.Count > 0 && _sent.All(SingleTheatre), $"aucun ordre envoyé ne mélange deux cartes ({_sent.Count} ordres)");

        await RestartWithTheatre(MatchScene.OrbitTheatre);
        var spaceSky = _match.ShownEnvironment;
        Check(_match.World.Space && spaceSky != null && _match.Camera.Camera.Far >= 1000f, "--theatre orbit : plateau spatial, ciel et caméra de l'espace");
        LayoutCheck("plateau spatial");
        Save(Shot("carte-orbite"));
        In.Select(Own(e => e.Kind == EntityKind.Unit && _match.Views.Shows(e)).Select(e => e.Id));
        RightClick(Ground(30, 26));
        await Ticks(3);
        Check(Own(e => e.Kind == EntityKind.Unit && _match.Views.Shows(e)).All(u => u.Order == OrderKind.Move), "plateau spatial : clic droit, la flotte part");
        await Frames(20);
        Save(Shot("carte-orbite-ordre"));
        Key(MatchScene.SwitchKey);
        await Until(() => !_match.World.Space, 20);
        Check(!_match.World.Space && _match.ShownEnvironment != spaceSky && _match.Camera.Camera.Far < 1000f, "F6 depuis l'espace : la Terre retrouve son ciel et sa caméra");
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
