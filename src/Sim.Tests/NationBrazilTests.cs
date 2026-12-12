using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Brazil (docs/design/civilisations/brazil.md): what its yards train at each age, the Combattant de selva hidden near the
/// trees, the genius' condition (the forest kept standing around the Centre de gouvernement) and its summit that lowers
/// everyone's emissions, and the Front pionnier that rules the genius out. The generic rules these use, and the three
/// brought by Brazil (GeniusCondition.ForestStanding, Stat.AllEmissions, TechDef.ExcludesGenius), are tested here.
/// </summary>
public class NationBrazilTests
{
    private static Simulation BrazilMatch() =>
        Simulation.CreateBench(new MatchSetup { Seed = 3, MapSize = 96, Players = [new("brazil", 0), new("usa", 1)] });

    [Fact]
    public void Brazil_replaces_the_fantassin_and_one_ship_at_each_later_age()
    {
        var c = GameContent.CreateDefault();
        int brazil = c.Nations.IndexOf("brazil");
        Assert.Equal(["jungle_fighter", "sniper", "medic"], c.TrainsFor(brazil, c.Buildings["barracks"], 1));
        Assert.Equal(GameContent.EquatorialFighterKey, c.UnitFor(brazil, GameContent.FighterKey, 2));
        Assert.Equal(GameContent.SymbioticSwarmKey, c.UnitFor(brazil, GameContent.DroneSwarmKey, 3));
        Assert.Equal(GameContent.ForestShipKey, c.UnitFor(brazil, GameContent.WorldShipKey, 4));
        Assert.Equal(GameContent.FighterKey, c.UnitFor(c.Nations.IndexOf("usa"), GameContent.FighterKey, 2));
        Assert.True(c.Units[GameContent.SymbioticSwarmKey].RegenPerSecond > 0 && c.Units[GameContent.ForestShipKey].RegenPerSecond > 0);
    }

    [Fact]
    public void A_jungle_fighter_standing_by_a_tree_is_seen_only_from_four_tiles()
    {
        var sim = BrazilMatch();
        var hq = sim.Hq(0);
        var tree = sim.NearestNode(hq, "forest");
        var cover = sim.CoverNear(Simulation.Ground, tree.Position, 4, 2)!.Value;
        var fighter = sim.SandboxSpawnUnit(GameContent.JungleFighterKey, 0, cover);
        fighter.Stance = UnitStance.Passive; // it would fire, and firing reveals it
        var scout = sim.SandboxSpawnUnit("infantry", 1, new FixVec2(cover.X + Fix.FromInt(5), cover.Y));
        scout.Stance = UnitStance.Passive;
        sim.Run(2);
        Assert.True(sim.InCover(fighter));
        Assert.True(sim.HiddenFrom(1, fighter), "à 5 cases, dans sa vue, le fantassin ne voit pas le combattant à couvert");

        var close = sim.SandboxSpawnUnit("infantry", 1, new FixVec2(cover.X + Fix.FromInt(3), cover.Y));
        close.Stance = UnitStance.Passive;
        sim.Run(2);
        Assert.False(sim.HiddenFrom(1, fighter), "à 3 cases, il est repéré");
    }

    [Fact]
    public void The_genius_is_quicker_while_the_forest_around_the_centre_still_stands()
    {
        var sim = BrazilMatch();
        sim.Run(1);
        var p = sim.Players[0];
        Assert.True(p.StartForestCounted);
        Assert.True(p.StartForest > 0, "des arbres entourent le Centre de gouvernement au départ");
        Assert.False(sim.Players[1].StartForestCounted); // a genius without this condition counts nothing
        Assert.Equal(100, sim.ForestStandingPercent(0));
        Assert.True(sim.GeniusAccelerated(0));

        var home = p.Home!.Value;
        int radius = sim.GeniusOf(0)!.AcceleratorRadiusTiles;
        var near = sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && sim.NodeDef(e).Kind == NodeKind.Forest
                                           && Square(e.TileX - home.TileX) + Square(e.TileY - home.TileY) <= radius * radius).ToList();
        Assert.Equal(p.StartForest, near.Count);
        foreach (var tree in near.Take(near.Count / 2 + 1)) tree.Hp = 0;
        sim.Run(1);
        Assert.InRange(sim.ForestStandingPercent(0), 0, 59);
        Assert.False(sim.GeniusAccelerated(0));
    }

    private static int Square(int v) => v * v;

    [Fact]
    public void The_summit_lowers_the_emissions_of_every_player_once_however_many_hold_it()
    {
        var sim = BrazilMatch();
        var p = sim.Players[0];
        p.GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.Run(1, Command.HostGenius(0));
        Assert.True(p.GeniusHosted);
        Assert.Equal(100, p.Modifier(Stat.CreditsCentiPerSecond));
        Assert.Equal(50, p.Modifier(Stat.ClimateFarmResilience));
        Assert.Equal(0, sim.Players[1].Modifier(Stat.Emissions));

        sim.SandboxCompletePlanetary(0); // age 2: the summit's signature
        sim.Run(1);
        Assert.Equal(300, p.Modifier(Stat.CreditsCentiPerSecond));
        Assert.Equal(-5, sim.Players[1].Modifier(Stat.Emissions));
        Assert.Equal(-5, p.Modifier(Stat.Emissions));
        // Its own thermal plants: the bioethanol's -10 on top.
        Assert.Equal(-10, p.BuildingModifier(sim.Content.Buildings.IndexOf("thermal"), Stat.Emissions));
    }

    [Fact]
    public void Two_summits_do_not_count_twice()
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, MapSize = 96, Players = [new("brazil", 0), new("brazil", 1)] });
        foreach (int i in new[] { 0, 1 })
        {
            sim.Players[i].GeniusGauge = Fix.FromInt(100);
            sim.Give(i, 0, 0, 1000);
            sim.SandboxCompletePlanetary(i);
        }
        sim.Run(1, Command.HostGenius(0), Command.HostGenius(1));
        sim.Run(1);
        Assert.Equal(-5, sim.Players[0].Modifier(Stat.Emissions));
        Assert.Equal(-5, sim.Players[1].Modifier(Stat.Emissions));
    }

    [Fact]
    public void A_defeated_summit_holder_lowers_no_one_s_emissions_any_more()
    {
        var sim = BrazilMatch();
        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        sim.Give(0, 0, 0, 1000);
        sim.SandboxCompletePlanetary(0);
        sim.Run(1, Command.HostGenius(0));
        sim.Run(1);
        Assert.Equal(-5, sim.Players[1].Modifier(Stat.Emissions));
        sim.Players[0].Defeated = true;
        sim.Run(1);
        Assert.Equal(0, sim.Players[1].Modifier(Stat.Emissions));
    }

    [Fact]
    public void The_pioneer_front_and_the_genius_rule_each_other_out()
    {
        var sim = BrazilMatch();
        var tech = sim.Content.Techs[GameContent.PioneerFrontTechKey];
        Assert.Equal(EthicsTag.Predatory, tech.Tag);
        sim.Give(0, 0, 0, 2000);
        sim.Give(1, 0, 0, 2000);
        Assert.NotNull(sim.ResearchBlocker(1, sim.Hq(1), tech)); // Brazil's only
        Assert.Null(sim.ResearchBlocker(0, sim.Hq(0), tech));

        // Researched first: the genius will never come, gauge full or not.
        sim.Run(1, Command.Research(0, sim.Hq(0).Id, tech.Index));
        sim.Players[0].GeniusGauge = Fix.FromInt(100);
        Assert.Equal(tech, sim.GeniusRefusedBy(0)); // queued is enough
        Assert.False(sim.GeniusCanBeHosted(0));
        sim.Run(Seconds(31));
        Assert.True(sim.Players[0].HasTech(tech.Index));
        sim.Run(1, Command.HostGenius(0));
        Assert.False(sim.Players[0].GeniusHosted);
        // The later ages stay open: the Planetary project asks for the full gauge instead of the genius.
        Assert.True(sim.GeniusRequirementMet(0));
        sim.Players[0].GeniusGauge = Fix.FromInt(50);
        sim.Players[0].GeniusReadyAnnounced = false;
        Assert.False(sim.GeniusRequirementMet(0));
        var events = sim.RunCollect(Seconds(600));
        Assert.True(sim.GeniusRequirementMet(0));
        Assert.DoesNotContain(events, e => e.Type == SimEventType.GeniusReady && e.B == 0); // no genius to announce
        Assert.Equal(20, sim.Players[0].Modifier(Stat.MaterialsGather));
        Assert.Equal(10 + 10, sim.Players[0].Modifier(Stat.FarmYield));

        // Hosted first: the technology is refused.
        var other = BrazilMatch();
        other.Players[0].GeniusGauge = Fix.FromInt(100);
        other.Give(0, 0, 0, 2000);
        other.Run(1, Command.HostGenius(0));
        Assert.True(other.Players[0].GeniusHosted);
        Assert.NotNull(other.ResearchBlocker(0, other.Hq(0), tech));
    }

    [Fact]
    public void A_forest_condition_without_a_share_or_a_radius_is_refused_at_start_up()
    {
        var c = GameContent.CreateDefault();
        c.Add(new GeniusDef
        {
            Key = "essai_foret", Name = "Essai", Title = "", Inspiration = "", Description = "", HostCost = Cost.None,
            Accelerator = GeniusCondition.ForestStanding, AcceleratorCount = 60,
        });
        var e = Assert.Throws<System.InvalidOperationException>(() => GameContent.CheckGenericRules(c));
        Assert.Contains("rayon", e.Message);
    }
}
