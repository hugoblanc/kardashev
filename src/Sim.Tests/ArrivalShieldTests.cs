using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The arrival shield (Simulation.ArrivalShield.cs): what a way back to a lost map delivers takes no damage for
/// ArrivalShieldTicks, so the player who comes back has time to rebuild instead of losing it in seconds.
/// </summary>
public class ArrivalShieldTests
{
    private static Simulation Orbit() =>
        Simulation.Create(new MatchSetup { Seed = 7, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });

    private static Entity Dock(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);

    /// <summary>Any live unit of the other player stands for the attacker: DealDamage does not check the range.</summary>
    private static Entity Attacker(Simulation sim, int player) =>
        sim.Entities.First(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Unit);

    private static Entity ModuleDock(Simulation sim)
    {
        var pad = sim.Place(0, GameContent.LaunchPadKey);
        var module = sim.Content.Units["station_module"];
        sim.Give(0, 0, 5000, 5000);
        sim.RunCollect(2, Command.Delete(0, [Dock(sim, 0).Id]));
        sim.RunCollect(module.TrainTicks + Seconds(2), Command.Train(0, pad.Id, module.Index));
        return Dock(sim, 0);
    }

    private static Entity CapsuleSite(Simulation sim)
    {
        var capsule = sim.Content.Units["return_capsule"];
        sim.Give(0, 0, 5000, 5000);
        sim.RunCollect(2, Command.Delete(0, [sim.Hq(0).Id]));
        sim.RunCollect(capsule.TrainTicks + Seconds(2), Command.Train(0, Dock(sim, 0).Id, capsule.Index));
        return sim.Entities.Single(e => e.Alive && e.Owner == 0 && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Building);
    }

    [Fact]
    public void A_dock_brought_by_a_station_module_takes_no_damage()
    {
        var sim = Orbit();
        var dock = ModuleDock(sim);
        Assert.True(sim.IsShielded(dock));
        int hp = dock.Hp;
        sim.DealDamage(Attacker(sim, 1), 500, [], dock);
        Assert.Equal(hp, dock.Hp);
    }

    [Fact]
    public void A_government_site_brought_by_a_capsule_takes_no_damage()
    {
        var sim = Orbit();
        var site = CapsuleSite(sim);
        Assert.True(sim.IsShielded(site));
        int hp = site.Hp;
        sim.DealDamage(Attacker(sim, 1), 500, [], site);
        Assert.Equal(hp, site.Hp);
    }

    [Fact]
    public void The_dock_opened_by_the_planetary_project_has_no_shield()
    {
        var sim = Orbit();
        var dock = Dock(sim, 1);
        Assert.False(sim.IsShielded(dock));
        int hp = dock.Hp;
        sim.DealDamage(Attacker(sim, 0), 500, [], dock);
        Assert.True(dock.Hp < hp, "the hit went through");
    }

    [Fact]
    public void The_shield_falls_after_90_seconds()
    {
        var sim = Orbit();
        var dock = ModuleDock(sim);
        sim.RunCollect(Simulation.ArrivalShieldTicks - Seconds(3));
        Assert.True(sim.IsShielded(dock));
        sim.RunCollect(Seconds(4));
        Assert.False(sim.IsShielded(dock));
        int hp = dock.Hp;
        sim.DealDamage(Attacker(sim, 1), 500, [], dock);
        Assert.True(dock.Hp < hp, "the hit went through");
    }

    [Fact]
    public void The_shield_falls_as_soon_as_its_holder_attacks()
    {
        var sim = Orbit();
        var dock = ModuleDock(sim);
        var enemy = Attacker(sim, 1);
        sim.DealDamage(dock, 1, [], enemy);
        Assert.False(sim.IsShielded(dock));
        int hp = dock.Hp;
        sim.DealDamage(enemy, 500, [], dock);
        Assert.True(dock.Hp < hp, "the hit went through");
    }

    /// <summary>The real case of an armed holder: the capsule's Centre de gouvernement, once built, shoots and loses its shield.</summary>
    [Fact]
    public void A_finished_government_loses_its_shield_at_its_first_shot()
    {
        var sim = Orbit();
        var site = CapsuleSite(sim);
        var army = sim.Entities.Where(e => e.Alive && e.Owner == 1 && e.Theatre == Simulation.Ground && e.Kind == EntityKind.Unit
                                           && sim.UnitDef(e).Damage > 0 && !sim.UnitDef(e).CanGather).Select(e => e.Id).ToArray();
        Assert.NotEmpty(army);
        sim.RunCollect(Seconds(1), Command.Move(1, army, site.Position));
        bool fired = false;
        for (int t = 0; t < Simulation.ArrivalShieldTicks && !fired; t++)
        {
            Assert.True(site.Alive);
            fired = sim.RunCollect(1).Any(e => e.Type == SimEventType.Attack && e.A == site.Id);
        }
        Assert.True(fired, "the finished Centre de gouvernement shot at the army around it");
        Assert.True(site.IsComplete);
        Assert.False(sim.IsShielded(site));
    }

    /// <summary>An enemy ship next to a shielded Dock neither picks it as a target nor stays stuck on it.</summary>
    [Fact]
    public void Units_ignore_a_shielded_dock_until_the_shield_falls()
    {
        var sim = Orbit();
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        var frigate = sim.Content.Units["frigate"];
        sim.Give(1, 0, 5000, 5000);
        sim.RunCollect(frigate.TrainTicks + Seconds(1), Command.Train(1, Dock(sim, 1).Id, frigate.Index));
        var ship = sim.Entities.Single(e => e.Alive && e.Owner == 1 && e.Theatre == orbit && e.DefIndex == frigate.Index && e.Kind == EntityKind.Unit);
        var dock = ModuleDock(sim);
        foreach (var e in sim.Entities.Where(e => e.Alive && e.Owner == 0 && e.Theatre == orbit && e.Kind == EntityKind.Unit).ToList()) e.Hp = 0;
        sim.RunCollect(Seconds(40), Command.Move(1, [ship.Id], dock.Position));
        Assert.True(sim.IsShielded(dock));
        Assert.NotEqual(dock.Id, ship.TargetId);
        int hp = dock.Hp;
        sim.RunCollect(Simulation.ArrivalShieldTicks);
        Assert.False(sim.IsShielded(dock));
        Assert.True(dock.Hp < hp, "once the shield is down, the ship nearby attacks the Dock");
    }

    [Fact]
    public void The_shield_is_in_the_state_hash()
    {
        var a = Orbit();
        var b = Orbit();
        ModuleDock(a);
        var dock = ModuleDock(b);
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        dock.ShieldUntilTick = -1;
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
    }
}
