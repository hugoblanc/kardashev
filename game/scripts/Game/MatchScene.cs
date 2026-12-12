using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>One seat of the match: its nation and team, and the AI level when a bot plays it (null = the local human).</summary>
public sealed record SeatOptions(string Nation, int Team, BotLevel? Bot);

public sealed record MatchOptions
{
    public ulong Seed { get; init; } = 1;
    /// <summary>Seat 0 is the local player (<see cref="MatchScene.LocalPlayer"/>); the others are bots.</summary>
    public IReadOnlyList<SeatOptions> Seats { get; init; } = [new("usa", 0, null), new("china", 1, BotLevel.Easy)];
    public int MapSize { get; init; } = MapSizes.Small;
    public MapType MapType { get; init; } = MapType.Continent;
    /// <summary>The menu's "Aléatoire" drew <see cref="MapType"/>: the briefing and the start of the match say which one.</summary>
    public bool MapTypeDrawn { get; init; }
    public ResourceLevel StartingResources { get; init; } = ResourceLevel.Standard;
    public bool PlanetaryVictory { get; init; } = true;
    /// <summary>Last age of the match (--max-age, menu "Âge maximal"), see MatchSetup.MaxAge.</summary>
    public int MaxAge { get; init; } = MatchSetup.FirstAge;
    /// <summary>A bot also plays the human's side (screenshots, demos).</summary>
    public bool Autoplay { get; init; }
    public double Speed { get; init; } = 1.0;
    public bool RevealMap { get; init; }
    /// <summary>Lets the camera follow the action by itself.</summary>
    public bool Director { get; init; }
    /// <summary>Test hook: every opponent resigns at this game second (checks the end screen). Negative = never.</summary>
    public double FoeResignsAt { get; init; } = -1;
    /// <summary>Ethical stance of the bots: the one playing the human's side (autoplay), then every other bot.</summary>
    public BotProfile HumanBotProfile { get; init; } = BotProfile.Balanced;
    public BotProfile FoeProfile { get; init; } = BotProfile.Balanced;
    /// <summary>Test hook (--rich, --selftest): every player starts with <see cref="RichStock"/> of each resource. Not in the menu.</summary>
    public bool Rich { get; init; }

    public const int RichStock = 20000;
    /// <summary>The age 2 stocks too: the returns to a lost map cost advanced materials, orbital mass and helium-3.</summary>
    public static Cost RichCost => new(RichStock, RichStock, RichStock, RichStock, RichStock, RichStock, RichStock);
    /// <summary>Test hook (--selftest): no AI on the other seats, the test drives them with plain commands.</summary>
    public bool PassiveFoe { get; init; }
    /// <summary>Test hook (--rulescheck): the content gets the test units of the civilisations' generic rules (RulesCheck.AddProbes).</summary>
    public bool RulesProbes { get; init; }
    /// <summary>Test hook (--selftest): the real start, with the simulation's Sandbox helpers allowed (Simulation.CreateBench).</summary>
    public bool Bench { get; init; }
    /// <summary>Starting point (--scenario), see Kardashev.Sim.Scenarios.ScenarioCatalog.</summary>
    public string Scenario { get; init; } = Kardashev.Sim.Scenarios.ScenarioCatalog.Default;
    /// <summary>Map shown first (--theatre), see <see cref="CreateSimulation"/>; null = the Earth.</summary>
    public string? Theatre { get; init; }
    /// <summary>The player this machine controls: 0 in solo, the player of this machine's seat in a network match.</summary>
    public int LocalPlayer { get; init; }
    /// <summary>A network match: the lobby's result and how to reach the host again. Null in solo.</summary>
    public Network.NetLaunch? Net { get; init; }
    /// <summary>A match watched, not played (menu "Regarder une partie", --watch): every seat is an AI, seat 0's level included. Null otherwise.</summary>
    public Watch.WatchSettings? Watch { get; init; }

    public MatchSetup ToSetup() => new()
    {
        Seed = Seed, MapSize = MapSize, MapType = MapType, StartingResources = StartingResources, PlanetaryVictory = PlanetaryVictory, MaxAge = MaxAge, Scenario = Scenario,
        Players = Seats.Select(s => new PlayerSetup(s.Nation, s.Team, s.Bot is { } level ? Kardashev.Bots.BotLevels.GatherBonusPercent(level) : 0)).ToList(),
    };
}

/// <summary>A match this client cannot show (<see cref="TheatreViews.Unshowable"/>); its message is worded for the player.</summary>
public sealed class UnshowableMatchException(string message) : System.InvalidOperationException(message);

/// <summary>One match on screen: scene setup, the fixed-step driver, the view, the input and the HUD.</summary>
public sealed partial class MatchScene : Node3D
{
    /// <summary>
    /// The player of this machine (<see cref="MatchOptions.LocalPlayer"/>), set by <see cref="Setup"/>. Static because
    /// a single match lives at a time and many views read it; 0 in solo, any player in a network match.
    /// </summary>
    public static int LocalPlayer { get; private set; }

    public event Action? Exit;
    public MatchDriver Driver { get; private set; } = null!;
    public RtsCamera Camera { get; private set; } = null!;

    private MatchOptions _options = null!;
    private Simulation _sim = null!;
    private TheatreViews _views = null!;
    private Hud _hud = null!;
    private double _directorTimer;
    private Vector3 _directorTarget;
    private bool _foeResigned;
    private MatchStats _stats = null!;
    private CanvasLayer _ui = null!;
    private Audio.MatchAudio _audio = null!;

    /// <param name="save">A saved match to resume (F9, --load): its commands are replayed up to the saved tick.</param>
    public void Setup(MatchOptions options, Kardashev.Net.Replays.SaveGame? save = null)
    {
        _options = options;
        LocalPlayer = options.LocalPlayer;
        var content = options.Rich ? GameContent.CreateDefault(MatchOptions.RichCost) : GameContent.CreateDefault();
        if (options.RulesProbes) RulesCheck.AddProbes(content);
        var setup = options.Net?.Lobby.Match.Setup ?? save?.Replay.Setup ?? options.ToSetup();
        if (TheatreViews.Unshowable(content, setup) is { } why) throw new UnshowableMatchException(why);
        if (options.Net is { } net) { SetupNet(options, net, content); return; }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _sim = save?.Begin(content) ?? CreateSimulation(options, content);
        _beginTime = save != null ? clock.Elapsed : TimeSpan.Zero;
        Driver = new MatchDriver(_sim, new LocalCommandChannel()) { Speed = options.Speed };
        for (int p = 0; p < options.Seats.Count; p++)
            if (p != LocalPlayer && !options.PassiveFoe)
                Driver.AddBot(BotFactory.CreateBot(options.Seats[p].Bot ?? BotLevel.Easy, p, options.FoeProfile, options.Seed));
        if (options.Autoplay) Driver.AddBot(BotFactory.CreateBot(options.Seats[LocalPlayer].Bot ?? BotLevel.Normal, LocalPlayer, options.HumanBotProfile, options.Seed));
        _stats = new MatchStats(_sim, Driver);
        Palette.AssignSeatColors(_sim.Players.Select(p => p.Team).ToList(), LocalPlayer);
        StartRecording(content, save);
    }

    public override void _Ready()
    {
        SceneLighting.AddTo(this);

        _views = new TheatreViews { Name = "Views" };
        AddChild(_views);
        _views.Init(_sim, Driver, LocalPlayer, _options.RevealMap, IsSpaceTheatre, StartTheatre());

        Camera = new RtsCamera { Name = "Camera" };
        AddChild(Camera);
        Camera.RestoreView(StartView(_views.Current));
        Camera.EdgeScroll = !_options.Autoplay;
        Camera.ScrollSpeed = Settings.GameSettings.CameraSpeedFactor;
        _directorTarget = Camera.Focus;

        var input = PlayerInput = new PlayerInput { Name = "Input" };
        AddChild(input);
        input.Init(_sim, Driver, _views, Camera, LocalPlayer);

        var icons = new IconFactory { Name = "Icons" };
        AddChild(icons);

        var layer = _ui = new CanvasLayer { Name = "Ui" };
        AddChild(layer);
        _hud = new Hud { Name = "Hud" };
        layer.AddChild(_hud);
        _hud.Init(_sim, Driver, input, _views, Camera, icons, LocalPlayer);
        _hud.FreezeMatch = Freeze;
        _hud.BriefingOptions = _options;

        _audio = new Audio.MatchAudio { Name = "Audio" };
        AddChild(_audio);
        _audio.Init(_sim, Driver, _views, Camera, LocalPlayer);
        AddChild(new QuickSave(this) { Name = "QuickSave" });
        ReadyTheatres();
        ReadyNet();
        ReadyWatch();
    }

    public override void _Process(double delta)
    {
        if (_options.FoeResignsAt >= 0 && !_foeResigned && _sim.Tick >= _options.FoeResignsAt * Simulation.TicksPerSecond)
        {
            _foeResigned = true;
            foreach (var p in _sim.Players)
                if (_sim.AreEnemies(LocalPlayer, p.Index)) Driver.Submit(Kardashev.Sim.Commands.Command.Resign(p.Index));
        }
        Driver.Advance(delta);
        AnnounceDrawnMap();
        _stats.Observe(Driver.PendingEvents);
        if (_sim.IsOver && EndScreen == null) ShowEndScreen();
        if (Driver.PendingEvents.Count > 0)
        {
            _audio.HandleEvents(Driver.PendingEvents);
            _views.HandleEvents(Driver.PendingEvents);
            _hud.HandleEvents(Driver.PendingEvents);
            _watch?.HandleEvents(Driver.PendingEvents);
            Driver.PendingEvents.Clear();
        }
        if (_options.Director) Direct(delta);
        ProcessTheatres(delta);
    }

    private void ShowEndScreen()
    {
        EndScreen = new EndScreen(_sim, _stats, LocalPlayer, _views, Camera) { Name = "EndScreen", Spectator = _options.Watch != null };
        EndScreen.BackToMenu += () => Exit?.Invoke();
        _ui.AddChild(EndScreen);
        ArchiveReplay();
        // The director would keep dragging the camera back to the base while the player looks at the map.
        _options = _options with { Director = false };
    }

    /// <summary>Autoplay camera: frames the latest fight involving the local player, else the base.</summary>
    private void Direct(double delta)
    {
        _directorTimer -= delta;
        if (_directorTimer <= 0)
        {
            _directorTimer = 1.5;
            if (FightFocus() is { } fight) _directorTarget = fight;
            else if (_sim.Entities.FirstOrDefault(e => e.Owner == LocalPlayer && _views.Shows(e) && e.Kind == EntityKind.Building && _sim.BuildingDef(e).IsHeadquarters) is { } hq)
                _directorTarget = SimBridge.ToWorld(hq.Position) + new Vector3(2, 0, 1);
        }
        Camera.LookAtPoint(Camera.Focus.Lerp(_directorTarget, 1f - Mathf.Exp(-(float)delta * 2.5f)));
    }

    /// <summary>Captures that frame the camera themselves: the autoplay director stops dragging it to the fights.</summary>
    public void StopDirector() => _options = _options with { Director = false };

    /// <summary>For screenshots: jump straight to the current fight. False when nobody is fighting.</summary>
    public bool SnapDirector()
    {
        if (FightFocus() is not { } fight) return false;
        Camera.LookAtPoint(fight);
        _directorTarget = fight;
        _directorTimer = 3;
        return true;
    }

    /// <summary>Centre of the biggest group of units that fired in the last two seconds, among those the player can see.</summary>
    private Vector3? FightFocus()
    {
        var shooters = _sim.Entities
            .Where(e => e.Alive && e.Kind == EntityKind.Unit && _sim.Tick - e.LastAttackTick < 2 * Simulation.TicksPerSecond && World.Fog.CanSee(e))
            .Select(e => SimBridge.ToWorld(e.Position)).ToList();
        if (shooters.Count == 0) return null;
        var best = shooters.OrderByDescending(p => shooters.Count(q => q.DistanceSquaredTo(p) < 64f)).First();
        var group = shooters.Where(q => q.DistanceSquaredTo(best) < 64f).ToList();
        return group.Aggregate(Vector3.Zero, (acc, q) => acc + q) / group.Count;
    }

    public Simulation Sim => _sim;
    public PlayerInput PlayerInput { get; private set; } = null!;
    /// <summary>The view of the map shown.</summary>
    public WorldView World => _views.View;
    public TheatreViews Views => _views;
    public Hud Hud => _hud;
    public MatchStats Stats => _stats;
    public Audio.MatchAudio Sound => _audio;
    public EndScreen? EndScreen { get; private set; }
}
