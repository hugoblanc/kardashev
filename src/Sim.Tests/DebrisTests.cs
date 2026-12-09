using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Debris fields (design-age2-planetaire.md, section 3, "Débris"; plan-technique-age2.md, lot 6b): every orbital loss
/// leaves a field that wears down the units inside and fades away, and a counter per map that never runs away.
/// </summary>
public class DebrisTests
{
    private const int Second = Simulation.TicksPerSecond;
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    private static (Simulation Sim, int Orbit) Orbit()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        return (sim, sim.SandboxAddOrbit(cargos: 0));
    }

    /// <summary>The middle of a stretch of open space of the orbit, 33 tiles across, out of every zone and site: the fights below take place around it.</summary>
    private static (int X, int Y) Open(Simulation sim, int orbit)
    {
        var hub = sim.Theatres[orbit].Hub;
        return SpaceTestUtil.OpenSpot(sim, orbit, 16, hub.X + 70, hub.Y);
    }

    /// <summary>A one-hit-point enemy frigate at (x, y), shot down by a fighter of player 0 placed beside it.</summary>
    private static Entity ShootDownFrigate(Simulation sim, int orbit, int x, int y)
    {
        var frigate = sim.SandboxSpawnUnit(GameContent.FrigateKey, 1, At(x, y), orbit);
        frigate.Hp = 1;
        var fighter = sim.SandboxSpawnUnit(GameContent.FighterKey, 0, At(x - 2, y), orbit);
        sim.Step([Command.Interact(0, [fighter.Id], frigate.Id)]);
        return frigate;
    }

    [Fact]
    public void A_ship_destroyed_in_orbit_leaves_a_field_where_it_died_which_fades_away()
    {
        var (sim, orbit) = Orbit();
        var o = Open(sim, orbit);
        var frigate = ShootDownFrigate(sim, orbit, o.X, o.Y);
        var where = frigate.Position;
        sim.Run(2 * Second);
        Assert.False(frigate.Alive);

        var field = Assert.Single(sim.Debris);
        Assert.Equal(orbit, field.Theatre);
        Assert.Equal(where, field.Position);
        Assert.Equal(320 / sim.Content.DebrisHpPerMass, field.Mass);
        Assert.Equal(field.BornTick + sim.Content.DebrisLifetimeTicks, field.ExpiresTick);
        Assert.Equal(field.Mass, sim.DebrisCounter(orbit));
        Assert.Equal(0, sim.DebrisCounter(Simulation.Ground));

        sim.Run(60 * Second);
        Assert.InRange(sim.DebrisCounter(orbit), 1, field.Mass - 1);
        sim.Run(60 * Second);
        Assert.Empty(sim.Debris);
        Assert.Equal(0, sim.DebrisCounter(orbit));
    }

    [Fact]
    public void A_field_wears_down_the_units_inside_but_not_the_buildings_and_its_losses_leave_no_new_field()
    {
        var (sim, orbit) = Orbit();
        var o = Open(sim, orbit);
        ShootDownFrigate(sim, orbit, o.X, o.Y);
        sim.Run(2 * Second);
        var field = Assert.Single(sim.Debris);

        var parked = sim.SandboxSpawnUnit(GameContent.FrigateKey, 0, field.Position, orbit);
        var platform = sim.SandboxSpawnBuilding(GameContent.DefensePlatformKey, 0, o.X - 1, o.Y - 1, orbit);
        var outside = sim.SandboxSpawnUnit(GameContent.FrigateKey, 0, At(o.X, o.Y + 10), orbit);
        var doomed = sim.SandboxSpawnUnit(GameContent.FighterKey, 0, field.Position, orbit);
        doomed.Hp = 1;
        int hp = parked.Hp;
        sim.Run(10 * Second);

        // 1 hit point a second, plus one per 5 of debris: 2 a second for a fresh frigate field of 8.
        Assert.InRange(hp - parked.Hp, 15, 20);
        Assert.Equal(sim.UnitDef(outside).Hp, outside.Hp);
        Assert.NotNull(platform);
        Assert.Equal(sim.BuildingDef(platform!).Hp, platform!.Hp);
        Assert.False(doomed.Alive);
        Assert.Equal(field with { }, Assert.Single(sim.Debris));
    }

    [Fact]
    public void A_destroyed_orbital_building_leaves_the_heaviest_field()
    {
        var (sim, orbit) = Orbit();
        var o = Open(sim, orbit);
        var platform = sim.SandboxSpawnBuilding(GameContent.DefensePlatformKey, 1, o.X - 2, o.Y, orbit)!;
        platform.Hp = 1;
        var torpedo = sim.SandboxSpawnUnit(GameContent.TorpedoKey, 0, At(o.X + 4, o.Y + 1), orbit);
        sim.Run(5 * Second, Command.Interact(0, [torpedo.Id], platform.Id));
        Assert.False(platform.Alive);
        var field = Assert.Single(sim.Debris);
        Assert.Equal(20, field.Mass);
        Assert.Equal(platform.Position, field.Position);
    }

    [Fact]
    public void Shielded_and_immobile_units_are_spared_by_debris()
    {
        var (sim, orbit) = Orbit();
        var o = Open(sim, orbit);
        ShootDownFrigate(sim, orbit, o.X, o.Y);
        sim.Run(2 * Second);
        var field = Assert.Single(sim.Debris);
        var shielded = sim.SandboxSpawnUnit(GameContent.FrigateKey, 0, field.Position, orbit);
        shielded.ShieldUntilTick = sim.Tick + 60 * Second;
        // A Constellation cannot move out of a field laid beside it: it is spared, like a building.
        var constellation = sim.SandboxSpawnUnit(GameContent.ConstellationKey, 0, field.Position, orbit);
        var exposed = sim.SandboxSpawnUnit(GameContent.FrigateKey, 0, field.Position, orbit);
        sim.Run(10 * Second);
        Assert.Equal(sim.UnitDef(shielded).Hp, shielded.Hp);
        Assert.Equal(sim.UnitDef(constellation).Hp, constellation.Hp);
        Assert.True(exposed.Hp < sim.UnitDef(exposed).Hp);
    }

    [Fact]
    public void Losses_in_the_low_orbit_leave_denser_fields_that_last_longer()
    {
        var (sim, orbit) = Orbit();
        var hub = sim.Theatres[orbit].Hub;
        int x = hub.X + OrbitMapGenerator.LowOrbitRadius, y = hub.Y;
        Assert.True(sim.InDenseDebrisZone(orbit, At(x, y)));
        var far = sim.Theatres[orbit].StartZones[0];
        Assert.False(sim.InDenseDebrisZone(orbit, At(far.AnchorX, far.AnchorY)));
        ShootDownFrigate(sim, orbit, x, y);
        sim.Run(2 * Second);
        var field = Assert.Single(sim.Debris);
        Assert.Equal(320 / sim.Content.DebrisHpPerMass * 3 / 2, field.Mass);
        Assert.Equal(field.BornTick + sim.Content.DebrisDenseLifetimeTicks, field.ExpiresTick);
    }

    [Fact]
    public void Losses_in_the_same_spot_pile_into_one_field_up_to_its_limit()
    {
        var (sim, orbit) = Orbit();
        var o = Open(sim, orbit);
        for (int i = 0; i < 6; i++)
        {
            ShootDownFrigate(sim, orbit, o.X, o.Y);
            sim.Run(2 * Second);
        }
        var field = Assert.Single(sim.Debris);
        Assert.Equal(sim.Content.DebrisFieldMaxMass, field.Mass);
    }

    [Fact]
    public void The_debris_counter_stops_at_its_maximum_however_many_ships_are_lost()
    {
        var (sim, orbit) = Orbit();
        var o = Open(sim, orbit);
        var frigates = new List<Entity>();
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
                frigates.Add(ShootDownFrigate(sim, orbit, o.X - 12 + 8 * i, o.Y - 12 + 8 * j));
        sim.Run(3 * Second);
        Assert.All(frigates, f => Assert.False(f.Alive));

        // 16 frigates of 8 would make 128: the counter stops at 100, and the last losses leave nothing.
        Assert.Equal(sim.Content.DebrisCounterMax, sim.DebrisCounter(orbit));
        Assert.Equal(sim.Content.DebrisCounterMax, sim.Debris.Sum(d => d.Mass));
        Assert.True(sim.Debris.Count < frigates.Count);
    }

    [Fact]
    public void Nothing_destroyed_on_the_earth_leaves_debris()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var tank = sim.SandboxSpawnUnit("tank", 1, At(30, 30));
        tank.Hp = 1;
        var soldier = sim.SandboxSpawnUnit("infantry", 0, At(29, 30));
        sim.Run(3 * Second, Command.Interact(0, [soldier.Id], tank.Id));
        Assert.False(tank.Alive);
        Assert.Empty(sim.Debris);
    }

    [Fact]
    public void An_orbital_battle_with_debris_replays_to_the_same_hash()
    {
        ulong Play()
        {
            var (sim, orbit) = Orbit();
            var o = Open(sim, orbit);
            for (int i = 0; i < 3; i++) ShootDownFrigate(sim, orbit, o.X - 10 + 6 * i, o.Y);
            var victim = sim.SandboxSpawnUnit(GameContent.CargoKey, 1, At(o.X - 10, o.Y), orbit);
            sim.Run(30 * Second);
            Assert.NotEmpty(sim.Debris);
            Assert.True(victim.Hp < sim.UnitDef(victim).Hp);
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
