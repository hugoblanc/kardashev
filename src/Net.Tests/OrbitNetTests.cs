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
/// Lot 4 of plan-technique-age2.md, sections 4.1 and 5: two machines play a match where the Planetary project
/// opens the orbit, orders go to both maps, and a player loses each map in turn and comes back to it.
/// </summary>
public class OrbitNetTests
{
    /// <summary>
    /// Player 0 walks through the whole lot, one step after the other: an order mixing its two maps, a Pas de
    /// tir, its Dock thrown away and a Station module to come back, then its Centre de gouvernement thrown away
    /// and a Return capsule to come back. Each step waits for the previous one to show in the simulation.
    /// </summary>
    private sealed class ReturnsScript(int player) : IBot
    {
        public int Player { get; } = player;
        public int Step { get; private set; }
        private int _pad;
        private readonly List<Command> _out = new();

        public IReadOnlyList<Command> Think(Simulation sim)
        {
            _out.Clear();
            var me = sim.Players[Player];
            int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
            switch (Step)
            {
                case 0 when me.InTheatre(orbit):
                    var worker = Mine(sim, "worker").First();
                    var cargo = Mine(sim, GameContent.CargoKey).First();
                    _out.Add(Command.Move(Player, [cargo.Id, worker.Id], worker.Position + new FixVec2(Fix.FromInt(3), Fix.Zero)));
                    var pad = sim.Content.Buildings[GameContent.LaunchPadKey];
                    var (x, y) = FreeSpot(sim, pad);
                    _out.Add(Command.Build(Player, Mine(sim, "worker").Take(4).Select(w => w.Id).ToArray(), pad.Index, x, y));
                    Step = 1;
                    break;
                case 1 when Owned(sim, GameContent.LaunchPadKey) is { IsComplete: true } built:
                    _pad = built.Id;
                    _out.Add(Command.Delete(Player, [Owned(sim, GameContent.OrbitalDockKey)!.Id]));
                    Step = 2;
                    break;
                case 2 when !me.InTheatre(orbit):
                    _out.Add(Command.Train(Player, _pad, sim.Content.Units.IndexOf("station_module")));
                    Step = 3;
                    break;
                case 3 when me.InTheatre(orbit):
                    _out.Add(Command.Delete(Player, [Owned(sim, "hq")!.Id]));
                    Step = 4;
                    break;
                case 4 when !me.InTheatre(Simulation.Ground):
                    _out.Add(Command.Train(Player, Owned(sim, GameContent.OrbitalDockKey)!.Id, sim.Content.Units.IndexOf("return_capsule")));
                    Step = 5;
                    break;
                case 5 when me.InTheatre(Simulation.Ground):
                    Step = 6;
                    break;
            }
            return _out;
        }

        private IEnumerable<Entity> Mine(Simulation sim, string unit) =>
            sim.Entities.Where(e => e.Alive && e.Owner == Player && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == unit);

        private Entity? Owned(Simulation sim, string building) =>
            sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == Player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == building);

        private (int X, int Y) FreeSpot(Simulation sim, BuildingDef def)
        {
            var hq = Owned(sim, "hq")!;
            var map = sim.Theatres[Simulation.Ground].Map;
            for (int r = 5; r < 30; r++)
                for (int y = hq.TileY - r; y <= hq.TileY + r; y++)
                    for (int x = hq.TileX - r; x <= hq.TileX + r; x++)
                        if (sim.CanBuildAt(Player, Simulation.Ground, def.Index, x, y) && map.CanPlace(x - 1, y - 1, def.Size + 2)) return (x, y);
            throw new InvalidOperationException("no room for the Pas de tir");
        }
    }

    private sealed class Idle(int player) : IBot
    {
        public int Player { get; } = player;
        public IReadOnlyList<Command> Think(Simulation sim) => [];
    }

    [Fact]
    public void Two_machines_open_lose_and_regain_both_maps_in_sync_and_the_replay_agrees()
    {
        var net = new InMemoryNetwork(new NetworkConditions(30, 20, Reorder: true), seed: 5);
        var match = NetHarness.Match(seats: 2, players: 2);
        // High stock (three times the starting point's): enough for the Pas de tir and both returns.
        match = match with { Setup = match.Setup with { MaxAge = 2, Scenario = ScenarioCatalog.EndOfAge1.Key, StartingResources = ResourceLevel.High } };
        var script = new ReturnsScript(0);
        // And an arrival in orbit rich enough in age 2 stocks for the Pas de tir and both returns, without an economy to run.
        var content = GameContent.CreateDefault();
        typeof(TheatreDef).GetProperty(nameof(TheatreDef.ArrivalStock))!.SetValue(content.Theatres[GameContent.OrbitTheatre], new Cost(0, 0, 0, 0, 5000, 5000, 5000));
        var peers = NetHarness.Connect(net, match, bot: p => p == 0 ? script : new Idle(p), content: content);
        var recorder = ReplayRecorder.Attach(peers[1].Session, content);

        int end = 0;
        for (int minutes = 1; minutes <= 12 && script.Step < 6; minutes++)
            NetHarness.RunUntil(net, peers, end = minutes * 60 * Simulation.TicksPerSecond);
        NetHarness.Pump(net, () => peers.All(p => p.Session.IsHashConfirmed(end)), peers);

        Assert.Equal(6, script.Step);
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
        var sim = peers[1].Sim;
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        Assert.True(sim.Players[0].InTheatre(orbit) && sim.Players[0].InTheatre(Simulation.Ground));
        Assert.True(sim.Players[1].PlanetaryDone);
        Assert.False(sim.IsOver);

        var check = ReplayPlayer.Verify(recorder.Finish(sim), content);
        Assert.True(check.Ok, check.Message);
        Assert.Equal(sim.ComputeHash(), check.FinalHash);
    }
}
