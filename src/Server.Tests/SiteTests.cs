using System.Net;
using Kardashev.Net.Relay;
using static Kardashev.Server.Tests.RelayFixture;

namespace Kardashev.Server.Tests;

/// <summary>The website served at the root (the repository's site/ folder), next to the routes the game uses.</summary>
public class SiteTests
{
    private static HttpClient Client(RelayFixture server) => new() { BaseAddress = new Uri(server.Address.Http.GetLeftPart(UriPartial.Authority)) };

    [Fact]
    public async Task The_root_serves_the_page_with_its_security_headers()
    {
        await using var server = await StartAsync();
        using var http = Client(server);
        using var page = await http.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        string html = await page.Content.ReadAsStringAsync();
        Assert.Contains("<title>Kardashev", html);
        Assert.Contains("releases/latest/download/Kardashev-macos.zip", html);
        Assert.Contains("releases/latest/download/Kardashev-windows.zip", html);
        // The policy forbids inline scripts and styles: the page must not need any.
        Assert.DoesNotContain(" style=", html);
        Assert.DoesNotContain("<style", html);
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("—", html);

        string csp = string.Join(" ", page.Headers.GetValues("Content-Security-Policy"));
        Assert.Equal(SiteFiles.ContentSecurityPolicy, csp);
        Assert.Contains("default-src 'none'", csp);
        Assert.Contains("connect-src https://api.github.com", csp);
        Assert.DoesNotContain("unsafe", csp);
        Assert.Equal("nosniff", page.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", page.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("max-age=31536000", page.Headers.GetValues("Strict-Transport-Security").Single());
        Assert.True(page.Headers.CacheControl?.NoCache);
    }

    [Theory]
    [InlineData("/css/site.css", "text/css", false)]
    [InlineData("/js/site.js", "text/javascript", false)]
    [InlineData("/fonts/bricolage-grotesque.woff2", "font/woff2", true)]
    [InlineData("/img/hero-1600.webp", "image/webp", true)]
    [InlineData("/video/accueil.mp4", "video/mp4", true)]
    public async Task The_files_of_the_page_are_served_with_their_type_and_cache(string path, string type, bool kept)
    {
        await using var server = await StartAsync();
        using var http = Client(server);
        using var file = await http.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(type, file.Content.Headers.ContentType?.MediaType);
        Assert.Equal(kept, file.Headers.CacheControl?.MaxAge > TimeSpan.FromDays(1));
        Assert.Equal("nosniff", file.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Every_file_the_page_names_exists()
    {
        await using var server = await StartAsync();
        using var http = Client(server);
        string html = await http.GetStringAsync("/");
        var paths = System.Text.RegularExpressions.Regex.Matches(html, "(?:src|href|srcset|data-film)=\"([^\"]+)\"")
            .SelectMany(m => m.Groups[1].Value.Split(',')).Select(p => p.Trim().Split(' ')[0])
            .Where(p => p.StartsWith('/') && p.Length > 1).Distinct().ToList();
        Assert.True(paths.Count > 20);
        foreach (string path in paths)
        {
            using var file = await http.GetAsync(path);
            Assert.True(file.IsSuccessStatusCode, $"{path} : {(int)file.StatusCode}");
        }
    }

    [Theory]
    [InlineData("/tools/captures.sh")]
    [InlineData("/tools/")]
    [InlineData("/../src/Server/Program.cs")]
    [InlineData("/%2e%2e/CLAUDE.md")]
    [InlineData("/.dockerignore")]
    [InlineData("/absent.html")]
    public async Task Nothing_but_the_page_is_served(string path)
    {
        await using var server = await StartAsync();
        using var http = Client(server);
        using var response = await http.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>Sent by hand: HttpClient would tidy these paths before sending them.</summary>
    [Theory]
    [InlineData("/../CLAUDE.md")]
    [InlineData("/img/../../CLAUDE.md")]
    [InlineData("//tools/captures.sh")]
    [InlineData("/TOOLS/captures.sh")]
    [InlineData("/tools%2Fcaptures.sh")]
    [InlineData("/%2e%2e/%2e%2e/src/Server/Program.cs")]
    [InlineData("/..%5c..%5cCLAUDE.md")]
    public async Task A_raw_request_cannot_leave_the_page(string path)
    {
        await using var server = await StartAsync();
        using var tcp = new System.Net.Sockets.TcpClient();
        await tcp.ConnectAsync(server.Address.Http.Host, server.Address.Http.Port);
        await using var stream = tcp.GetStream();
        await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: {server.Address.Http.Authority}\r\nConnection: close\r\n\r\n"));
        using var reader = new StreamReader(stream);
        string answer = await reader.ReadToEndAsync();
        string status = answer.Split('\r')[0];
        Assert.True(status.Contains(" 404 ") || status.Contains(" 400 "), $"{path} : {status}");
        Assert.DoesNotContain("SITESHOTS", answer);
        Assert.DoesNotContain("Kardashev - RTS", answer);
    }

    [Fact]
    public void Hidden_paths_are_recognized_however_written()
    {
        Assert.True(SiteFiles.IsHidden("/tools/captures.sh"));
        Assert.True(SiteFiles.IsHidden("//Tools//images.sh"));
        Assert.True(SiteFiles.IsHidden("/.git/config"));
        Assert.True(SiteFiles.IsHidden("/img/../x"));
        Assert.False(SiteFiles.IsHidden("/"));
        Assert.False(SiteFiles.IsHidden("/img/hero-1600.webp"));
        Assert.False(SiteFiles.IsHidden("/css/site.css"));
    }

    [Fact]
    public async Task The_routes_of_the_game_still_answer()
    {
        await using var server = await StartAsync();
        using var http = Client(server);
        Assert.Equal("ok\n", await http.GetStringAsync("/health"));
        using var rooms = await http.GetAsync(RelayProtocol.RoomsPath);
        Assert.Equal("application/json", rooms.Content.Headers.ContentType?.MediaType);
        Assert.Equal("[]", await rooms.Content.ReadAsStringAsync());
        // Not the page's policy on the game's routes: they are read by the game, not by a browser.
        Assert.False(rooms.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("nosniff", rooms.Headers.GetValues("X-Content-Type-Options").Single());
        using var host = await server.HostAsync();
        Assert.True(RelayProtocol.IsValidRoomId(host.RoomId));
        // A plain GET on the WebSocket path is still refused as before, not answered by a file.
        using var plain = await http.GetAsync(RelayProtocol.WebSocketPath);
        Assert.Equal(HttpStatusCode.BadRequest, plain.StatusCode);
    }

    [Fact]
    public async Task Without_a_site_folder_the_server_still_starts()
    {
        await using var server = await StartAsync(o => o.SiteDirectory = Path.Combine(Path.GetTempPath(), "kardashev-no-site-" + Guid.NewGuid().ToString("N")));
        using var http = Client(server);
        Assert.Contains("Kardashev", await http.GetStringAsync("/"));
        Assert.Equal("ok\n", await http.GetStringAsync("/health"));
    }
}
