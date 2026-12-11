using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Kardashev.Sim.World;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Decision 84: a player comes out of the Grand Faisceau's wormhole at an exit of the galaxy drawn for it, among twice as
/// many exits as players (six at least), each with the same kit. The same draw on every machine; never closer than 60
/// degrees (or than even spacing past six players) to a player already out, nor farther than 135 from the nearest; nothing
/// to read from the seat; every exit as good as another; the exits nobody came out of are open to all.
/// </summary>
public class WormholeTests(ITestOutputHelper output)
{
    private static Simulation GalaxyStart(int players, ulong seed, int teams = 0) => Simulation.Create(new MatchSetup
    {
        Seed = seed, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, MapSize = MapSizes.MinFor(players),
        Players = Enumerable.Range(0, players).Select(i => new PlayerSetup(i % 2 == 0 ? "usa" : "china", teams > 0 ? i % teams : i)).ToList(),
    });

    private static Theatre Galaxy(Simulation sim) => sim.Theatres[sim.TheatreIndex(GameContent.GalaxyTheatre)];

    [Theory]
    [InlineData(2, 6)]
    [InlineData(3, 6)]
    [InlineData(4, 8)]
    [InlineData(6, 12)]
    [InlineData(8, 16)]
    public void The_galaxy_has_twice_as_many_exits_as_players_each_with_its_kit(int players, int exits)
    {
        Assert.Equal(exits, GalaxyMapGenerator.ExitCount(players));
        var layout = GalaxyMapGenerator.Generate(players, 3, MapSizes.MinFor(players));
        Assert.True(layout.DrawsExits);
        Assert.Equal(exits, layout.StartZones.Count);
        for (int e = 0; e < exits; e++)
        {
            Assert.Equal([StarKind.RedDwarf, StarKind.YellowDwarf, StarKind.YellowDwarf], layout.Stars!.Where(s => s.Seat == e).Select(s => s.Kind).Order());
            Assert.Single(layout.Sites, s => s.Kind == SiteKind.Ruin && s.Seat == e);
        }
    }

    [Fact]
    public void Before_its_draw_a_player_has_no_zone_and_the_exits_belong_to_no_one()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 5, MaxAge = 4 });
        var t = Galaxy(sim);
        Assert.Equal(6, t.Exits.Count);
        Assert.All(sim.Players, p => Assert.Equal((-1, true), (t.ExitOf(p.Index), t.StartZones[p.Index].IsNone)));
        Assert.All(t.Stars, s => Assert.Equal(-1, s.Seat));
        Assert.All(t.Sites, s => Assert.Equal(-1, s.Seat));
    }

    /// <summary>Two machines that play the same match draw the same exits, and their states hash the same.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void Two_simulations_draw_the_same_exits(int players)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var a = GalaxyStart(players, seed);
            var b = GalaxyStart(players, seed);
            Assert.Equal(Exits(a), Exits(b));
            Assert.All(Exits(a), e => Assert.InRange(e, 0, Galaxy(a).Exits.Count - 1));
            Assert.Equal(players, Exits(a).Distinct().Count());
            a.Run(Simulation.TicksPerSecond * 5);
            b.Run(Simulation.TicksPerSecond * 5);
            Assert.Equal(a.ComputeHash(), b.ComputeHash());
        }
    }

    private static int[] Exits(Simulation sim) => sim.Players.Select(p => Galaxy(sim).ExitOf(p.Index)).ToArray();

    /// <summary>The exit drawn is state: two matches that differ only by it do not hash the same.</summary>
    [Fact]
    public void The_exit_drawn_changes_the_hash()
    {
        var a = GalaxyStart(2, 9);
        var b = GalaxyStart(2, 9);
        var t = Galaxy(b);
        int free = Enumerable.Range(0, t.Exits.Count).First(e => t.HolderOfExit(e) < 0);
        t.AssignExit(1, free);
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
    }

    /// <summary>
    /// Every player with no ally out yet comes out within the angles of those already out, at every count of players; with
    /// teams, the first of each team (its mates come out beside it: <see cref="A_team_comes_out_grouped_and_never_mixed_with_another"/>).
    /// </summary>
    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 0)]
    [InlineData(4, 2)]
    [InlineData(6, 0)]
    [InlineData(6, 2)]
    [InlineData(8, 0)]
    [InlineData(8, 4)]
    public void Every_player_comes_out_neither_beside_the_others_nor_at_the_far_end(int players, int teams)
    {
        long min = Simulation.ExitMinAngle(players);
        int draws = 0, forced = 0;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var sim = GalaxyStart(players, seed, teams);
            var exits = Exits(sim);
            int m = Galaxy(sim).Exits.Count;
            for (int k = 1; k < players; k++)
            {
                if (Enumerable.Range(0, k).Any(j => !sim.AreEnemies(j, k))) continue;
                draws++;
                var before = exits.Take(k).ToList();
                bool Within(int e) => before.All(h => Simulation.ExitAngle(e, h, m) >= min) && before.Min(h => Simulation.ExitAngle(e, h, m)) <= Simulation.ExitMaxAngle;
                if (Within(exits[k])) continue;
                // Out of bounds only when no free exit was within them.
                Assert.DoesNotContain(Enumerable.Range(0, m).Where(e => !before.Contains(e)), Within);
                forced++;
            }
        }
        output.WriteLine($"{players} players, {draws} draws, {forced} forced beside someone");
        Assert.Equal(0, forced);
    }

    /// <summary>
    /// Nothing to read from the seat: across seeds, each seat comes out at many exits, and the second player in a duel at
    /// each of the four exits it may take around the first (60 and 120 degrees, both ways).
    /// </summary>
    [Fact]
    public void The_exit_cannot_be_read_from_the_seat()
    {
        var bySeat = new[] { new HashSet<int>(), new HashSet<int>() };
        var turns = new HashSet<int>();
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var sim = GalaxyStart(2, seed);
            var exits = Exits(sim);
            bySeat[0].Add(exits[0]);
            bySeat[1].Add(exits[1]);
            turns.Add(((exits[1] - exits[0]) % 6 + 6) % 6);
        }
        Assert.Equal(6, bySeat[0].Count);
        Assert.Equal(6, bySeat[1].Count);
        Assert.Equal([1, 2, 4, 5], turns.Order());
        // At four players too, from the same seat.
        var seat0 = Enumerable.Range(1, 30).Select(s => Exits(GalaxyStart(4, (ulong)s))[0]).ToHashSet();
        Assert.True(seat0.Count >= 6, string.Join(",", seat0));
    }

    /// <summary>
    /// Every exit is as good as another: from each Citadel's spot, on foot around the obstacles, as far to the farthest of its
    /// three stars, to the nearest blue giant, dead star matter, accretion matter, free ruin and to the accretion disk.
    /// The exits are turned copies, rounded to the tile: a few tiles of difference remain (lot 3 measured 9 at most). From
    /// five players on, exits stand at every angle, and a walk on eight directions is up to 8 % longer at 22.5 degrees than
    /// along an axis or a diagonal: some 15 tiles over the 200 from an exit to the black hole at eight players.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    public void Every_exit_is_as_far_on_foot_from_what_it_needs(int players)
    {
        string[] columns = ["stars", "giant", "dead", "accretion", "ruin", "disk"];
        int worst = 0;
        foreach (ulong seed in new ulong[] { 1, 2, 3, 4 })
        {
            var layout = GalaxyMapGenerator.Generate(players, seed, MapSizes.MinFor(players));
            var rows = Enumerable.Range(0, layout.StartZones.Count).Select(e => WalkRow(layout, e)).ToList();
            var spread = columns.Select((_, i) => rows.Max(r => r[i]) - rows.Min(r => r[i])).ToArray();
            output.WriteLine($"{players} players, seed {seed}, side {layout.Map.Width}: " + string.Join("  ", columns.Select((c, i) => $"{c} {spread[i]}")));
            worst = System.Math.Max(worst, spread.Max());
        }
        Assert.True(worst <= (players <= 4 ? 9 : 16), $"spread {worst}");
    }

    private static int[] WalkRow(TheatreLayout layout, int exit)
    {
        var zone = layout.StartZones[exit];
        var dist = Walk(layout.Map, zone.AnchorX, zone.AnchorY, GalaxyMapGenerator.CitadelSize);
        int w = layout.Map.Width;
        int ToDisk(FixVec2 centre, int radius)
        {
            int best = int.MaxValue, cx = centre.X.ToIntFloor(), cy = centre.Y.ToIntFloor();
            for (int y = cy - radius - 1; y <= cy + radius + 1; y++)
                for (int x = cx - radius - 1; x <= cx + radius + 1; x++)
                    if (layout.Map.InBounds(x, y) && SeatRotation.InDisk(x, y, centre, radius)) best = System.Math.Min(best, dist[y * w + x]);
            return best;
        }
        int Near(int x, int y)
        {
            int best = int.MaxValue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (layout.Map.InBounds(x + dx, y + dy)) best = System.Math.Min(best, dist[(y + dy) * w + x + dx]);
            return best;
        }
        int Node(string key) => layout.Nodes.Where(n => n.NodeKey == key).Min(n => Near(n.X, n.Y));
        var hub = FixVec2.FromInts(layout.Hub.X, layout.Hub.Y);
        return
        [
            layout.Stars!.Where(s => s.Seat == exit).Max(s => ToDisk(s.Centre, s.Outer)),
            layout.Stars!.Where(s => s.Kind == StarKind.BlueGiant).Min(s => ToDisk(s.Centre, s.Outer)),
            Node(GalaxyMapGenerator.DeadStarNode), Node(GalaxyMapGenerator.AccretionNode),
            layout.Sites.Where(s => s.Kind == SiteKind.Ruin && s.Seat < 0).Min(s => Near(s.TileX + 1, s.TileY + 1)),
            ToDisk(hub, GalaxyMapGenerator.AccretionOuter),
        ];
    }

    /// <summary>Walk in tenths of a tile from the ring around a footprint over open tiles: a straight step 10, a diagonal 14.</summary>
    private static int[] Walk(Map map, int x0, int y0, int size)
    {
        int w = map.Width, h = map.Height;
        var dist = Enumerable.Repeat(int.MaxValue, w * h).ToArray();
        var queue = new PriorityQueue<int, int>();
        for (int y = y0 - 1; y <= y0 + size; y++)
            for (int x = x0 - 1; x <= x0 + size; x++)
                if ((x == x0 - 1 || x == x0 + size || y == y0 - 1 || y == y0 + size) && map.InBounds(x, y) && map.IsWalkable(x, y))
                {
                    dist[y * w + x] = 0;
                    queue.Enqueue(y * w + x, 0);
                }
        while (queue.TryDequeue(out int i, out int d))
        {
            if (d > dist[i]) continue;
            int cx = i % w, cy = i / w;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx, ny = cy + dy;
                    if ((dx == 0 && dy == 0) || !map.InBounds(nx, ny) || !map.IsWalkable(nx, ny)) continue;
                    if (dx != 0 && dy != 0 && (!map.IsWalkable(cx + dx, cy) || !map.IsWalkable(cx, cy + dy))) continue;
                    int nd = d + (dx != 0 && dy != 0 ? 14 : 10);
                    if (nd >= dist[ny * w + nx]) continue;
                    dist[ny * w + nx] = nd;
                    queue.Enqueue(ny * w + nx, nd);
                }
        }
        for (int i = 0; i < dist.Length; i++) if (dist[i] != int.MaxValue) dist[i] /= 10;
        return dist;
    }

    /// <summary>
    /// The exits nobody came out of are open to all: the first player out may raise a Collector at the home star of a free
    /// exit, and not at the one of an exit someone else came out of.
    /// </summary>
    [Fact]
    public void The_free_exits_are_open_to_all()
    {
        var sim = GalaxyStart(2, 4);
        var t = Galaxy(sim);
        var collector = sim.Content.Buildings[GameContent.StellarCollectorKey];
        bool CanCollectAt(int player, int exit)
        {
            var home = t.Exits[exit].Disks![0];
            int cx = home.Centre.X.ToIntFloor(), cy = home.Centre.Y.ToIntFloor();
            return Enumerable.Range(-6, 13).Any(d => sim.CanBuildAt(player, t.Index, collector.Index, cx + d, cy + 5) || sim.CanBuildAt(player, t.Index, collector.Index, cx + 5, cy + d));
        }
        int free = Enumerable.Range(0, t.Exits.Count).First(e => t.HolderOfExit(e) < 0);
        Assert.True(CanCollectAt(0, free), "a free exit's star is open");
        Assert.True(CanCollectAt(1, free));
        Assert.False(CanCollectAt(0, t.ExitOf(1)), "an exit someone came out of is its start zone");
        Assert.True(CanCollectAt(0, t.ExitOf(0)));
        var citadel = sim.Content.Buildings[GameContent.CitadelKey];
        var spot = t.Exits[free];
        Assert.False(sim.CanBuildAt(0, t.Index, citadel.Index, spot.AnchorX, spot.AnchorY), "a free exit's Citadel spot stays clear");
        Assert.False(sim.CanBuildAt(0, t.Index, collector.Index, spot.AnchorX, spot.AnchorY));

        // Its ruin too is open to all, and the home ruin of an exit someone came out of is that player's alone.
        Ruin RuinOf(int exit) => sim.Ruins.Single(r => t.SitesByExit.Any(s => s.Kind == SiteKind.Ruin && s.Seat == exit && (s.TileX, s.TileY) == (r.Site.TileX, r.Site.TileY)));
        Assert.Null(sim.RuinBlocker(0, RuinOf(free).Index, pillage: false));
        Assert.Null(sim.RuinBlocker(1, RuinOf(free).Index, pillage: true));
        Assert.Equal(1, RuinOf(t.ExitOf(1)).Site.Seat);
        Assert.NotNull(sim.RuinBlocker(0, RuinOf(t.ExitOf(1)).Index, pillage: false));
    }

    /// <summary>
    /// A later arrival avoids an exit where someone else built: with every exit within the angles but one built over by the
    /// first player, the second comes out at the clean one.
    /// </summary>
    [Fact]
    public void A_later_arrival_avoids_an_exit_built_over()
    {
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var sim = Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 4, Players = [new("usa", 0), new("china", 1)] });
            var t = Galaxy(sim);
            var collector = sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey);
            sim.SpawnStartAnchor(0, t);
            int first = t.ExitOf(0);
            var within = Enumerable.Range(0, 6).Where(e => e != first && Simulation.ExitAngle(e, first, 6) <= Simulation.ExitMaxAngle).ToList();
            Assert.Equal(4, within.Count);
            int clean = within[(int)(seed % (ulong)within.Count)];
            foreach (int e in within.Where(e => e != clean))
            {
                var home = t.Exits[e].Disks![0];
                sim.SpawnBuilding(collector, 0, home.Centre.X.ToIntFloor() + home.Radius - 3, home.Centre.Y.ToIntFloor(), complete: true, t.Index);
            }
            sim.SpawnStartAnchor(1, t);
            Assert.Equal(clean, t.ExitOf(1));
        }
    }

    /// <summary>
    /// Hugo, 11/12: a player whose ally is already out comes out beside it, at the next exit, and teams never mix: around
    /// the black hole, each team's exits follow one another. In 2v2, 3v3 and 4v4, and with three or four teams, players
    /// arriving in a different order for every seed.
    /// </summary>
    [Theory]
    [InlineData("2,2")]
    [InlineData("3,3")]
    [InlineData("4,4")]
    [InlineData("2,1,1")]
    [InlineData("2,2,2")]
    [InlineData("3,3,2")]
    [InlineData("2,2,2,2")]
    public void A_team_comes_out_grouped_and_never_mixed_with_another(string sizes)
    {
        var teamOf = sizes.Split(',').SelectMany((n, team) => Enumerable.Repeat(team, int.Parse(n))).ToList();
        int players = teamOf.Count, teamCount = teamOf.Distinct().Count(), later = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var sim = Simulation.Create(new MatchSetup
            {
                Seed = seed, MaxAge = 4, MapSize = MapSizes.MinFor(players),
                Players = teamOf.Select(team => new PlayerSetup("usa", team)).ToList(),
            });
            var t = Galaxy(sim);
            int m = t.Exits.Count;
            long step = SeatRotation.FullTurn / m;
            var order = Enumerable.Range(0, players).OrderBy(i => (i * 7919 + (int)seed * 104729) % 1009).ToList();
            var arrived = new List<int>();
            foreach (int p in order)
            {
                sim.SpawnStartAnchor(p, t);
                Assert.All(arrived.Where(a => sim.AreEnemies(a, p)), a =>
                    Assert.True(Simulation.ExitAngle(t.ExitOf(p), t.ExitOf(a), m) >= Simulation.ExitMinAngle(players), $"seed {seed}: player {p} beside an enemy"));
                var allies = arrived.Where(a => !sim.AreEnemies(a, p)).ToList();
                if (allies.Count > 0)
                {
                    later++;
                    long nearest = allies.Min(a => Simulation.ExitAngle(t.ExitOf(p), t.ExitOf(a), m));
                    Assert.True(nearest == step, $"seed {seed}: player {p} comes out {nearest / 1000} degrees from its nearest ally");
                }
                arrived.Add(p);
            }
            var ring = Enumerable.Range(0, m).Where(e => t.HolderOfExit(e) >= 0).Select(e => sim.Players[t.HolderOfExit(e)].Team).ToList();
            Assert.Equal(teamCount, ring.Where((team, i) => team != ring[(i + 1) % ring.Count]).Count());
        }
        output.WriteLine($"{sizes}: {later} later arrivals, all at the next exit to an ally");
    }

    /// <summary>A later teammate whose two next exits are free takes the one where no enemy has built.</summary>
    [Fact]
    public void A_later_teammate_avoids_the_next_exit_an_enemy_built_in()
    {
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var sim = Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 4, MapSize = MapSizes.MinFor(4), Players = [new("usa", 0), new("usa", 0), new("china", 1), new("china", 1)] });
            var t = Galaxy(sim);
            int m = t.Exits.Count;
            sim.SpawnStartAnchor(0, t);
            int first = t.ExitOf(0), built = (first + 1) % m, clean = (first + m - 1) % m;
            var home = t.Exits[built].Disks![0];
            sim.SpawnBuilding(sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey), 2, home.Centre.X.ToIntFloor() + home.Radius - 3, home.Centre.Y.ToIntFloor(), complete: true, t.Index);
            sim.SpawnStartAnchor(1, t);
            Assert.Equal(clean, t.ExitOf(1));
        }
    }
}
