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
/// Lot 4 of plan-technique-age3.md, section 5: two machines play a match where the First Petal opens the solar system,
/// orders go to the three maps, and a player loses its orbit and its system in turn and comes back to each.
/// </summary>
public class SolarNetTests
{
    /// <summary>
    /// Player 0: its Cargos raise the First Petal when the system is not open yet, then one order on each map, its Dock
    /// thrown away and a Return shuttle to come back, then its Forge thrown away and a Swarm seed to come back. Each
    /// step waits for the previous one to show.
    /// </summary>
    private sealed class ReturnsScript(int player) : IBot
    {
        public int Player { get; } = player;
        public int Step { get; private set; }
        private readonly List<Command> _out = new();

        public IReadOnlyList<Command> Think(Simulation sim)
        {
            _out.Clear();
            var me = sim.Players[Player];
            int orbit = sim.TheatreIndex(GameContent.OrbitTheatre), solar = sim.TheatreIndex(GameContent.SolarTheatre);
            if (!me.PetalDone)
            {
                if (sim.FindPetal(Player) == null && sim.PetalSite(Player) is { } site)
                    _out.Add(Command.Build(Player, Mine(sim, GameContent.CargoKey).Select(c => c.Id).ToArray(), sim.Content.Buildings.IndexOf(GameContent.PetalKey), site.TileX, site.TileY));
                return _out;
            }
            switch (Step)
            {
                case 0 when me.InTheatre(solar):
                    foreach (var key in new[] { "worker", GameContent.CargoKey, GameContent.ConstructionSwarmKey })
                    {
                        var unit = Mine(sim, key).First();
                        _out.Add(Command.Move(Player, [unit.Id], unit.Position + new FixVec2(Fix.FromInt(3), Fix.Zero)));
                    }
                    Step = 1;
                    break;
                case 1:
                    _out.Add(Command.Delete(Player, [Owned(sim, GameContent.OrbitalDockKey)!.Id]));
                    Step = 2;
                    break;
                case 2 when !me.InTheatre(orbit):
                    _out.Add(Command.Train(Player, Owned(sim, GameContent.StellarForgeKey)!.Id, sim.Content.Units.IndexOf(GameContent.ReturnShuttleKey)));
                    Step = 3;
                    break;
                case 3 when me.InTheatre(orbit):
                    _out.Add(Command.Delete(Player, [Owned(sim, GameContent.StellarForgeKey)!.Id]));
                    Step = 4;
                    break;
                case 4 when !me.InTheatre(solar):
                    _out.Add(Command.Train(Player, Owned(sim, GameContent.OrbitalDockKey)!.Id, sim.Content.Units.IndexOf(GameContent.SwarmSeedKey)));
                    Step = 5;
                    break;
                case 5 when me.InTheatre(solar) && Mine(sim, GameContent.ConstructionSwarmKey).Count() == 2:
                    Step = 6;
                    break;
            }
            return _out;
        }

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

    /// <param name="start">"systeme" (the system open at tick 0) or "orbite" (player 0 opens it with its Petal).</param>
    [Theory]
    [InlineData("systeme", 8)]
    [InlineData("orbite", 14)]
    public void Two_machines_open_lose_and_regain_the_orbit_and_the_system_in_sync_and_the_replay_agrees(string start, int maxMinutes)
    {
        var net = new InMemoryNetwork(new NetworkConditions(30, 20, Reorder: true), seed: 5);
        var match = NetHarness.Match(seats: 2, players: 2);
        match = match with { Setup = match.Setup with { MaxAge = 3, Scenario = start } };
        var script = new ReturnsScript(0);
        // An orbit arrival rich enough in age 2 stocks for the Petal and the Swarm seed, without an economy to run; the
        // Shuttle is paid from the 300 Flux the system opens with.
        var content = GameContent.CreateDefault();
        typeof(TheatreDef).GetProperty(nameof(TheatreDef.ArrivalStock))!.SetValue(content.Theatres[GameContent.OrbitTheatre], new Cost(0, 0, 0, 5000, 5000, 5000, 5000));
        var peers = NetHarness.Connect(net, match, bot: p => p == 0 ? script : new Idle(p), content: content);
        var recorder = ReplayRecorder.Attach(peers[1].Session, content);

        int end = 0;
        for (int minutes = 1; minutes <= maxMinutes && script.Step < 6; minutes++)
            NetHarness.RunUntil(net, peers, end = minutes * 60 * Simulation.TicksPerSecond);
        NetHarness.Pump(net, () => peers.All(p => p.Session.IsHashConfirmed(end)), peers);

        Assert.Equal(6, script.Step);
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
        var sim = peers[1].Sim;
        Assert.Equal(0b111, sim.Players[0].EnteredTheatres);
        Assert.Equal(start == ScenarioCatalog.SolarSystem.Key, sim.Players[1].PetalDone);
        Assert.False(sim.IsOver);

        var check = ReplayPlayer.Verify(recorder.Finish(sim), content);
        Assert.True(check.Ok, check.Message);
        Assert.Equal(sim.ComputeHash(), check.FinalHash);
    }
}
