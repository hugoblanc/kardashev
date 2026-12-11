using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// --rulescheck DOSSIER (in the sandbox of --theatre test): the generic rules of the civilisations
/// (docs/design/civilisations/GABARIT.md, section 11) in the real client, on test units only this match has
/// (<see cref="AddProbes"/>). An enemy scout camouflaged by a grove stays undrawn while our scout sees its tile from six
/// tiles, and shows once ours walks up to it; a wounded swarm heals itself after its delay, and a workshop repairs a tank.
/// Captures each state, checks it, then quits.
/// </summary>
public sealed partial class RulesCheck : Node
{
    public const string Ranger = "probe_ranger", Swarm = "probe_swarm", Workshop = "probe_workshop";

    private readonly MatchScene _match;
    private readonly string _dir;
    private readonly List<string> _failures = new();

    public RulesCheck(MatchScene match, string dir)
    {
        _match = match;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    /// <summary>The test units: a camouflaged soldier, a tank that regenerates, a weaponless tank that repairs vehicles.</summary>
    public static void AddProbes(GameContent c)
    {
        var infantry = c.Units["infantry"];
        var tank = c.Units["tank"];
        c.Add(new UnitDef
        {
            Key = Ranger, Name = "Éclaireur camouflé (essai)", BaseUnit = "infantry", Cost = infantry.Cost, Hp = infantry.Hp, Armor = infantry.Armor,
            Speed = infantry.Speed, Damage = infantry.Damage, TrainTicks = infantry.TrainTicks,
            CamouflageForestTiles = 2, CamouflageSpotTiles = 4, CamouflageRevealTicks = 3 * Simulation.TicksPerSecond,
        });
        c.Add(new UnitDef
        {
            Key = Swarm, Name = "Nuée régénérante (essai)", BaseUnit = "tank", Cost = tank.Cost, Hp = tank.Hp, Armor = tank.Armor,
            Speed = tank.Speed, Radius = tank.Radius, Damage = tank.Damage, Range = tank.Range, TrainTicks = tank.TrainTicks,
            RegenPerSecond = 3, RegenDelayTicks = 8 * Simulation.TicksPerSecond,
        });
        c.Add(new UnitDef
        {
            Key = Workshop, Name = "Atelier mobile (essai)", BaseUnit = "tank", Cost = tank.Cost, Hp = tank.Hp, Armor = tank.Armor,
            Speed = tank.Speed, Radius = tank.Radius, TrainTicks = tank.TrainTicks,
            RepairPerSecond = 8, RepairRange = Fix.FromInt(4), HealArmor = [ArmorClass.Vehicle],
        });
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
            GD.PrintErr($"RULESCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(10);
        var sim = _match.Sim;
        int me = MatchScene.LocalPlayer;
        _match.Driver.Speed = 0;
        foreach (var (x, y) in new[] { (44, 39), (45, 39), (46, 39), (45, 38), (44, 38) }) sim.SandboxSpawnNode("forest", x, y);
        var hidden = sim.SandboxSpawnUnit(Ranger, 1, FixVec2.TileCenter(45, 41));
        var scout = sim.SandboxSpawnUnit("recon", me, FixVec2.TileCenter(51, 41));
        var swarm = sim.SandboxSpawnUnit(Swarm, me, FixVec2.TileCenter(43, 47));
        var tank = sim.SandboxSpawnUnit("tank", me, FixVec2.TileCenter(51, 47));
        sim.SandboxSpawnUnit(Workshop, me, FixVec2.TileCenter(53, 48));
        var middle = SimBridge.ToWorld(FixVec2.TileCenter(48, 42));
        _match.SwitchTheatre(Simulation.Ground, middle);
        await Frames(60);
        _match.Camera.SetZoom(19);
        _match.Camera.LookAtPoint(middle);
        // An ambush and a lookout: neither runs at what it sees.
        _match.Driver.Submit(Command.SetStance(1, [hidden.Id], UnitStance.StandGround));
        _match.Driver.Submit(Command.SetStance(me, [scout.Id], UnitStance.StandGround));
        _match.Driver.Speed = 1;
        await SimSeconds(4);

        var fog = _match.World.Fog;
        Expect(fog.IsVisible(hidden.Position.TileX, hidden.Position.TileY), "notre éclaireur voit la case de l'ennemi camouflé");
        Expect(sim.HiddenFrom(me, hidden), "l'ennemi près des arbres est caché à six cases");
        Expect(!fog.CanSee(hidden) && !Drawn(hidden), "l'ennemi camouflé n'est pas dessiné");
        Expect(sim.Get(scout.Id) is { } s && s.Hp == sim.MaxHp(s), "notre éclaireur n'est pas pris pour cible");
        _match.PlayerInput.Select([scout.Id]);
        await Shot("camouflage-cache.png");

        _match.Driver.Submit(Command.Move(me, [scout.Id], FixVec2.TileCenter(47, 42)));
        await SimSeconds(10, until: () => !sim.HiddenFrom(me, hidden));
        await Frames(4);
        Expect(!sim.HiddenFrom(me, hidden) && fog.CanSee(hidden) && Drawn(hidden), "l'ennemi camouflé apparaît quand notre éclaireur s'approche");
        await Shot("camouflage-repere.png");

        sim.SandboxWound(swarm, sim.MaxHp(swarm) * 3 / 10);
        sim.SandboxWound(tank, sim.MaxHp(tank) / 4);
        int swarmBefore = swarm.Hp, tankBefore = tank.Hp;
        _match.PlayerInput.Select([swarm.Id, tank.Id]);
        await Shot("regeneration-blesses.png");
        await SimSeconds(6);
        Expect(swarm.Hp == swarmBefore, $"la nuée ne régénère pas avant son délai ({swarm.Hp}/{swarmBefore})");
        Expect(tank.Hp > tankBefore, $"l'atelier répare le blindé ({tankBefore} puis {tank.Hp})");
        await SimSeconds(8);
        Expect(swarm.Hp > swarmBefore, $"la nuée régénère après son délai ({swarmBefore} puis {swarm.Hp})");
        await Shot("regeneration-soignes.png");

        foreach (var f in _failures) GD.PrintErr("  " + f);
        GD.Print(_failures.Count == 0 ? "RULESCHECK OK" : $"RULESCHECK ÉCHEC : {_failures.Count} contrôle(s)");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private bool Drawn(Entity e) => _match.World.Visuals.TryGetValue(e.Id, out var v) && v.Root.Visible;

    private void Expect(bool ok, string what)
    {
        GD.Print($"  {(ok ? "ok" : "ÉCHEC")} : {what}");
        if (!ok) _failures.Add(what);
    }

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
