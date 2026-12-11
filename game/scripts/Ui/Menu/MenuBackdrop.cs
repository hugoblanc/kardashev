using System.Collections.Generic;
using Godot;
using Kardashev.Client.Prototypes.Space;
using Kardashev.Client.Prototypes.Space.Boards;
using Kardashev.Client.Render.Models;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The living scene behind the title screen: the game's low-poly Earth turning slowly in the dark, its three orbits, a
/// dock of the player and cargos of the age 2 going round, the Moon far behind. Drawn in a world of its own (a
/// SubViewport), so it never meets a match's camera or environment, at the 1600 x 900 canvas size whatever the window,
/// without shadows: the frame rate cap of the project (60) keeps it cool.
/// </summary>
public sealed partial class MenuBackdrop : SubViewportContainer
{
    private const float EarthRadius = 10f;
    private static readonly Vector3 SunFrom = new(-1f, 0.45f, 0.25f);
    private static readonly float[] Orbits = [14.5f, 18.5f, 24f];
    /// <summary>Camera on the title screen (the Earth to the right of the title) and behind a page (further, centred, dimmer).</summary>
    private static readonly (Vector3 Eye, Vector3 Look) HomeView = (new Vector3(-8f, 21f, 56f), new Vector3(-19f, -3f, 0f));
    private static readonly (Vector3 Eye, Vector3 Look) PageView = (new Vector3(-2f, 30f, 74f), new Vector3(-2f, -4f, 0f));

    private SubViewport _viewport = null!;
    private Camera3D _camera = null!;
    private Node3D _spin = null!;
    private Earth _earth = null!;
    private readonly List<(Model Model, Node3D Pivot, float Speed)> _craft = new();
    private float _time;
    private Tween? _move;
    private (Vector3 Eye, Vector3 Look)? _first;

    /// <summary>Seconds the scene took to build (client checks: the menu must open at once).</summary>
    public double BuildMilliseconds { get; private set; }

    public override void _Ready()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _viewport = new SubViewport
        {
            Name = "Scene",
            OwnWorld3D = true,
            Msaa3D = Viewport.Msaa.Msaa2X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            PositionalShadowAtlasSize = 0,
        };
        AddChild(_viewport);
        _viewport.AddChild(SpaceKit.SpaceEnvironment(0.16f));
        _viewport.AddChild(SpaceKit.Sun(SunFrom, 1.7f));
        _camera = new Camera3D { Fov = 34f, Current = true, Far = 400f };
        _viewport.AddChild(_camera);
        Place(_first ?? HomeView);

        // The orbits lie in a plane tilted toward the camera, like the board of the orbit seen from above.
        var plane = new Node3D { Name = "Orbits", RotationDegrees = new Vector3(4f, 0f, 9f) };
        _viewport.AddChild(plane);
        _earth = new Earth(EarthRadius, SunFrom.Normalized(), clouds: true, regions: false, detail: 5, relief: 0.6f) { Name = "Earth" };
        // The player's country toward the camera, as in the orbit where one goes down to the age-1 map.
        var region = EarthMap.Direction(EarthMap.PlayerRegion.X, EarthMap.PlayerRegion.Y);
        _earth.Quaternion = new Quaternion(region, new Vector3(-0.35f, 0.45f, 0.82f).Normalized());
        _spin = new Node3D { Name = "Spin" };
        _spin.AddChild(_earth);
        plane.AddChild(_spin);
        foreach (float r in Orbits) plane.AddChild(SpaceKit.Ring(r, 0.16f, new Color(0.55f, 0.78f, 1f, 0.34f), 256));

        // The player's dock on the middle orbit, cargos on the low and high ones, a frigate of the other side far out.
        Add(plane, GameContent.OrbitalDockKey, ModelKind.Building, 0, Orbits[1], 2.2f, 0.012f, 0.95f);
        Add(plane, GameContent.CargoKey, ModelKind.Unit, 0, Orbits[0], 0.4f, 0.05f, 1.7f);
        Add(plane, GameContent.CargoKey, ModelKind.Unit, 0, Orbits[0], 3.6f, 0.05f, 1.7f);
        Add(plane, GameContent.CargoKey, ModelKind.Unit, 0, Orbits[2], 1.2f, 0.022f, 1.8f);
        Add(plane, GameContent.FrigateKey, ModelKind.Unit, 1, Orbits[2], 4.4f, 0.022f, 1.9f);

        var moon = BoardKit.Planet(2.6f, new Color(0.42f, 0.42f, 0.45f), new Color(0.8f, 0.79f, 0.77f), 17, relief: 0.05f);
        moon.Name = "Moon";
        moon.Position = new Vector3(34f, 22f, -60f);
        _viewport.AddChild(moon);
        BuildMilliseconds = clock.Elapsed.TotalMilliseconds;
    }

    private void Add(Node3D parent, string key, ModelKind kind, int owner, float radius, float angle, float speed, float scale)
    {
        var pivot = new Node3D { Name = key + "Orbit", Rotation = new Vector3(0, angle, 0) };
        parent.AddChild(pivot);
        var model = ModelRegistry.Create(key, kind, owner, _craft.Count * 7 + 3);
        // Units face +X: on the circle of the pivot they move toward -Z of their slot, so they turn a quarter.
        model.Root.Position = new Vector3(radius, 0.1f, 0);
        model.Root.Rotation = new Vector3(0, kind == ModelKind.Unit ? Mathf.Pi / 2 : 0.4f, 0);
        model.Root.Scale = Vector3.One * scale;
        pivot.AddChild(model.Root);
        _craft.Add((model, pivot, speed));
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        float dt = (float)delta;
        _time += dt;
        _spin.RotateY(dt * 0.035f);
        _earth.Spin(dt);
        var state = ModelState.Default with { Dt = dt, Time = _time };
        foreach (var (model, pivot, speed) in _craft)
        {
            pivot.RotateY(dt * speed);
            model.Update(state);
        }
    }

    /// <summary>Home: the Earth beside the title. A page: the camera backs away so the scene stays a backdrop.</summary>
    public void Frame(bool home, bool animate = true)
    {
        _move?.Kill();
        var to = home ? HomeView : PageView;
        if (!IsInsideTree() || _camera == null) { _first = to; return; }
        if (!animate) { Place(to); return; }
        var from = (_camera.Position, Look: _camera.Position + -_camera.GlobalTransform.Basis.Z * 40f);
        _move = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        _move.TweenMethod(Callable.From<float>(k => Place((from.Position.Lerp(to.Eye, k), from.Look.Lerp(to.Look, k)))), 0f, 1f, 0.7f);
    }

    private void Place((Vector3 Eye, Vector3 Look) view)
    {
        _camera.Position = view.Eye;
        _camera.LookAt(view.Look, Vector3.Up);
    }
}
