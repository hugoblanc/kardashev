using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Kardashev.Net.Protocol;

namespace Kardashev.Net.Discovery;

/// <summary>
/// What a host says about its game on the local network, once a second by UDP broadcast. Nothing personal:
/// the name is the one the player typed, never the machine or account name.
/// </summary>
public sealed record GameAnnouncement(int ProtocolVersion, int Port, string Name, bool Started, int Players, int MaxPlayers, string SimBuild, ulong HostId)
{
    private const uint Magic = 0x48534B44; // "DKSH"
    public const int MaxBytes = 512;

    public byte[] Encode()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8);
        w.Write(Magic);
        w.Write(ProtocolVersion);
        w.Write((ushort)Port);
        w.Write(MessageLimits.TrimText(Name, MessageLimits.MaxNameLength));
        w.Write(Started);
        w.Write((byte)Players);
        w.Write((byte)MaxPlayers);
        w.Write(MessageLimits.TrimText(SimBuild, 64));
        w.Write(HostId);
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Null for anything that is not a well-formed announcement: the local network is not trusted.</summary>
    public static GameAnnouncement? TryDecode(byte[] data)
    {
        if (data.Length < 8 || data.Length > MaxBytes) return null;
        try
        {
            using var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
            if (r.ReadUInt32() != Magic) return null;
            var a = new GameAnnouncement(r.ReadInt32(), r.ReadUInt16(), MessageCodec.ReadText(r), r.ReadBoolean(), r.ReadByte(), r.ReadByte(), MessageCodec.ReadText(r), r.ReadUInt64());
            if (a.Port == 0 || a.Name.Length > MessageLimits.MaxNameLength || a.SimBuild.Length > 64) return null;
            return a;
        }
        catch (Exception e) when (e is EndOfStreamException or InvalidDataException or IOException or ArgumentException) { return null; }
    }
}

/// <summary>A game seen on the local network: where to connect, and what its host announced.</summary>
public sealed record LanGame(IPAddress Address, GameAnnouncement Info, long LastSeenMs)
{
    public string Endpoint => $"{Address}:{Info.Port}";
}

public static class LanDiscovery
{
    /// <summary>UDP port of the announcements; the game itself listens on <see cref="DefaultGamePort"/> (TCP).</summary>
    public const int DiscoveryPort = 47801;
    public const int DefaultGamePort = 47800;

    /// <summary>
    /// IPv4 addresses of this machine that another one could reach, with their interface name, for the host to show:
    /// the one of the default route first (the wifi or cable in use), then the other physical ones, then Tailscale.
    /// Virtual bridges (virtual machines, containers) are left out: nobody else can reach them.
    /// </summary>
    public static List<(string Interface, IPAddress Address)> LocalAddresses()
    {
        var result = new List<(string, IPAddress)>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || IsVirtual(ni.Name)) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address) && !IsLinkLocal(ua.Address))
                        result.Add((IsTailscale(ua.Address) ? "Tailscale" : ni.Name, ua.Address));
            }
        }
        catch (NetworkInformationException) { }
        var primary = PrimaryAddress();
        return result
            .OrderBy(a => a.Item2.Equals(primary) ? 0 : IsTailscale(a.Item2) ? 2 : 1)
            .ThenBy(a => a.Item1, StringComparer.Ordinal).ToList();
    }

    /// <summary>The address the system would use to reach the internet: no packet leaves, a UDP "connect" only picks the route.</summary>
    private static IPAddress? PrimaryAddress()
    {
        try
        {
            using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            probe.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));
            return (probe.LocalEndPoint as IPEndPoint)?.Address;
        }
        catch (SocketException) { return null; }
    }

    private static bool IsVirtual(string name) =>
        name.StartsWith("bridge", StringComparison.Ordinal) || name.StartsWith("vmnet", StringComparison.Ordinal)
        || name.StartsWith("vboxnet", StringComparison.Ordinal) || name.StartsWith("docker", StringComparison.Ordinal);

    /// <summary>100.64.0.0/10, the range Tailscale gives its machines.</summary>
    public static bool IsTailscale(IPAddress a) => a.GetAddressBytes() is [100, var b, ..] && b >= 64 && b < 128;

    /// <summary>Directed broadcast address of each IPv4 interface that is up, plus the limited broadcast and loopback.</summary>
    internal static List<IPAddress> BroadcastTargets()
    {
        var targets = new List<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null || IPAddress.IsLoopback(ua.Address)) continue;
                    byte[] ip = ua.Address.GetAddressBytes(), mask = ua.IPv4Mask.GetAddressBytes();
                    for (int i = 0; i < 4; i++) ip[i] = (byte)(ip[i] | ~mask[i]);
                    var broadcast = new IPAddress(ip);
                    if (!targets.Contains(broadcast)) targets.Add(broadcast);
                }
            }
        }
        catch (NetworkInformationException) { }
        return targets;
    }

    private static bool IsLinkLocal(IPAddress a) => a.GetAddressBytes() is [169, 254, ..];

}

/// <summary>Host side: broadcasts the game's announcement once a second while <see cref="Update"/> is called.</summary>
public sealed class LanAnnouncer : IDisposable
{
    private const int IntervalMs = 1000;
    private readonly UdpClient _udp;
    private readonly int _port;
    private readonly bool _fixedTargets;
    private List<IPAddress> _targets;
    private long _lastSentMs = long.MinValue;
    private long _lastTargetsMs;

    /// <param name="targets">Where to send; default every broadcast address of this machine. Tests pass loopback only.</param>
    public LanAnnouncer(int discoveryPort = LanDiscovery.DiscoveryPort, IReadOnlyList<IPAddress>? targets = null)
    {
        _port = discoveryPort;
        _fixedTargets = targets != null;
        _targets = targets?.ToList() ?? LanDiscovery.BroadcastTargets();
        _udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
    }

    public GameAnnouncement? Current { get; set; }

    public void Update(long nowMs)
    {
        if (Current == null || (_lastSentMs != long.MinValue && nowMs - _lastSentMs < IntervalMs)) return;
        _lastSentMs = nowMs;
        // Interfaces come and go (wifi to hotspot): look again every few seconds.
        if (!_fixedTargets && nowMs - _lastTargetsMs > 5000) { _targets = LanDiscovery.BroadcastTargets(); _lastTargetsMs = nowMs; }
        byte[] data = Current.Encode();
        foreach (var target in _targets)
        {
            try { _udp.Send(data, data.Length, new IPEndPoint(target, _port)); }
            catch (SocketException) { } // No network on this interface right now: the next second tries again.
        }
    }

    public void Dispose() => _udp.Dispose();
}

/// <summary>Client side: listens for announcements and lists the games heard in the last few seconds.</summary>
public sealed class LanBrowser : IDisposable
{
    private const int ForgetAfterMs = 4000;
    private const int MaxGames = 32;
    /// <summary>One machine hosts one game, two at most (tests): more is a flood meant to hide the real ones.</summary>
    private const int MaxGamesPerAddress = 2;
    private readonly UdpClient? _udp;
    private readonly Dictionary<string, LanGame> _games = new();

    public LanBrowser(int discoveryPort = LanDiscovery.DiscoveryPort)
    {
        try
        {
            var udp = new UdpClient(AddressFamily.InterNetwork);
            // Several games on one machine (tests, two windows) all hear the broadcasts.
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, discoveryPort));
            _udp = udp;
        }
        catch (SocketException e)
        {
            Error = $"Recherche automatique indisponible ({e.SocketErrorCode}) : saisissez l'adresse de l'hôte.";
        }
    }

    /// <summary>Why the search cannot run, in French; null when it listens.</summary>
    public string? Error { get; }

    /// <summary>Reads what arrived. Returns the games heard recently, by name then address.</summary>
    public IReadOnlyList<LanGame> Poll(long nowMs)
    {
        // A burst of datagrams cannot freeze a frame: at most a few hundred are read each time.
        for (int i = 0; i < 256 && _udp != null && _udp.Available > 0; i++)
        {
            IPEndPoint from = new(IPAddress.Any, 0);
            byte[] data;
            try { data = _udp.Receive(ref from); }
            catch (SocketException) { break; }
            if (GameAnnouncement.TryDecode(data) is not { } info) continue;
            var game = new LanGame(from.Address.IsIPv4MappedToIPv6 ? from.Address.MapToIPv4() : from.Address, info, nowMs);
            if (_games.ContainsKey(game.Endpoint)
                || (_games.Count < MaxGames && _games.Values.Count(g => g.Address.Equals(game.Address)) < MaxGamesPerAddress))
                _games[game.Endpoint] = game;
        }
        foreach (var key in _games.Where(g => nowMs - g.Value.LastSeenMs > ForgetAfterMs).Select(g => g.Key).ToList()) _games.Remove(key);
        // The same host heard on several interfaces (loopback and wifi) is listed once, preferring a non-loopback address.
        return _games.Values
            .GroupBy(g => (g.Info.HostId, g.Info.Port))
            .Select(group => group.OrderBy(g => IPAddress.IsLoopback(g.Address) ? 1 : 0).First())
            .OrderBy(g => g.Info.Name, StringComparer.Ordinal).ThenBy(g => g.Endpoint, StringComparer.Ordinal).ToList();
    }

    public void Dispose() => _udp?.Dispose();
}
