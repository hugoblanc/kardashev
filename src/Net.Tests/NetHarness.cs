using Kardashev.Bots;
using Kardashev.Net.Lobby;
using Kardashev.Net.Replays;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Net.Tests;

public sealed record Peer(Simulation Sim, LockstepSession Session, ITransport Transport);

/// <summary>Builds matches on the in-memory network and drives them with a virtual clock.</summary>
public static class NetHarness
{
    public const int FrameMs = 10;

    /// <summary>Player p sits on seat p; players beyond the seat count are bots on the host.</summary>
    public static NetMatch Match(int seats, int players, ulong seed = 7)
    {
        var setup = new MatchSetup
        {
            Seed = seed,
            Players = Enumerable.Range(0, players).Select(p => new PlayerSetup(p % 2 == 0 ? "usa" : "china", p % 2)).ToList(),
        };
        var slots = Enumerable.Range(0, players).Select(p => p < seats ? new PlayerSlot(p, false) : new PlayerSlot(0, true)).ToList();
        return new NetMatch { Setup = setup, Slots = slots, SeatCount = seats };
    }

    /// <summary>Full handshake through the lobby, then one session per seat. Every player is driven by a bot, BasicBot by default. Default content unless given.</summary>
    public static List<Peer> Connect(InMemoryNetwork net, NetMatch match, Func<int, LockstepConfig>? config = null, Func<int, IBot>? bot = null, GameContent? content = null)
    {
        content ??= GameContent.CreateDefault();
        var hostTransport = net.CreateHost();
        var host = new HostLobby(hostTransport, content);
        var clients = Enumerable.Range(1, match.SeatCount - 1)
            .Select(i => new ClientLobby(net.Connect(), content, $"client{i}")).ToList();

        Pump(net, () => { host.Poll(); clients.ForEach(c => c.Poll()); return host.Guests.Count == clients.Count; });
        var results = new List<LobbyResult> { host.Start(match) };
        Pump(net, () => { clients.ForEach(c => c.Poll()); return clients.All(c => c.State == ClientLobbyState.Started); });
        results.AddRange(clients.Select(c => c.Result!));

        return results.Select(r =>
        {
            var bots = match.PlayersOf(r.LocalSeat).Select(p => bot?.Invoke(p) ?? new BasicBot(p)).ToList();
            var cfg = (config?.Invoke(r.LocalSeat) ?? new LockstepConfig()) with { ClockMs = () => net.NowMs };
            return new Peer(Simulation.Create(match.Setup, content), LockstepSession.FromLobby(r, bots, cfg), r.Transport);
        }).ToList();
    }

    /// <summary>
    /// A dropped client comes back: new connection, rejoin with its token, history replayed into a fresh simulation
    /// (its bots thinking along), then a new session. <paramref name="others"/> keep polling meanwhile.
    /// </summary>
    public static Peer Rejoin(InMemoryNetwork net, IReadOnlyList<Peer> others, int seat, ulong token, LockstepConfig? config = null,
                              GameContent? content = null, Func<int, IBot>? bot = null)
    {
        content ??= GameContent.CreateDefault();
        var transport = net.Connect();
        var lobby = ClientLobby.Rejoin(transport, content, seat, token);
        Pump(net, () => { lobby.Poll(); return lobby.State is not (ClientLobbyState.Connecting or ClientLobbyState.WaitingForStart); }, others);
        if (lobby.Result is not { Resume: { } resume } result) throw new InvalidOperationException($"Rejoin refused: {lobby.State} {lobby.RejectReason}");
        return Resume(net, result, content, config, bot);
    }

    /// <summary>
    /// A session for a lobby result that carries a resume: the state is loaded from its snapshot, which must be usable when
    /// there is one, and the history after it replayed first.
    /// </summary>
    public static Peer Resume(InMemoryNetwork net, LobbyResult result, GameContent content, LockstepConfig? config = null, Func<int, IBot>? bot = null)
    {
        var sim = result.Resume!.Begin(result.Match.Setup, content, out string? refused);
        if (result.Resume.State != null && (refused != null || sim.Tick != result.Resume.State.Tick))
            throw new InvalidOperationException($"Snapshot of the resume not used: {refused}");
        var bots = result.Match.PlayersOf(result.LocalSeat).Select(p => bot?.Invoke(p) ?? new BasicBot(p)).ToList();
        result.Resume!.Rebuild(sim, bots);
        var cfg = (config ?? new LockstepConfig()) with { ClockMs = () => net.NowMs };
        return new Peer(sim, LockstepSession.FromLobby(result, bots, cfg), result.Transport);
    }

    /// <summary>Plays in virtual real time until every peer reached <paramref name="tick"/>. Returns the virtual milliseconds spent.</summary>
    public static long RunUntil(InMemoryNetwork net, IReadOnlyList<Peer> peers, int tick, long maxMs = 60L * 60 * 1000)
    {
        long start = net.NowMs;
        while (peers.Any(p => p.Sim.Tick < tick))
        {
            if (net.NowMs - start > maxMs) throw new TimeoutException($"Stuck at ticks {string.Join(",", peers.Select(p => p.Sim.Tick))}.");
            net.Advance(FrameMs);
            foreach (var p in peers)
            {
                if (p.Sim.Tick < tick) p.Session.Update(p.Sim, FrameMs / 1000.0, maxTicks: tick - p.Sim.Tick);
                else p.Session.Poll();
            }
        }
        return net.NowMs - start;
    }

    /// <summary>Keeps polling (relays, hashes) until the condition holds.</summary>
    public static void Pump(InMemoryNetwork net, Func<bool> done, IReadOnlyList<Peer>? peers = null, long maxMs = 10_000, bool throwOnTimeout = true)
    {
        long start = net.NowMs;
        while (!done())
        {
            if (net.NowMs - start > maxMs)
            {
                if (throwOnTimeout) throw new TimeoutException("Condition not reached.");
                return;
            }
            net.Advance(FrameMs);
            foreach (var p in peers ?? []) p.Session.Poll();
        }
    }

    /// <summary>Same game data with workers gathering twice as fast: what a platform-dependent bug would do.</summary>
    public static GameContent AlteredContent()
    {
        var content = GameContent.CreateDefault();
        typeof(UnitDef).GetProperty(nameof(UnitDef.GatherRate))!.SetValue(content.Units["worker"], Fix.Ratio(1, 10));
        return content;
    }
}
