using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Net.Diagnostics;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Headless;

/// <summary>
/// Network modes of the headless runner: bot-vs-bot over real TCP between processes, replay check, dump diff.
///   --host PORT [--seats 2] [--bots 0] [--seed 1] [--minutes 5] [--size 96] [--record FILE] [--realtime]
///   --join HOST:PORT [--name NAME] [--record FILE] [--realtime]   (match length comes from the host)
///   --replay FILE       verifies a replay against its recorded hashes
///   --diff A B          compares two state dumps written after a desync
/// </summary>
public static class NetPlay
{
    private static readonly TimeSpan LobbyTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

    public static bool Handles(Dictionary<string, string> opts) =>
        opts.ContainsKey("host") || opts.ContainsKey("join") || opts.ContainsKey("replay") || opts.ContainsKey("diff");

    public static int Run(Dictionary<string, string> opts, string[] args)
    {
        if (opts.TryGetValue("replay", out var replayFile)) return VerifyReplay(replayFile);
        if (opts.ContainsKey("diff")) return Diff(args);

        var content = GameContent.CreateDefault();
        var lobby = opts.TryGetValue("host", out var port) ? Host(int.Parse(port), opts, content) : Join(opts["join"], opts, content);
        if (lobby == null) return 1;
        using (lobby.Transport) return Play(lobby, content, opts);
    }

    private static LobbyResult? Host(int port, Dictionary<string, string> opts, GameContent content)
    {
        int seats = int.Parse(opts.GetValueOrDefault("seats", "2"));
        int bots = int.Parse(opts.GetValueOrDefault("bots", "0"));
        var transport = TcpHostTransport.Listen(port);
        var lobby = new HostLobby(transport, content, maxGuests: seats - 1);
        Console.WriteLine($"[hôte] écoute sur le port {transport.Port}, attente de {seats - 1} joueur(s)");
        if (!WaitFor(() => { lobby.Poll(); return lobby.Guests.Count == seats - 1; }, LobbyTimeout))
        {
            Console.WriteLine("[hôte] personne n'est venu");
            transport.Dispose();
            return null;
        }
        foreach (var g in lobby.Guests) Console.WriteLine($"[hôte] {g.Name} (pair {g.Peer}) au siège {g.Seat}");

        int players = seats + bots;
        var setup = new MatchSetup
        {
            Seed = ulong.Parse(opts.GetValueOrDefault("seed", "1")),
            MapSize = int.Parse(opts.GetValueOrDefault("size", "96")),
            Players = Enumerable.Range(0, players).Select(p => new PlayerSetup(p % 2 == 0 ? "usa" : "china", p % 2)).ToList(),
            Scenario = MatchRunner.Scenario,
            MaxAge = MatchRunner.MaxAge,
        };
        var slots = Enumerable.Range(0, players).Select(p => p < seats ? new PlayerSlot(p, false) : new PlayerSlot(0, true)).ToList();
        int ticks = int.Parse(opts.GetValueOrDefault("minutes", "5")) * 60 * Simulation.TicksPerSecond;
        return lobby.Start(new NetMatch { Setup = setup, Slots = slots, SeatCount = seats, TickLimit = ticks });
    }

    private static LobbyResult? Join(string address, Dictionary<string, string> opts, GameContent content)
    {
        int colon = address.LastIndexOf(':');
        string host = address[..colon].Trim('[', ']');
        int port = int.Parse(address[(colon + 1)..]);
        var transport = TcpClientTransport.Connect(host, port, TimeSpan.FromSeconds(10));
        var lobby = new ClientLobby(transport, content, opts.GetValueOrDefault("name", "headless"));
        WaitFor(() => { lobby.Poll(); return lobby.State is not (ClientLobbyState.Connecting or ClientLobbyState.WaitingForStart); }, LobbyTimeout);
        if (lobby.Result != null) return lobby.Result;
        Console.WriteLine($"[client] refusé : {lobby.RejectReason ?? lobby.State.ToString()}");
        transport.Dispose();
        return null;
    }

    private static int Play(LobbyResult lobby, GameContent content, Dictionary<string, string> opts)
    {
        string me = $"[siège {lobby.LocalSeat}]";
        var sim = Simulation.Create(lobby.Match.Setup, content);
        var bots = lobby.Match.PlayersOf(lobby.LocalSeat).Select(p => (IBot)new BasicBot(p)).ToList();
        var session = LockstepSession.FromLobby(lobby, bots, new LockstepConfig { KeepDumps = true });
        var recorder = opts.ContainsKey("record") ? ReplayRecorder.Attach(session, content) : null;
        session.Desynced += report => OnDesync(session, report, me);
        Console.WriteLine($"{me} joueurs locaux [{string.Join(",", session.LocalPlayers.Order())}], graine {lobby.Match.Setup.Seed}");

        int end = lobby.Match.TickLimit > 0 ? lobby.Match.TickLimit : int.MaxValue;
        var clock = Stopwatch.StartNew();
        var lastProgress = Stopwatch.StartNew();
        bool realtime = opts.ContainsKey("realtime");
        double lastFrame = 0;
        while (!sim.IsOver && sim.Tick < end)
        {
            int before = sim.Tick;
            if (realtime)
            {
                double now = clock.Elapsed.TotalSeconds;
                session.Update(sim, now - lastFrame, maxTicks: end - sim.Tick);
                lastFrame = now;
                Thread.Sleep(5);
            }
            else if (!session.TryAdvance(sim)) Thread.Sleep(1);

            if (session.HostLost) { Console.WriteLine($"{me} connexion à l'hôte perdue au tick {sim.Tick}{(session.DisconnectReason is { } why ? " : " + why : "")}"); return 3; }
            if (sim.Tick != before) lastProgress.Restart();
            else if (lastProgress.Elapsed > StallTimeout) { Console.WriteLine($"{me} bloqué au tick {sim.Tick}, en attente de [{string.Join(",", session.WaitingForSeats)}]"); return 4; }
            if (sim.Tick != before && sim.Tick % (60 * Simulation.TicksPerSecond) == 0)
                Console.WriteLine($"{me} {sim.Tick / Simulation.TicksPerSecond / 60} min, délai {session.InputDelay} ticks, hash {sim.ComputeHash():x16}");
        }

        ulong hash = session.ShareHash(sim);
        bool confirmed = WaitFor(() => { session.Poll(); return session.IsHashConfirmed(sim.Tick) || session.Desync != null; }, StallTimeout)
                         && session.Desync == null;
        Console.WriteLine($"{me} FIN tick={sim.Tick} vainqueur={(sim.WinningTeam >= 0 ? "équipe " + sim.WinningTeam : "aucun")} " +
                          $"hash={hash:x16} {(confirmed ? "identique chez tous les pairs" : "NON CONFIRMÉ")} en {clock.Elapsed.TotalSeconds:0.0}s");

        if (recorder != null)
        {
            recorder.Finish(sim).Save(opts["record"]);
            Console.WriteLine($"{me} replay écrit dans {opts["record"]}");
        }
        return confirmed ? 0 : 2;
    }

    private static void OnDesync(LockstepSession session, DesyncReport report, string me)
    {
        Console.WriteLine($"{me} {report}");
        if (session.DumpAt(report.Tick) is not string dump) return;
        string file = $"desync-tick{report.Tick}-seat{session.LocalSeat}.txt";
        File.WriteAllText(file, dump);
        Console.WriteLine($"{me} état écrit dans {file} : comparer avec --diff <fichier A> <fichier B>");
    }

    private static int VerifyReplay(string file)
    {
        var check = ReplayPlayer.Verify(Replay.Load(file), GameContent.CreateDefault());
        Console.WriteLine(check.Message);
        return check.Ok ? 0 : 2;
    }

    private static int Diff(string[] args)
    {
        int i = Array.IndexOf(args, "--diff");
        var diffs = StateDump.Diff(File.ReadAllText(args[i + 1]), File.ReadAllText(args[i + 2]));
        Console.WriteLine(diffs.Count == 0 ? "États identiques." : string.Join("\n", diffs));
        return diffs.Count == 0 ? 0 : 2;
    }

    private static bool WaitFor(Func<bool> done, TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (!done())
        {
            if (sw.Elapsed > timeout) return false;
            Thread.Sleep(2);
        }
        return true;
    }
}
