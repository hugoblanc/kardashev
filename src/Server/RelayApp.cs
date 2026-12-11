using System;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kardashev.Net.Relay;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kardashev.Server;

/// <summary>
/// The online server: the game's website at / (<see cref="SiteFiles"/>), GET /health for the host platform, GET /v1/rooms for the list of open games, and the WebSocket
/// /v1/relay through which games host and join. No account, no database, no file: everything lives in memory.
/// </summary>
public static class RelayApp
{
    private static readonly TimeSpan SweepEvery = TimeSpan.FromSeconds(5);

    public static WebApplication Build(string[] args, Action<RelayOptions>? configure = null, TimeProvider? time = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        var options = builder.Configuration.GetSection("Relay").Get<RelayOptions>() ?? new RelayOptions();
        configure?.Invoke(options);
        // Sober logs, set here rather than in a settings file so that they hold wherever the server is started from:
        // one line per room event, no request lines (which would carry addresses), UTC times.
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "yyyy-MM-dd HH:mm:ss "; o.UseUtcTimestamp = true; });
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information);
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(time ?? TimeProvider.System);
        builder.Services.AddSingleton<RelayHub>();
        builder.Services.AddHostedService<Sweeper>();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Limits.MaxConcurrentConnections = options.MaxConnections + 100;
            k.Limits.MaxRequestBodySize = 0;
            k.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
        });

        var app = builder.Build();
        // Only with proxies to trust: with both of its lists empty, the middleware believes every client's X-Forwarded-For.
        if (options.TrustedProxies.Trim().Length > 0) app.UseForwardedHeaders(ForwardedHeaders(options));
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15), KeepAliveTimeout = TimeSpan.FromSeconds(20) });
        // The website at the root when its folder is there; the endpoints below keep their paths either way.
        if (SiteFiles.Find(options.SiteDirectory) is { } site) SiteFiles.Use(app, site);
        else app.MapGet("/", () => "Kardashev - serveur de parties en ligne\n");
        // Only "ok": the counts would tell an attacker how close the server is to its limits. They are in the logs.
        app.MapGet("/health", () => "ok\n");
        app.MapGet(RelayProtocol.RoomsPath, (HttpContext ctx, RelayHub hub) =>
            hub.AllowList(ClientAddress(ctx))
                ? Results.Text(JsonSerializer.Serialize(hub.List(), RelayJson.Default.RoomInfoArray), "application/json")
                : Results.StatusCode(StatusCodes.Status429TooManyRequests));
        app.Map(RelayProtocol.WebSocketPath, (HttpContext ctx, RelayHub hub) => Accept(ctx, hub));
        return app;
    }

    private static ForwardedHeadersOptions ForwardedHeaders(RelayOptions options)
    {
        var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor, ForwardLimit = 1 };
        forwarded.KnownProxies.Clear();
        forwarded.KnownIPNetworks.Clear();
        foreach (var cidr in options.TrustedProxies.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
        return forwarded;
    }

    /// <summary>The address the limits count: IPv4 as is, IPv6 by its /64, the block one home or one server gets.</summary>
    internal static IPAddress ClientAddress(HttpContext ctx)
    {
        var a = ctx.Connection.RemoteIpAddress ?? IPAddress.None;
        if (a.IsIPv4MappedToIPv6) return a.MapToIPv4();
        if (a.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return a;
        var bytes = a.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes);
    }

    private static async Task Accept(HttpContext ctx, RelayHub hub)
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = StatusCodes.Status400BadRequest; return; }
        var address = ClientAddress(ctx);
        if (!hub.TryAdmit(address)) { ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable; return; }
        RelayPeer? peer = null;
        try
        {
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            peer = new RelayPeer(socket, address, hub.Budget, hub.AddressBudget(address));
            var sender = peer.RunSender(64 * 1024);
            await Serve(peer, socket, hub);
            peer.CloseAfterFlush();
            await Task.WhenAny(sender, Task.Delay(TimeSpan.FromSeconds(5)));
            await AwaitPeerClose(socket);
            peer.Abort();
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException) { peer?.Abort(); }
        finally
        {
            if (peer != null) hub.Release(peer);
            else hub.ReleaseUnaccepted(address);
        }
    }

    /// <summary>
    /// Waits briefly for the game to answer our close. Aborting right away would reset the TCP connection, and a reset
    /// can destroy what the game has received but not read yet: a refusal would arrive as a mere "connection closed".
    /// </summary>
    private static async Task AwaitPeerClose(WebSocket socket)
    {
        if (socket.State != WebSocketState.CloseSent) return;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var scratch = new byte[1024];
        try
        {
            while ((await socket.ReceiveAsync(scratch.AsMemory(), cts.Token)).MessageType != WebSocketMessageType.Close) { }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException) { }
    }

    private static async Task Serve(RelayPeer peer, WebSocket socket, RelayHub hub)
    {
        var options = hub.Options;
        var buffer = new Box();
        var hello = await Receive(socket, buffer, TimeSpan.FromSeconds(options.HelloTimeoutSeconds), peer.Aborted);
        if (hello == null || RelayProtocol.TryDecodeHello(hello) is not { } h) return;
        if (h.RelayVersion != RelayProtocol.Version)
        {
            peer.Refuse($"Version du serveur en ligne différente de celle du jeu (serveur {RelayProtocol.Version}, jeu {h.RelayVersion}). Le jeu et le serveur doivent être à jour.");
            return;
        }
        if (h.Op == RelayOp.Host) hub.Host(peer, h); else hub.Join(peer, h);
        if (peer.Room == null) return;
        bool host = peer.IsHost;
        var bytes = new TokenBucket(host ? options.HostBytesPerSecond : options.GuestBytesPerSecond, host ? options.HostBurstBytes : options.GuestBurstBytes, hub.Time);
        var messages = new TokenBucket(host ? options.HostMessagesPerSecond : options.GuestMessagesPerSecond, 5.0 * (host ? options.HostMessagesPerSecond : options.GuestMessagesPerSecond), hub.Time);
        while (await Receive(socket, buffer, null, peer.Aborted) is { } message)
        {
            hub.Relay(peer, message);
            // Over its rate, a connection is not cut but no longer read for a while: TCP slows the sender down.
            var wait = bytes.Take(message.Length);
            var wait2 = messages.Take(1);
            if (wait2 > wait) wait = wait2;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, peer.Aborted);
        }
    }

    /// <summary>
    /// One whole message, or null when the connection ends, is too slow to say hello, sends too big a message, or sends
    /// empty fragments that never end a message (they would spin here without ever being rated).
    /// </summary>
    private sealed class Box { public byte[] Buffer = new byte[16 * 1024]; }

    private const int MaxEmptyFragments = 16;

    private static async Task<byte[]?> Receive(WebSocket socket, Box box, TimeSpan? timeout, CancellationToken aborted)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        if (timeout is { } t) cts.CancelAfter(t);
        int length = 0;
        int empty = 0;
        while (empty < MaxEmptyFragments)
        {
            if (length == box.Buffer.Length)
            {
                if (box.Buffer.Length >= RelayProtocol.MaxMessageBytes) return null;
                Array.Resize(ref box.Buffer, Math.Min(box.Buffer.Length * 2, RelayProtocol.MaxMessageBytes));
            }
            ValueWebSocketReceiveResult result;
            try { result = await socket.ReceiveAsync(box.Buffer.AsMemory(length), cts.Token); }
            catch (OperationCanceledException) { return null; }
            if (result.MessageType == WebSocketMessageType.Close) return null;
            if (result.MessageType != WebSocketMessageType.Binary) return null;
            length += result.Count;
            if (result.EndOfMessage) return box.Buffer.AsSpan(0, length).ToArray();
            if (result.Count == 0) empty++;
        }
        return null;
    }

    private sealed class Sweeper(RelayHub hub) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stop)
        {
            using var timer = new PeriodicTimer(SweepEvery);
            while (await timer.WaitForNextTickAsync(stop)) hub.Sweep();
        }
    }
}
