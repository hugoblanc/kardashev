using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading.Tasks;
using Kardashev.Net.Lobby;
using Kardashev.Net.Transport;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Network;

/// <summary>
/// A guest joining a host, without any screen: connects in the background (the menu stays responsive), says hello
/// or asks for its seat back, then waits for the match. Used by the menu and by --join.
/// </summary>
public sealed class JoinRunner : IDisposable
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
    private readonly string _host;
    private readonly int _port;
    private readonly Func<ITransport, ClientLobby> _lobbyFor;
    private Task<TcpClientTransport>? _connecting;
    private TcpClientTransport? _transport;
    private ClientLobby? _lobby;
    private bool _handedOver;

    /// <param name="rejoin">Seat and token to take a seat back in a running match, instead of joining a new one.</param>
    public JoinRunner(string host, int port, string name, GameContent content, (int Seat, ulong Token)? rejoin = null, string? hostName = null)
    {
        _host = host;
        _port = port;
        HostName = hostName;
        _lobbyFor = t => rejoin is { } r ? ClientLobby.Rejoin(t, content, r.Seat, r.Token) : new ClientLobby(t, content, name);
        _connecting = Task.Run(() => TcpClientTransport.Connect(host, port, ConnectTimeout));
    }

    public string Endpoint => $"{_host}:{_port}";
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
        }
        _lobby!.Poll();
        switch (_lobby.State)
        {
            case ClientLobbyState.Started:
                var names = new Dictionary<int, string>();
                if (HostName != null) names[0] = HostName;
                Launch = new NetLaunch { Lobby = _lobby.Result!, HostAddress = _host, HostPort = _port, Names = names,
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
        TimeoutException => $"Aucune réponse de {Endpoint}. Vérifiez l'adresse, que l'hôte est sur le même réseau et que son pare-feu accepte Kardashev.",
        SocketException { SocketErrorCode: SocketError.ConnectionRefused } => $"{Endpoint} refuse la connexion : l'hôte n'a pas ouvert de partie, ou le port est faux.",
        SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData } => $"Adresse introuvable : {_host}.",
        SocketException s => $"Connexion impossible ({s.SocketErrorCode}).",
        _ => "Connexion impossible.",
    };
}
