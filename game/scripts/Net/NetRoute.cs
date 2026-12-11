using System;
using System.Threading.Tasks;
using Kardashev.Net.Relay;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Network;

/// <summary>How a guest reaches its host, to join and to come back after a drop: directly, or through the online server.</summary>
public abstract record NetRoute
{
    /// <summary>A link to the host, or an exception whose message is shown to the player.</summary>
    public abstract Task<ITransport> ConnectAsync(GameContent content, TimeSpan timeout);

    /// <summary>Where the host is, for the player: an address, or the online server.</summary>
    public abstract string Describe();
}

/// <summary>A host on the same network (or Tailscale), by address and port.</summary>
public sealed record TcpRoute(string Host, int Port) : NetRoute
{
    public override Task<ITransport> ConnectAsync(GameContent content, TimeSpan timeout) =>
        Task.Run<ITransport>(() => TcpClientTransport.Connect(Host, Port, timeout));

    public override string Describe() => $"{Host}:{Port}";
}

/// <summary>A game on the online server, by its room id (internal, never shown).</summary>
public sealed record OnlineRoute(RelayServerAddress Server, string RoomId) : NetRoute
{
    public override async Task<ITransport> ConnectAsync(GameContent content, TimeSpan timeout) =>
        await RelayClientTransport.JoinAsync(Server.WebSocket, RelayIdentity.Of(content), RoomId, timeout).ConfigureAwait(false);

    public override string Describe() => $"{Server.Http.Host} (en ligne)";
}

/// <summary>--server, --online-host, --online-join: the room id to join ("" for the first open game), and the file where a test host writes its own.</summary>
public sealed record NetOnlineArgs(string? Server, bool Host, string? Join, string? RoomIdFile);

/// <summary>The host's room on the online server: what a resumed save needs to get the same room back.</summary>
public sealed record OnlineRoom(RelayServerAddress Server, string RoomId, byte[] Key);
