using System;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

public sealed record MatchOptions
{
    public ulong Seed { get; init; } = 1;
    public string HumanNation { get; init; } = "usa";
    /// <summary>A bot also plays the human's side (screenshots, demos).</summary>
    public bool Autoplay { get; init; }
    public double Speed { get; init; } = 1.0;
    public bool RevealMap { get; init; }
    /// <summary>Lets the camera follow the action by itself.</summary>
    public bool Director { get; init; }
    /// <summary>Test hook: the AI resigns at this game second (checks the end screen). Negative = never.</summary>
    public double FoeResignsAt { get; init; } = -1;
}

/// <summary>One match on screen: scene setup, the fixed-step driver, the view, the input and the HUD.</summary>
public sealed partial class MatchScene : Node3D
{
    public const int LocalPlayer = 0;

    public event Action? Exit;
    public MatchDriver Driver { get; private set; } = null!;
    public RtsCamera Camera { get; private set; } = null!;

    private MatchOptions _options = null!;
    private Simulation _sim = null!;
    private WorldView _world = null!;
    private Hud _hud = null!;
    private double _directorTimer;
    private Vector3 _directorTarget;
    private bool _foeResigned;

    public void Setup(MatchOptions options)
    {
        _options = options;
        string foe = options.HumanNation == "usa" ? "china" : "usa";
        _sim = Simulation.Create(new MatchSetup
        {
            Seed = options.Seed,
            Players = [new PlayerSetup(options.HumanNation, 0), new PlayerSetup(foe, 1)],
        });
        Driver = new MatchDriver(_sim, new LocalCommandChannel()) { Speed = options.Speed };
        Driver.AddBot(new BasicBot(1));
        if (options.Autoplay) Driver.AddBot(new BasicBot(LocalPlayer));
    }

    public override void _Ready()
    {
        BuildEnvironment();

        _world = new WorldView { Name = "World" };
        AddChild(_world);
        _world.Init(_sim, Driver, LocalPlayer, _options.RevealMap);

        Camera = new RtsCamera { Name = "Camera", MapSize = new Vector2(_sim.Map.Width, _sim.Map.Height) };
        AddChild(Camera);
        var hq = _sim.Entities.First(e => e.Owner == LocalPlayer && e.Kind == EntityKind.Building);
        Camera.LookAtPoint(SimBridge.ToWorld(hq.Position) + new Vector3(3, 0, 4));
        Camera.SetZoom(24f);
        Camera.EdgeScroll = !_options.Autoplay;
        _directorTarget = Camera.Focus;

        var input = PlayerInput = new PlayerInput { Name = "Input" };
        AddChild(input);
        input.Init(_sim, Driver, _world, Camera, LocalPlayer);

        var icons = new IconFactory { Name = "Icons" };
        AddChild(icons);

        var layer = new CanvasLayer { Name = "Ui" };
        AddChild(layer);
        _hud = new Hud { Name = "Hud" };
        layer.AddChild(_hud);
        _hud.Init(_sim, Driver, input, _world, Camera, icons, LocalPlayer);
        _hud.BackToMenu += () => Exit?.Invoke();
    }

    private void BuildEnvironment()
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.32f, 0.52f, 0.78f),
            SkyHorizonColor = new Color(0.72f, 0.80f, 0.86f),
            GroundBottomColor = new Color(0.12f, 0.14f, 0.16f),
            GroundHorizonColor = new Color(0.62f, 0.68f, 0.72f),
            SunAngleMax = 30f,
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.8f,
            AmbientLightEnergy = 0.85f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.0f,
            TonemapWhite = 6f,
            GlowEnabled = true,
            GlowIntensity = 0.55f,
            GlowBloom = 0.04f,
            GlowHdrThreshold = 1.1f,
            SsaoEnabled = true,
            SsaoRadius = 1.2f,
            SsaoIntensity = 1.6f,
            FogEnabled = true,
            FogLightColor = new Color(0.70f, 0.78f, 0.86f),
            FogDensity = 0.0012f,
            FogSkyAffect = 0.3f,
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.08f,
            AdjustmentContrast = 1.04f,
        };
        if (OS.GetEnvironment("KD_NOFOG") == "1") env.FogEnabled = false;
        AddChild(new WorldEnvironment { Environment = env });

        var sun = new DirectionalLight3D
        {
            Name = "Sun",
            LightColor = new Color(1f, 0.95f, 0.86f),
            LightEnergy = 1.35f,
            ShadowEnabled = true,
            ShadowBlur = 1.2f,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowMaxDistance = 90f,
            RotationDegrees = new Vector3(-52, -35, 0),
        };
        AddChild(sun);
    }

    public override void _Process(double delta)
    {
        if (_options.FoeResignsAt >= 0 && !_foeResigned && _sim.Tick >= _options.FoeResignsAt * Simulation.TicksPerSecond)
        {
            _foeResigned = true;
            Driver.Submit(Kardashev.Sim.Commands.Command.Resign(1));
        }
        Driver.Advance(delta);
        if (Driver.PendingEvents.Count > 0)
        {
            _world.HandleEvents(Driver.PendingEvents);
            _hud.HandleEvents(Driver.PendingEvents);
            Driver.PendingEvents.Clear();
        }
        if (_options.Director) Direct(delta);
    }

    /// <summary>Autoplay camera: frames the latest fight involving the local player, else the base.</summary>
    private void Direct(double delta)
    {
        _directorTimer -= delta;
        if (_directorTimer <= 0)
        {
            _directorTimer = 1.5;
            if (FightFocus() is { } fight) _directorTarget = fight;
            else if (_sim.Entities.FirstOrDefault(e => e.Owner == LocalPlayer && e.Kind == EntityKind.Building && _sim.BuildingDef(e).IsHeadquarters) is { } hq)
                _directorTarget = SimBridge.ToWorld(hq.Position) + new Vector3(2, 0, 1);
        }
        Camera.LookAtPoint(Camera.Focus.Lerp(_directorTarget, 1f - Mathf.Exp(-(float)delta * 2.5f)));
    }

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
            .Where(e => e.Alive && e.Kind == EntityKind.Unit && _sim.Tick - e.LastAttackTick < 2 * Simulation.TicksPerSecond && _world.Fog.CanSee(e))
            .Select(e => SimBridge.ToWorld(e.Position)).ToList();
        if (shooters.Count == 0) return null;
        var best = shooters.OrderByDescending(p => shooters.Count(q => q.DistanceSquaredTo(p) < 64f)).First();
        var group = shooters.Where(q => q.DistanceSquaredTo(best) < 64f).ToList();
        return group.Aggregate(Vector3.Zero, (acc, q) => acc + q) / group.Count;
    }

    public Simulation Sim => _sim;
    public PlayerInput PlayerInput { get; private set; } = null!;
    public WorldView World => _world;
    public Hud Hud => _hud;
}
