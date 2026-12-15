using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The end of the galaxy's content (lot 6e of plan-technique-age4.md; design-age4-galactique.md, sections 4, 8 and 9), on
/// the real "galaxie" start: the upgrades of its buildings and their exclusive choices, the Siphon stellaire star by star
/// (refused on a star the team does not hold alone, a reserve that runs down only while held, a star gone out for everyone
/// that leaves its deposit and stays in the galaxy's count, Cohesion -1 a star up to -5, saved and hashed), and each
/// genius' age 4 effect.
/// </summary>
public class Age4TechsTests
{
    private static Simulation GalaxyStart(string p0 = "usa", string p1 = "china") => Simulation.Create(new MatchSetup
    {
        Seed = 7, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, MapSize = MapSizes.MinFor(2),
        Players = [new PlayerSetup(p0, 0), new PlayerSetup(p1, 1)],
    });

    private static int Galaxy(Simulation sim) => sim.TheatreIndex(GameContent.GalaxyTheatre);

    private static Entity Citadel(Simulation sim, int player) =>
        sim.Entities.First(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.CitadelKey);

    private static List<(int X, int Y)> DiskSpots(Simulation sim, int player, int star, string key)
    {
        int galaxy = Galaxy(sim);
        var s = sim.Theatres[galaxy].Stars[star];
        var def = sim.Content.Buildings[key];
        int cx = s.Centre.X.ToIntFloor(), cy = s.Centre.Y.ToIntFloor();
        var spots = new List<(int, int, long)>();
        for (int y = cy - s.Outer - 3; y <= cy + s.Outer + 3; y++)
            for (int x = cx - s.Outer - 3; x <= cx + s.Outer + 3; x++)
                if (sim.CanBuildAt(player, galaxy, def.Index, x, y)) spots.Add((x, y, (long)(x - cx) * (x - cx) + (long)(y - cy) * (y - cy)));
        return spots.OrderBy(p => p.Item3).Select(p => (p.Item1, p.Item2)).ToList();
    }

    /// <summary>Stars free of anyone's Collector where this player may build, its own first, then the nearest.</summary>
    private static List<int> FreeStars(Simulation sim, int player)
    {
        int galaxy = Galaxy(sim);
        var stars = sim.Theatres[galaxy].Stars;
        var citadel = Citadel(sim, player).Position;
        var holders = sim.StarHolders(galaxy);
        return Enumerable.Range(0, stars.Count).Where(i => holders[i] == Simulation.NoHolder && DiskSpots(sim, player, i, GameContent.StellarCollectorKey).Count > 0)
            .OrderBy(i => stars[i].Seat != player).ThenBy(i => FixVec2.DistanceSquared(stars[i].Centre, citadel)).ToList();
    }

    private static Entity Collect(Simulation sim, int player, int star, bool complete = true)
    {
        var (x, y) = DiskSpots(sim, player, star, GameContent.StellarCollectorKey).First();
        return sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey), player, x, y, complete, Galaxy(sim));
    }

    private static Entity Place(Simulation sim, int player, string key)
    {
        int galaxy = Galaxy(sim);
        var def = sim.Content.Buildings[key];
        var near = Citadel(sim, player);
        for (int r = 4; r < 40; r++)
            for (int y = near.TileY - r; y <= near.TileY + r; y++)
                for (int x = near.TileX - r; x <= near.TileX + r; x++)
                    if (sim.CanBuildAt(player, galaxy, def.Index, x, y)) return sim.SpawnBuilding(def.Index, player, x, y, complete: true, galaxy);
        throw new Xunit.Sdk.XunitException($"no room for {key}");
    }

    private static int CohesionTarget(Simulation sim, int player) => sim.Players[player].Modifier(Stat.CohesionTarget);

    // Upgrades ------------------------------------------------------------------------------------------------

    [Fact]
    public void Every_galaxy_building_but_the_habitat_and_the_wonder_has_its_upgrades_exclusive_where_ethical()
    {
        var c = GameContent.CreateDefault();
        var byBuilding = c.Techs.All.Where(t => t.IsUpgrade && t.Age == 4).GroupBy(t => t.Building).ToDictionary(g => g.Key, g => g.ToList());
        string[] ethical = [GameContent.CitadelKey, GameContent.StellarCollectorKey, GameContent.ExoticRefineryKey, GameContent.GalacticYardKey];
        foreach (var key in ethical)
        {
            var ups = byBuilding[key];
            Assert.Equal(3, ups.Count);
            Assert.Equal([EthicsTag.Neutral, EthicsTag.Virtuous, EthicsTag.Predatory], ups.Select(t => t.Tag));
            Assert.Equal(ups[2].Key, ups[1].Excludes);
        }
        // No natural ethical path (design, section 4.1): neutral upgrades only.
        Assert.Single(byBuilding[GameContent.CondenserKey]);
        Assert.Single(byBuilding[GameContent.PortalKey]);
        Assert.Equal(2, byBuilding[GameContent.BastionKey].Count);
        foreach (var key in new[] { GameContent.CondenserKey, GameContent.PortalKey, GameContent.BastionKey })
            Assert.All(byBuilding[key], t => Assert.Equal(EthicsTag.Neutral, t.Tag));
        Assert.Equal(7, byBuilding.Count);
        // The Chantier's upgrades reach every ship it trains, the Bastion's aim every armour of the galaxy's fleet.
        var ships = c.Buildings[GameContent.GalacticYardKey].Trains;
        Assert.Equal(ships.Order(), c.Techs["galactic_yard_volunteers"].Modifiers.Where(m => m.Unit != null).Select(m => m.Unit!).Order());
        Assert.Equal(ships.Order(), c.Techs["galactic_yard_contract"].Modifiers.Where(m => m.Unit != null).Select(m => m.Unit!).Order());
        Assert.All(ships.Select(k => c.Units[k].Armor).Distinct(), a => Assert.Contains(c.Techs["bastion_aim"].Modifiers, m => m.Against == a));
    }

    [Fact]
    public void Preserved_stars_and_bare_hulls_exclude_each_other()
    {
        var sim = GalaxyStart();
        var collector = Collect(sim, 0, FreeStars(sim, 0)[0]);
        sim.GrantTech(0, "collector_preserved");
        Assert.Equal("Incompatible avec Étoiles préservées", sim.ResearchBlocker(0, collector, sim.Content.Techs["collector_bare"]));
        var other = GalaxyStart();
        var hers = Collect(other, 0, FreeStars(other, 0)[0]);
        other.GrantTech(0, "collector_bare");
        Assert.Equal("Incompatible avec Coques nues", other.ResearchBlocker(0, hers, other.Content.Techs["collector_preserved"]));
    }

    [Fact]
    public void Adaptive_mirrors_raise_a_collectors_flux_by_a_fifth_and_not_the_citadels()
    {
        var sim = GalaxyStart();
        var collector = Collect(sim, 0, FreeStars(sim, 0)[0]);
        var citadel = Citadel(sim, 0);
        sim.Run(1);
        var before = sim.FluxPerSecond(collector);
        var citadelBefore = sim.FluxPerSecond(citadel);
        sim.GrantTech(0, "collector_mirrors");
        sim.Run(1);
        Assert.Equal(before * 120 / 100, sim.FluxPerSecond(collector));
        Assert.Equal(citadelBefore, sim.FluxPerSecond(citadel));
    }

    [Fact]
    public void Preserved_stars_give_a_point_of_cohesion_per_five_stars_held()
    {
        var sim = GalaxyStart();
        var stars = FreeStars(sim, 0);
        Assert.True(stars.Count >= 5, $"only {stars.Count} stars to hold");
        foreach (int star in stars.Take(4)) Collect(sim, 0, star);
        sim.Run(1);
        int before = CohesionTarget(sim, 0);
        sim.GrantTech(0, "collector_preserved");
        sim.Run(1);
        Assert.Equal(before, CohesionTarget(sim, 0));
        Collect(sim, 0, stars[4]);
        sim.Run(1);
        Assert.Equal(5, sim.StarsHeld(0));
        Assert.Equal(before + 1, CohesionTarget(sim, 0));
    }

    [Fact]
    public void Bare_hulls_make_collectors_cheaper_and_frailer_those_standing_included()
    {
        var sim = GalaxyStart();
        var def = sim.Content.Buildings[GameContent.StellarCollectorKey];
        var standing = Collect(sim, 0, FreeStars(sim, 0)[0]);
        sim.Run(1);
        int target = CohesionTarget(sim, 0);
        var theirs = sim.BuildingCost(1, def);
        sim.GrantTech(0, "collector_bare");
        sim.Run(2);
        Assert.Equal(def.Cost.Percent(70), sim.BuildingCost(0, def));
        Assert.Equal(def.Hp * 70 / 100, sim.MaxHp(standing));
        Assert.Equal(def.Hp * 70 / 100, standing.Hp);
        var built = Collect(sim, 0, FreeStars(sim, 0)[0]);
        Assert.Equal(def.Hp * 70 / 100, built.Hp);
        Assert.Equal(target - 3, CohesionTarget(sim, 0));
        // The other player's stay as they are.
        Assert.Equal(theirs, sim.BuildingCost(1, def));
    }

    [Fact]
    public void Stellar_armour_raises_the_bastions_standing_and_a_wounded_one_keeps_its_wound()
    {
        var sim = GalaxyStart();
        var bastion = Place(sim, 0, GameContent.BastionKey);
        int full = sim.Content.Buildings[GameContent.BastionKey].Hp;
        bastion.Hp = full - 500;
        sim.GrantTech(0, "bastion_armour");
        sim.Run(2);
        Assert.Equal(full * 130 / 100, sim.MaxHp(bastion));
        Assert.Equal(full * 130 / 100 - 500, bastion.Hp);
    }

    [Fact]
    public void Stellar_guns_reach_beyond_fourteen_tiles_and_short_of_the_launcher()
    {
        var sim = GalaxyStart();
        var def = sim.Content.Buildings[GameContent.CitadelKey];
        sim.GrantTech(0, "citadel_guns");
        sim.Run(1);
        var range = sim.BuildingRange(0, def);
        Assert.True(range >= Fix.FromInt(14) && range < Fix.FromInt(GameContent.LauncherRange), $"range {range}");
        Assert.Equal(def.Range, sim.BuildingRange(1, def));
    }

    [Fact]
    public void Hospitality_and_conscription_price_the_replicators()
    {
        var sim = GalaxyStart();
        var replicator = sim.Content.Units[GameContent.ReplicatorKey];
        sim.GrantTech(0, "citadel_hospitality");
        sim.GrantTech(1, "citadel_conscription");
        sim.Run(1);
        // The Japanese genius is not hosted here: the Citadel's upgrades alone.
        Assert.Equal(replicator.Cost.Percent(80), sim.UnitCost(0, replicator));
        Assert.Equal(replicator.Cost.Percent(60), sim.UnitCost(1, replicator));
        Assert.Equal(replicator.Hp * 70 / 100, sim.UnitMaxHp(1, replicator));
    }

    [Fact]
    public void Fast_transit_takes_three_seconds_for_its_owner_only()
    {
        var sim = GalaxyStart();
        Assert.Equal(Seconds(5), sim.TransitTicksOf(0));
        sim.GrantTech(0, "portal_fast");
        sim.Run(1);
        Assert.Equal(Seconds(3), sim.TransitTicksOf(0));
        Assert.Equal(Seconds(5), sim.TransitTicksOf(1));
    }

    [Fact]
    public void Fine_condensation_runs_a_quarter_more_flux_into_exotic_matter_at_the_same_rate()
    {
        var sim = GalaxyStart();
        Place(sim, 0, GameContent.CondenserKey);
        sim.Give(0, new Cost(0, 0, 0, Flux: 5000));
        sim.Run(Seconds(2));
        Fix Gain(int ticks)
        {
            var start = sim.Players[0].ExoticMatter;
            sim.Run(ticks);
            return sim.Players[0].ExoticMatter - start;
        }
        var plain = Gain(Minutes(1));
        sim.GrantTech(0, "condenser_fine");
        sim.Run(1);
        var fine = Gain(Minutes(1));
        Assert.True(plain > Fix.Zero, "the Condenseur makes Exotic matter");
        Assert.InRange((fine * 100 / plain).ToDoubleForDisplay(), 124.0, 126.0);
    }

    /// <summary>A Replicator put beside an Exotic matter deposit, gathering, for <paramref name="ticks"/>: what it carries and what the deposit lost.</summary>
    private static (Fix Carried, int Taken) Gather(string? tech, int ticks)
    {
        var sim = GalaxyStart();
        if (tech != null) sim.GrantTech(0, tech);
        int galaxy = Galaxy(sim);
        var replicator = sim.Entities.First(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.ReplicatorKey);
        var node = sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && e.Theatre == galaxy && sim.NodeDef(e).Gives == ResourceKind.ExoticMatter)
            .OrderBy(e => FixVec2.DistanceSquared(e.Position, replicator.Position)).First();
        int before = node.Amount;
        replicator.Position = node.Position + new FixVec2(Fix.One, Fix.Zero);
        sim.Run(ticks, Command.Interact(0, [replicator.Id], node.Id));
        return (replicator.CarryAmount, before - node.Amount);
    }

    [Fact]
    public void The_refinery_upgrades_gather_more_or_spare_the_deposits()
    {
        var plain = Gather(null, Seconds(6));
        Assert.True(plain.Carried > Fix.FromInt(5), $"carried {plain.Carried}");
        var tanks = Gather("refinery_tanks", Seconds(6));
        var deep = Gather("refinery_deep", Seconds(6));
        Assert.InRange((tanks.Carried * 100 / plain.Carried).ToDoubleForDisplay(), 120.0, 130.0);
        Assert.InRange((deep.Carried * 100 / plain.Carried).ToDoubleForDisplay(), 145.0, 155.0);
        var measured = Gather("refinery_measured", Seconds(6));
        Assert.Equal(plain.Carried, measured.Carried);
        Assert.InRange(measured.Taken, plain.Taken * 70 / 100 - 1, plain.Taken * 70 / 100 + 1);
    }

    // The Siphon --------------------------------------------------------------------------------------------------

    [Fact]
    public void A_siphon_is_refused_on_a_disputed_star_a_foreign_collector_and_a_site()
    {
        var sim = GalaxyStart();
        var stars = FreeStars(sim, 0);
        int open = stars.First(i => DiskSpots(sim, 1, i, GameContent.StellarCollectorKey).Count > 0);
        var mine = Collect(sim, 0, open);
        var theirs = Collect(sim, 1, open);
        Assert.Equal(Simulation.Disputed, sim.StarHolders(Galaxy(sim))[open]);
        Assert.StartsWith("Étoile disputée", sim.SiphonBlocker(0, mine));
        sim.Run(2, Command.SiphonStar(0, mine.Id));
        Assert.Empty(sim.Siphons);

        // Another player's Collector, a site, a unit, ids out of range: refused and harmless, whatever a peer sends.
        var site = Collect(sim, 0, stars.First(i => i != open), complete: false);
        Assert.Equal("Collecteur en construction", sim.SiphonBlocker(0, site));
        var unit = sim.Entities.First(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit);
        sim.Run(2, Command.SiphonStar(0, theirs.Id), Command.SiphonStar(0, site.Id), Command.SiphonStar(0, unit.Id),
            Command.SiphonStar(0, -5), Command.SiphonStar(0, int.MaxValue), Command.SiphonStar(0, 0), Command.SiphonStar(7, mine.Id));
        Assert.Empty(sim.Siphons);
        Assert.Equal("Sélectionnez un de vos Collecteurs stellaires", sim.SiphonBlocker(0, theirs));
    }

    [Fact]
    public void A_siphoned_star_pays_more_then_goes_out_for_everyone_leaves_its_deposit_and_stays_counted()
    {
        var sim = GalaxyStart();
        int galaxy = Galaxy(sim);
        int star = FreeStars(sim, 0)[0];
        var collector = Collect(sim, 0, star);
        var second = Collect(sim, 0, star);
        sim.Run(1);
        var plain = sim.FluxPerSecond(collector);
        int stars = sim.GalaxyStars, threshold = sim.TypeIIIThreshold;
        Assert.Null(sim.SiphonBlocker(0, collector));

        var events = sim.RunCollect(Seconds(1), Command.SiphonStar(0, collector.Id));
        Assert.Contains(events, e => e.Type == SimEventType.StarSiphoned && e.A == collector.Id && e.B == 0 && e.C == star);
        Assert.Equal(plain * 160 / 100, sim.FluxPerSecond(collector));
        Assert.Equal("Étoile déjà siphonnée", sim.SiphonBlocker(0, second));
        // A second order on the same star changes nothing.
        sim.Run(1, Command.SiphonStar(0, second.Id));
        Assert.Single(sim.Siphons);

        // Still lit a second short of its reserve (one second already run since the order, one more counted below).
        sim.Run(Seconds(sim.Content.SiphonReserveSeconds - 2));
        Assert.False(sim.StarExtinct(galaxy, star));
        Assert.Equal(plain * 160 / 100, sim.FluxPerSecond(collector));
        events = sim.RunCollect(Seconds(2));
        var gone = Assert.Single(events, e => e.Type == SimEventType.StarExtinguished);
        Assert.True(sim.StarExtinct(galaxy, star));
        Assert.Equal(Fix.Zero, sim.FluxPerSecond(collector));
        Assert.Equal(Simulation.NoHolder, sim.StarHolders(galaxy)[star]);
        Assert.Equal(stars, sim.GalaxyStars);
        Assert.Equal(threshold, sim.TypeIIIThreshold);
        var deposit = sim.Get(gone.A)!;
        Assert.Equal(GameContent.ExtinctStarMatterKey, sim.NodeDef(deposit).Key);
        Assert.Equal(GameContent.ExtinctStarMatter, deposit.Amount);
        var s = sim.Theatres[galaxy].Stars[star];
        Assert.True(FixVec2.Distance(deposit.Position, s.Centre) <= Fix.FromInt(s.Outer));
        // Nobody builds there any more: an out star is no star to hold.
        Assert.Empty(DiskSpots(sim, 1, star, GameContent.StellarCollectorKey));
        Assert.Equal("Étoile éteinte", sim.SiphonBlocker(0, second));
    }

    [Fact]
    public void A_star_with_a_layered_brain_in_its_disk_is_never_siphoned()
    {
        var sim = GalaxyStart();
        int star = FreeStars(sim, 0)[0];
        var collector = Collect(sim, 0, star);
        var brain = sim.Content.Buildings[GameContent.LayeredBrainKey];
        var s = sim.Theatres[Galaxy(sim)].Stars[star];
        var spot = Enumerable.Range(s.Centre.TileY - s.Outer, 2 * s.Outer + 1)
            .SelectMany(y => Enumerable.Range(s.Centre.TileX - s.Outer, 2 * s.Outer + 1).Select(x => (x, y)))
            .Where(p => sim.CanPlaceBuilding(Galaxy(sim), brain.Index, p.x, p.y))
            .OrderBy(p => System.Math.Abs((p.x - s.Centre.TileX) * (p.x - s.Centre.TileX) + (p.y - s.Centre.TileY) * (p.y - s.Centre.TileY) - s.Inner * s.Inner)).First();
        var site = sim.SpawnBuilding(brain.Index, 0, spot.x, spot.y, complete: false, Galaxy(sim));
        Assert.Equal(star, sim.StarOf(site));
        Assert.StartsWith("Un Cerveau en couches", sim.SiphonBlocker(0, collector));
        sim.Run(2, Command.SiphonStar(0, collector.Id));
        Assert.Empty(sim.Siphons);
    }

    [Fact]
    public void The_reserve_only_runs_down_while_the_siphoners_team_holds_the_star()
    {
        var sim = GalaxyStart();
        int galaxy = Galaxy(sim);
        int star = FreeStars(sim, 0).First(i => DiskSpots(sim, 1, i, GameContent.StellarCollectorKey).Count > 0);
        var collector = Collect(sim, 0, star);
        sim.Run(1);
        var plain = sim.FluxPerSecond(collector);
        sim.Run(Seconds(10), Command.SiphonStar(0, collector.Id));
        int left = sim.SiphonOf(galaxy, star)!.Value.TicksLeft;
        Assert.InRange(left, Seconds(sim.Content.SiphonReserveSeconds - 11), Seconds(sim.Content.SiphonReserveSeconds - 9));

        // An enemy Collector disputes it: the siphon waits, and the bonus with it.
        var theirs = Collect(sim, 1, star);
        sim.Run(Seconds(30));
        var paused = sim.SiphonOf(galaxy, star)!.Value;
        Assert.False(paused.Draining);
        Assert.InRange(paused.TicksLeft, left - Seconds(1), left);
        Assert.Equal(plain, sim.FluxPerSecond(collector));

        theirs.Hp = 0;
        sim.Run(Seconds(5));
        Assert.True(sim.SiphonOf(galaxy, star)!.Value.Draining);
        Assert.True(sim.SiphonOf(galaxy, star)!.Value.TicksLeft < paused.TicksLeft);
    }

    [Fact]
    public void Each_star_siphoned_costs_a_point_of_cohesion_up_to_five()
    {
        var sim = GalaxyStart();
        var stars = FreeStars(sim, 0);
        Assert.True(stars.Count >= 6, $"only {stars.Count} stars to hold");
        var collectors = stars.Take(6).Select(s => Collect(sim, 0, s)).ToList();
        sim.Run(1);
        int before = CohesionTarget(sim, 0);
        sim.Run(2, Command.SiphonStar(0, collectors[0].Id));
        Assert.Equal(before - 1, CohesionTarget(sim, 0));
        sim.Run(2, collectors.Skip(1).Select(c => Command.SiphonStar(0, c.Id)).ToArray());
        Assert.Equal(6, sim.StarsSiphonedBy(0));
        Assert.Equal(before - 5, CohesionTarget(sim, 0));
        Assert.Equal(0, sim.StarsSiphonedBy(1));
    }

    [Fact]
    public void A_snapshot_in_the_middle_of_a_siphon_steps_like_the_match_it_was_taken_from()
    {
        var setup = new MatchSetup
        {
            Seed = 7, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, MapSize = MapSizes.MinFor(2),
            Players = [new PlayerSetup("usa", 0), new PlayerSetup("china", 1)],
        };
        var sim = Simulation.Create(setup);
        var twin = Simulation.Create(setup);
        var collector = Collect(sim, 0, FreeStars(sim, 0)[0]);
        Collect(twin, 0, FreeStars(twin, 0)[0]);
        sim.Run(Seconds(3), Command.SiphonStar(0, collector.Id));
        twin.Run(Seconds(3));
        Assert.Single(sim.Siphons);
        var copy = Simulation.Create(setup);
        copy.LoadState(sim.SaveState());
        Assert.Equal(sim.ComputeHash(), copy.ComputeHash());
        Assert.Equal(sim.Siphons, copy.Siphons);
        sim.Run(Seconds(20));
        copy.Run(Seconds(20));
        Assert.Equal(sim.ComputeHash(), copy.ComputeHash());
        // The siphon is in the hash: the same match without it, at the same tick, differs.
        twin.Run(Seconds(20));
        Assert.NotEqual(twin.ComputeHash(), sim.ComputeHash());
    }

    // Geniuses ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Every_genius_has_an_age_4_effect_of_one_item_of_the_galaxy()
    {
        var c = GameContent.CreateDefault();
        foreach (var g in c.Geniuses.All)
        {
            Assert.StartsWith("Âge 4", g.Age4Description);
            Assert.NotEmpty(g.Age4Modifiers);
            foreach (var m in g.Age4Modifiers)
            {
                // The one exception, measured (chine.md, 14/12/2026): China's building speed, which won it the race to the stars.
                if (g.Key == "china_genius" && m == new Modifier(Stat.BuildSpeed, -10)) continue;
                string? galaxy = m.Building != null ? c.Buildings[m.Building].Theatre : m.Unit != null ? c.Units[m.Unit].Theatre : null;
                Assert.Equal(GameContent.GalaxyTheatre, galaxy);
                Assert.InRange(m.Value, -25, 33);
            }
        }
        // Design, section 9.
        Assert.Contains(c.Geniuses["usa_genius"].Age4Modifiers, m => m.Stat == Stat.BuildingCost && m.Value == -25 && m.Building == GameContent.PortalKey);
        Assert.Contains(c.Geniuses["china_genius"].Age4Modifiers, m => m.Stat == Stat.BuildingCost && m.Value == -15 && m.Building == GameContent.StellarCollectorKey);
    }

    [Fact]
    public void The_geniuses_age_4_effects_apply_at_age_4_only()
    {
        var sim = GalaxyStart();
        var portal = sim.Content.Buildings[GameContent.PortalKey];
        var collector = sim.Content.Buildings[GameContent.StellarCollectorKey];
        foreach (var p in sim.Players) { p.GeniusHosted = true; p.GeniusHostedTick = sim.Tick; }
        sim.Run(1);
        Assert.Equal(portal.Cost.Percent(75), sim.BuildingCost(0, portal));
        Assert.Equal(collector.Cost.Percent(85), sim.BuildingCost(1, collector));
        Assert.Equal(collector.Cost, sim.BuildingCost(0, collector));
        Assert.Equal(33, sim.Players[0].BuildingModifier(portal.Index, Stat.BuildSpeed));
        Assert.Equal(0, sim.Players[1].Modifier(Stat.BuildSpeed));

        sim.Players[0].GreatBeamDone = false;
        sim.Players[1].GreatBeamDone = false;
        sim.Run(1);
        Assert.Equal(portal.Cost, sim.BuildingCost(0, portal));
        Assert.Equal(10, sim.Players[1].Modifier(Stat.BuildSpeed));
    }

    [Fact]
    public void The_american_genius_builds_portals_a_quarter_faster()
    {
        static int TicksToBuild(bool hosted)
        {
            var sim = GalaxyStart();
            sim.Players[0].GeniusHosted = hosted;
            int galaxy = Galaxy(sim);
            var def = sim.Content.Buildings[GameContent.PortalKey];
            var site = Place(sim, 0, GameContent.PortalKey);
            site.IsComplete = false;
            site.BuildProgress = Fix.Zero;
            var worker = sim.Entities.First(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && e.Theatre == galaxy && sim.UnitDef(e).CanBuild);
            worker.Position = site.Position + new FixVec2(Fix.FromInt(2), Fix.Zero);
            sim.Run(1, Command.Interact(0, [worker.Id], site.Id));
            int ticks = 1;
            while (!site.IsComplete && ticks < Minutes(5)) { sim.Step([]); ticks++; }
            Assert.True(site.IsComplete);
            Assert.Equal(galaxy, site.Theatre);
            return ticks;
        }
        int plain = TicksToBuild(false), fast = TicksToBuild(true);
        Assert.InRange(fast * 100.0 / plain, 72.0, 78.0);
    }
}
