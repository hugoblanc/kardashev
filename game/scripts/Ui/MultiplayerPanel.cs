using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Network;
using Kardashev.Net;
using Kardashev.Net.Discovery;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Ui;

/// <summary>
/// "Multijoueur": host a game (address to give, players connected, the host's settings, launch) or join one
/// (games found on the local network, or an address typed by hand). Also resumes the host's saved network match
/// and takes a guest back into a running one.
/// </summary>
public sealed partial class MultiplayerPanel : PanelContainer
{
    public enum Page { Choice, Host, Join, Online }

    /// <summary>The match starts: its launch, and each player's AI level (null for the humans).</summary>
    public event Action<NetLaunch, IReadOnlyList<BotLevel?>>? StartNet;
    public event Action? Back;

    /// <summary>--host: these settings, launched as soon as this many guests are there; with a save, that match resumed once its players are back.</summary>
    public (NetHostSettings Settings, int Guests, int Port, SaveGame? Resume)? AutoHost { get; init; }
    /// <summary>--join: connects to this address at once, taking a saved seat back when the target has one.</summary>
    public NetJoinTarget? AutoJoin { get; init; }
    /// <summary>--menu heberger|rejoindre: page opened first (captures).</summary>
    public Page FirstPage { get; init; } = Page.Choice;
    /// <summary>--name: the name shown to the others, instead of the remembered one.</summary>
    public string? InitialName { get; init; }
    /// <summary>False in test runs: neither reads nor writes the player's name and last address.</summary>
    public bool Remember { get; init; } = true;

    private const string ConfigPath = "user://reseau.cfg";
    private static readonly (BotLevel Level, string Name)[] Levels = BotLevels.Skirmish.Select(l => (l, BotLevels.Name(l))).ToArray();
    private static readonly (int Size, string Name)[] Sizes = [(MapSizes.Small, "Petite"), (MapSizes.Medium, "Moyenne"), (MapSizes.Large, "Grande"), (MapSizes.Huge, "Très grande")];
    private static readonly (ResourceLevel Level, string Name)[] Stocks = [(ResourceLevel.Low, "Réduites"), (ResourceLevel.Standard, "Standard"), (ResourceLevel.High, "Abondantes")];

    private readonly GameContent _content = GameContent.CreateDefault();
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private Control _choice = null!, _host = null!, _join = null!;
    private LineEdit _name = null!, _address = null!;
    private Label _choiceMessage = null!;
    private Button _resumeHost = null!, _rejoin = null!;

    private HostLobbyRunner? _hosting;
    private Label _hostAddressTitle = null!, _hostAddress = null!, _hostOther = null!, _hostProblem = null!, _hostTitle = null!;
    private VBoxContainer _hostPlayers = null!;
    private Control _hostSettings = null!;
    private Button _launch = null!;
    private OptionButton _mode = null!, _bots = null!, _level = null!, _nation = null!, _size = null!, _stock = null!, _age = null!, _start = null!;
    private SeedField _seed = null!;
    private MapPicker _map = null!;
    private Control _hostMap = null!;
    /// <summary>The players list of the host page as last drawn: guests, seats and nations.</summary>
    private string? _shownPlayers;

    private LanBrowser? _browser;
    private JoinRunner? _joining;
    private VBoxContainer _found = null!;
    private Label _joinStatus = null!, _hostInfo = null!;
    private string? _foundKey;

    public Page Current { get; private set; } = Page.Choice;
    /// <summary>The host page's map type picker (captures, client checks).</summary>
    public MapPicker Map => _map;

    public override void _Ready()
    {
        Theme = MenuStyle.Theme;
        CustomMinimumSize = new Vector2(1180, 0);
        var stack = new VBoxContainer();
        AddChild(stack);
        stack.AddChild(_choice = ChoicePage());
        stack.AddChild(_host = HostPage());
        stack.AddChild(_join = JoinPage());
        stack.AddChild(_online = OnlinePage());
        LoadConfig();
        if (InitialNation != null) SetGuestNation(InitialNation);
        if (InitialName != null) _name.Text = Kardashev.Net.Protocol.MessageLimits.TrimText(InitialName, Kardashev.Net.Protocol.MessageLimits.MaxNameLength);
        if (InitialServer != null) _server.Text = InitialServer;
        Show(Page.Choice);
        if (AutoHost is { } auto && AutoOnlineHost) { if (OnlineServer() is { } server) OpenHost(auto.Resume, 0, server); }
        else if (AutoHost is { } lan) OpenHost(lan.Resume, lan.Port);
        else if (AutoOnlineJoin is { } room) { Show(Page.Online); AutoJoinOnline(room); }
        // --menu heberger --server URL: the online version of the page, for captures.
        else if (FirstPage == Page.Host) OpenHost(null, LanDiscovery.DefaultGamePort, InitialServer != null && Kardashev.Net.Relay.RelayServerAddress.TryParse(InitialServer, out var s) ? s : null);
        else if (FirstPage == Page.Join) Show(Page.Join);
        else if (FirstPage == Page.Online) Show(Page.Online);
        else if (AutoJoin is { } target) { Show(target.Route is OnlineRoute ? Page.Online : Page.Join); ConnectRoute(target.Route, target.Rejoin, null); }
    }

    public override void _ExitTree() => Close();

    /// <summary>Hosting or joining a game: leaving the page would drop it.</summary>
    public bool Busy => _hosting != null || _joining != null;

    public void Show(Page page)
    {
        Current = page;
        _choice.Visible = page == Page.Choice;
        _host.Visible = page == Page.Host;
        _join.Visible = page == Page.Join;
        _online.Visible = page == Page.Online;
        if (page == Page.Choice) RefreshSaves();
        if (page == Page.Online) OpenOnline();
        if (page == Page.Join && _browser == null) _browser = new LanBrowser();
        if (IsInsideTree()) MenuStyle.FocusFirst(page switch { Page.Host => _host, Page.Join => _join, Page.Online => _online, _ => _choice });
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (Current == Page.Host && _hosting != null) ProcessHost();
        if (Current == Page.Join) ProcessJoin();
        if (Current == Page.Online) ProcessOnline(delta);
    }

    /// <summary>Stops hosting or joining (Retour, leaving the menu).</summary>
    private void Close()
    {
        _hosting?.Dispose();
        _hosting = null;
        _joining?.Dispose();
        _joining = null;
        _browser?.Dispose();
        _browser = null;
        _autoJoinFirst = false;
    }

    private string PlayerName => _name.Text.Trim() is { Length: > 0 } n ? n : "Joueur";

    // Choice --------------------------------------------------------------------------------------

    private Control ChoicePage()
    {
        var col = MenuStyle.Column(20);
        var head = MenuStyle.Bar(24);
        col.AddChild(head);
        var title = MenuStyle.Title("Multijoueur");
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        _name = new LineEdit { MaxLength = Kardashev.Net.Protocol.MessageLimits.MaxNameLength, PlaceholderText = "Joueur", CustomMinimumSize = new Vector2(300, 44),
            TooltipText = "Le nom que verront les autres joueurs. Rien d'autre n'est envoyé sur le réseau." };
        var name = Row("Votre nom", _name, 300);
        name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(name);
        col.AddChild(new Update.UpdateBanner { Name = "UpdateBanner", Online = true });

        // Two ways to play together, side by side: the same two actions in each.
        var ways = MenuStyle.Bar(20);
        col.AddChild(ways);
        var (lan, lanCol) = Card("Réseau local",
            "Deux ordinateurs sur le même réseau : même wifi, partage de connexion d'un téléphone, ou Tailscale. " +
            "L'un héberge, l'autre rejoint. Les deux doivent avoir exactement la même version du jeu.");
        ways.AddChild(lan);
        var host = BigButton("Héberger une partie");
        host.Pressed += () => OpenHost(null, LanDiscovery.DefaultGamePort);
        var join = new Button { Text = "Rejoindre une partie", CustomMinimumSize = new Vector2(0, 52), TooltipText = "Une partie hébergée sur ce réseau, ou à une adresse donnée" };
        join.Pressed += () => { SaveConfig(); Show(Page.Join); };
        lanCol.AddChild(Actions(host, join));
        ways.AddChild(OnlineChoice());

        _resumeHost = new Button { CustomMinimumSize = new Vector2(0, 44), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _resumeHost.Pressed += ResumeHosting;
        col.AddChild(_resumeHost);
        _rejoin = new Button { CustomMinimumSize = new Vector2(0, 44), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _rejoin.Pressed += RejoinSaved;
        col.AddChild(_rejoin);
        _choiceMessage = MenuStyle.Paragraph("", 15, MenuStyle.Warning);
        col.AddChild(_choiceMessage);
        var back = MenuStyle.Back();
        back.Name = "Back";
        back.Pressed += () => { SaveConfig(); Back?.Invoke(); };
        col.AddChild(MenuStyle.Footer(back, null));
        return col;
    }

    private void RefreshSaves()
    {
        var host = TryLoad(NetSaves.HostPath);
        _resumeHost.Visible = host != null && NetSaves.HostMatch(host) != null;
        if (_resumeHost.Visible) _resumeHost.Text = $"Reprendre la partie réseau sauvegardée ({Clock(host!.Replay.FinalTick)})";
        var guest = TryLoad(NetSaves.GuestPath);
        var rejoin = guest != null ? NetSaves.Rejoin(guest) : null;
        _rejoin.Visible = rejoin != null;
        if (rejoin is { } r) _rejoin.Text = $"Revenir dans la partie en cours ({(r.Route is OnlineRoute o ? $"en ligne sur {o.Server.Http.Host}" : $"hôte {r.Route.Describe()}")})";
    }

    private static SaveGame? TryLoad(string path)
    {
        if (!File.Exists(path)) return null;
        try { return SaveGame.Load(path); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    private void ResumeHosting()
    {
        var save = TryLoad(NetSaves.HostPath);
        if (save == null) { _choiceMessage.Text = "La sauvegarde réseau est illisible."; return; }
        if (ContentFingerprint.Compute(_content) != save.Replay.ContentFingerprint) { _choiceMessage.Text = "La sauvegarde réseau vient d'une autre version du jeu."; return; }
        // An online game is resumed online, in its own room: its guests come back without typing anything.
        if (NetSaves.HostRoom(save) is { } room) OpenHost(save, 0, room.Server);
        else OpenHost(save, LanDiscovery.DefaultGamePort);
    }

    private void RejoinSaved()
    {
        var save = TryLoad(NetSaves.GuestPath);
        if (save == null || NetSaves.Rejoin(save) is not { } r) { _choiceMessage.Text = "Aucune partie en cours à rejoindre."; return; }
        SaveConfig();
        Show(r.Route is OnlineRoute ? Page.Online : Page.Join);
        ConnectRoute(r.Route, (r.Seat, r.Token), null);
    }

    // Host ----------------------------------------------------------------------------------------

    private Control HostPage()
    {
        var col = MenuStyle.Column(20);
        col.AddChild(_hostTitle = MenuStyle.Title("Héberger une partie"));
        var columns = MenuStyle.Bar(26);
        col.AddChild(columns);

        var left = MenuStyle.Column(10, 380);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(left);
        left.AddChild(_hostAddressTitle = MenuStyle.Text("Adresse à donner à votre ami", 15, MenuStyle.Soft, MenuStyle.StrongFont));
        _hostAddress = MenuStyle.Text("", 40, MenuStyle.Cyan, MenuStyle.HeadingFont);
        left.AddChild(_hostAddress);
        _hostOther = MenuStyle.Paragraph("", 15, MenuStyle.Soft, 380);
        left.AddChild(_hostOther);
        left.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
        left.AddChild(MenuStyle.Heading("Joueurs connectés"));
        _hostPlayers = MenuStyle.Column(6);
        left.AddChild(_hostPlayers);

        // The map type in a column of its own, hidden with the other settings when resuming a saved match.
        _hostMap = MenuStyle.Column(12, MapPicker.PictureSize.X + 20);
        _hostMap.AddChild(MenuStyle.Heading("Carte"));
        _hostMap.AddChild(_map = new MapPicker());
        columns.AddChild(new VSeparator());
        columns.AddChild(_hostMap);

        columns.AddChild(new VSeparator());
        _hostSettings = HostSettingsColumn();
        columns.AddChild(_hostSettings);

        var footer = MenuStyle.Bar(24);
        col.AddChild(footer);
        var back = MenuStyle.Back();
        back.Name = "Back";
        back.Pressed += () => { Close(); Show(Page.Choice); };
        footer.AddChild(back);
        _hostProblem = MenuStyle.Text("", 15, MenuStyle.Warning, MenuStyle.StrongFont);
        _hostProblem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hostProblem.HorizontalAlignment = HorizontalAlignment.Right;
        _hostProblem.VerticalAlignment = VerticalAlignment.Center;
        _hostProblem.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(_hostProblem);
        _launch = BigButton("Lancer la partie");
        _launch.CustomMinimumSize = new Vector2(300, 56);
        _launch.Pressed += () =>
        {
            // As in the solo menu: each match its own map, unless the host typed a seed.
            _seed.Redraw();
            Launch();
        };
        footer.AddChild(_launch);
        return col;
    }

    private Control HostSettingsColumn()
    {
        var col = MenuStyle.Column(10, 400);
        col.AddChild(MenuStyle.Heading("Réglages de la partie"));
        _mode = Choice(["Chacun pour soi", "Ensemble contre l'IA"], 0);
        _mode.TooltipText = "Chacun pour soi : chaque joueur et chaque IA joue seul. Ensemble : les joueurs humains forment une équipe contre les IA.";
        col.AddChild(Row("Mode", _mode));
        _bots = Choice(["Aucune", "1", "2", "3"], 0);
        col.AddChild(Row("IA", _bots));
        _level = LevelTooltips.Describe(Choice(Levels.Select(l => l.Name), Array.FindIndex(Levels, l => l.Level == BotLevel.Easy)), BotLevels.Skirmish);
        col.AddChild(Row("Niveau des IA", _level));
        _nation = NationCatalog.Describe(Choice(NationCatalog.All.Select(n => n.Name), 0), "Votre pays. Chaque invité choisit le sien ; ceux qui le laissent à votre choix reçoivent les pays libres qui suivent le vôtre dans la liste.");
        col.AddChild(Row("Votre pays", WithSheets(_nation, () => NationCatalog.All[_nation.Selected].Key, "Votre pays, l'hôte de la partie", key =>
        {
            _nation.Select(NationCatalog.All.ToList().FindIndex(n => n.Key == key));
        })));
        _size = Choice(Sizes.Select(s => $"{s.Name} ({s.Size} x {s.Size})"), 0);
        col.AddChild(Row("Taille", _size));
        col.AddChild(Row("Graine", _seed = new SeedField()));
        _stock = Choice(Stocks.Select(s => s.Name), 1);
        col.AddChild(Row("Ressources", _stock));
        _age = Choice(MatchSetupPanel.Ages.Take(MatchSetupPanel.ClientMaxAge), 0);
        _age.TooltipText = MatchSetupPanel.MaxAgeTip(1);
        // The « Âge de départ » of MatchSetupPanel (StartChoices), the age not offered yet greyed.
        _start = Choice(StartChoices.All.Select(StartChoices.Label), 0);
        StartChoices.Decorate(_start);
        _start.TooltipText = StartChoices.Tooltip(StartChoices.All[0]);
        // A start at a later age raises the last age rather than refusing the match.
        _start.ItemSelected += i =>
        {
            if (StartChoices.All[(int)i].MinAge > _age.Selected + 1) _age.Selected = StartChoices.All[(int)i].MinAge - 1;
            _age.TooltipText = MatchSetupPanel.MaxAgeTip(_age.Selected + 1);
            _start.TooltipText = StartChoices.Tooltip(StartChoices.All[(int)i]);
        };
        _age.ItemSelected += i =>
        {
            if (StartChoices.All[_start.Selected].MinAge > i + 1) _start.Selected = 0;
            _start.TooltipText = StartChoices.Tooltip(StartChoices.All[_start.Selected]);
            _age.TooltipText = MatchSetupPanel.MaxAgeTip((int)i + 1);
        };
        col.AddChild(Row("Âge de départ", _start));
        col.AddChild(Row("Âge maximal", _age));
        return col;
    }

    /// <summary>The settings as chosen on the host page.</summary>
    public NetHostSettings Settings => AutoHost?.Settings ?? new NetHostSettings
    {
        Together = _mode.Selected == 1,
        Bots = _bots.Selected,
        BotLevel = Levels[_level.Selected].Level,
        HostNation = NationCatalog.All[_nation.Selected].Key,
        Seed = _seed.Value,
        MapSize = Sizes[_size.Selected].Size,
        MapType = _map.Choice ?? MapType.Continent,
        RandomMap = _map.Choice == null,
        Resources = Stocks[_stock.Selected].Level,
        MaxAge = _age.Selected + 1,
        Scenario = StartChoices.All[_start.Selected].Key,
    };

    /// <param name="server">Online: the game is listed on this server instead of the local network.</param>
    private void OpenHost(SaveGame? resume, int port, Kardashev.Net.Relay.RelayServerAddress? server = null)
    {
        SaveConfig();
        Close();
        try { _hosting = server != null ? new HostLobbyRunner(PlayerName, _content, server, resume) : new HostLobbyRunner(PlayerName, _content, port, resume); }
        catch (Exception e) when (e is System.Net.Sockets.SocketException or ArgumentException)
        {
            _choiceMessage.Text = $"Impossible d'héberger : {e.Message}";
            Show(Page.Choice);
            return;
        }
        _hostTitle.Text = resume != null ? "Reprendre la partie réseau" : server != null ? "Créer une partie en ligne" : "Héberger une partie";
        _hostSettings.Visible = _hostMap.Visible = resume == null && AutoHost == null;
        _shownPlayers = null;
        _hostAddressTitle.Text = server != null ? "Partie en ligne sur le serveur" : "Adresse à donner à votre ami";
        if (server != null)
        {
            _hostAddress.Text = server.Http.Host;
            _hostOther.Text = _hosting.Status ?? "";
            Show(Page.Host);
            return;
        }
        var addresses = LanDiscovery.LocalAddresses();
        _hostAddress.Text = addresses.Count > 0 ? $"{addresses[0].Address}:{_hosting.Port}" : $"port {_hosting.Port}";
        _hostOther.Text = addresses.Count == 0
            ? "Aucun réseau détecté : connectez cet ordinateur au wifi."
            : (addresses.Count > 1 ? "Autres adresses de cet ordinateur : " + string.Join(", ", addresses.Skip(1).Take(3).Select(a => $"{a.Address}:{_hosting.Port} ({a.Interface})")) + "\n" : "") +
              "Votre ami voit aussi la partie dans « Rejoindre » s'il est sur le même réseau.";
        Show(Page.Host);
    }

    private void ProcessHost()
    {
        var hosting = _hosting!;
        var settings = Settings;
        hosting.Poll(settings);
        if (hosting.Status is { } online) _hostOther.Text = online;
        WriteRoomId(hosting);
        RebuildPlayers(hosting, settings);
        string? problem = hosting.Problem(settings);
        _hostProblem.Text = problem ?? (hosting.LastRejection is { } r ? $"Dernier refus : {r}" : "");
        // Waiting for the friend is the normal state, not an error.
        _hostProblem.AddThemeColorOverride("font_color", hosting.Guests.Count == 0 && problem != null ? MenuStyle.Soft : MenuStyle.Warning);
        _launch.Disabled = problem != null;
        if (problem == null && AutoHost is { } auto && hosting.Guests.Count >= auto.Guests) Launch();
    }

    /// <summary>The players connected, each with the nation it will play (a resumed match keeps its saved nations: none shown).</summary>
    private void RebuildPlayers(HostLobbyRunner hosting, NetHostSettings settings)
    {
        var guests = hosting.SeatedGuests.ToList();
        var nations = hosting.ResumeMatch == null
            ? settings.Build(guests.Select(g => g.Nation).ToList()).Match.Setup.Players.Select(p => $" - {NationCatalog.Name(p.Nation)}").ToList()
            : Enumerable.Repeat("", guests.Count + 1).ToList();
        string key = string.Join("|", guests.Select(g => $"{g.Seat}/{g.Name}")) + string.Concat(nations);
        if (key == _shownPlayers) return;
        _shownPlayers = key;
        foreach (var c in _hostPlayers.GetChildren()) { _hostPlayers.RemoveChild(c); c.QueueFree(); }
        _hostPlayers.AddChild(MenuStyle.Text($"Vous ({hosting.HostName}) - hôte{nations[0]}", 17, MenuStyle.Cyan, MenuStyle.HeadingFont));
        if (hosting.Server != null) _hostPlayers.AddChild(MenuStyle.Text($"{hosting.Guests.Count + 1} joueur(s) sur {(hosting.RequiredGuests ?? NetHostSettings.MaxGuests) + 1} au plus", 15, MenuStyle.Soft));
        for (int i = 0; i < guests.Count; i++)
        {
            var line = MenuStyle.Text($"{guests[i].Name}{nations[i + 1]} - connecté", 17, MenuStyle.Good, MenuStyle.StrongFont);
            line.TooltipText = guests[i].Nation == null && hosting.ResumeMatch == null ? "Ce joueur n'a pas choisi : il reçoit le premier pays libre après le vôtre dans la liste." : "";
            line.MouseFilter = MouseFilterEnum.Pass;
            line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _hostPlayers.AddChild(line);
        }
        if (hosting.Guests.Count == 0) _hostPlayers.AddChild(MenuStyle.Text("En attente d'un joueur…", 16, MenuStyle.Soft));
    }

    private void Launch()
    {
        if (_hosting == null) return;
        NetLaunch launch;
        List<BotLevel?> levels;
        try { launch = _hosting.Start(Settings, out levels); }
        catch (InvalidOperationException e) { _hostProblem.Text = e.Message; return; }
        _hosting.Dispose();
        _hosting = null;
        StartNet?.Invoke(launch, levels);
    }

    // Join ----------------------------------------------------------------------------------------

    private Control JoinPage()
    {
        var col = MenuStyle.Column(20);
        col.AddChild(MenuStyle.Title("Rejoindre une partie"));
        var columns = MenuStyle.Bar(26);
        col.AddChild(columns);

        var left = MenuStyle.Column(10);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(left);
        left.AddChild(MenuStyle.Heading("Parties trouvées sur ce réseau"));
        _found = MenuStyle.Column(8);
        left.AddChild(_found);

        columns.AddChild(new VSeparator());
        var right = MenuStyle.Column(12, 420);
        columns.AddChild(right);
        right.AddChild(MenuStyle.Heading("Ou saisir l'adresse de l'hôte"));
        _address = new LineEdit { PlaceholderText = "192.168.1.23:47800", CustomMinimumSize = new Vector2(0, 44), MaxLength = 255 };
        _address.TextSubmitted += t => Connect(t, null, null);
        right.AddChild(_address);
        var connect = BigButton("Se connecter");
        connect.CustomMinimumSize = new Vector2(0, 52);
        connect.Pressed += () => Connect(_address.Text, null, null);
        right.AddChild(GuestNationRow(fill: true));
        right.AddChild(connect);
        _joinStatus = MenuStyle.Paragraph("", 16, MenuStyle.Chalk, 420);
        right.AddChild(_joinStatus);
        _hostInfo = MenuStyle.Paragraph("", 15, MenuStyle.Soft, 420);
        right.AddChild(_hostInfo);

        var back = MenuStyle.Back();
        back.Name = "Back";
        back.Pressed += () => { Close(); _joinStatus.Text = ""; _hostInfo.Text = ""; Show(Page.Choice); };
        col.AddChild(MenuStyle.Footer(back, null));
        return col;
    }

    private void Connect(string address, (int Seat, ulong Token)? rejoin, string? hostName)
    {
        if (!Endpoints.TryParse(address, out var host, out int port))
        {
            _joinStatus.Text = "Adresse invalide : écrivez par exemple 192.168.1.23:47800.";
            return;
        }
        ConnectRoute(new TcpRoute(host, port), rejoin, hostName);
    }

    private void ConnectRoute(NetRoute route, (int Seat, ulong Token)? rejoin, string? hostName)
    {
        _joining?.Dispose();
        _hostInfo.Text = "";
        _joining = new JoinRunner(route, PlayerName, _content, rejoin, hostName, _guestNation);
        if (route is TcpRoute) _address.Text = _joining.Endpoint;
        SaveConfig();
    }

    private void ProcessJoin()
    {
        if (_browser != null) RefreshFound(_browser.Poll(_clock.ElapsedMilliseconds));
        if (_joining == null) return;
        _joining.Poll();
        _joinStatus.Text = _joining.Status;
        _joinStatus.AddThemeColorOverride("font_color", _joining.Error != null ? MenuStyle.Warning : MenuStyle.Chalk);
        _hostInfo.Text = _joining.HostInfo ?? "";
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

    private void RefreshFound(IReadOnlyList<LanGame> games)
    {
        string key = string.Join("|", games.Select(g => $"{g.Endpoint}/{g.Info.Name}/{g.Info.Players}/{g.Info.Started}")) + _browser?.Error;
        if (key == _foundKey) return;
        _foundKey = key;
        foreach (var c in _found.GetChildren()) { _found.RemoveChild(c); c.QueueFree(); }
        if (_browser?.Error is { } error) _found.AddChild(Wrapped(error, MenuStyle.Warning));
        foreach (var g in games)
        {
            bool compatible = g.Info.ProtocolVersion == Kardashev.Net.Protocol.MessageCodec.ProtocolVersion && g.Info.SimBuild == SimBuild.Current;
            var b = new Button
            {
                Text = $"{g.Info.Name} - {g.Endpoint} - {g.Info.Players} joueur(s)" + (compatible ? "" : " - version différente"),
                CustomMinimumSize = new Vector2(0, 48), Alignment = HorizontalAlignment.Left, Disabled = !compatible || g.Info.Started,
                TooltipText = compatible ? "Rejoindre cette partie" : "Cet hôte n'a pas la même version du jeu : la partie se désynchroniserait.",
            };
            var game = g;
            b.Pressed += () => Connect(game.Endpoint, null, game.Info.Name);
            _found.AddChild(b);
        }
        if (games.Count == 0)
            _found.AddChild(Wrapped("Aucune partie trouvée pour l'instant. L'hôte doit avoir ouvert « Héberger une partie ». " +
                "Si rien n'apparaît, le wifi isole peut-être les appareils : saisissez l'adresse affichée chez l'hôte.", MenuStyle.Soft));
    }

    // Helpers -------------------------------------------------------------------------------------

    private static Label Wrapped(string text, Color color)
    {
        return MenuStyle.Paragraph(text, 15, color, 560);
    }

    private static Button BigButton(string text)
    {
        return MenuStyle.Primary(new Button { Text = text, CustomMinimumSize = new Vector2(0, 52) }, 19);
    }

    private static Control Row(string label, Control field, int fieldWidth = 0)
    {
        var row = MenuStyle.Row(label, field, fieldWidth == 0 ? 130 : 100);
        if (fieldWidth > 0) field.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        return row;
    }

    private static OptionButton Choice(IEnumerable<string> items, int selected) => MenuStyle.Choice(items, selected);

    /// <summary>A group of the choice page: a heading, a few lines, then its actions (added by the caller).</summary>
    private static (Control Card, VBoxContainer Column) Card(string title, string text)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", MenuStyle.Card());
        var col = MenuStyle.Column(14);
        card.AddChild(col);
        col.AddChild(MenuStyle.Heading(title, 26));
        var intro = MenuStyle.Paragraph(text, 16, MenuStyle.Soft, 480);
        intro.SizeFlagsVertical = SizeFlags.ExpandFill;
        col.AddChild(intro);
        return (card, col);
    }

    /// <summary>The two actions of a card, sharing its width.</summary>
    private static Control Actions(Button first, Button second)
    {
        var row = MenuStyle.Bar(12);
        first.SizeFlagsHorizontal = second.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(first);
        row.AddChild(second);
        return row;
    }

    private static string Clock(int tick)
    {
        int s = tick / Simulation.TicksPerSecond;
        return $"{s / 60}:{s % 60:00}";
    }

    private void LoadConfig()
    {
        if (!Remember) return;
        var cfg = new ConfigFile();
        if (cfg.Load(ConfigPath) != Error.Ok) return;
        _name.Text = Kardashev.Net.Protocol.MessageLimits.TrimText(cfg.GetValue("reseau", "nom", "").AsString(), Kardashev.Net.Protocol.MessageLimits.MaxNameLength);
        _address.Text = cfg.GetValue("reseau", "adresse", "").AsString();
        SetGuestNation(cfg.GetValue("reseau", "pays", "").AsString() is { Length: > 0 } nation ? nation : null);
        // The first default address, never deployed, is replaced by the server's real one.
        if (cfg.GetValue("reseau", "serveur", "").AsString() is { Length: > 0 } server && server != "https://kardashev.hugoblanc.fr") _server.Text = server;
    }

    private void SaveConfig()
    {
        if (!Remember) return;
        var cfg = new ConfigFile();
        cfg.SetValue("reseau", "nom", _name.Text.Trim());
        cfg.SetValue("reseau", "adresse", _address.Text.Trim());
        cfg.SetValue("reseau", "serveur", _server.Text.Trim());
        cfg.SetValue("reseau", "pays", _guestNation ?? "");
        cfg.Save(ConfigPath);
    }
}
