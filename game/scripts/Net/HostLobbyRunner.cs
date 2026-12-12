using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;
using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Net.Discovery;
using Kardashev.Net.Lobby;
using Kardashev.Net.Protocol;
using Kardashev.Net.Relay;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Network;

/// <summary>
/// The host's waiting room, without any screen: listens for guests (on the local network, or in a room of the online
/// server), announces the game (local broadcast, or the server's list of open games), keeps the guests informed, then
/// starts the match (new, or resumed from the host's automatic save). Used by the menu, --host and --online-host.
/// </summary>
public sealed class HostLobbyRunner : IDisposable
{
    private readonly GameContent _content;
    private ITransport? _transport;
    private Task<RelayHostTransport>? _opening;
    private HostLobby? _lobby;
    private LanAnnouncer? _announcer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ulong _hostId = BitConverter.ToUInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8));
    private string _info = "";
    private RoomAnnouncement? _announced;
    private bool _started;

    /// <summary>On the local network: listens on <paramref name="port"/>, or any free port when taken.</summary>
    /// <exception cref="SocketException">No port could be opened.</exception>
    public HostLobbyRunner(string hostName, GameContent content, int port = LanDiscovery.DefaultGamePort, SaveGame? resume = null)
        : this(hostName, content, resume)
    {
        TcpHostTransport tcp;
        try { tcp = TcpHostTransport.Listen(port); }
        // Another game already listens there (a second window, a test): any free port will do, it is shown on screen.
        catch (SocketException) when (port != 0) { tcp = TcpHostTransport.Listen(0); }
        Port = tcp.Port;
        Ready(tcp);
        try { _announcer = new LanAnnouncer(); }
        catch (SocketException) { _announcer = null; }
    }

    /// <summary>
    /// On the online server: opens a room in the background (<see cref="Status"/> says when it is ready). A resumed save
    /// takes its own room back, so that its guests find it without typing anything.
    /// </summary>
    public HostLobbyRunner(string hostName, GameContent content, RelayServerAddress server, SaveGame? resume = null)
        : this(hostName, content, resume)
    {
        Server = server;
        var room = resume != null ? NetSaves.HostRoom(resume) : null;
        _opening = RelayHostTransport.OpenAsync(server.WebSocket, RelayIdentity.Of(content), room?.RoomId, room?.Key is { Length: > 0 } k ? k : null);
    }

    private HostLobbyRunner(string hostName, GameContent content, SaveGame? resume)
    {
        HostName = hostName;
        _content = content;
        Resume = resume;
        ResumeMatch = resume != null ? NetSaves.HostMatch(resume) ?? throw new ArgumentException("Cette sauvegarde n'est pas une partie réseau hébergée sur cette machine.") : null;
    }

    public string HostName { get; }
    /// <summary>Local network: the port listened on. 0 online.</summary>
    public int Port { get; }
    /// <summary>Online: the server. Null on the local network.</summary>
    public RelayServerAddress? Server { get; }
    public SaveGame? Resume { get; }
    /// <summary>The saved match being resumed: same players on the same seats. Null for a new match.</summary>
    public NetMatch? ResumeMatch { get; }
    public IReadOnlyList<LobbyGuest> Guests => _lobby?.Guests ?? [];
    /// <summary>The guests in seat order, as the match places them.</summary>
    public IEnumerable<LobbyGuest> SeatedGuests => Guests.OrderBy(g => g.Seat);
    public string? LastRejection => _lobby?.LastRejection;
    /// <summary>Guests needed before the match can start: exactly the saved seats when resuming.</summary>
    public int? RequiredGuests => ResumeMatch?.SeatCount - 1;
    /// <summary>Online: why the room could not be opened (the panel shows it and stops). Null otherwise.</summary>
    public string? Error { get; private set; }

    /// <summary>Online: where the room stands, for the screen. Null on the local network.</summary>
    public string? Status => Server == null ? null
        : Error != null ? $"Impossible d'ouvrir la partie sur {Server.Http.Host} : {Error}"
        : _transport is RelayHostTransport { Online: false } r ? $"Connexion au serveur perdue, reconnexion… {r.LastError}"
        : _transport == null ? $"Connexion au serveur {Server.Http.Host}…"
        : "Partie ouverte : elle apparaît dans la liste « En ligne » des autres joueurs, qui la rejoignent d'un clic.";

    public void Poll(NetHostSettings settings)
    {
        if (_started) return;
        if (_opening != null) PollOpening();
        if (_lobby == null) return;
        _lobby.Poll();
        string info = ResumeMatch != null
            ? $"Hôte : {HostName}\nReprise d'une partie sauvegardée à {Clock(Resume!.Replay.FinalTick)}"
            : settings.Describe(HostName, SeatedGuests.Select(g => (g.Name, g.Nation)).ToList());
        if (info != _info) { _info = info; _lobby.SetInfo(info); }
        int players = (ResumeMatch?.Setup.Players.Count ?? 1 + settings.Bots) + (ResumeMatch == null ? _lobby.Guests.Count : 0);
        if (_announcer != null)
        {
            _announcer.Current = new GameAnnouncement(MessageCodec.ProtocolVersion, Port, HostName, false, players,
                ResumeMatch?.SeatCount ?? NetHostSettings.MaxGuests + 1, SimBuild.Current, _hostId);
            _announcer.Update(_clock.ElapsedMilliseconds);
        }
        if (_transport is RelayHostTransport relay) Announce(relay, Listing(settings, open: true));
    }

    public string? Problem(NetHostSettings settings)
    {
        if (_lobby == null) return Status;
        if (ResumeMatch == null && Server != null && _lobby.Guests.Count == 0) return "En attente d'un autre joueur…";
        if (ResumeMatch == null) return settings.Problem(_lobby.Guests.Count);
        int missing = ResumeMatch.SeatCount - 1 - _lobby.Guests.Count;
        return missing > 0 ? $"Reprise : en attente de {missing} joueur(s) de la partie sauvegardée." : null;
    }

    /// <summary>Starts the match for everyone. The transport now belongs to the match.</summary>
    public NetLaunch Start(NetHostSettings settings, out List<BotLevel?> levels)
    {
        if (Problem(settings) is { } problem) throw new InvalidOperationException(problem);
        var lobby = _lobby!;
        var names = new Dictionary<int, string> { [0] = HostName };
        foreach (var g in lobby.Guests) names[g.Seat] = g.Name;
        LobbyResult result;
        if (ResumeMatch != null)
        {
            levels = Game.SaveOptions.ToOptions(Resume!).Seats.Select((s, i) => ResumeMatch.Slots[i].IsBot ? s.Bot : null).ToList();
            // A test run (--nettest) plays its seconds from the saved tick; a save holds no limit of its own.
            var match = settings.TickLimit > 0 ? ResumeMatch with { TickLimit = Resume!.Replay.FinalTick + settings.TickLimit } : ResumeMatch;
            result = lobby.Start(match, NetSaves.Resume(Resume!));
        }
        else
        {
            var (match, botLevels) = settings.Build(SeatedGuests.Select(g => g.Nation).ToList());
            levels = botLevels;
            result = lobby.Start(match);
        }
        // Only once the lobby has really started: before, a failure leaves the lobby open and the port owned here.
        _started = true;
        _announcer?.Dispose();
        _announcer = null;
        OnlineRoom? room = null;
        if (_transport is RelayHostTransport relay)
        {
            Announce(relay, Listing(settings, open: false));
            room = new OnlineRoom(Server!, relay.RoomId, relay.Key);
        }
        return new NetLaunch { Lobby = result, Names = names, Room = room, MapTypeDrawn = ResumeMatch == null && settings.RandomMap, Save = ResumeMatch != null ? Resume : null };
    }

    /// <summary>Online: the room's internal id, once open (tests write it for the guests they start).</summary>
    public string? RoomId => (_transport as RelayHostTransport)?.RoomId;

    public void Dispose()
    {
        _announcer?.Dispose();
        if (!_started) _transport?.Dispose();
        _opening?.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Dispose(); }, TaskScheduler.Default);
    }

    private void PollOpening()
    {
        if (!_opening!.IsCompleted) return;
        if (_opening.IsCompletedSuccessfully) Ready(_opening.Result);
        else Error = _opening.Exception?.InnerException switch
        {
            RelayRefusedException r => r.Message,
            TimeoutException => "le serveur ne répond pas.",
            { } e => e.Message,
            null => "erreur inconnue.",
        };
        _opening = null;
    }

    private void Ready(ITransport transport)
    {
        _transport = transport;
        int maxGuests = ResumeMatch != null ? ResumeMatch.SeatCount - 1 : NetHostSettings.MaxGuests;
        _lobby = new HostLobby(transport, _content, maxGuests);
    }

    private RoomAnnouncement Listing(NetHostSettings settings, bool open)
    {
        var setup = ResumeMatch?.Setup;
        int humans = ResumeMatch?.SeatCount ?? NetHostSettings.MaxGuests + 1;
        var mode = setup != null ? (setup.Players.Select(p => p.Team).Distinct().Count() < setup.Players.Count ? RoomMode.Teams : RoomMode.FreeForAll)
            : settings.Together ? RoomMode.TogetherVsAi : RoomMode.FreeForAll;
        return new RoomAnnouncement(HostName, 1 + Guests.Count, humans, mode,
            // "Aléatoire" is listed as such: the type is drawn at the start, and the room list must not give it away wrong.
            setup != null ? setup.MapType.ToString().ToLowerInvariant() : settings.RandomMap ? Ui.MapPicker.RandomKey : settings.MapType.ToString().ToLowerInvariant(),
            setup?.MaxAge ?? settings.MaxAge, open);
    }

    private void Announce(RelayHostTransport relay, RoomAnnouncement a)
    {
        if (a == _announced) return;
        _announced = a;
        relay.Announce(a);
    }

    private static string Clock(int tick)
    {
        int s = tick / Kardashev.Sim.Simulation.TicksPerSecond;
        return $"{s / 60}:{s % 60:00}";
    }
}
