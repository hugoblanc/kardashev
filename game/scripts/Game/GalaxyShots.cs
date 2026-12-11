using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// --galaxyshots DOSSIER (with --theatre galaxy, --players N, --seed S): the captures of the galaxy's board for Hugo's
/// validation H1 (lot 5a of plan-technique-age4.md). On the sandbox's real galaxy of N seats: the arrival under the black
/// fog, then our two probes explore toward the black hole and a neighbour for a minute and a half of game time (two
/// trails of the board explored; the second probe is the sandbox's watch probe, which a real arrival does not have), then the fog lifted (the whole board, and the black hole up close). The file names carry the
/// seats, the seed and the window size; quits once done.
/// </summary>
public sealed partial class GalaxyShots : Node
{
    private readonly MatchScene _match;
    private readonly string _dir;
    private string _prefix = "";

    public GalaxyShots(MatchScene match, string dir)
    {
        _match = match;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        _ = Guarded();
    }

    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"GALAXYSHOTS ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(30);
        var sim = _match.Sim;
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        if (galaxy < 0 || _match.Views.Current != galaxy)
        {
            GD.PrintErr("GALAXYSHOTS ÉCHEC : la galaxie n'est pas affichée (lancer avec --theatre galaxy)");
            GetTree().Quit(1);
            return;
        }
        // The window's size, not the viewport's: the canvas stretches to 1600x900 whatever the window.
        var size = DisplayServer.WindowGetSize();
        _prefix = $"galaxie-{sim.Players.Count}j-graine{_match.Options.Seed}-{size.X}x{size.Y}";
        _match.Camera.EdgeScroll = false;
        await Shot("1-arrivee");

        var t = sim.Theatres[galaxy];
        // Our wormhole up close while the Citadel's arrival still flashes, then the sweep of a whole board.
        var camera = (_match.Camera.Focus, _match.Camera.Distance);
        _match.Camera.LookAtPoint(Render.WormholeView.ExitPoint(t, t.ExitOf(MatchScene.LocalPlayer)));
        _match.Camera.SetZoom(26f);
        await Frames(6);
        await Shot("0-trou-de-ver");
        _match.Camera.LookAtPoint(camera.Focus);
        _match.Camera.SetZoom(camera.Distance);
        var hole = new Vector3(t.Hub.X, 0, t.Hub.Y);
        var probes = sim.Entities.Where(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Theatre == galaxy && e.Kind == EntityKind.Unit
            && sim.UnitDef(e).Key == GameContent.GalacticProbeKey).ToList();
        var citadel = SimBridge.ToWorld(sim.Entities.First(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Theatre == galaxy
            && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.CitadelKey).Position);
        // One probe to the black hole's edge, the other along the ring of seats, toward the next gap.
        var toHole = (hole - citadel).Normalized();
        var legs = new[]
        {
            hole - toHole * (t.Galaxy!.AccretionOuter + 4),
            hole + (citadel - hole).Rotated(Vector3.Up, Mathf.Pi / Mathf.Max(2, sim.Players.Count)) * 0.85f,
        };
        for (int i = 0; i < probes.Count && i < legs.Length; i++)
            _match.Driver.Submit(Command.Move(MatchScene.LocalPlayer, [probes[i].Id], ToFix(legs[i], t.Map)));
        await SimSeconds(90);
        WholeBoard(hole);
        await Shot("2-mi-explore");

        _match.Views.View.Fog.Disabled = true;
        _match.Views.View.Fog.Refresh();
        await Frames(10);
        await Shot("3-revele");
        _match.Camera.LookAtPoint(hole);
        _match.Camera.SetZoom(t.Galaxy.AccretionOuter * 4.2f);
        await Frames(10);
        await Shot("4-revele-trou-noir");
        GD.Print("GALAXYSHOTS OK");
        GetTree().Quit(0);
    }

    /// <summary>The widest zoom, looking at the black hole: the whole arm on screen.</summary>
    private void WholeBoard(Vector3 hole)
    {
        // The camera leans: looking a little below the hole keeps the near edge of the board above the bottom panel.
        // The player's widest zoom: the whole board, its far corners included, between the two HUD bars.
        var cam = _match.Camera;
        cam.LookAtPoint(hole + new Vector3(0, 0, cam.MapSize.Y * 0.11f));
        cam.SetZoom(cam.MaxDistance);
    }

    private static FixVec2 ToFix(Vector3 p, Kardashev.Sim.World.Map map) =>
        FixVec2.TileCenter(Mathf.Clamp((int)p.X, 2, map.Width - 3), Mathf.Clamp((int)p.Z, 2, map.Height - 3));

    private async Task SimSeconds(int seconds)
    {
        int end = _match.Sim.Tick + seconds * Sim.Simulation.TicksPerSecond;
        _match.Driver.Speed = 8;
        while (_match.Sim.Tick < end) await Frames(1);
        _match.Driver.Speed = 1;
        await Frames(20);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        string path = System.IO.Path.Combine(_dir, $"{_prefix}-{name}.png");
        if (NoWindow.Capture(GetViewport(), path) is not { } img) return;
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path} (tick {_match.Sim.Tick})" : $"échec de la capture {name} : {err}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
