using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// --workercheck DOSSIER: plays Hugo's complaint in the real client. Five workers are selected and sent to the
/// nearest tree, like a right-click; captures the forest once they have settled, later at work, and the
/// headquarters where the carriers drop their wood. Prints how many work on each tree, then quits.
/// </summary>
public sealed partial class WorkerCheck : Node
{
    private readonly MatchScene _match;
    private readonly string _dir;

    public WorkerCheck(MatchScene match, string dir)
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
            GD.PrintErr($"WORKERCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(5);
        var sim = _match.Sim;
        var workers = sim.Entities.Where(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Kind == EntityKind.Unit && sim.UnitDef(e).CanGather).Take(5).ToList();
        var tree = sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && sim.NodeDef(e).Key == "forest")
            .OrderBy(e => Kardashev.Sim.Math.FixVec2.DistanceSquared(e.Position, workers[0].Position).Raw).First();
        _match.PlayerInput.Select(workers.Select(w => w.Id));
        _match.Driver.Submit(Command.Interact(MatchScene.LocalPlayer, workers.Select(w => w.Id).ToArray(), tree.Id));

        var forest = SimBridge.ToWorld(tree.Position);
        _match.Camera.SetZoom(9);
        _match.Camera.LookAtPoint(forest);
        await SimSeconds(10);
        bool spread = Report(workers, "10 s");
        await Shot("foret-10s.png");
        await SimSeconds(50);
        _match.Camera.LookAtPoint(forest);
        Report(workers, "60 s");
        await Shot("foret-60s.png");

        var hq = sim.Entities.First(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters);
        _match.Camera.LookAtPoint(SimBridge.ToWorld(hq.Position));
        var near = Kardashev.Sim.Math.Fix.FromInt(25);
        await SimSeconds(20, until: () => workers.Count(w => w.Order == OrderKind.ReturnCargo && Kardashev.Sim.Math.FixVec2.DistanceSquared(w.Position, hq.Position) < near) >= 2);
        await Shot("depot.png");
        GD.Print(spread ? "WORKERCHECK OK" : "WORKERCHECK ÉCHEC : plus de deux ouvriers sur un arbre");
        GetTree().Quit(spread ? 0 : 1);
    }

    /// <summary>Prints the workers per tree; true when no tree has more than two.</summary>
    private static bool Report(System.Collections.Generic.List<Entity> workers, string when)
    {
        var groups = workers.Where(w => w.Order == OrderKind.Gather).GroupBy(w => w.TargetId).Select(g => g.Count()).ToList();
        GD.Print($"  {when} : ouvriers par arbre {string.Join(", ", groups)}");
        return groups.All(n => n <= 2);
    }

    /// <summary>Waits for this much game time (run at x4, then back to normal speed so the picture shows real motion), or until the condition holds.</summary>
    private async Task SimSeconds(int seconds, System.Func<bool>? until = null)
    {
        int end = _match.Sim.Tick + seconds * Sim.Simulation.TicksPerSecond;
        _match.Driver.Speed = 4;
        while (_match.Sim.Tick < end && until?.Invoke() != true) await Frames(1);
        _match.Driver.Speed = 1;
        await Frames(20);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        string path = System.IO.Path.Combine(_dir, name);
        if (NoWindow.Capture(GetViewport(), path) is not { } img) return;
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path} (tick {_match.Sim.Tick})" : $"échec de la capture {name} : {err}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
