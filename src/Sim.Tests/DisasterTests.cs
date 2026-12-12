using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>Climate disasters of the Earth (biomes v2, rapport-biomes-v2.md).</summary>
public class DisasterTests
{
    /// <summary>
    /// Every player an equal emitter: each takes the whole harm (the polluter pays is in PolluterPaysTests). A test that
    /// makes one player emit more during the run lowers the others' share: set the emissions it needs instead.
    /// </summary>
    private static Simulation Match(MapType map, ulong seed = 7)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed, MapSize = 96, MapType = map });
        foreach (var p in sim.Players) p.EmittedNanoDeg = 1;
        return sim;
    }

    /// <summary>Announces a disaster of this key with one zone of the given radius on each of these buildings.</summary>
    private static void Strike(Simulation sim, string key, params Entity[] on) =>
        Strike(sim, key, on.Select(b => (b.Owner, b)).ToArray());

    /// <summary>The same, with the player each zone belongs to (a forest has no owner).</summary>
    private static void Strike(Simulation sim, string key, params (int Player, Entity At)[] on)
    {
        var def = sim.Content.Disasters[key];
        sim.Announce(def, on.Select(z => new DisasterZone(z.Player, z.At.Position, def.RadiusTiles)));
    }

    private static int Warning(Simulation sim) => sim.Content.DisasterRules.WarningTicks;

    [Fact]
    public void Disasters_are_rare_and_mild_at_first_then_frequent_and_severe_when_the_climate_warms()
    {
        var mild = Match(MapType.Lakes);
        var warnings = mild.RunCollect(Minutes(9) + 1).Where(e => e.Type == SimEventType.DisasterWarning).ToList();
        Assert.Single(warnings);
        Assert.Equal(Minutes(9), warnings[0].Tick);
        Assert.Equal(50, mild.DisasterSeverity);

        var hot = Match(MapType.Lakes);
        hot.ClimateNanoDeg = 2_600_000_000;
        var hotWarnings = hot.RunCollect(Minutes(9) + 1).Where(e => e.Type == SimEventType.DisasterWarning).ToList();
        Assert.Equal(Minutes(3), hotWarnings[0].Tick);
        Assert.True(hotWarnings.Count >= 2, $"{hotWarnings.Count} disasters in 9 minutes at +2.6 °C");
        Assert.Equal(200, hot.DisasterSeverity);
    }

    [Fact]
    public void A_warning_gives_every_player_a_zone_near_its_buildings_before_the_disaster_strikes()
    {
        var sim = Match(MapType.Lakes);
        var events = sim.RunCollect(Minutes(9) + 1);
        Assert.Equal(sim.Players.Count, sim.DisasterZones.Count);
        foreach (var z in sim.DisasterZones)
        {
            var reach = Fix.FromInt(sim.Content.DisasterRules.SourceSearchTiles + 3);
            Assert.Contains(sim.Entities, b => b.Owner == z.Player && b.Kind == EntityKind.Building && FixVec2.DistanceSquared(b.Position, z.Centre) <= reach * reach);
        }
        Assert.False(sim.DisasterStriking);
        var def = sim.Disaster!;
        var later = sim.RunCollect(Warning(sim) + def.DurationTicks + 1);
        Assert.Contains(later, e => e.Type == SimEventType.DisasterStarted && e.Tick == Minutes(9) + Warning(sim));
        Assert.Contains(later, e => e.Type == SimEventType.DisasterEnded);
        Assert.Null(sim.Disaster);
        Assert.Equal(Minutes(9) + Warning(sim) + def.DurationTicks + Minutes(9), sim.NextDisasterTick);
    }

    [Fact]
    public void Lakes_flood_the_buildings_of_the_zone_but_spare_the_headquarters_and_those_behind_a_dike()
    {
        var sim = Match(MapType.Lakes);
        sim.ClimateNanoDeg = 2_600_000_000;
        sim.Run(1);
        var farm0 = sim.Place(0, "farm");
        var farm1 = sim.Place(1, "farm");
        sim.Place(1, GameContent.DikeKey);
        Strike(sim, "flood", farm0, farm1, sim.Hq(0));
        sim.Run(Warning(sim) + sim.Disaster!.DurationTicks + 2);

        Assert.Null(sim.Get(farm0.Id));
        Assert.Equal(sim.BuildingDef(farm1).Hp, sim.Get(farm1.Id)!.Hp);
        Assert.Equal(sim.BuildingDef(sim.Hq(0)).Hp, sim.Hq(0).Hp);
    }

    [Fact]
    public void A_flood_at_the_start_climate_damages_without_destroying()
    {
        var sim = Match(MapType.Lakes);
        sim.Run(1);
        var farm = sim.Place(0, "farm");
        Strike(sim, "flood", farm);
        sim.Run(Warning(sim) + sim.Disaster!.DurationTicks + 2);
        int hp = sim.BuildingDef(farm).Hp;
        Assert.InRange(sim.Get(farm.Id)!.Hp, hp * 65 / 100, hp * 75 / 100); // 60 % at a severity of 50: under a third of its points
    }

    [Fact]
    public void A_heatwave_kills_exposed_workers_and_a_cooling_network_shelters_them()
    {
        var sim = Match(MapType.Desert);
        sim.ClimateNanoDeg = 2_600_000_000;
        sim.Run(1);
        var exposed = sim.Place(0, "farm");
        var sheltered = sim.Place(1, "farm");
        sim.Place(1, GameContent.CoolingKey);
        int worker = sim.Content.Units.IndexOf(GameContent.WorkerKey);
        for (int i = 0; i < 20; i++)
        {
            sim.SpawnUnitNear(worker, 0, exposed);
            sim.SpawnUnitNear(worker, 1, sheltered);
        }
        int before0 = sim.UnitsOf(0, GameContent.WorkerKey).Count, before1 = sim.UnitsOf(1, GameContent.WorkerKey).Count;
        Strike(sim, "heatwave", exposed, sheltered);
        var events = sim.RunCollect(Warning(sim) + sim.Disaster!.DurationTicks + 2);

        int lost0 = before0 - sim.UnitsOf(0, GameContent.WorkerKey).Count;
        Assert.InRange(lost0, 3, before0 - 1);
        Assert.Equal(before1, sim.UnitsOf(1, GameContent.WorkerKey).Count);
        Assert.Equal(lost0, events.Count(e => e.Type == SimEventType.DisasterKilled && e.B == 0));
        Assert.True(sim.Players[0].Defeated == false);
    }

    [Fact]
    public void Units_slow_down_where_a_disaster_strikes_unless_sheltered()
    {
        var sim = Match(MapType.Tundra);
        sim.Run(1);
        int worker = sim.Content.Units.IndexOf(GameContent.WorkerKey);
        var hq = sim.Hq(0);
        var walker = sim.SpawnUnitNear(worker, 0, hq);
        var calm = Match(MapType.Tundra);
        calm.Run(1);
        var calmWalker = calm.SpawnUnitNear(worker, 0, calm.Hq(0));
        var target = new FixVec2(hq.Position.X + Fix.FromInt(12), hq.Position.Y);
        Strike(sim, "thaw", hq);
        sim.Run(Warning(sim));
        calm.Run(Warning(sim));
        sim.Run(Seconds(3), Command.Move(0, [walker.Id], target));
        calm.Run(Seconds(3), Command.Move(0, [calmWalker.Id], target));
        var moved = FixVec2.Distance(walker.Position, hq.Position);
        var calmMoved = FixVec2.Distance(calmWalker.Position, calm.Hq(0).Position);
        Assert.True(moved < calmMoved * 3 / 4, $"thaw {moved} vs calm {calmMoved}");
    }

    [Fact]
    public void Reinforced_foundations_cut_the_thaw_and_the_storms_by_three_quarters()
    {
        var sim = Match(MapType.Tundra);
        sim.Run(1);
        sim.GrantTech(1, GameContent.FoundationsTechKey);
        var a = sim.Place(0, "barracks");
        var b = sim.Place(1, "barracks");
        Strike(sim, "thaw", a, b);
        sim.Run(Warning(sim) + sim.Disaster!.DurationTicks + 2);
        int hp = sim.BuildingDef(a).Hp;
        int lostA = hp - sim.Get(a.Id)!.Hp, lostB = hp - sim.Get(b.Id)!.Hp;
        Assert.True(lostA > 0);
        Assert.InRange(lostB, lostA / 4 - 15, lostA / 4 + 15);
    }

    [Fact]
    public void A_wildfire_burns_forests_and_firebreaks_spare_most_of_the_wood()
    {
        var sim = Match(MapType.Continent);
        sim.Run(1);
        sim.GrantTech(1, GameContent.FirebreakTechKey);
        var forest0 = sim.NearestNode(sim.Hq(0), "forest");
        var forest1 = sim.NearestNode(sim.Hq(1), "forest");
        int before0 = forest0.Amount, before1 = forest1.Amount;
        Strike(sim, "wildfire", (0, forest0), (1, forest1));
        sim.Run(Warning(sim) + sim.Disaster!.DurationTicks + 2);
        int burnt0 = before0 - (sim.Get(forest0.Id)?.Amount ?? 0), burnt1 = before1 - (sim.Get(forest1.Id)?.Amount ?? 0);
        Assert.True(burnt0 > 0);
        Assert.True(burnt1 < burnt0, $"{burnt1} burnt with firebreaks, {burnt0} without");
    }

    [Fact]
    public void Countermeasures_are_only_offered_where_their_disaster_strikes()
    {
        var desert = Match(MapType.Desert);
        Assert.False(desert.MeetsRequirements(0, desert.Content.Buildings[GameContent.DikeKey]));
        Assert.True(desert.MeetsRequirements(0, desert.Content.Buildings[GameContent.CoolingKey]));
        var tech = desert.Content.Techs[GameContent.FoundationsTechKey];
        Assert.NotNull(desert.ResearchBlocker(0, desert.Hq(0), tech));

        var lakes = Match(MapType.Lakes);
        Assert.True(lakes.MeetsRequirements(0, lakes.Content.Buildings[GameContent.DikeKey]));
        Assert.Contains(lakes.DisastersOfMap, d => d.Kind == DisasterKind.Storm);
        Assert.DoesNotContain(lakes.DisastersOfMap, d => d.Kind == DisasterKind.Heatwave);
    }

    [Fact]
    public void Every_map_type_has_a_disaster_and_every_disaster_a_countermeasure()
    {
        var content = GameContent.CreateDefault();
        foreach (var map in System.Enum.GetValues<MapType>())
            Assert.Contains(content.Disasters.All, d => d.Maps.Contains(map));
        foreach (var d in content.Disasters.All)
            Assert.True(d.CounterBuilding != null && content.Buildings.Contains(d.CounterBuilding) || d.CounterTech != null && content.Techs.Contains(d.CounterTech), d.Key);
        // The polluter pays: a clean player never takes more than the biggest emitter.
        Assert.InRange(content.DisasterRules.CleanDamagePercent, 0, 100);
    }

    [Fact]
    public void Disasters_never_defeat_a_player()
    {
        var sim = Match(MapType.Pangaea, seed: 3);
        sim.ClimateNanoDeg = 3_000_000_000;
        var events = sim.RunCollect(Minutes(30));
        Assert.True(events.Count(e => e.Type == SimEventType.DisasterWarning) >= 6);
        Assert.All(sim.Players, p => Assert.False(p.Defeated));
        Assert.All(sim.Players, p => Assert.Equal(sim.Content.Buildings["hq"].Hp, sim.Hq(p.Index).Hp));
    }

    [Fact]
    public void The_same_match_brings_the_same_disasters()
    {
        ulong Hash()
        {
            var sim = Match(MapType.Savanna, seed: 5);
            sim.ClimateNanoDeg = 2_600_000_000;
            sim.Run(Minutes(8));
            return sim.ComputeHash();
        }
        Assert.Equal(Hash(), Hash());
    }

    [Fact]
    public void Content_without_disasters_plays_without_them()
    {
        var content = GameContent.CreateDefault();
        content.DisasterRules = new DisasterRules { Enabled = false };
        var sim = Simulation.Create(new MatchSetup { Seed = 7, MapType = MapType.Lakes }, content);
        Assert.DoesNotContain(sim.RunCollect(Minutes(10)), e => e.Type == SimEventType.DisasterWarning);
        Assert.False(sim.MeetsRequirements(0, sim.Content.Buildings[GameContent.DikeKey]));
    }

    [Fact]
    public void The_sandbox_announces_a_disaster_where_a_real_one_would_strike_and_can_skip_the_warning()
    {
        Assert.Throws<System.InvalidOperationException>(() => Match(MapType.Desert).SandboxAnnounceDisaster("heatwave"));
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 7, MapSize = 96, MapType = MapType.Desert });
        sim.SandboxAnnounceDisaster("heatwave", strikeNow: true);
        Assert.Equal(sim.Players.Count, sim.DisasterZones.Count);
        Assert.Contains(sim.RunCollect(1), e => e.Type == SimEventType.DisasterStarted);
        Assert.True(sim.DisasterStriking);
    }

    [Fact]
    public void A_heatwave_slows_soldiers_but_never_kills_them()
    {
        var sim = Match(MapType.Desert);
        sim.ClimateNanoDeg = 3_000_000_000;
        sim.Run(1);
        var farm = sim.Place(0, "farm");
        int infantry = sim.Content.Units.IndexOf("infantry");
        for (int i = 0; i < 20; i++) sim.SpawnUnitNear(infantry, 0, farm);
        Strike(sim, "heatwave", farm);
        sim.Run(Warning(sim) + sim.Disaster!.DurationTicks + 2);
        Assert.Equal(20, sim.UnitsOf(0, "infantry").Count);
    }

    [Fact]
    public void A_zone_is_drawn_near_the_players_headquarters_never_on_a_forward_building()
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 7, MapSize = 96, MapType = MapType.Tundra });
        var hq0 = sim.Hq(0);
        var hq1 = sim.Hq(1);
        // A forward building of player 0 right next to the opponent's base.
        Assert.NotNull(sim.SandboxSpawnBuilding("farm", 0, hq1.TileX - 6, hq1.TileY));
        int reach = sim.Content.DisasterRules.AnchorReachTiles + 3;
        for (int i = 0; i < 12; i++)
        {
            sim.SandboxAnnounceDisaster("thaw");
            var zone = sim.DisasterZoneOf(0)!.Value;
            Assert.True(FixVec2.DistanceSquared(zone.Centre, hq0.Position) <= Fix.FromInt(reach * reach), $"zone {i} far from the headquarters");
            sim.Run(1);
        }
    }

    [Fact]
    public void A_climate_tier_crossed_while_waiting_brings_the_next_disaster_closer()
    {
        var sim = Match(MapType.Lakes);
        sim.Run(1);
        Assert.Equal(Minutes(9), sim.NextDisasterTick);
        sim.ClimateNanoDeg = 2_600_000_000;
        sim.Run(1);
        Assert.Equal(Minutes(3), sim.NextDisasterTick);
    }

    [Fact]
    public void Reading_the_shelters_between_steps_changes_nothing_in_the_simulation()
    {
        ulong Play(bool read)
        {
            var sim = Match(MapType.Lakes);
            sim.ClimateNanoDeg = 2_600_000_000;
            sim.Run(1);
            var farm = sim.Place(0, "farm");
            var dike = sim.Place(0, GameContent.DikeKey);
            Strike(sim, "flood", farm);
            var def = sim.Disaster!;
            sim.Run(Warning(sim) + 10);
            for (int t = 0; t < def.DurationTicks; t++)
            {
                // The HUD asks between two steps, as the client does each frame; the dike is torn down in the next one.
                if (read) sim.ShieldedFrom(def, 0, farm.Position);
                sim.Step(t == 5 ? [Command.Delete(0, [dike.Id])] : []);
            }
            Assert.True(sim.Get(farm.Id) is not { } f || f.Hp < sim.BuildingDef(farm).Hp, "the farm is flooded once its dike is gone");
            return sim.ComputeHash();
        }
        Assert.Equal(Play(false), Play(true));
    }
}
