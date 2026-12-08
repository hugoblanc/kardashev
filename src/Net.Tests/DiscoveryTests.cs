using System.Diagnostics;
using Kardashev.Net.Discovery;
using Kardashev.Net.Protocol;

namespace Kardashev.Net.Tests;

/// <summary>Finding games on the local network: the announcement format, and a real broadcast heard on this machine.</summary>
public class DiscoveryTests
{
    private static GameAnnouncement Sample(ulong id = 7) =>
        new(MessageCodec.ProtocolVersion, 47800, "Test", false, 1, 4, SimBuild.Current, id);

    [Fact]
    public void Announcement_round_trips_and_garbage_is_ignored()
    {
        var a = Sample();
        Assert.Equal(a, GameAnnouncement.TryDecode(a.Encode()));
        Assert.Null(GameAnnouncement.TryDecode([]));
        Assert.Null(GameAnnouncement.TryDecode(new byte[GameAnnouncement.MaxBytes + 1]));
        var bytes = a.Encode();
        bytes[0] ^= 0xFF;
        Assert.Null(GameAnnouncement.TryDecode(bytes));
        Assert.Null(GameAnnouncement.TryDecode(a.Encode()[..12]));
        Assert.Equal(MessageLimits.MaxNameLength, GameAnnouncement.TryDecode((a with { Name = new string('x', 500) }).Encode())!.Name.Length);
    }

    [Fact]
    public void A_browser_hears_an_announcer_on_this_machine()
    {
        // A port of its own, so that a game running on this machine does not interfere.
        const int port = 47811;
        using var browser = new LanBrowser(port);
        Assert.Null(browser.Error);
        // Loopback only: running the tests must not broadcast on the wifi.
        using var announcer = new LanAnnouncer(port, [System.Net.IPAddress.Loopback]) { Current = Sample(id: 99) };
        var clock = Stopwatch.StartNew();
        IReadOnlyList<LanGame> games = [];
        while (clock.ElapsedMilliseconds < 5000 && games.Count == 0)
        {
            announcer.Update(clock.ElapsedMilliseconds);
            Thread.Sleep(20);
            games = browser.Poll(clock.ElapsedMilliseconds);
        }

        var game = Assert.Single(games);
        Assert.Equal("Test", game.Info.Name);
        Assert.Equal(47800, game.Info.Port);
        Assert.Empty(browser.Poll(clock.ElapsedMilliseconds + 10_000));
    }

    [Fact]
    public void One_machine_cannot_fill_the_list_of_games()
    {
        const int port = 47812;
        using var browser = new LanBrowser(port);
        Assert.Null(browser.Error);
        using var udp = new System.Net.Sockets.UdpClient();
        for (int i = 0; i < 10; i++)
        {
            var data = (Sample(id: (ulong)i) with { Port = 40000 + i }).Encode();
            udp.Send(data, data.Length, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port));
        }
        var clock = Stopwatch.StartNew();
        IReadOnlyList<LanGame> games = [];
        while (clock.ElapsedMilliseconds < 1000) { Thread.Sleep(20); games = browser.Poll(clock.ElapsedMilliseconds); }
        Assert.Equal(2, games.Count);
    }

    [Fact]
    public void Local_addresses_are_ipv4_and_never_loopback()
    {
        Assert.All(LanDiscovery.LocalAddresses(), a =>
        {
            Assert.Equal(System.Net.Sockets.AddressFamily.InterNetwork, a.Address.AddressFamily);
            Assert.False(System.Net.IPAddress.IsLoopback(a.Address));
        });
    }
}
