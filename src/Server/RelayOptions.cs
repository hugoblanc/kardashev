namespace Kardashev.Server;

/// <summary>
/// The server's limits. Every value can be changed without rebuilding, by an environment variable of the CapRover app
/// named Relay__ and the property, for example Relay__MaxRooms=50 (docs/serveur-en-ligne.md).
/// </summary>
public sealed class RelayOptions
{
    public int MaxRooms { get; set; } = 200;
    /// <summary>Host included. The game itself plays at most 4 humans today (NetHostSettings.MaxGuests + 1).</summary>
    public int MaxPlayersPerRoom { get; set; } = 8;
    public int MaxConnections { get; set; } = 1000;
    /// <summary>Open WebSockets from one address: a family behind one box hosts and joins a few games at most.</summary>
    public int MaxConnectionsPerAddress { get; set; } = 16;
    /// <summary>Games shown by GET /v1/rooms, newest first.</summary>
    public int MaxListedRooms { get; set; } = 50;
    /// <summary>GET /v1/rooms per address and per minute, with a burst of 5: a game refreshes every 3 s (20 a minute), a few players may share one address.</summary>
    public int ListRequestsPerMinute { get; set; } = 120;
    /// <summary>Joins of a room that does not exist, per address and per minute, before refusing for a while.</summary>
    public int FailedJoinsPerMinute { get; set; } = 60;
    /// <summary>A new connection must say whether it hosts or joins within this delay.</summary>
    public int HelloTimeoutSeconds { get; set; } = 10;
    /// <summary>A room whose host dropped stays reserved this long for it to come back (and its guests after it).</summary>
    public int HostGraceSeconds { get; set; } = 120;
    /// <summary>A room where nothing was relayed for this long is closed.</summary>
    public int IdleRoomMinutes { get; set; } = 30;

    // Rates per connection: past them the server stops reading the connection for a while instead of cutting it,
    // so an honest burst (a whole match history on a reconnection) only slows down.
    public int GuestBytesPerSecond { get; set; } = 1024 * 1024;
    public int GuestBurstBytes { get; set; } = 4 * 1024 * 1024;
    public int GuestMessagesPerSecond { get; set; } = 400;
    /// <summary>The host sends every guest the others' orders, and whole histories on reconnections.</summary>
    public int HostBytesPerSecond { get; set; } = 8 * 1024 * 1024;
    public int HostBurstBytes { get; set; } = 64 * 1024 * 1024;
    public int HostMessagesPerSecond { get; set; } = 2000;

    /// <summary>Waiting to be sent to one guest (a whole history fits); past it the guest is too slow and is cut.</summary>
    public int MaxQueuedBytesToGuest { get; set; } = 96 * 1024 * 1024;
    public int MaxQueuedBytesToHost { get; set; } = 16 * 1024 * 1024;
    /// <summary>Waiting to be sent, all connections together: the server's memory guard.</summary>
    public long MaxQueuedBytesTotal { get; set; } = 512L * 1024 * 1024;

    /// <summary>
    /// Proxies whose X-Forwarded-For is trusted, as CIDR ranges separated by commas. On CapRover, NGINX reaches the app
    /// through Docker's overlay network: the Dockerfile sets 10.0.0.0/8. Empty: the client is the TCP peer itself.
    /// </summary>
    public string TrustedProxies { get; set; } = "";
}
