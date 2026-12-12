using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The artificial intelligence, phase 1 (GameContent.ArtificialIntelligence.cs, Simulation.ArtificialIntelligence.cs,
/// Simulation.Jamming.cs): the Centre de données of age 1, the programme fed in Compute, its levels and their effects, the
/// alignment gauge and the AI's choice, the units it unlocks and the jamming that counters them.
/// </summary>
public class ArtificialIntelligenceTests
{
    private static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);

    /// <summary>Pace index 4 (240 Compute a minute) and every Compute to capacity, or the given step.</summary>
    private static Command Policy(int pace = 4, int step = 4) => Command.SetAiPolicy(0, pace, step);

    private static Simulation WithCompute(int compute)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.Give(0, new Cost(0, 0, 0, Compute: compute));
        return sim;
    }

    /// <summary>Puts the player's programme at a level without playing the minutes it takes.</summary>
    private static void SetLevel(Simulation sim, int player, int level)
    {
        var p = sim.Players[player];
        p.AiCapacity = Fix.FromInt(level == 0 ? 0 : sim.Content.Ai.Levels[level - 1].Threshold);
        p.AiLevel = level;
    }

    [Fact]
    public void The_data_center_is_an_age_1_building_priced_near_the_fusion_and_computes_from_age_1()
    {
        var c = GameContent.CreateDefault();
        var dc = c.Buildings[GameContent.DataCenterKey];
        Assert.Equal("Centre de données", dc.Name);
        Assert.Equal(1, dc.Age);
        int price = dc.Cost.Food + dc.Cost.Materials + dc.Cost.Credits;
        var fusion = c.Techs["fusion"].Cost + c.Buildings["fusion"].Cost;
        Assert.InRange(price, (fusion.Materials + fusion.Credits) * 2 / 3, fusion.Materials + fusion.Credits);
        Assert.Equal(0, dc.Cost.AdvancedMaterials);

        var sim = Simulation.CreateSandbox(2, 64);
        Assert.False(sim.Players[0].PlanetaryDone);
        sim.Place(0, "solar"); sim.Place(0, "solar"); sim.Place(0, "thermal");
        sim.Place(0, GameContent.DataCenterKey);
        sim.Run(Minutes(1));
        Assert.True(sim.Players[0].Compute > Fix.FromInt(55), $"{sim.Players[0].Compute}");
    }

    [Fact]
    public void The_programme_spends_its_pace_of_compute_split_by_the_slider()
    {
        var sim = WithCompute(1000);
        var p = sim.Players[0];
        Assert.Equal(0, p.AiPace);
        sim.Run(Seconds(10));
        Assert.Equal(Fix.FromInt(1000), p.Compute);

        // 60 Compute a minute, half to capacity.
        sim.Run(Minutes(1), Command.SetAiPolicy(0, 2, 2));
        Assert.True(Fix.Abs(p.AiSpent - Fix.FromInt(60)) <= Fix.One, $"{p.AiSpent}");
        Assert.True(Fix.Abs(p.Compute - Fix.FromInt(940)) <= Fix.One);
        Assert.True(Fix.Abs(p.AiCapacity - Fix.FromInt(30)) <= Fix.One, $"{p.AiCapacity}");
        Assert.True(Fix.Abs(p.AiAlignmentInvested - Fix.FromInt(30)) <= Fix.One);
        // Two shares of 30, an alignment Compute weighing two: 100 x 60 / 90.
        Assert.Equal(66, sim.AiAlignment(0));

        // No stock, nothing spent; a forged policy is ignored.
        p.Compute = Fix.Zero;
        var spent = p.AiSpent;
        sim.Run(Seconds(5), Command.SetAiPolicy(0, 99, -1));
        Assert.Equal(spent, p.AiSpent);
        Assert.Equal(2, p.AiPace);
    }

    [Fact]
    public void Levels_come_with_the_capacity_and_add_their_effects()
    {
        var sim = WithCompute(5000);
        var p = sim.Players[0];
        int research = p.Modifier(Stat.ResearchSpeed);
        // 240 a minute to capacity: Outils (200) within a minute.
        var events = sim.RunCollect(Minutes(1), Policy());
        Assert.Equal(1, p.AiLevel);
        Assert.Contains(events, e => e.Type == SimEventType.AiLevelReached && e.B == 0 && e.C == 1);
        Assert.Equal(research + 10, p.Modifier(Stat.ResearchSpeed));
        Assert.StartsWith("Encore ", sim.AiNextLevelBlocker(0));
    }

    [Fact]
    public void The_last_level_waits_for_the_ai_choice_whose_technologies_need_the_third()
    {
        var sim = WithCompute(0);
        var p = sim.Players[0];
        var dc = sim.Place(0, GameContent.DataCenterKey);
        sim.Place(0, "solar"); sim.Place(0, "solar"); sim.Place(0, "solar");
        var aligned = sim.Content.Techs[GameContent.AlignedAiKey];
        sim.Give(0, Each(5000));
        SetLevel(sim, 0, 2);
        Assert.Equal("Nécessite l'IA au niveau IA générale", sim.ResearchBlocker(0, dc, aligned));

        p.AiCapacity = Fix.FromInt(10_000);
        sim.Run(1);
        Assert.Equal(3, p.AiLevel);
        Assert.StartsWith("Choisissez d'abord IA alignée ou IA débridée", sim.AiNextLevelBlocker(0));
        Assert.Null(sim.ResearchBlocker(0, dc, aligned));
        sim.Run(Seconds(61), Command.Research(0, dc.Id, aligned.Index));
        Assert.Equal(AiChoice.Aligned, sim.AiChoiceOf(0));
        Assert.Equal(4, p.AiLevel);
        Assert.Equal("Incompatible avec IA alignée", sim.ResearchBlocker(0, dc, sim.Content.Techs[GameContent.UnbridledAiKey]));
        Assert.Null(sim.AiNextLevelBlocker(0));
    }

    [Fact]
    public void The_aligned_superintelligence_advises_only_with_enough_alignment_and_the_unbridled_one_pushes()
    {
        var sim = WithCompute(0);
        var p = sim.Players[0];
        sim.GrantTech(0, GameContent.AlignedAiKey);
        SetLevel(sim, 0, 4);
        // No alignment at all: the gauge reads 0, no advisor, and the public fears it.
        sim.Run(1);
        Assert.False(sim.AiBenevolent(0));
        Assert.Equal(-4, sim.AiConcern(0));
        // Aligned (weight four): 100 x 4 x 2000 / (3500 + 8000) = 69.
        p.AiAlignmentInvested = Fix.FromInt(2000);
        sim.Run(1);
        Assert.Equal(69, sim.AiAlignment(0));
        Assert.True(sim.AiBenevolent(0));
        Assert.Equal(0, sim.AiConcern(0));
        Assert.Equal(-10, p.Modifier(Stat.UnitCost));
        Assert.Equal(-10, p.Modifier(Stat.BuildingCost));

        var other = WithCompute(0);
        other.GrantTech(0, GameContent.UnbridledAiKey);
        SetLevel(other, 0, 4);
        other.Players[0].AiAlignmentInvested = Fix.FromInt(100_000);
        other.Run(1);
        Assert.Equal(other.Content.Ai.UnbridledAlignmentCap, other.AiAlignment(0));
        Assert.Equal(25, other.Players[0].Modifier(Stat.UnitProductionSpeed));
        Assert.Equal(0, other.AiConcern(0));
    }

    [Fact]
    public void The_unbridled_ai_grows_its_capacity_half_again_and_a_nation_leans_its_race()
    {
        var sim = WithCompute(1000);
        sim.GrantTech(0, GameContent.UnbridledAiKey);
        sim.Run(Minutes(1), Command.SetAiPolicy(0, 2, 4));
        Assert.True(Fix.Abs(sim.Players[0].AiCapacity - Fix.FromInt(90)) <= Fix.One, $"{sim.Players[0].AiCapacity}");

        var c = GameContent.CreateDefault();
        Assert.Equal(20, c.Nations["usa"].AiCapacityPercent);
        Assert.Equal(20, c.Nations["france"].AiAlignmentPercent);
        Assert.All(c.Nations.All, n =>
        {
            Assert.InRange(n.AiCapacityPercent, -20, 20);
            Assert.InRange(n.AiAlignmentPercent, -20, 20);
            Assert.False(string.IsNullOrEmpty(n.AiRace));
        });
        var usa = Simulation.Create(new MatchSetup { Seed = 3, Players = [new PlayerSetup("usa", 0), new PlayerSetup("china", 1)] });
        usa.Players[0].Compute = Fix.FromInt(1000);
        for (int i = 0; i < Minutes(1); i++) usa.Step(i == 0 ? [Command.SetAiPolicy(0, 2, 4)] : []);
        Assert.True(Fix.Abs(usa.Players[0].AiCapacity - Fix.FromInt(72)) <= Fix.One, $"{usa.Players[0].AiCapacity}");
    }

    [Fact]
    public void The_ai_units_wait_for_their_level_and_take_no_morale()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var swarm = sim.Content.Units[GameContent.AutonomousSwarmKey];
        var robot = sim.Content.Units[GameContent.CombatRobotKey];
        Assert.Contains(GameContent.AutonomousSwarmKey, sim.Content.Buildings["factory"].Trains);
        Assert.Equal("Nécessite l'IA au niveau Agents", sim.TrainBlocker(0, swarm));
        Assert.Equal("Nécessite l'IA au niveau IA générale", sim.TrainBlocker(0, robot));
        SetLevel(sim, 0, 3);
        Assert.Null(sim.TrainBlocker(0, swarm));
        Assert.Null(sim.TrainBlocker(0, robot));
        // The army tiers of the Complexe industriel reach them.
        Assert.Contains(sim.Content.Techs.All, t => t.Tier == 1 && t.Modifiers.Any(m => m.Unit == GameContent.CombatRobotKey));
        // Repaired by the workers like any machine, unlike the swarm.
        Assert.True(Simulation.IsMachine(robot));
        Assert.False(Simulation.IsMachine(swarm));
    }

    [Fact]
    public void A_swarm_trains_once_agents_are_reached()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var factory = sim.Place(0, "factory");
        sim.Place(0, "solar"); sim.Place(0, "solar");
        sim.Give(0, Each(2000));
        SetLevel(sim, 0, 2);
        int pop = sim.Players[0].PopUsed;
        sim.Run(Seconds(10), Command.Train(0, factory.Id, sim.Content.Units.IndexOf(GameContent.AutonomousSwarmKey)));
        Assert.Single(sim.Entities, e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.AutonomousSwarmKey);
        Assert.Equal(pop + 1, sim.Players[0].PopUsed);
    }

    [Fact]
    public void Jamming_downs_an_enemy_swarm_in_reach_only()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var swarm = sim.SandboxSpawnUnit(GameContent.AutonomousSwarmKey, 1, At(30, 30));
        var far = sim.SandboxSpawnUnit(GameContent.AutonomousSwarmKey, 1, At(50, 50));
        var jammer = sim.SandboxSpawnUnit(GameContent.AntiAirKey, 0, At(25, 30));
        // Held fire, so that only the jamming acts on the swarm.
        sim.Run(1, Command.SetStance(0, [jammer.Id], UnitStance.Passive), Command.SetStance(1, [swarm.Id, far.Id], UnitStance.Passive));
        Assert.True(sim.IsJammed(swarm));
        Assert.False(sim.IsJammed(far));
        Assert.False(sim.IsJammed(jammer));
        sim.Run(Seconds(5));
        Assert.False(swarm.Alive);
        Assert.True(far.Alive);
        Assert.Equal(far.Hp, sim.MaxHp(far));
    }

    [Fact]
    public void A_jammed_robot_fires_at_a_third()
    {
        int Hit(bool jammed)
        {
            var sim = Simulation.CreateSandbox(2, 64);
            var robot = sim.SandboxSpawnUnit(GameContent.CombatRobotKey, 1, At(30, 30));
            var target = sim.SandboxSpawnUnit("infantry", 0, At(33, 30));
            target.Hp = 10_000;
            if (jammed) sim.SandboxSpawnUnit(GameContent.AntiAirKey, 0, At(31, 34));
            sim.Run(1, Command.Interact(1, [robot.Id], target.Id));
            sim.Run(Seconds(3));
            return 10_000 - target.Hp;
        }
        int free = Hit(false), jammed = Hit(true);
        Assert.True(free > 0);
        Assert.InRange(jammed * 100, free * 20, free * 40);
    }

    [Fact]
    public void Agents_set_idle_workers_back_to_work()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var worker = sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(14, 14));
        sim.SandboxSpawnNode("forest", 18, 14);
        sim.Run(Seconds(6));
        Assert.Equal(OrderKind.Idle, worker.Order);
        SetLevel(sim, 0, 2);
        sim.Run(Seconds(6));
        Assert.Equal(OrderKind.Gather, worker.Order);
    }

    [Fact]
    public void The_programme_survives_a_snapshot()
    {
        var setup = new MatchSetup { Seed = 5, Players = [new PlayerSetup("france", 0), new PlayerSetup("russia", 1)] };
        var sim = Simulation.Create(setup);
        sim.Players[0].Compute = Fix.FromInt(2000);
        sim.Run(Minutes(2), Policy(3, 1));
        Assert.True(sim.Players[0].AiSpent > Fix.Zero);
        var copy = Simulation.Create(setup);
        copy.LoadState(sim.SaveState());
        var a = sim.Players[0];
        var b = copy.Players[0];
        Assert.Equal(a.AiPace, b.AiPace);
        Assert.Equal(a.AiCapacityStep, b.AiCapacityStep);
        Assert.Equal(a.AiCapacity, b.AiCapacity);
        Assert.Equal(a.AiAlignmentInvested, b.AiAlignmentInvested);
        Assert.Equal(a.AiSpent, b.AiSpent);
        Assert.Equal(a.AiLevel, b.AiLevel);
        Assert.Equal(sim.ComputeHash(), copy.ComputeHash());
    }
}
