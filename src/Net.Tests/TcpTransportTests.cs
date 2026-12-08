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
    public void A_client_whose_connection_breaks_reconnects_over_tcp_and_stays_in_sync()
    {
        var content = GameContent.CreateDefault();
        var config = new LockstepConfig { AdaptiveDelay = false, InputDelay = 2, HoldAbsentSeats = true };
        using var hostTransport = TcpHostTransport.Listen(0);
        var clientTransport = TcpClientTransport.Connect("127.0.0.1", hostTransport.Port, TimeSpan.FromSeconds(5));
        var lobby = new HostLobby(hostTransport, content);
        var client = new ClientLobby(clientTransport, content, "tcp");
        Wait(() => { lobby.Poll(); client.Poll(); return lobby.Guests.Count == 1; });
        var hostResult = lobby.Start(NetHarness.Match(seats: 2, players: 2));
        Wait(() => { client.Poll(); return client.State == ClientLobbyState.Started; });
        var host = (Sim: Simulation.Create(hostResult.Match.Setup, content), Session: LockstepSession.FromLobby(hostResult, [new BasicBot(0)], config));
        var guest = (Sim: Simulation.Create(hostResult.Match.Setup, content), Session: LockstepSession.FromLobby(client.Result!, [new BasicBot(1)], config));
        Wait(() =>
        {
            while (host.Sim.Tick < 300 && host.Session.TryAdvance(host.Sim)) { }
            while (guest.Sim.Tick < 300 && guest.Session.TryAdvance(guest.Sim)) { }
            return host.Sim.Tick == 300 && guest.Sim.Tick == 300;
        });

        // The cable is pulled on the client's side: its socket closes, the host holds the seat.
        ulong token = guest.Session.TokenOf(1)!.Value;
        clientTransport.Dispose();
        Wait(() => { host.Session.TryAdvance(host.Sim); return host.Session.AbsentSeats.ContainsKey(1); });

        using var again = TcpClientTransport.Connect("127.0.0.1", hostTransport.Port, TimeSpan.FromSeconds(5));
        var rejoin = ClientLobby.Rejoin(again, content, 1, token);
        Wait(() => { host.Session.Poll(); rejoin.Poll(); return rejoin.State == ClientLobbyState.Started; });
        var sim = Simulation.Create(hostResult.Match.Setup, content);
        var bots = new List<IBot> { new BasicBot(1) };
        rejoin.Result!.Resume!.Rebuild(sim, bots);
        var back = (Sim: sim, Session: LockstepSession.FromLobby(rejoin.Result, bots, config));
        const int end = 700;
        Wait(() =>
        {
            foreach (var p in new[] { host, back })
                while (p.Sim.Tick < end && p.Session.TryAdvance(p.Sim)) { }
            host.Session.Poll();
            back.Session.Poll();
            return host.Sim.Tick == end && back.Sim.Tick == end && host.Session.IsHashConfirmed(end) && back.Session.IsHashConfirmed(end);
        });

        Assert.Equal(host.Sim.ComputeHash(), back.Sim.ComputeHash());
        Assert.Null(host.Session.Desync);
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

    [Fact]
    public void Closing_the_host_does_not_wait_two_seconds_per_silent_connection()
    {
        var host = TcpHostTransport.Listen(0);
        var silent = new List<System.Net.Sockets.TcpClient>();
        for (int i = 0; i < 8; i++)
        {
            var c = new System.Net.Sockets.TcpClient();
            c.Connect(System.Net.IPAddress.Loopback, host.Port);
            silent.Add(c);
        }
        var sw = Stopwatch.StartNew();
        int connected = 0;
        while (sw.Elapsed < TimeSpan.FromSeconds(5) && connected < 8)
        {
            while (host.TryReceive(out var e)) if (e.Kind == TransportEventKind.Connected) connected++;
            Thread.Sleep(5);
        }
        Assert.Equal(8, connected);

        sw.Restart();
        host.Dispose();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(4), $"Dispose took {sw.Elapsed.TotalSeconds:0.0} s");
        foreach (var c in silent) c.Dispose();
    }
}
