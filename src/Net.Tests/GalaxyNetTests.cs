using Kardashev.Bots;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Net.Tests;

/// <summary>
/// Lot 4 of plan-technique-age4.md, section 5: two machines play an age 4 match where the Grand Faisceau opens the galaxy,
/// orders go to the four maps, a Galactic supply lands, and the player loses its system then its galaxy and comes back to
/// each (Vaisseau de retour, Galactic seed). Then (lot 6d) its two Replicators raise two Portals far apart and one of them
/// is sent beyond the far one: it goes through the network by itself, in sync on both machines.
/// </summary>
public class GalaxyNetTests
{
    /// <summary>Player 0's script; each step waits for the previous one to show on its machine.</summary>
    private sealed class GalaxyScript(int player) : IBot
    {
        public int Player { get; } = player;
        public int Step { get; private set; }
        private readonly List<Command> _out = new();

        public IReadOnlyList<Command> Think(Simulation sim)
        {
            _out.Clear();
            var me = sim.Players[Player];
            int solar = sim.TheatreIndex(GameContent.SolarTheatre), galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
            switch (Step)
            {
                case 0 when me.GreatBeamDone:
                    Step = 1;
                    break;
                case 0 when sim.FindGreatBeam(Player) == null && BeamSite(sim, solar) is { } site:
                    _out.Add(Command.Build(Player, Mine(sim, GameContent.ConstructionSwarmKey).Select(c => c.Id).ToArray(),
                        sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey), site.X, site.Y));
                    break;
                case 1 when me.InTheatre(galaxy):
                    foreach (var key in new[] { "worker", GameContent.CargoKey, GameContent.ConstructionSwarmKey, GameContent.ReplicatorKey })
                    {
                        var unit = Mine(sim, key).First();
                        _out.Add(Command.Move(Player, [unit.Id], unit.Position + new FixVec2(Fix.FromInt(3), Fix.Zero)));
                    }
                    _out.Add(Command.Train(Player, Owned(sim, GameContent.StellarForgeKey)!.Id, Unit(sim, GameContent.GalacticSupplyKey)));
                    Step = 2;
                    break;
                case 2 when Mine(sim, GameContent.ReplicatorKey).Count() == 4:
                    _out.Add(Command.Delete(Player, [Owned(sim, GameContent.StellarForgeKey)!.Id]));
                    Step = 3;
                    break;
                case 3 when !me.InTheatre(solar):
                    _out.Add(Command.Train(Player, Owned(sim, GameContent.CitadelKey)!.Id, Unit(sim, GameContent.GalacticReturnKey)));
                    Step = 4;
                    break;
                case 4 when me.InTheatre(solar):
                    _out.Add(Command.Delete(Player, [Owned(sim, GameContent.CitadelKey)!.Id]));
                    Step = 5;
                    break;
                case 5 when !me.InTheatre(galaxy):
                    _out.Add(Command.Train(Player, Owned(sim, GameContent.StellarForgeKey)!.Id, Unit(sim, GameContent.GalacticSeedKey)));
                    Step = 6;
                    break;
                case 6 when me.InTheatre(galaxy) && Mine(sim, GameContent.ReplicatorKey).Count() == 2:
                    Step = 7;
                    break;
                case 7 when PortalSites(sim, galaxy) is var (near, far):
                    var builders = Mine(sim, GameContent.ReplicatorKey).ToList();
                    int portal = sim.Content.Buildings.IndexOf(GameContent.PortalKey);
                    _out.Add(Command.Build(Player, [builders[0].Id], portal, near.X, near.Y));
                    _out.Add(Command.Build(Player, [builders[1].Id], portal, far.X, far.Y));
                    Step = 8;
                    break;
                case 8 when sim.OpenPortals(Player, galaxy) is { Count: 2 } portals:
                    var beyond = portals[1].Position + (portals[1].Position - portals[0].Position).Normalized() * Fix.FromInt(5);
                    _out.Add(Command.Move(Player, [Mine(sim, GameContent.ReplicatorKey).First().Id], beyond));
                    Step = 9;
                    break;
                case 9 when sim.InTransit.Count == 1:
                    Step = 10;
                    break;
                case 10 when sim.InTransit.Count == 0:
                    Step = 11;
                    break;
            }
            return _out;
        }

        /// <summary>A Portal site near the Citadel, and one at least 40 tiles from it toward the middle of the galaxy.</summary>
        private ((int X, int Y), (int X, int Y))? PortalSites(Simulation sim, int galaxy)
        {
            var citadel = Owned(sim, GameContent.CitadelKey)!;
            var map = sim.Theatres[galaxy].Map;
            int def = sim.Content.Buildings.IndexOf(GameContent.PortalKey);
            var toward = (new FixVec2(Fix.FromInt(map.Width / 2), Fix.FromInt(map.Height / 2)) - citadel.Position).Normalized();
            (int, int)? Site(int from, int to)
            {
                for (int d = from; d < to; d++)
                    for (int side = -3; side <= 3; side++)
                    {
                        var p = citadel.Position + toward * Fix.FromInt(d) + new FixVec2(-toward.Y, toward.X) * Fix.FromInt(side);
                        if (sim.CanBuildAt(Player, galaxy, def, p.TileX, p.TileY)) return (p.TileX, p.TileY);
                    }
                return null;
            }
            return Site(5, 20) is { } near && Site(45, 80) is { } far ? (near, far) : null;
        }

        /// <summary>The free tile of the capture disk nearest the player's Forge where its Grand Faisceau may stand.</summary>
        private (int X, int Y)? BeamSite(Simulation sim, int solar)
        {
            var forge = Owned(sim, GameContent.StellarForgeKey)!;
            var sun = sim.Theatres[solar].Stars[0];
            int def = sim.Content.Buildings.IndexOf(GameContent.GreatBeamKey), r = sun.Outer + 4;
            int cx = sun.Centre.X.ToIntFloor(), cy = sun.Centre.Y.ToIntFloor();
            (int, int)? best = null;
            long bestD = long.MaxValue;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    long dx = x - forge.TileX, dy = y - forge.TileY, d = dx * dx + dy * dy;
                    if (d < bestD && sim.CanBuildAt(Player, solar, def, x, y)) { bestD = d; best = (x, y); }
                }
            return best;
        }

        private static int Unit(Simulation sim, string key) => sim.Content.Units.IndexOf(key);

        private IEnumerable<Entity> Mine(Simulation sim, string unit) =>
            sim.Entities.Where(e => e.Alive && e.Owner == Player && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == unit);

        private Entity? Owned(Simulation sim, string building) =>
            sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == Player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == building);
    }

    private sealed class Idle(int player) : IBot
    {
        public int Player { get; } = player;
        public IReadOnlyList<Command> Think(Simulation sim) => [];
    }

    private static void Set<T>(T target, string property, object value) => typeof(T).GetProperty(property)!.SetValue(target, value);

    [Fact]
    public void Two_machines_open_lose_and_regain_the_galaxy_in_sync_and_the_replay_agrees()
    {
        var net = new InMemoryNetwork(new NetworkConditions(30, 20, Reorder: true), seed: 5);
        var match = NetHarness.Match(seats: 2, players: 2);
        match = match with { Setup = match.Setup with { MaxAge = 4, Scenario = ScenarioCatalog.SolarSystem.Key } };
        var script = new GalaxyScript(0);
        // A shorter road to the galaxy than a real match's (no Segments, a quick site, wait and countdown), and a system
        // arrival rich enough to pay the Grand Faisceau, the supply and the seed without an economy to run. Both machines
        // share this content, as the lobby makes them.
        var content = GameContent.CreateDefault();
        Set(content, nameof(GameContent.GreatBeamSegments), 0);
        Set(content, nameof(GameContent.GreatBeamGraceTicks), 30 * Simulation.TicksPerSecond);
        Set(content, nameof(GameContent.GreatBeamCountdownTicks), 30 * Simulation.TicksPerSecond);
        Set(content.Buildings[GameContent.GreatBeamKey], nameof(BuildingDef.BuildTicks), 10 * Simulation.TicksPerSecond);
        Set(content.Theatres[GameContent.SolarTheatre], nameof(TheatreDef.ArrivalStock), new Cost(0, 0, 0, 5000, 5000, 5000, 5000, 5000));
        // The Galactic seed brings back what two Portals cost, and they go up quickly.
        Set(content.Theatres[GameContent.GalaxyTheatre], nameof(TheatreDef.ReturnStock), new Cost(0, 0, 0, Flux: 1000, ExoticMatter: 1000));
        Set(content.Buildings[GameContent.PortalKey], nameof(BuildingDef.BuildTicks), 10 * Simulation.TicksPerSecond);
        var peers = NetHarness.Connect(net, match, bot: p => p == 0 ? script : new Idle(p), content: content);
        var recorder = ReplayRecorder.Attach(peers[1].Session, content);

        int end = 0;
        for (int minutes = 1; minutes <= 14 && script.Step < 11; minutes++)
            NetHarness.RunUntil(net, peers, end = minutes * 60 * Simulation.TicksPerSecond);
        NetHarness.Pump(net, () => peers.All(p => p.Session.IsHashConfirmed(end)), peers);

        Assert.Equal(11, script.Step);
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
        var sim = peers[1].Sim;
        Assert.Equal(0b1111, sim.Players[0].EnteredTheatres);
        Assert.Equal(4, sim.Players[0].Age);
        Assert.Equal(0b0111, sim.Players[1].EnteredTheatres);
        Assert.False(sim.IsOver);

        var check = ReplayPlayer.Verify(recorder.Finish(sim), content);
        Assert.True(check.Ok, check.Message);
        Assert.Equal(sim.ComputeHash(), check.FinalHash);
    }
}
