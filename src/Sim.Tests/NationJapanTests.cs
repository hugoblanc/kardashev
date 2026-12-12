using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Japan (GameContent.Nation.Japan.cs, docs/design/civilisations/japan.md): what its buildings train at each age, the
/// Androïde's duel against a Tireur d'élite, the Nuée d'assemblage that rebuilds itself,
/// and its genius (two factories, disasters that pay). The place of its ships in each triangle is in
/// OrbitFleetTests, SolarFleetTests and GalaxyFleetTests.
/// </summary>
public class NationJapanTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    [Fact]
    public void Japan_replaces_the_sniper_and_one_ship_on_each_later_map_from_its_age()
    {
        var c = GameContent.CreateDefault();
        int japan = c.Nations.IndexOf("japan");
        Assert.Equal(["infantry", GameContent.PrecisionAndroidKey, "medic"], c.TrainsFor(japan, c.Buildings["barracks"], 1));
        Assert.Equal(c.Buildings["factory"].Trains, c.TrainsFor(japan, c.Buildings["factory"], 1));
        Assert.Equal(GameContent.TorpedoKey, c.UnitFor(japan, GameContent.TorpedoKey, 1));
        Assert.Equal(GameContent.PrecisionTorpedoKey, c.UnitFor(japan, GameContent.TorpedoKey, 2));
        Assert.Equal(GameContent.AssemblySwarmKey, c.UnitFor(japan, GameContent.DroneSwarmKey, 3));
        Assert.Equal(GameContent.CrewlessSentinelKey, c.UnitFor(japan, GameContent.SentinelKey, 4));
        Assert.Equal(GameContent.SniperKey, c.UnitFor(c.Nations.IndexOf("usa"), GameContent.SniperKey, 1));
    }

    [Fact]
    public void The_android_survives_one_sniper_shot_and_kills_a_sniper_with_one()
    {
        var sim = Simulation.CreateSandbox();
        var android = sim.SandboxSpawnUnit(GameContent.PrecisionAndroidKey, 0, At(20, 30));
        var sniper = sim.SandboxSpawnUnit(GameContent.SniperKey, 1, At(28, 30));
        android.Stance = UnitStance.Passive;
        sim.Run(1, Command.Interact(1, [sniper.Id], android.Id));
        for (int t = 0; t < Seconds(4) && android.Hp == sim.UnitDef(android).Hp; t++) sim.Step([]);
        Assert.Equal(60 - 48, android.Hp);

        var duel = Simulation.CreateSandbox();
        var shooter = duel.SandboxSpawnUnit(GameContent.PrecisionAndroidKey, 0, At(20, 30));
        var target = duel.SandboxSpawnUnit(GameContent.SniperKey, 1, At(28, 30));
        target.Stance = UnitStance.Passive;
        duel.Run(1, Command.Interact(0, [shooter.Id], target.Id));
        // Stop at the first hit: the shot that lands must also be the one that kills.
        for (int t = 0; t < Seconds(4) && target.Alive && target.Hp == duel.UnitDef(target).Hp; t++) duel.Step([]);
        Assert.False(target.Alive);
    }

    [Fact]
    public void The_assembly_swarm_rebuilds_itself_after_eight_seconds_out_of_combat()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        int solar = sim.SandboxAddSolar(swarms: 0);
        var (x, y) = SpaceTestUtil.OpenSpot(sim, solar, 4, 4, 29);
        var swarm = sim.SandboxSpawnUnit(GameContent.AssemblySwarmKey, 0, At(x, y), solar);
        var common = sim.SandboxSpawnUnit(GameContent.DroneSwarmKey, 0, At(x + 2, y), solar);
        sim.SandboxWound(swarm, 40);
        sim.SandboxWound(common, 40);
        sim.Run(Seconds(7));
        Assert.Equal(40, swarm.Hp);
        sim.Run(Seconds(5));
        Assert.InRange(swarm.Hp, 40 + 3 * 3, 40 + 5 * 3);
        sim.Run(Seconds(30));
        Assert.Equal(sim.MaxHp(swarm), swarm.Hp);
        Assert.Equal(40, common.Hp);
    }

    [Fact]
    public void Japan_resists_disasters_and_its_genius_needs_two_factories_and_is_paid_at_each_disaster()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MapSize = 96, MapType = MapType.Tundra, Players = [new("japan", 0), new("usa", 1)] });
        sim.Run(1);
        Assert.Equal(-20, sim.Players[0].Modifier(Stat.DisasterDamage));
        Assert.Equal(10, sim.Players[0].Modifier(Stat.MaterialsGather));
        Assert.Equal(-10, sim.Players[0].Modifier(Stat.FarmYield));

        sim.Place(0, "factory");
        sim.Run(1);
        Assert.False(sim.GeniusAccelerated(0));
        sim.Place(0, "factory");
        sim.Run(1);
        Assert.True(sim.GeniusAccelerated(0));

        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(sim.Players[0].GeniusHosted);
        Assert.Equal(15, sim.Players[0].Modifier(Stat.MilitaryProductionSpeed));
        Assert.Equal(-3, sim.Players[0].Modifier(Stat.CohesionTarget));
        Assert.Equal(0, sim.Players[0].Modifier(Stat.DisasterIncome));

        // Two launches put the reconstruction contracts in service: credits at each disaster that strikes the Earth.
        sim.Players[0].Launches = 2;
        sim.Run(1);
        Assert.Equal(150, sim.Players[0].Modifier(Stat.CreditsCentiPerSecond));
        Assert.Equal(150, sim.Players[0].Modifier(Stat.DisasterIncome));
        var def = sim.Content.Disasters["thaw"];
        var far = sim.Hq(1);
        sim.Announce(def, [new DisasterZone(1, far.Position, def.RadiusTiles)]);
        var before = sim.Players[0].Credits - sim.Players[1].Credits;
        var events = sim.RunCollect(sim.Content.DisasterRules.WarningTicks + 1);
        Assert.Contains(events, e => e.Type == SimEventType.DisasterStarted);
        // 150 at the strike, plus 1.5 credits a second over the warning.
        int flat = 150 * (sim.Content.DisasterRules.WarningTicks + 1) / Simulation.TicksPerSecond / 100;
        Assert.InRange((sim.Players[0].Credits - sim.Players[1].Credits - before).ToIntRound(), 150 + flat - 5, 150 + flat + 5);
    }
}
