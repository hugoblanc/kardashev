using Kardashev.Net.Lockstep;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;

namespace Kardashev.Net.Tests;

/// <summary>A signal to the allies crosses the network like any order, and leaves both machines in sync.</summary>
public class SignalNetTests
{
    [Fact]
    public void A_signal_reaches_the_other_machine_on_the_same_tick_and_changes_nothing()
    {
        var net = new InMemoryNetwork(new NetworkConditions(30, 20));
        var peers = NetHarness.Connect(net, NetHarness.Match(seats: 2, players: 2), _ => new LockstepConfig { AdaptiveDelay = false, InputDelay = 4 });
        var seen = peers.Select(_ => new List<(int Tick, Command Cmd)>()).ToList();
        for (int i = 0; i < peers.Count; i++)
        {
            var log = seen[i];
            peers[i].Session.TickExecuted += t => log.AddRange(t.Commands.Where(c => c.Type == CommandType.Signal).Select(c => (t.Tick, c)));
        }
        NetHarness.RunUntil(net, peers, 40);
        var at = new FixVec2(Fix.FromInt(33), Fix.Cents(1250));
        peers[0].Session.SubmitLocal(Command.Signal(0, Simulation.Ground, at));
        NetHarness.RunUntil(net, peers, 120);
        NetHarness.Pump(net, () => peers.All(p => p.Session.IsHashConfirmed(120)), peers);

        var (tick, cmd) = Assert.Single(seen[1]);
        Assert.Equal(seen[0].Single().Tick, tick);
        Assert.Equal((0, Simulation.Ground, at), (cmd.Player, cmd.DefIndex, cmd.TargetPos));
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
        Assert.Single(peers.Select(p => p.Sim.ComputeHash()).Distinct());
    }
}
