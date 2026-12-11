using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Network;
using Kardashev.Net.Relay;

namespace Kardashev.Client.Ui;

/// <summary>
/// "En ligne": the online server's list of games waiting for players, refreshed every few seconds and joined with a
/// click, and the creation of a game listed there. Nothing to type but the server's address, once.
/// </summary>
public sealed partial class MultiplayerPanel
{
    private const double RefreshSeconds = 3;

    /// <summary>--server: the online server, instead of the remembered one.</summary>
    public string? InitialServer { get; init; }
    /// <summary>--online-host: hosts on the online server instead of the local network (with <see cref="AutoHost"/>).</summary>
    public bool AutoOnlineHost { get; init; }
    /// <summary>--online-join: joins this room id at once, or the first compatible open game when empty.</summary>
    public string? AutoOnlineJoin { get; init; }

    private Control _online = null!;
    private LineEdit _server = null!;
    private Label _onlineServer = null!, _onlineStatus = null!, _onlineHostInfo = null!;
    private VBoxContainer _rooms = null!;
    private Task<RoomInfo[]>? _listing;
    private double _refreshIn;
    private string _roomsKey = "";
    private string? _listError;
    private RelayIdentity? _identity;

    private RelayIdentity Identity => _identity ??= RelayIdentity.Of(_content);

    /// <summary>The server field of the choice page, under the local network buttons.</summary>
    private Control OnlineChoice()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        col.AddChild(new HSeparator());
        var intro = UiTheme.Label("En ligne : depuis n'importe où, sans adresse à échanger ni port à ouvrir. Il suffit de l'adresse du serveur, une fois.", 15, UiTheme.TextDim);
        intro.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        intro.CustomMinimumSize = new Vector2(1060, 0);
        col.AddChild(intro);
        _server = new LineEdit { Text = RelayServerAddress.Default, PlaceholderText = RelayServerAddress.Default, CustomMinimumSize = new Vector2(420, 36), MaxLength = 255,
            TooltipText = "L'adresse du serveur de parties en ligne : celui du jeu par défaut, ou un autre donné par celui qui l'héberge." };
        col.AddChild(Row("Serveur", _server, 420));
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 14);
        col.AddChild(buttons);
        var create = BigButton("En ligne : créer une partie");
        create.Pressed += () => { if (OnlineServer() is { } s) OpenHost(null, 0, s); };
        buttons.AddChild(create);
        var browse = BigButton("En ligne : rejoindre une partie");
        browse.Pressed += () => { if (OnlineServer() != null) { SaveConfig(); Show(Page.Online); } };
        buttons.AddChild(browse);
        return col;
    }

    /// <summary>The server typed on the choice page; null (and the reason shown) when it is not a valid address.</summary>
    private RelayServerAddress? OnlineServer()
    {
        if (RelayServerAddress.TryParse(_server.Text, out var address)) return address;
        _choiceMessage.Text = _server.Text.Trim().Length == 0
            ? "Saisissez d'abord l'adresse du serveur en ligne."
            : "Adresse de serveur invalide : écrivez par exemple kardashev.exemple.fr.";
        return null;
    }

    private Control OnlinePage()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        col.AddChild(UiTheme.Label("Parties en ligne", 22, UiTheme.Text, true));
        col.AddChild(new Update.UpdateBanner { Name = "UpdateBanner", Online = true });
        _onlineServer = UiTheme.Label("", 14, UiTheme.TextDim);
        col.AddChild(_onlineServer);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(1060, 300), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _rooms = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rooms.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_rooms);
        col.AddChild(scroll);
        _onlineStatus = UiTheme.Label("", 15, UiTheme.Text);
        _onlineStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _onlineStatus.CustomMinimumSize = new Vector2(1060, 0);
        col.AddChild(_onlineStatus);
        _onlineHostInfo = UiTheme.Label("", 14, UiTheme.TextDim);
        _onlineHostInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _onlineHostInfo.CustomMinimumSize = new Vector2(1060, 0);
        col.AddChild(_onlineHostInfo);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 12);
        col.AddChild(buttons);
        var back = new Button { Text = "Retour", CustomMinimumSize = new Vector2(160, 46) };
        back.Pressed += () => { Close(); _onlineStatus.Text = ""; _onlineHostInfo.Text = ""; Show(Page.Choice); };
        buttons.AddChild(back);
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var create = BigButton("Créer une partie");
        create.CustomMinimumSize = new Vector2(280, 46);
        create.Pressed += () => { if (OnlineServer() is { } s) OpenHost(null, 0, s); };
        buttons.AddChild(create);
        return col;
    }

    private void OpenOnline()
    {
        _roomsKey = "";
        _refreshIn = 0;
        _listError = null;
        _onlineServer.Text = RelayServerAddress.TryParse(_server.Text, out var s) ? $"Serveur : {s.Http.Host}. La liste se met à jour toute seule." : "";
        RebuildRooms([]);
    }

    private void ProcessOnline(double delta)
    {
        PollListing(delta);
        if (_joining == null) return;
        _joining.Poll();
        _onlineStatus.Text = _joining.Status;
        _onlineStatus.AddThemeColorOverride("font_color", _joining.Error != null ? UiTheme.Warning : UiTheme.Text);
        _onlineHostInfo.Text = _joining.HostInfo ?? "";
        if (_joining.Launch is { } launch)
        {
            _joining = null;
            StartNet?.Invoke(launch, []);
        }
        else if (_joining.Error != null)
        {
            _joining.Dispose();
            _joining = null;
        }
    }

    private void PollListing(double delta)
    {
        if (!RelayServerAddress.TryParse(_server.Text, out var server)) return;
        if (_listing is { IsCompleted: true } done)
        {
            _listing = null;
            if (done.IsCompletedSuccessfully)
            {
                _listError = null;
                RebuildRooms(done.Result);
                if (_autoJoinFirst && _joining == null && done.Result.FirstOrDefault(r => r.Identity.Mismatch(Identity) == null) is { } first)
                {
                    _autoJoinFirst = false;
                    JoinRoom(first);
                }
            }
            else
            {
                _listError = done.Exception?.InnerException switch
                {
                    HttpRequestException { StatusCode: null } or TaskCanceledException => $"Serveur {server.Http.Host} injoignable : vérifiez son adresse et la connexion à Internet.",
                    { } e => e.Message,
                    null => "Liste indisponible.",
                };
                RebuildRooms([]);
            }
        }
        if (_listing != null || (_refreshIn -= delta) > 0) return;
        _refreshIn = RefreshSeconds;
        _listing = server.ListRoomsAsync();
    }

    private void RebuildRooms(RoomInfo[] rooms)
    {
        string key = string.Join("|", rooms.Select(r => $"{r.Id}/{r.HostName}/{r.Taken}/{r.Capacity}/{r.Mode}/{r.Map}/{r.MaxAge}")) + _listError;
        if (key == _roomsKey && _rooms.GetChildCount() > 0) return;
        _roomsKey = key;
        foreach (var c in _rooms.GetChildren()) { _rooms.RemoveChild(c); c.QueueFree(); }
        if (_listError != null) _rooms.AddChild(Wrapped(_listError, UiTheme.Warning));
        // The games this version can join first; the others stay visible, greyed, with the reason.
        foreach (var room in rooms.OrderBy(r => r.Identity.Mismatch(Identity) != null)) _rooms.AddChild(RoomButton(room));
        if (rooms.Length == 0 && _listError == null)
            _rooms.AddChild(Wrapped("Aucune partie en attente pour l'instant. Créez-en une : elle apparaîtra ici chez les autres joueurs.", UiTheme.TextDim));
    }

    /// <summary>One open game: a button to join it, greyed with the reason under it when it is another version of the game.</summary>
    private Control RoomButton(RoomInfo room)
    {
        // Worded from the listed game's host: "hôte <its version>, vous <ours>".
        string? mismatch = room.Identity.Mismatch(Identity);
        int free = Math.Max(0, room.Capacity - room.Taken);
        var b = new Button
        {
            Text = $"{room.HostName}  -  {room.Taken} joueur(s), {free} place(s) libre(s)  -  {ModeName(room.Mode)}  -  {MapName(room.Map)}  -  âge {room.MaxAge} au plus  -  version {ShortBuild(room.SimBuild)}",
            CustomMinimumSize = new Vector2(0, 44), Alignment = HorizontalAlignment.Left, Disabled = mismatch != null,
            TooltipText = mismatch ?? "Rejoindre cette partie", ClipText = true,
        };
        b.Pressed += () => JoinRoom(room);
        if (mismatch == null) return b;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);
        box.AddChild(b);
        box.AddChild(Wrapped("Impossible de la rejoindre : " + mismatch, UiTheme.Warning));
        return box;
    }

    private void JoinRoom(RoomInfo room)
    {
        if (!RelayServerAddress.TryParse(_server.Text, out var server)) return;
        _joining?.Dispose();
        _onlineHostInfo.Text = "";
        _joining = new JoinRunner(new OnlineRoute(server, room.Id), PlayerName, _content, null, room.HostName);
        SaveConfig();
    }

    /// <summary>--online-join: a given room, or the first open game of this version once the list arrives.</summary>
    private void AutoJoinOnline(string room)
    {
        if (room.Length > 0)
        {
            if (RelayServerAddress.TryParse(_server.Text, out var server))
                _joining = new JoinRunner(new OnlineRoute(server, room), PlayerName, _content);
            return;
        }
        _autoJoinFirst = true;
    }

    private bool _autoJoinFirst;

    /// <summary>--online-host with --nettest: the file where the room id is written once open, for the test's guests.</summary>
    public string? RoomIdFile { get; init; }
    private bool _roomIdWritten;

    private void WriteRoomId(HostLobbyRunner hosting)
    {
        if (RoomIdFile == null || _roomIdWritten || hosting.RoomId is not { } id) return;
        _roomIdWritten = true;
        System.IO.File.WriteAllText(RoomIdFile, id + "\n");
    }

    private static string ModeName(RoomMode mode) => mode switch
    {
        RoomMode.TogetherVsAi => "ensemble contre l'IA",
        RoomMode.Teams => "équipes",
        _ => "chacun pour soi",
    };

    private static string MapName(string key) =>
        key == MapPicker.RandomKey ? MapTypeNames.RandomName.ToLowerInvariant()
        : MapTypeNames.All.FirstOrDefault(t => t.Type.ToString().Equals(key, StringComparison.OrdinalIgnoreCase)).Name?.ToLowerInvariant() ?? key;

    /// <summary>The version as the list shows it: the release's tag ("v2026.12.11-1a3594f"), bounded for a list line.</summary>
    private static string ShortBuild(string build) => build.Length > 32 ? build[..32] : build;
}
