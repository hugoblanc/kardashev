using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading.Tasks;
using Kardashev.Net.Lobby;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Network;

/// <summary>
/// A guest joining a host, without any screen: connects in the background (the menu stays responsive), directly or
/// through the online server, says hello or asks for its seat back, then waits for the match. Used by the menu,
/// --join and --online-join.
/// </summary>
public sealed class JoinRunner : IDisposable
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
    private readonly NetRoute _route;
    private readonly Func<ITransport, ClientLobby> _lobbyFor;
    private Task<ITransport>? _connecting;
    private ITransport? _transport;
    private ClientLobby? _lobby;
    private string? _nation;
    private bool _handedOver;

    /// <param name="rejoin">Seat and token to take a seat back in a running match, instead of joining a new one.</param>
    /// <param name="nation">The nation the guest wants to play, null to let the host give one (<see cref="SetNation"/> changes it while waiting).</param>
    public JoinRunner(NetRoute route, string name, GameContent content, (int Seat, ulong Token)? rejoin = null, string? hostName = null, string? nation = null)
    {
        _nation = nation;
        _route = route;
        HostName = hostName;
        _lobbyFor = t => rejoin is { } r ? ClientLobby.Rejoin(t, content, r.Seat, r.Token) : new ClientLobby(t, content, name);
        _connecting = route.ConnectAsync(content, ConnectTimeout);
    }

    public string Endpoint => _route.Describe();
    public NetRoute Route => _route;
    public string? HostName { get; }
    public NetLaunch? Launch { get; private set; }
    /// <summary>Why it failed, in French, or null.</summary>
    public string? Error { get; private set; }
    public bool Done => Launch != null || Error != null;

    /// <summary>What to show while it runs.</summary>
    public string Status =>
        Error ?? (Launch != null ? "Partie lancée !"
        : _lobby == null ? $"Connexion à {Endpoint}…"
        : _lobby.HistoryProgress.Total > 0 ? $"Réception de la partie en cours ({_lobby.HistoryProgress.Received * 100 / Math.Max(1, _lobby.HistoryProgress.Total)} %)…"
        : $"Connecté à {Endpoint}. En attente du lancement par l'hôte…");

    /// <summary>The host's description of the match being prepared.</summary>
    public string? HostInfo => _lobby?.HostInfo;

    /// <summary>Changes the nation asked of the host while waiting for the start. Ignored when taking a seat back.</summary>
    public void SetNation(string? nation)
    {
        _nation = nation;
        _lobby?.SetNation(nation);
    }

    public void Poll()
    {
        if (Done) return;
        if (_connecting != null)
        {
            if (!_connecting.IsCompleted) return;
            if (!_connecting.IsCompletedSuccessfully) { Error = Explain(_connecting.Exception?.InnerException); _connecting = null; return; }
            _transport = _connecting.Result;
            _connecting = null;
            _lobby = _lobbyFor(_transport);
            _lobby.SetNation(_nation);
        }
        _lobby!.Poll();
        switch (_lobby.State)
        {
            case ClientLobbyState.Started:
                var names = new Dictionary<int, string>();
                if (HostName != null) names[0] = HostName;
                Launch = new NetLaunch { Lobby = _lobby.Result!, Route = _route, Names = names,
                    MapTypeDrawn = _lobby.Result!.Resume == null && NetHostSettings.SaysDrawn(_lobby.HostInfo) };
                _handedOver = true;
                break;
            case ClientLobbyState.Rejected:
                Error = "Refusé par l'hôte : " + (_lobby.RejectReason ?? "sans raison");
                break;
            case ClientLobbyState.Lost:
                Error = "L'hôte a fermé la connexion.";
                break;
        }
    }

    public void Dispose()
    {
        if (!_handedOver) _transport?.Dispose();
        _connecting?.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Dispose(); }, TaskScheduler.Default);
    }

    private string Explain(Exception? e) => e switch
    {
        RelayRefusedException r => r.Message,
        TimeoutException when _route is OnlineRoute => $"Aucune réponse de {Endpoint}. Vérifiez la connexion à Internet et l'adresse du serveur.",
        TimeoutException => $"Aucune réponse de {Endpoint}. Vérifiez l'adresse, que l'hôte est sur le même réseau et que son pare-feu accepte Kardashev.",
        SocketException { SocketErrorCode: SocketError.ConnectionRefused } => $"{Endpoint} refuse la connexion : l'hôte n'a pas ouvert de partie, ou le port est faux.",
        SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData } => $"Adresse introuvable : {Endpoint}.",
        SocketException s => $"Connexion impossible ({s.SocketErrorCode}).",
        System.Net.WebSockets.WebSocketException => $"Connexion impossible à {Endpoint} : le serveur est injoignable ou ce n'est pas un serveur Kardashev.",
        _ => "Connexion impossible.",
    };
}
