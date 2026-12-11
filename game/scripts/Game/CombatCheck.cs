using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// --combatcheck DOSSIER (in the sandbox of --theatre test): the combat lot of manques-genre.md in the real client. Our line holds a
/// point: soldiers on Defensive, tanks on StandGround, artillery behind; a packed column of enemy soldiers halts in
/// sight of the guns, then charges. Captures the stance buttons, the shells in flight, a blast, and the line after the fight; checks that a shell hit
/// several soldiers at once, that the tanks never moved and that the soldiers came back to their post, then quits.
/// </summary>
public sealed partial class CombatCheck : Node
{
    private readonly MatchScene _match;
    private readonly string _dir;
    private readonly List<string> _failures = new();

    public CombatCheck(MatchScene match, string dir)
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
            GD.PrintErr($"COMBATCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(10);
        var sim = _match.Sim;
        int me = MatchScene.LocalPlayer;
        _match.Driver.Speed = 0;
        var soldiers = Line(sim, me, "infantry", 42, 44, 6);
        var tanks = Line(sim, me, "tank", 43, 46, 2);
        var guns = Line(sim, me, "artillery", 38, 45, 3);
        var column = new List<int>();
        for (int i = 0; i < 16; i++) column.Add(sim.SandboxSpawnUnit("infantry", 1, new FixVec2(Fix.Cents(4650 + i % 4 * 70), Fix.Cents(4450 + i / 4 * 70))).Id);
        var middle = SimBridge.ToWorld(FixVec2.TileCenter(48, 48));
        _match.SwitchTheatre(Simulation.Ground, middle);
        await Frames(60);
        _match.Camera.SetZoom(14);
        _match.Camera.LookAtPoint(middle);

        _match.Driver.Submit(Command.SetStance(me, soldiers, UnitStance.Defensive));
        _match.Driver.Submit(Command.SetStance(me, tanks, UnitStance.StandGround));
        _match.Driver.Speed = 1;
        await Frames(10);
        _match.PlayerInput.Select(soldiers);
        await Frames(10);
        Expect(_match.Hud.Buttons.FirstOrDefault(b => b.Slot == CommandGrid.DefensiveSlot)?.Badge?.Invoke() == "●", "les soldats montrent la posture défensive dans la grille");
        await Shot("postures-grille.png");
        var posts = soldiers.ToDictionary(id => id, id => sim.Get(id)!.Position);
        var tankAt = tanks.ToDictionary(id => id, id => sim.Get(id)!.Position);

        // The column halts packed in the guns' sight: the first shell falls on a still crowd, then it charges the line.
        await SimSeconds(20, until: () => sim.Shells.Count > 0);
        Expect(sim.Shells.Count > 0, "l'artillerie tire des obus");
        await Frames(6);
        await Shot("obus-en-vol.png");
        int fired = sim.Shells.Count > 0 ? sim.Shells[0].ImpactTick : sim.Tick;
        await SimSeconds(5, until: () => sim.Tick > fired);
        await Frames(3);
        await Shot("impact-zone.png");
        int hurt = column.Count(id => sim.Get(id) is not { } e || e.Hp < sim.UnitDef(e).Hp);
        Expect(hurt >= 2, $"un obus touche plusieurs soldats de la colonne ({hurt})");
        _match.Driver.Submit(Command.AttackMove(1, column.Where(id => sim.Get(id) != null).ToArray(), FixVec2.TileCenter(36, 48)));

        await SimSeconds(40, until: () => column.All(id => sim.Get(id) == null));
        await SimSeconds(25, until: () => soldiers.All(id => sim.Get(id) is not { } e || e.Order == OrderKind.Idle && !e.AutoEngaged));
        await SimSeconds(2);
        _match.PlayerInput.Select([]);
        await Shot("apres-combat.png");
        Expect(tanks.Where(id => sim.Get(id) != null).All(id => FixVec2.Distance(sim.Get(id)!.Position, tankAt[id]) < Fix.Cents(60)), "les blindés en « tenir la position » n'ont pas bougé");
        var back = soldiers.Where(id => sim.Get(id) != null).ToList();
        string gaps = string.Join(" ", back.Select(id => $"{FixVec2.Distance(sim.Get(id)!.Position, posts[id]).ToDoubleForDisplay():0.0}/{sim.Get(id)!.Order}"));
        Expect(back.All(id => FixVec2.Distance(sim.Get(id)!.Position, posts[id]) < Fix.FromInt(2)), $"les soldats défensifs sont revenus à leur poste ({back.Count} debout, écarts {gaps})");

        foreach (var f in _failures) GD.PrintErr("  " + f);
        GD.Print(_failures.Count == 0 ? "COMBATCHECK OK" : $"COMBATCHECK ÉCHEC : {_failures.Count} contrôle(s)");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        GD.Print($"  {(ok ? "ok" : "ÉCHEC")} : {what}");
        if (!ok) _failures.Add(what);
    }

    /// <summary>A file of <paramref name="count"/> units across the field, two tiles apart.</summary>
    private static int[] Line(Simulation sim, int owner, string key, int x, int y, int count) =>
        Enumerable.Range(0, count).Select(i => sim.SandboxSpawnUnit(key, owner, FixVec2.TileCenter(x, y + 2 * i)).Id).ToArray();

    private async Task SimSeconds(int seconds, System.Func<bool>? until = null)
    {
        int end = _match.Sim.Tick + seconds * Simulation.TicksPerSecond;
        while (_match.Sim.Tick < end && until?.Invoke() != true) await Frames(1);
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
