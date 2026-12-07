using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Tests;

/// <summary>Real sockets on localhost, both ends in this process. Kept short: the long run is the Headless --host/--join check.</summary>
public class TcpTransportTests
{
    [Fact]
    public void Two_sessions_play_over_real_tcp_and_agree()
    {
        var content = GameContent.CreateDefault();
        using var hostTransport = TcpHostTransport.Listen(0);
        using var clientTransport = TcpClientTransport.Connect("localhost", hostTransport.Port, TimeSpan.FromSeconds(5));
        var host = new HostLobby(hostTransport, content);
        var client = new ClientLobby(clientTransport, content, "tcp");
        Wait(() => { host.Poll(); client.Poll(); return host.Guests.Count == 1; });

        var match = NetHarness.Match(seats: 2, players: 2);
        var hostResult = host.Start(match);
        Wait(() => { client.Poll(); return client.State == ClientLobbyState.Started; });

        var config = new LockstepConfig { AdaptiveDelay = false, InputDelay = 2 };
        var peers = new[] { hostResult, client.Result! }
            .Select(r => (Sim: Simulation.Create(r.Match.Setup, content), Session: LockstepSession.FromLobby(r, [new BasicBot(r.LocalSeat)], config)))
            .ToList();
        const int end = 600;
        Wait(() =>
        {
            foreach (var p in peers)
                while (p.Sim.Tick < end && p.Session.TryAdvance(p.Sim)) { }
            foreach (var p in peers) p.Session.Poll();
            return peers.All(p => p.Sim.Tick == end && p.Session.IsHashConfirmed(end));
        });

        Assert.Equal(peers[0].Sim.ComputeHash(), peers[1].Sim.ComputeHash());
        Assert.All(peers, p => Assert.Null(p.Session.Desync));
    }

    [Fact]
    public void Connecting_to_a_closed_port_fails_fast()
    {
        int port;
        using (var probe = TcpHostTransport.Listen(0)) port = probe.Port;
        Assert.ThrowsAny<Exception>(() => TcpClientTransport.Connect("127.0.0.1", port, TimeSpan.FromSeconds(3)));
    }

    private static void Wait(Func<bool> done)
    {
        var sw = Stopwatch.StartNew();
        while (!done())
        {
            if (sw.Elapsed > TimeSpan.FromSeconds(20)) throw new TimeoutException();
            Thread.Sleep(1);
        }
    }
}
