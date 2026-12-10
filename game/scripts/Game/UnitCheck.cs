using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// --unitcheck DOSSIER: the ground units of docs/design/unites-sol-age1.md in a real fight, in the sandbox of
/// --theatre test. Two mixed armies of every ground unit meet in the middle of the Earth; captures the clash, the
/// medics at work and the scout cars on the artillery, checks that every new unit fired or healed, then quits.
/// </summary>
public sealed partial class UnitCheck : Node
{
    private static readonly (string Key, int Count)[] Army =
    [
        ("infantry", 6), (GameContent.SniperKey, 3), (GameContent.MedicKey, 2), ("tank", 2),
        ("drone", 2), (GameContent.ReconKey, 2), (GameContent.AntiAirKey, 1), ("artillery", 1),
    ];

    private readonly MatchScene _match;
    private readonly string _dir;
    private readonly HashSet<string> _acted = new();
    /// <summary>The tick of the last look at the units (<see cref="Watch"/>).</summary>
    private int _watchedTick;

    public UnitCheck(MatchScene match, string dir)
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
            GD.PrintErr($"UNITCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(10);
        var sim = _match.Sim;
        _match.Driver.Speed = 0;
        var own = Spawn(sim, MatchScene.LocalPlayer, 40, 48, +1);
        var foe = Spawn(sim, 1, 56, 48, -1);
        var middle = SimBridge.ToWorld(new FixVec2(Fix.FromInt(48), Fix.FromInt(48)));
        // The sandbox opens on its test map: the armies stand on the Earth.
        _match.SwitchTheatre(Simulation.Ground, middle);
        await Frames(60);
        _match.Camera.SetZoom(16);
        _match.Camera.LookAtPoint(middle);
        await Frames(20);
        await Shot("unites-avant-combat.png");

        _match.Driver.Submit(Command.AttackMove(MatchScene.LocalPlayer, own, FixVec2.TileCenter(60, 48)));
        _match.Driver.Submit(Command.AttackMove(1, foe, FixVec2.TileCenter(36, 48)));
        _match.Driver.Speed = 1;
        _watchedTick = sim.Tick;
        await SimSeconds(5);
        await Shot("unites-combat-mixte.png");
        await SimSeconds(6);
        _match.Camera.SetZoom(10);
        _match.Camera.LookAtPoint(middle);
        await Frames(10);
        await Shot("unites-combat-rapproche.png");
        await SimSeconds(25, until: () => own.All(id => sim.Get(id) == null) || foe.All(id => sim.Get(id) == null));
        await Shot("unites-apres-combat.png");

        string[] expected = [GameContent.SniperKey, GameContent.MedicKey, GameContent.ReconKey, GameContent.AntiAirKey];
        var missing = expected.Where(k => !_acted.Contains(k)).ToList();
        GD.Print($"  ont tiré ou soigné : {string.Join(", ", _acted.OrderBy(k => k))}");
        GD.Print(missing.Count == 0 ? "UNITCHECK OK" : $"UNITCHECK ÉCHEC : sans action {string.Join(", ", missing)}");
        GetTree().Quit(missing.Count == 0 ? 0 : 1);
    }

    /// <summary>
    /// Every unit that fired or healed since the last look (both set LastAttackTick): a frame may run several ticks when
    /// the machine is busy, so the window is the ticks run since then, not the last one.
    /// </summary>
    private void Watch()
    {
        var sim = _match.Sim;
        foreach (var e in sim.Entities)
            if (e.Alive && e.Kind == EntityKind.Unit && e.LastAttackTick >= _watchedTick) _acted.Add(sim.UnitDef(e).Key);
        _watchedTick = sim.Tick;
    }

    /// <summary>One army in ranks, front toward the enemy: fighters ahead, artillery and medics behind.</summary>
    private static int[] Spawn(Simulation sim, int owner, int x, int y, int toward)
    {
        var ids = new List<int>();
        int row = 0;
        foreach (var (key, count) in Army)
        {
            int depth = key is "artillery" or GameContent.MedicKey ? -3 : key is "infantry" or "tank" ? 0 : -1;
            for (int i = 0; i < count; i++)
                ids.Add(sim.SandboxSpawnUnit(key, owner, FixVec2.TileCenter(x + toward * depth, y - 6 + (row + i) % 13)).Id);
            row += count;
        }
        return ids.ToArray();
    }

    private async Task SimSeconds(int seconds, System.Func<bool>? until = null)
    {
        int end = _match.Sim.Tick + seconds * Simulation.TicksPerSecond;
        while (_match.Sim.Tick < end && until?.Invoke() != true) { await Frames(1); Watch(); }
        await Frames(2);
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
