using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Net.Discovery;
using Kardashev.Net.Lobby;
using Kardashev.Net.Protocol;
using Kardashev.Net.Replays;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Network;

/// <summary>
/// The host's waiting room, without any screen: listens for guests, announces the game on the local network,
/// keeps the guests informed, then starts the match (new, or resumed from the host's automatic save).
/// Used by the menu and by --host.
/// </summary>
public sealed class HostLobbyRunner : IDisposable
{
    private readonly TcpHostTransport _transport;
    private readonly HostLobby _lobby;
    private LanAnnouncer? _announcer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ulong _hostId = BitConverter.ToUInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8));
    private string _info = "";
    private bool _started;

    /// <exception cref="SocketException">No port could be opened.</exception>
    public HostLobbyRunner(string hostName, GameContent content, int port = LanDiscovery.DefaultGamePort, SaveGame? resume = null)
    {
        HostName = hostName;
        Resume = resume;
        ResumeMatch = resume != null ? NetSaves.HostMatch(resume) ?? throw new ArgumentException("Cette sauvegarde n'est pas une partie réseau hébergée sur cette machine.") : null;
        try { _transport = TcpHostTransport.Listen(port); }
        // Another game already listens there (a second window, a test): any free port will do, it is shown on screen.
        catch (SocketException) when (port != 0) { _transport = TcpHostTransport.Listen(0); }
        int maxGuests = ResumeMatch != null ? ResumeMatch.SeatCount - 1 : NetHostSettings.MaxGuests;
        _lobby = new HostLobby(_transport, content, maxGuests);
        try { _announcer = new LanAnnouncer(); }
        catch (SocketException) { _announcer = null; }
    }

    public string HostName { get; }
    public int Port => _transport.Port;
    public SaveGame? Resume { get; }
    /// <summary>The saved match being resumed: same players on the same seats. Null for a new match.</summary>
    public NetMatch? ResumeMatch { get; }
    public IReadOnlyList<LobbyGuest> Guests => _lobby.Guests;
    public string? LastRejection => _lobby.LastRejection;
    /// <summary>Guests needed before the match can start: exactly the saved seats when resuming.</summary>
    public int? RequiredGuests => ResumeMatch?.SeatCount - 1;

    public void Poll(NetHostSettings settings)
    {
        if (_started) return;
        _lobby.Poll();
        string info = ResumeMatch != null
            ? $"Hôte : {HostName}\nReprise d'une partie sauvegardée à {Clock(Resume!.Replay.FinalTick)}"
            : settings.Describe(HostName, _lobby.Guests.Select(g => g.Name));
        if (info != _info) { _info = info; _lobby.SetInfo(info); }
        if (_announcer != null)
        {
            int players = (ResumeMatch?.Setup.Players.Count ?? 1 + settings.Bots) + (ResumeMatch == null ? _lobby.Guests.Count : 0);
            _announcer.Current = new GameAnnouncement(MessageCodec.ProtocolVersion, Port, HostName, false, players,
                ResumeMatch?.SeatCount ?? NetHostSettings.MaxGuests + 1, SimBuild.Current, _hostId);
            _announcer.Update(_clock.ElapsedMilliseconds);
        }
    }

    public string? Problem(NetHostSettings settings)
    {
        if (ResumeMatch == null) return settings.Problem(_lobby.Guests.Count);
        int missing = ResumeMatch.SeatCount - 1 - _lobby.Guests.Count;
        return missing > 0 ? $"Reprise : en attente de {missing} joueur(s) de la partie sauvegardée." : null;
    }

    /// <summary>Starts the match for everyone. The transport now belongs to the match.</summary>
    public NetLaunch Start(NetHostSettings settings, out List<BotLevel?> levels)
    {
        if (Problem(settings) is { } problem) throw new InvalidOperationException(problem);
        var names = new Dictionary<int, string> { [0] = HostName };
        foreach (var g in _lobby.Guests) names[g.Seat] = g.Name;
        LobbyResult result;
        if (ResumeMatch != null)
        {
            levels = Game.SaveOptions.ToOptions(Resume!).Seats.Select((s, i) => ResumeMatch.Slots[i].IsBot ? s.Bot : null).ToList();
            // A test run (--nettest) plays its seconds from the saved tick; a save holds no limit of its own.
            var match = settings.TickLimit > 0 ? ResumeMatch with { TickLimit = Resume!.Replay.FinalTick + settings.TickLimit } : ResumeMatch;
            result = _lobby.Start(match, NetSaves.Resume(Resume!));
        }
        else
        {
            var (match, botLevels) = settings.Build(_lobby.Guests.Count);
            levels = botLevels;
            result = _lobby.Start(match);
        }
        // Only once the lobby has really started: before, a failure leaves the lobby open and the port owned here.
        _started = true;
        _announcer?.Dispose();
        _announcer = null;
        return new NetLaunch { Lobby = result, Names = names, MapTypeDrawn = ResumeMatch == null && settings.RandomMap };
    }

    public void Dispose()
    {
        _announcer?.Dispose();
        if (!_started) _transport.Dispose();
    }

    private static string Clock(int tick)
    {
        int s = tick / Kardashev.Sim.Simulation.TicksPerSecond;
        return $"{s / 60}:{s % 60:00}";
    }
}
