using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Game;
using Kardashev.Net;
using Kardashev.Net.Lobby;
using Kardashev.Net.Lockstep;
using Kardashev.Net.Relay;
using Kardashev.Net.Replays;

namespace Kardashev.Client.Network;

/// <summary>A network match about to start: the lobby's result, and what the client needs to show and reconnect.</summary>
public sealed record NetLaunch
{
    public required LobbyResult Lobby { get; init; }
    /// <summary>Client: how to reach the host again after a drop. Null on the host.</summary>
    public NetRoute? Route { get; init; }
    /// <summary>Host of an online game: its room on the server, saved so that a resumed match gets it back.</summary>
    public OnlineRoom? Room { get; init; }
    /// <summary>Names by seat, as typed by each player (seat 0 is the host).</summary>
    public IReadOnlyDictionary<int, string> Names { get; init; } = new Dictionary<int, string>();
    /// <summary>Host resuming a saved network match: that save, for what the client kept beside the state (the end screen's history).</summary>
    public SaveGame? Save { get; init; }
    /// <summary>The host chose "Aléatoire": its setup holds the type drawn, which the start of the match announces.</summary>
    public bool MapTypeDrawn { get; init; }

    public bool IsHost => Lobby.LocalSeat == 0;

    public string NameOf(int seat) =>
        Names.TryGetValue(seat, out var n) && n.Length > 0 ? n : seat == 0 ? "l'hôte" : $"le joueur {seat + 1}";

    /// <summary>
    /// The client options of this match: seats from the agreed setup, the local player being the first human of
    /// this machine's seat. <paramref name="levels"/> gives each bot's level on the host (the only machine running them).
    /// </summary>
    public MatchOptions ToOptions(IReadOnlyList<BotLevel?>? levels = null, double speed = 1.0)
    {
        var match = Lobby.Match;
        var setup = match.Setup;
        int local = match.PlayersOf(Lobby.LocalSeat).First(p => !match.Slots[p].IsBot);
        return new MatchOptions
        {
            Seed = setup.Seed,
            Seats = setup.Players.Select((p, i) => new SeatOptions(p.Nation, p.Team,
                match.Slots[i].IsBot ? (levels != null && i < levels.Count ? levels[i] : null) ?? BotLevel.Easy : null)).ToList(),
            MapSize = setup.MapSize,
            MapType = setup.MapType,
            MapTypeDrawn = MapTypeDrawn,
            StartingResources = setup.StartingResources,
            PlanetaryVictory = setup.PlanetaryVictory,
            MaxAge = setup.MaxAge,
            Scenario = setup.Scenario,
            Speed = speed,
            LocalPlayer = local,
            Net = this,
        };
    }
}

/// <summary>
/// The automatic save of a network match, one file per role so that a machine that both hosted and joined keeps
/// both. Written in the game's user folder, or in <see cref="NetSaves.Folder"/> for test runs. The host resumes its file in a new lobby; a guest uses its file
/// to take its seat back (host address, seat and token) after its game closed.
/// </summary>
public static class NetSaves
{
    /// <summary>
    /// Test runs (--nettest, --net-saves): the folder of this process's automatic saves, so that a test never overwrites
    /// the player's own network saves. Null: the game's user folder.
    /// </summary>
    public static string? Folder { get; set; }

    public static string HostPath => Path("reseau-hote.kdsave");
    public static string GuestPath => Path("reseau-invite.kdsave");

    private static string Path(string file) =>
        Folder != null ? System.IO.Path.Combine(System.IO.Path.GetFullPath(Folder), file) : ProjectSettings.GlobalizePath($"user://saves/{file}");

    public static SortedDictionary<string, string> Options(MatchOptions o, LockstepSession session, NetLaunch launch)
    {
        var options = SaveOptions.From(o);
        var match = session.Match;
        options["net-role"] = launch.IsHost ? "host" : "guest";
        options["net-seat"] = session.LocalSeat.ToString(CultureInfo.InvariantCulture);
        options["net-slots"] = string.Join(",", match.Slots.Select(s => $"{s.Seat}{(s.IsBot ? "b" : "h")}"));
        options["net-names"] = string.Join(",", Enumerable.Range(0, match.SeatCount).Select(s => Uri.EscapeDataString(launch.Names.GetValueOrDefault(s, ""))));
        if (!launch.IsHost && session.TokenOf(session.LocalSeat) is ulong token)
        {
            options["net-token"] = token.ToString(CultureInfo.InvariantCulture);
            if (launch.Route is TcpRoute tcp) options["net-host"] = tcp.Describe();
            if (launch.Route is OnlineRoute online) { options["net-server"] = online.Server.ToString(); options["net-room"] = online.RoomId; }
        }
        // The room key stays on this machine, in the host's own save: it only proves to the server that the room is ours.
        if (launch.IsHost && launch.Room is { } room)
        {
            options["net-server"] = room.Server.ToString();
            options["net-room"] = room.RoomId;
            options["net-room-key"] = Convert.ToHexString(room.Key);
        }
        return options;
    }

    /// <summary>The match of a host's save: same players on the same seats. Null when the save is not a host's network save.</summary>
    public static NetMatch? HostMatch(SaveGame save)
    {
        var o = save.Options;
        if (o.GetValueOrDefault("net-role") != "host") return null;
        var slots = new List<PlayerSlot>();
        foreach (var part in o.GetValueOrDefault("net-slots", "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Length < 2 || !int.TryParse(part[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out int seat)) return null;
            slots.Add(new PlayerSlot(seat, part[^1] == 'b'));
        }
        var match = new NetMatch { Setup = save.Replay.Setup, Slots = slots, SeatCount = slots.Count == 0 ? 0 : slots.Max(s => s.Seat) + 1 };
        try { match.Validate(); }
        catch (ArgumentException) { return null; }
        return match;
    }

    /// <summary>
    /// The history a resumed match sends to its guests: the save's latest snapshot of the state and every saved command,
    /// checked against the saved hash.
    /// </summary>
    public static ResumeData Resume(SaveGame save) => new()
    {
        Tick = save.Replay.FinalTick, NextSendTick = save.Replay.FinalTick, Frames = save.Replay.Frames,
        Checkpoint = (save.Replay.FinalTick, save.Replay.FinalHash),
        State = save.Snapshots.Count > 0 ? save.Snapshots[^1] : null,
    };

    /// <summary>Names saved with the match, by seat.</summary>
    public static Dictionary<int, string> Names(SaveGame save)
    {
        var names = new Dictionary<int, string>();
        var parts = save.Options.GetValueOrDefault("net-names", "").Split(',');
        for (int s = 0; s < parts.Length; s++)
        {
            string name = Uri.UnescapeDataString(parts[s]);
            if (name.Length > 0) names[s] = Kardashev.Net.Protocol.MessageLimits.TrimText(name, Kardashev.Net.Protocol.MessageLimits.MaxNameLength);
        }
        return names;
    }

    /// <summary>A guest's way back into a running match: route to the host, seat and token. Null when the save has none.</summary>
    public static (NetRoute Route, int Seat, ulong Token)? Rejoin(SaveGame save)
    {
        var o = save.Options;
        if (o.GetValueOrDefault("net-role") != "guest") return null;
        if (!int.TryParse(o.GetValueOrDefault("net-seat"), NumberStyles.None, CultureInfo.InvariantCulture, out int seat)
            || !ulong.TryParse(o.GetValueOrDefault("net-token"), NumberStyles.None, CultureInfo.InvariantCulture, out ulong token)) return null;
        if (OnlineRoomOf(o) is { } online) return (new OnlineRoute(online.Server, online.RoomId), seat, token);
        if (!Endpoints.TryParse(o.GetValueOrDefault("net-host", ""), out var host, out int port)) return null;
        return (new TcpRoute(host, port), seat, token);
    }

    /// <summary>The online room of a host's save, to take it back on resuming. Null for a game on the local network.</summary>
    public static OnlineRoom? HostRoom(SaveGame save)
    {
        if (save.Options.GetValueOrDefault("net-role") != "host" || OnlineRoomOf(save.Options) is not { } room) return null;
        try { return room with { Key = Convert.FromHexString(save.Options.GetValueOrDefault("net-room-key", "")) }; }
        catch (FormatException) { return null; }
    }

    private static OnlineRoom? OnlineRoomOf(IReadOnlyDictionary<string, string> o) =>
        RelayServerAddress.TryParse(o.GetValueOrDefault("net-server"), out var server) && RelayProtocol.IsValidRoomId(o.GetValueOrDefault("net-room", ""))
            ? new OnlineRoom(server, o["net-room"], []) : null;
}

/// <summary>--join, --online-join: the host to reach, and the seat and token to take back when joining from a guest's save.</summary>
public sealed record NetJoinTarget(NetRoute Route, (int Seat, ulong Token)? Rejoin = null);

public static class Endpoints
{
    /// <summary>"192.168.1.5:47800", "192.168.1.5" (default port), "[::1]:47800", "mon-mac.local:47800".</summary>
    public static bool TryParse(string text, out string host, out int port)
    {
        text = text.Trim();
        host = "";
        port = Kardashev.Net.Discovery.LanDiscovery.DefaultGamePort;
        if (text.Length == 0 || text.Length > 255) return false;
        int colon = text.LastIndexOf(':');
        bool bracketed = text.StartsWith('[');
        if (colon > 0 && (bracketed ? text[colon - 1] == ']' : text.IndexOf(':') == colon))
        {
            if (!int.TryParse(text[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out port) || port < 1 || port > 65535) return false;
            text = text[..colon];
        }
        host = text.Trim('[', ']');
        return host.Length > 0 && host.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or ':' or '_');
    }
}
