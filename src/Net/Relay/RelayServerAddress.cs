using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Kardashev.Net.Relay;

/// <summary>
/// Where the online server is, as the player types it: "jeu.exemple.fr", "https://jeu.exemple.fr", or
/// "http://127.0.0.1:8080" for a server on this machine. HTTPS (wss) unless the address says http.
/// </summary>
public sealed record RelayServerAddress(Uri Http, Uri WebSocket)
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) })
    {
        // The list is at most a few dozen short lines: anything bigger is not our server.
        MaxResponseContentBufferSize = 256 * 1024,
        Timeout = TimeSpan.FromSeconds(8),
    };

    /// <summary>The game's own server, filled in until the player types another one (or --server gives one).</summary>
    public const string Default = "https://kardashev.neverblunder.com";

    /// <summary>The address as saved and shown: what the player typed, made canonical.</summary>
    public override string ToString() => Http.GetLeftPart(UriPartial.Authority);

    public static bool TryParse(string? text, out RelayServerAddress address)
    {
        address = null!;
        text = text?.Trim().TrimEnd('/') ?? "";
        if (text.Length == 0 || text.Length > 255) return false;
        if (!text.Contains("://", StringComparison.Ordinal)) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.UserInfo.Length > 0 || uri.Host.Length == 0) return false;
        string scheme = uri.Scheme switch { "https" or "wss" => "https", "http" or "ws" => "http", _ => "" };
        if (scheme.Length == 0 || uri.AbsolutePath is not ("/" or "") || uri.Query.Length > 0) return false;
        var http = new UriBuilder(scheme, uri.Host, uri.IsDefaultPort ? -1 : uri.Port).Uri;
        var ws = new UriBuilder(scheme == "https" ? "wss" : "ws", uri.Host, uri.IsDefaultPort ? -1 : uri.Port, RelayProtocol.WebSocketPath).Uri;
        address = new RelayServerAddress(http, ws);
        return true;
    }

    /// <summary>The games waiting for players on this server.</summary>
    /// <exception cref="HttpRequestException">Unreachable, or not a Kardashev server.</exception>
    public async Task<RoomInfo[]> ListRoomsAsync(CancellationToken cancel = default)
    {
        using var response = await Client.GetAsync(new Uri(Http, RelayProtocol.RoomsPath), cancel).ConfigureAwait(false);
        if ((int)response.StatusCode == 429) throw new HttpRequestException("Trop de demandes au serveur : patientez quelques secondes.");
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
        try { return JsonSerializer.Deserialize(bytes, RelayJson.Default.RoomInfoArray) ?? []; }
        catch (JsonException) { throw new HttpRequestException("Ce serveur ne répond pas comme un serveur Kardashev."); }
    }
}
