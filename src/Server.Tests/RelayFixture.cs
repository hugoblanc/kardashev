using System.Diagnostics;
using System.Net.WebSockets;
using Kardashev.Net.Relay;
using Kardashev.Net.Transport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Kardashev.Server.Tests;

/// <summary>A real server (Kestrel) on a free port of localhost, for one test.</summary>
public sealed class RelayFixture : IAsyncDisposable
{
    private readonly WebApplication _app;

    private RelayFixture(WebApplication app, Uri http)
    {
        _app = app;
        Address = RelayServerAddress.TryParse(http.ToString(), out var a) ? a : throw new InvalidOperationException();
    }

    public RelayServerAddress Address { get; }
    public Uri WebSocket => Address.WebSocket;
    internal RelayHub Hub => _app.Services.GetRequiredService<RelayHub>();

    public static readonly RelayIdentity Identity = new(7, new string('a', 64), "test-build");

    public static async Task<RelayFixture> StartAsync(Action<RelayOptions>? configure = null, TimeProvider? time = null)
    {
        var app = RelayApp.Build(["--urls", "http://127.0.0.1:0", "--Logging:LogLevel:Default=Warning"], configure, time);
        await app.StartAsync();
        var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
        return new RelayFixture(app, http);
    }

    public Task<RelayHostTransport> HostAsync(RelayIdentity? identity = null, string? room = null, byte[]? key = null) =>
        RelayHostTransport.OpenAsync(WebSocket, identity ?? Identity, room, key);

    public Task<RelayClientTransport> JoinAsync(string room, RelayIdentity? identity = null) =>
        RelayClientTransport.JoinAsync(WebSocket, identity ?? Identity, room, TimeSpan.FromSeconds(5));

    /// <summary>A WebSocket that speaks the relay protocol by hand, for what a well-behaved game never sends.</summary>
    public async Task<ClientWebSocket> RawAsync()
    {
        var ws = new ClientWebSocket();
        await ws.ConnectAsync(WebSocket, CancellationToken.None);
        return ws;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    public static void Wait(Func<bool> done, double seconds = 10)
    {
        var sw = Stopwatch.StartNew();
        while (!done())
        {
            if (sw.Elapsed > TimeSpan.FromSeconds(seconds)) throw new TimeoutException();
            Thread.Sleep(2);
        }
    }

    /// <summary>Waits for the next event of this kind, skipping the others.</summary>
    public static TransportEvent Next(ITransport t, TransportEventKind kind, double seconds = 10)
    {
        TransportEvent found = default;
        Wait(() =>
        {
            while (t.TryReceive(out var e)) if (e.Kind == kind) { found = e; return true; }
            return false;
        }, seconds);
        return found;
    }

    public static async Task<byte[]?> ReceiveRaw(ClientWebSocket ws, double seconds = 5)
    {
        var buffer = new byte[64 * 1024];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        try
        {
            var r = await ws.ReceiveAsync(buffer, cts.Token);
            return r.MessageType == WebSocketMessageType.Close ? null : buffer[..r.Count];
        }
        catch (WebSocketException) { return null; }
    }
}

/// <summary>A clock the test moves by hand.</summary>
public sealed class ManualTime : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}
