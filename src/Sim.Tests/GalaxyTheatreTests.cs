using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using static Kardashev.Sim.Tests.SystemsTestUtil;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The galaxy in the simulation (lot 3 of plan-technique-age4.md), reached here through the sandbox (the Grand Faisceau
/// opens it in a real match, see GreatBeamTests): the Citadel that shoots and makes Flux, the Replicator that gathers Exotic matter, the Stellar collector in a
/// star's disk only, its yield by type of star and distance, the stars held, disputed and lost, the start zones that no one
/// else builds in, the nebulae that slow ships, and ships that go round the black hole.
/// </summary>
public class GalaxyTheatreTests
{
    private static (Simulation Sim, int Galaxy) Galaxy(int players = 2, int replicators = 2)
    {
        var sim = Simulation.CreateSandbox(players, 64);
        int galaxy = sim.SandboxAddGalaxy(replicators);
        for (int p = 0; p < players; p++) sim.SandboxCompleteGreatBeam(p);
        return (sim, galaxy);
    }

    private static Entity Citadel(Simulation sim, int player) =>
        sim.Entities.Single(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.CitadelKey);

    private static BuildingDef Collector(Simulation sim) => sim.Content.Buildings[GameContent.StellarCollectorKey];

    /// <summary>Every tile where this player may raise a Collector in the disk of this star, with the distance of its centre to the star.</summary>
    private static List<(int X, int Y, Fix Distance)> DiskSpots(Simulation sim, int galaxy, StarDisk star, int player)
    {
        var def = Collector(sim);
        var spots = new List<(int, int, Fix)>();
        int cx = star.Centre.X.ToIntFloor(), cy = star.Centre.Y.ToIntFloor();
        for (int y = cy - star.Outer - 2; y <= cy + star.Outer + 2; y++)
            for (int x = cx - star.Outer - 2; x <= cx + star.Outer + 2; x++)
                if (sim.CanBuildAt(player, galaxy, def.Index, x, y))
                    spots.Add((x, y, FixVec2.Distance(new FixVec2(Fix.FromInt(x + 1), Fix.FromInt(y + 1)), star.Centre)));
        // The corners of the square may reach a neighbouring star's disk (a giant of the next gap lies 20 tiles from a near star).
        return spots.FindAll(s => s.Item3 <= Fix.FromInt(star.Outer + 1));
    }

    [Fact]
    public void Only_a_match_of_age_4_has_the_galaxy_and_nobody_holds_it_at_first()
    {
        Assert.Equal(-1, Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 3 }).TheatreIndex(GameContent.GalaxyTheatre));
        var sim = Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 4 });
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        Assert.Equal(3, galaxy);
        Assert.Equal(TheatreGenerator.Galaxy, sim.Theatres[galaxy].Def.Generator);
        Assert.All(sim.Players, p => Assert.False(p.InTheatre(galaxy)));
        Assert.DoesNotContain(sim.Entities, e => e.Theatre == galaxy && e.Kind != EntityKind.ResourceNode);
        Assert.Throws<System.InvalidOperationException>(() => sim.SandboxAddGalaxy());
    }

    [Fact]
    public void The_sandbox_opens_the_galaxy_with_a_citadel_and_two_replicators_in_each_start_zone()
    {
        var (sim, galaxy) = Galaxy(players: 3);
        Assert.Equal(4, sim.TopAge);
        for (int p = 0; p < 3; p++)
        {
            Assert.True(sim.Players[p].InTheatre(galaxy));
            Assert.Equal(4, sim.Players[p].Age);
            var zone = sim.Theatres[galaxy].StartZones[p];
            var citadel = Citadel(sim, p);
            Assert.Equal((galaxy, zone.AnchorX, zone.AnchorY), (citadel.Theatre, citadel.TileX, citadel.TileY));
            Assert.Equal(2, sim.UnitsOf(p, GameContent.ReplicatorKey).Count(u => u.Theatre == galaxy));
            Assert.Equal(10, sim.Players[p].EconomyIn(galaxy).PopCap);
        }
    }

    [Fact]
    public void Galaxy_buildings_wait_for_the_great_beam()
    {
        var sim = Simulation.CreateSandbox(2, 64);
        sim.SandboxAddGalaxy();
        var collector = Collector(sim);
        sim.SandboxCompletePetal(0);
        Assert.False(sim.MeetsRequirements(0, collector));
        sim.SandboxCompleteGreatBeam(0);
        Assert.True(sim.MeetsRequirements(0, collector));
        Assert.False(sim.MeetsRequirements(1, collector));
    }

    /// <summary>The economy of the galaxy is paid in Flux alone; the Citadel itself is the first price in Exotic matter.</summary>
    [Fact]
    public void The_citadel_trains_replicators_for_flux_alone_and_costs_exotic_matter_itself()
    {
        var (sim, galaxy) = Galaxy(replicators: 0);
        var replicator = sim.Content.Units[GameContent.ReplicatorKey];
        Assert.Equal(new Cost(0, 0, 0, Flux: replicator.Cost.Flux), replicator.Cost);
        Assert.Equal(new Cost(0, 0, 0, Flux: Collector(sim).Cost.Flux), Collector(sim).Cost);
        Assert.True(sim.Content.Buildings[GameContent.CitadelKey].Cost.ExoticMatter > 0);
        var citadel = Citadel(sim, 0);
        sim.Give(0, new Cost(0, 0, 0, Flux: replicator.Cost.Flux));

        sim.Run(replicator.TrainTicks + Seconds(2), Command.Train(0, citadel.Id, replicator.Index));

        var built = Assert.Single(sim.UnitsOf(0, GameContent.ReplicatorKey));
        Assert.Equal(galaxy, built.Theatre);
    }

    [Fact]
    public void A_replicator_gathers_exotic_matter_and_unloads_at_its_citadel()
    {
        var (sim, galaxy) = Galaxy(replicators: 1);
        var citadel = Citadel(sim, 0);
        var replicator = sim.UnitsOf(0, GameContent.ReplicatorKey).Single();
        var deposit = sim.NearestNode(citadel, GameContent.DeadStarMatterKey);
        Assert.Equal(galaxy, deposit.Theatre);
        int capacity = sim.UnitDef(replicator).CarryCapacity;

        sim.Step([Command.Interact(0, [replicator.Id], deposit.Id)]);
        bool unloadedAtCitadel = false;
        for (int t = 0; t < Minutes(4) && sim.Players[0].ExoticMatter < Fix.FromInt(capacity); t++)
        {
            if (replicator.Order == OrderKind.ReturnCargo) unloadedAtCitadel = replicator.TargetId == citadel.Id;
            sim.Step([]);
            Assert.Equal(Terrain.Grass, sim.MapOf(replicator).GetTerrain(replicator.Position.TileX, replicator.Position.TileY));
        }

        Assert.True(sim.Players[0].ExoticMatter >= Fix.FromInt(capacity), "a full load of Exotic matter reached the stock");
        Assert.True(unloadedAtCitadel, "the load went to the Citadel, the only depot of the galaxy");
    }

    [Fact]
    public void The_citadel_makes_30_flux_a_minute()
    {
        var (sim, _) = Galaxy(replicators: 0);
        sim.Run(7);
        var start = sim.Players[0].Flux;
        sim.Run(Minutes(1));
        Assert.Equal(start + Fix.FromInt(30), sim.Players[0].Flux);
    }

    /// <summary>
    /// A Collector yields from 150 % on its star's inner edge to 60 % on the outer one, times the star's type: 70 % around
    /// a red dwarf, 100 % around a yellow one, 150 % around a blue giant (design, section 1.1).
    /// </summary>
    [Fact]
    public void A_collector_yields_by_its_distance_to_the_star_and_the_type_of_star()
    {
        var (sim, galaxy) = Galaxy(replicators: 0);
        var def = Collector(sim);
        foreach (var star in sim.Theatres[galaxy].Stars)
        {
            var spots = DiskSpots(sim, galaxy, star, star.Seat < 0 ? 0 : star.Seat);
            var nearest = spots.MinBy(s => s.Distance);
            var farthest = spots.MaxBy(s => s.Distance);
            int near = sim.SegmentYieldPercent(galaxy, def, nearest.X, nearest.Y), far = sim.SegmentYieldPercent(galaxy, def, farthest.X, farthest.Y);
            Assert.InRange(near, (sim.Content.SegmentNearYieldPercent - 15) * star.YieldPercent / 100, sim.Content.SegmentNearYieldPercent * star.YieldPercent / 100);
            Assert.InRange(far, sim.Content.SegmentFarYieldPercent * star.YieldPercent / 100, (sim.Content.SegmentFarYieldPercent + 15) * star.YieldPercent / 100);
        }
        Assert.Equal([70, 100, 150], sim.Theatres[galaxy].Stars.Select(s => s.YieldPercent).Distinct().Order());

        // The Flux follows: a Collector by a blue giant's inner edge makes 60 a minute times its yield.
        var giant = sim.Theatres[galaxy].Stars.First(s => s.Kind == StarKind.BlueGiant);
        var spot = DiskSpots(sim, galaxy, giant, 0).MinBy(s => s.Distance);
        var built = sim.SandboxSpawnBuilding(GameContent.StellarCollectorKey, 0, spot.X, spot.Y, galaxy)!;
        sim.Run(7);
        var start = sim.Players[0].Flux;
        sim.Run(Minutes(1));
        Assert.Equal(start + Fix.FromInt(30) + sim.FluxPerSecond(built) * 60, sim.Players[0].Flux);
        Assert.True(sim.FluxPerSecond(built) * 60 > Fix.FromInt(120), "a blue giant's inner edge yields more than twice a Collector's 60");
    }

    /// <summary>A Collector stands only in a star's disk, apart from every other Collector, and never in another seat's start zone.</summary>
    [Fact]
    public void A_collector_stands_only_in_a_free_disk_and_never_in_another_seats_start_zone()
    {
        var (sim, galaxy) = Galaxy(replicators: 1);
        var t = sim.Theatres[galaxy];
        var def = Collector(sim);
        var own = t.Stars.Where(s => s.Seat == 0).ToList();
        Assert.Equal(3, own.Count);
        foreach (var star in own)
        {
            Assert.NotEmpty(DiskSpots(sim, galaxy, star, 0));
            Assert.Empty(DiskSpots(sim, galaxy, star, 1));
        }
        var giant = t.Stars.First(s => s.Kind == StarKind.BlueGiant);
        Assert.NotEmpty(DiskSpots(sim, galaxy, giant, 0));
        Assert.NotEmpty(DiskSpots(sim, galaxy, giant, 1));

        // Beyond the outer edge, and on the star's own body, nothing stands.
        int gx = giant.Centre.X.ToIntFloor(), gy = giant.Centre.Y.ToIntFloor();
        Assert.False(sim.CanBuildAt(0, galaxy, def.Index, gx - 1, gy - giant.Outer - 4), "beyond the disk");
        Assert.False(sim.CanBuildAt(0, galaxy, def.Index, gx - 1, gy - 1), "on the star");
        Assert.False(sim.CanBuildAt(0, galaxy, sim.Content.Buildings[GameContent.SwarmSegmentKey].Index, DiskSpots(sim, galaxy, giant, 0)[0].X, DiskSpots(sim, galaxy, giant, 0)[0].Y), "a building of the system");
        // No other building of another seat in a zone either: the Citadel of player 1 by player 0's home star.
        var home = own.First(s => s.Kind == StarKind.YellowDwarf);
        var citadel = sim.Content.Buildings[GameContent.CitadelKey];
        Assert.False(sim.CanBuildAt(1, galaxy, citadel.Index, home.Centre.X.ToIntFloor() + home.Outer + 1, home.Centre.Y.ToIntFloor()), "another seat's Citadel by the home star");

        // Spacing: two tiles at least from any other Collector, the opponent's included.
        var (x, y, _) = DiskSpots(sim, galaxy, giant, 0).MinBy(s => s.Distance);
        Assert.NotNull(sim.SandboxSpawnBuilding(GameContent.StellarCollectorKey, 1, x, y, galaxy));
        Assert.DoesNotContain(DiskSpots(sim, galaxy, giant, 0), s => System.Math.Abs(s.X - x) < def.Size + sim.Content.SegmentSpacing && System.Math.Abs(s.Y - y) < def.Size + sim.Content.SegmentSpacing);

        // The refused order is ignored before anything is paid.
        var replicator = sim.UnitsOf(0, GameContent.ReplicatorKey).Single();
        sim.Give(0, new Cost(0, 0, 0, Flux: 1000));
        var flux = sim.Players[0].Flux;
        sim.Run(Seconds(5), Command.Build(0, [replicator.Id], def.Index, gx - 1, gy - giant.Outer - 4));
        Assert.True(sim.Players[0].Flux >= flux);
        Assert.DoesNotContain(sim.Entities, e => e.Kind == EntityKind.Building && e.DefIndex == def.Index && e.Owner == 0);
    }

    /// <summary>
    /// A star is held by the team that alone has complete Collectors in its disk, counted once however many allies stand
    /// there; disputed when two teams have; held again once the other's Collector falls (design, section 3.4).
    /// </summary>
    [Fact]
    public void A_star_is_held_by_one_team_disputed_by_two_and_counted_once()
    {
        var sim = Simulation.Create(new MatchSetup
        {
            Seed = 4, MaxAge = 4, Players = [new("usa", 0), new("china", 0), new("usa", 1), new("china", 1)],
        });
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        var t = sim.Theatres[galaxy];
        var def = Collector(sim);
        int giant = t.Stars.ToList().FindIndex(s => s.Kind == StarKind.BlueGiant);
        var spots = DiskSpots(sim, galaxy, t.Stars[giant], 0);
        Entity Raise(int player, bool complete = true)
        {
            var (x, y, _) = DiskSpots(sim, galaxy, t.Stars[giant], player).First();
            return sim.SpawnBuilding(def.Index, player, x, y, complete, galaxy);
        }
        Assert.NotEmpty(spots);
        Assert.All(sim.StarHolders(galaxy), h => Assert.Equal(Simulation.NoHolder, h));

        Raise(0);
        Raise(1);
        Assert.Equal(0, sim.StarHolders(galaxy)[giant]);
        Assert.Equal(1, sim.StarsHeldBy(0, galaxy));
        Assert.Equal(0, sim.StarsHeldBy(1, galaxy));

        var site = Raise(2, complete: false);
        Assert.Equal(0, sim.StarHolders(galaxy)[giant]);
        site.Hp = 0;
        sim.Step([]);
        Assert.Equal(0, sim.StarHolders(galaxy)[giant]);

        var enemy = Raise(3);
        Assert.Equal(Simulation.Disputed, sim.StarHolders(galaxy)[giant]);
        Assert.Equal(0, sim.StarsHeldBy(0, galaxy));
        enemy.Hp = 0;
        sim.Step([]);
        Assert.Equal(1, sim.StarsHeldBy(0, galaxy));
    }

    [Fact]
    public void A_nebula_slows_a_ship_by_30_percent()
    {
        var (sim, galaxy) = Galaxy(replicators: 0);
        var map = sim.Theatres[galaxy].Map;
        var (sx, sy) = Enumerable.Range(0, map.Height).SelectMany(y => Enumerable.Range(0, map.Width).Select(x => (x, y)))
            .First(c => map.IsSlow(c.x, c.y) && Enumerable.Range(-2, 5).All(d => map.IsSlow(c.x + d, c.y) && map.IsSlow(c.x, c.y + d)));
        var probe = sim.SandboxSpawnUnit(GameContent.GalacticProbeKey, 0, FixVec2.TileCenter(sx, sy), galaxy);
        var def = sim.UnitDef(probe);
        Assert.Equal(def.Speed * 70 / 100, sim.SpeedOf(probe, def));

        var start = probe.Position;
        sim.Step([Command.Move(0, [probe.Id], FixVec2.TileCenter(sx + 2, sy))]);
        sim.Step([]);
        sim.Step([]);
        Assert.True(probe.Position != start, "the probe moves");
        Assert.True(FixVec2.Distance(start, probe.Position) <= def.Speed * 3 * 70 / 100 + Fix.Cents(1), "three ticks in the nebula at most, at 70 %");

        var citadel = Citadel(sim, 0);
        Assert.False(map.IsSlow(citadel.TileX, citadel.TileY));
        var outside = sim.SandboxSpawnUnit(GameContent.GalacticProbeKey, 0, citadel.Position, galaxy);
        Assert.Equal(def.Speed, sim.SpeedOf(outside, def));
        Assert.True(OnlyTheGalaxyIsSlow(sim), "the speeds of ages 1 to 3 are unchanged");
    }

    private static bool OnlyTheGalaxyIsSlow(Simulation sim)
    {
        for (int t = 0; t < sim.Theatres.Count; t++)
        {
            if (sim.Theatres[t].Def.Key == GameContent.GalaxyTheatre) continue;
            var m = sim.Theatres[t].Map;
            for (int y = 0; y < m.Height; y++)
                for (int x = 0; x < m.Width; x++)
                    if (m.IsSlow(x, y)) return false;
        }
        return true;
    }

    /// <summary>The Citadel fires on its own on an enemy in range, like the Forum of Age of Empires (decision 79), and not beyond.</summary>
    [Fact]
    public void The_citadel_fires_on_an_enemy_in_range_and_not_beyond()
    {
        var (sim, galaxy) = Galaxy(replicators: 0);
        var citadel = Citadel(sim, 0);
        var def = sim.BuildingDef(citadel);
        var map = sim.Theatres[galaxy].Map;
        // The first open tile whose centre lies this far from the Citadel's.
        FixVec2 Free(int from, int to)
        {
            for (int y = 1; y < map.Height - 1; y++)
                for (int x = 1; x < map.Width - 1; x++)
                {
                    var at = FixVec2.TileCenter(x, y);
                    var d = FixVec2.Distance(at, citadel.Position);
                    if (d >= Fix.FromInt(from) && d <= Fix.FromInt(to) && map.IsWalkable(x, y)) return at;
                }
            throw new System.InvalidOperationException("no open tile");
        }
        var near = sim.SandboxSpawnUnit(GameContent.ReplicatorKey, 1, Free(6, 8), galaxy);
        var far = sim.SandboxSpawnUnit(GameContent.ReplicatorKey, 1, Free(22, 26), galaxy);
        int nearHp = near.Hp, farHp = far.Hp;
        Assert.True(sim.InRange(citadel, Fix.Zero, near, def.Range));
        Assert.False(sim.InRange(citadel, Fix.Zero, far, def.Range), $"far at {far.Position}, citadel at {citadel.Position}, range {def.Range}");

        sim.Run(Seconds(3));

        Assert.True(!near.Alive || near.Hp <= nearHp - GameContent.CitadelDamage, "the Citadel hit the one in range");
        Assert.Equal(farHp, far.Hp);
    }

    [Fact]
    public void A_ship_goes_round_the_black_hole_without_crossing_it()
    {
        var (sim, galaxy) = Galaxy(replicators: 0);
        var map = sim.Theatres[galaxy].Map;
        var (c, cy) = sim.Theatres[galaxy].Hub;
        var ship = sim.SandboxSpawnUnit(GameContent.StellarFrigateKey, 0, new FixVec2(Fix.FromInt(c) + Fix.Half, Fix.FromInt(cy - 26)), galaxy);
        var goal = new FixVec2(Fix.FromInt(c) + Fix.Half, Fix.FromInt(cy + 26));

        sim.Step([Command.Move(0, [ship.Id], goal)]);
        int ticks = 0;
        for (; ticks < Seconds(90) && ship.Position != goal; ticks++)
        {
            sim.Step([]);
            Assert.Equal(Terrain.Grass, map.GetTerrain(ship.Position.TileX, ship.Position.TileY));
        }

        Assert.Equal(goal, ship.Position);
        Assert.True(Fix.FromInt(ticks) * sim.UnitDef(ship).Speed > Fix.FromInt(56), "the ship went round, not through");
    }

    [Fact]
    public void Two_sandboxes_with_the_galaxy_stay_in_step()
    {
        ulong Play()
        {
            var (sim, _) = Galaxy(players: 3);
            foreach (var p in sim.Players)
            {
                var replicators = sim.UnitsOf(p.Index, GameContent.ReplicatorKey).Select(u => u.Id).ToArray();
                sim.Step([Command.Interact(p.Index, replicators, sim.NearestNode(Citadel(sim, p.Index), GameContent.AccretionMatterKey).Id)]);
            }
            sim.Run(Minutes(2));
            return sim.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }
}
