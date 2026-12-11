using System.Diagnostics;
using Kardashev.Net.Relay;
using Kardashev.Net.Transport;

namespace Kardashev.Headless;

/// <summary>
/// --relay-rooms URL [--seconds 120]: opens a few open games on the server, one of another version, and keeps them
/// listed for the menu captures of the "En ligne" page.
/// --relay-ping URL [--count 500]: round trips of a lockstep-sized message (100 bytes) between two ends in this
/// process, directly over TCP on localhost, then through the online server at URL. The difference is what the relay
/// adds (docs/serveur-en-ligne.md).
/// </summary>
public static class RelayPing
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("relay-ping") || opts.ContainsKey("relay-rooms");

    public static int Run(Dictionary<string, string> opts)
    {
        if (opts.TryGetValue("relay-rooms", out var url)) return DemoRooms(url, opts.TryGetValue("seconds", out var sec) ? int.Parse(sec) : 120);
        if (!RelayServerAddress.TryParse(opts["relay-ping"], out var server)) { Console.Error.WriteLine("--relay-ping : adresse de serveur invalide"); return 2; }
        int count = opts.TryGetValue("count", out var c) ? int.Parse(c) : 500;

        using (var host = TcpHostTransport.Listen(0))
        using (var guest = TcpClientTransport.Connect("127.0.0.1", host.Port, TimeSpan.FromSeconds(5)))
            Report("TCP direct (localhost)", Measure(host, guest, count));

        var identity = new RelayIdentity(0, "relay-ping", "relay-ping");
        using (var host = RelayHostTransport.OpenAsync(server.WebSocket, identity).GetAwaiter().GetResult())
        using (var guest = RelayClientTransport.JoinAsync(server.WebSocket, identity, host.RoomId, TimeSpan.FromSeconds(5)).GetAwaiter().GetResult())
            Report($"par le serveur {server}", Measure(host, guest, count));
        return 0;
    }

    private static int DemoRooms(string url, int seconds)
    {
        if (!RelayServerAddress.TryParse(url, out var server)) { Console.Error.WriteLine("--relay-rooms : adresse de serveur invalide"); return 2; }
        var ours = RelayIdentity.Of(Kardashev.Sim.Content.GameContent.CreateDefault());
        var other = ours with { SimBuild = "1.0.0+0ld3r5ion", ContentFingerprint = new string('0', 64) };
        var rooms = new (RelayIdentity Identity, RoomAnnouncement Announcement)[]
        {
            (ours, new RoomAnnouncement("Camille", 1, 4, RoomMode.FreeForAll, "continent", 2, true)),
            (ours, new RoomAnnouncement("Yanis", 2, 4, RoomMode.TogetherVsAi, "highlands", 3, true)),
            (ours, new RoomAnnouncement("Léa", 1, 2, RoomMode.Teams, "lakes", 1, true)),
            (other, new RoomAnnouncement("Marc", 1, 2, RoomMode.FreeForAll, "continent", 1, true)),
        };
        var hosts = rooms.Select(r =>
        {
            var h = RelayHostTransport.OpenAsync(server.WebSocket, r.Identity).GetAwaiter().GetResult();
            h.Announce(r.Announcement);
            return h;
        }).ToList();
        Console.WriteLine($"{hosts.Count} parties ouvertes sur {server} pendant {seconds} s");
        Thread.Sleep(TimeSpan.FromSeconds(seconds));
        foreach (var h in hosts) h.Dispose();
        return 0;
    }

    /// <summary>The guest sends, the host echoes, the guest times the answer.</summary>
    private static List<double> Measure(ITransport host, ITransport guest, int count)
    {
        int peer = -1;
        Until(() => { while (host.TryReceive(out var e)) if (e.Kind == TransportEventKind.Connected) peer = e.Peer; return peer > 0; });
        while (guest.TryReceive(out _)) { }
        var rtts = new List<double>();
        var payload = new byte[100];
        for (int i = 0; i < count + 20; i++)
        {
            var sw = Stopwatch.StartNew();
            guest.Send(Peers.Host, payload);
            Until(() => { while (host.TryReceive(out var e)) if (e.Kind == TransportEventKind.Data) { host.Send(peer, e.Data); return true; } return false; });
            Until(() => guest.TryReceive(out var e) && e.Kind == TransportEventKind.Data);
            if (i >= 20) rtts.Add(sw.Elapsed.TotalMilliseconds); // The first ones warm the JIT and the sockets up.
        }
        return rtts;
    }

    private static void Until(Func<bool> done)
    {
        var sw = Stopwatch.StartNew();
        while (!done())
        {
            if (sw.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException();
            Thread.SpinWait(50);
        }
    }

    private static void Report(string what, List<double> rtts)
    {
        rtts.Sort();
        double P(double q) => rtts[Math.Min(rtts.Count - 1, (int)(q * rtts.Count))];
        Console.WriteLine($"{what} : aller-retour médian {P(0.5):0.00} ms, p90 {P(0.9):0.00} ms, p99 {P(0.99):0.00} ms, max {rtts[^1]:0.00} ms ({rtts.Count} mesures)");
    }
}
