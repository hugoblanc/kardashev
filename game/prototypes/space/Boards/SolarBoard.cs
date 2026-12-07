using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>
/// Age 3 board: the solar system flattened into a playing surface, as Sins of a Solar Empire does. Planets do not
/// orbit (a board must keep still), distances are compressed: at full zoom-out the screen holds the Sun to Jupiter, Saturn and Uranus sit at the edges.
/// The player holds Earth and Mars, China holds Venus and Jupiter; the asteroid belt is the contested mine.
/// </summary>
public sealed partial class SolarBoard : Board
{
    public static readonly Vector3 Sun = new(120, 0, 120);
    public static readonly Vector3 EarthAt = Polar(Sun, 44, 2.35f);
    public static readonly Vector3 MarsAt = Polar(Sun, 60, 1.55f);
    public static readonly Vector3 VenusAt = Polar(Sun, 30, -0.6f);
    public static readonly Vector3 JupiterAt = Polar(Sun, 100, -0.15f);
    public const float BeltInner = 72f, BeltOuter = 82f;
    public static readonly Vector3 FirstDeposit = Polar(Sun, 77, 1.25f);

    public override int Age => 3;
    public override string MapName => "Système solaire";
    public override Vector2 Size => new(240, 240);
    public override float MinZoom => 16f;
    public override float MaxZoom => 190f;
    public override float ShipSpeed => 14f;
    public override (string Name, Color Colour)[] Resources =>
    [
        ("Énergie stellaire", UiTheme.Credits), ("Métaux d'astéroïdes", UiTheme.Materials), ("Hélium-3", UiTheme.Energy),
    ];

    private Node3D _swarm = null!;

    protected override void Build()
    {
        Stock["Énergie stellaire"] = 4200;
        Stock["Métaux d'astéroïdes"] = 1850;
        Stock["Hélium-3"] = 620;
        BuildSun();
        foreach (float r in new[] { 18f, 30f, 44f, 60f, 100f, 128f, 150f })
        {
            var orbit = SpaceKit.Ring(r, 0.12f, new Color(0.5f, 0.65f, 0.9f, 0.16f), 256);
            orbit.Position = Sun;
            AddChild(orbit);
        }

        Territory(EarthAt, 17, 0);
        Territory(MarsAt, 13, 0);
        Territory(VenusAt, 13, 1);
        Territory(JupiterAt, 20, 1);

        World("Mercure", Polar(Sun, 18, 0.9f), 1.6f, new Color(0.45f, 0.42f, 0.4f), new Color(0.68f, 0.64f, 0.6f), -1);
        World("Vénus", VenusAt, 3.2f, new Color(0.78f, 0.6f, 0.36f), new Color(0.95f, 0.86f, 0.6f), 1, "solar", "fusion");
        World("Mars", MarsAt, 2.8f, new Color(0.55f, 0.25f, 0.14f), new Color(0.85f, 0.5f, 0.3f), 0, "spaceport", "mine", "solar");
        World("Jupiter", JupiterAt, 9f, new Color(0.62f, 0.45f, 0.32f), new Color(0.93f, 0.85f, 0.72f), 1, bands: 14f);
        World("Saturne", Polar(Sun, 128, 1.0f), 7f, new Color(0.75f, 0.65f, 0.45f), new Color(0.95f, 0.88f, 0.66f), -1, bands: 10f);
        var rings = SpaceKit.Ring(11.5f, 4f, new Color(0.85f, 0.78f, 0.6f, 0.45f), 128);
        rings.Position = Polar(Sun, 128, 1.0f);
        rings.RotationDegrees = new Vector3(8, 0, 4);
        AddChild(rings);
        World("Uranus", Polar(Sun, 150, 0.45f), 4.5f, new Color(0.45f, 0.72f, 0.78f), new Color(0.7f, 0.9f, 0.92f), -1);

        var earth = new Space.Earth(4.2f, (Sun - EarthAt).Normalized(), clouds: true, regions: false, detail: 4) { Position = EarthAt };
        earth.RotationDegrees = new Vector3(-40, 80, 0);
        AddChild(earth);
        Landmarks.Add((EarthAt, new Color(0.35f, 0.6f, 0.95f), 4.2f));
        Name3D("Terre - monde-capitale", EarthAt + new Vector3(0, 5.5f, 0), Palette.TeamColor(0).Lightened(0.4f));
        AddStation(EarthAt + new Vector3(6.5f, 0, 2.5f), 0);
        AddStation(MarsAt + new Vector3(4.5f, 0, -3f), 0);
        AddStation(JupiterAt + new Vector3(-12f, 0, 3f), 1);
        AddStation(VenusAt + new Vector3(-4.5f, 0, 2f), 1);
        AddPortal(EarthAt + new Vector3(0, 0, 7.5f), 2, "Descendre : orbite terrestre (âge 2)");

        BuildBelt();
        // Jupiter's upper atmosphere: helium-3 scooped by China's gas harvesters.
        var gas = new Field { Position = JupiterAt + new Vector3(-6f, 0, -9f), Resource = "Hélium-3" };
        Fields.Add(gas);
        var cloud = SpaceKit.Glow(9f, new Color(0.45f, 0.85f, 1f, 0.5f));
        cloud.Position = gas.Position;
        AddChild(cloud);
        for (int i = 0; i < 3; i++) SpawnHarvester(1, gas, JupiterAt + new Vector3(-12f, 0, 3f), i / 3f);

        // The player's main fleet waits by Mars, China's guards Jupiter.
        for (int i = 0; i < 9; i++) Spawn(0, CraftRole.Warship, MarsAt + new Vector3(8 + i % 3 * 2.6f, 0, 6 + i / 3 * 2.6f), 1.1f);
        for (int i = 0; i < 7; i++) Spawn(1, CraftRole.Warship, JupiterAt + new Vector3(-8 - i % 3 * 2.6f, 0, 11 + i / 3 * 2.6f), 1.1f);
    }

    private void BuildSun()
    {
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 7, Height = 14 }, Position = Sun, MaterialOverride = SpaceKit.Emissive(new Color(1f, 0.78f, 0.4f), 3f) });
        var glow = SpaceKit.Glow(44, new Color(1f, 0.7f, 0.35f, 0.9f));
        glow.Position = Sun;
        AddChild(glow);
        AddChild(new OmniLight3D { Position = Sun + new Vector3(0, 6, 0), OmniRange = 400, OmniAttenuation = 0.15f, LightEnergy = 2.2f, LightColor = new Color(1f, 0.93f, 0.82f) });
        Landmarks.Add((Sun, new Color(1f, 0.8f, 0.4f), 7f));
        Name3D("Soleil", Sun + new Vector3(0, 8.5f, 0), new Color(1f, 0.85f, 0.55f));
        // First petal of the Dyson swarm: the player's mirrors, the age-3 power plant.
        _swarm = new Node3D { Position = Sun };
        AddChild(_swarm);
        var mirror = SpaceKit.Emissive(new Color(0.55f, 0.8f, 1f), 0.6f);
        for (int i = 0; i < 26; i++)
        {
            float a = 2.0f + i * 0.055f;
            var panel = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.7f, BottomRadius = 0.7f, Height = 0.08f, RadialSegments = 6 }, MaterialOverride = mirror };
            panel.Position = new Vector3(Mathf.Cos(a) * 12.5f, 0.4f, Mathf.Sin(a) * 12.5f);
            panel.Rotation = new Vector3(0, -a, 1.2f);
            _swarm.AddChild(panel);
        }
        var label = Name3D("Essaim de Dyson (vous)", Polar(Sun, 15f, 2.7f), Palette.TeamColor(0).Lightened(0.4f), 17);
        label.Offset = new Vector2(0, -14);
    }

    private void BuildBelt()
    {
        AddChild(BoardKit.Rocks(1400, Sun, BeltInner, BeltOuter, 0.25f, 1.3f, new Color(0.5f, 0.46f, 0.42f), 11));
        Name3D("Ceinture d'astéroïdes", Polar(Sun, 77, 0.75f), new Color(0.85f, 0.75f, 0.6f), 18);
        float[] rich = [1.25f, 1.75f, 2.25f, -0.45f, 0.2f];
        for (int i = 0; i < rich.Length; i++)
        {
            var f = new Field { Position = Polar(Sun, 77, rich[i]), Resource = "Métaux d'astéroïdes" };
            Fields.Add(f);
            var deposit = BoardKit.Deposit(new Color(1f, 0.62f, 0.25f), i);
            deposit.Position = f.Position;
            AddChild(deposit);
        }
        var marsDock = MarsAt + new Vector3(4.5f, 0, -3f);
        var earthDock = EarthAt + new Vector3(6.5f, 0, 2.5f);
        for (int i = 0; i < 4; i++) SpawnHarvester(0, Fields[i < 2 ? 0 : 1], marsDock, i * 0.27f);
        for (int i = 0; i < 2; i++) SpawnHarvester(0, Fields[2], earthDock, 0.2f + i * 0.45f);
        for (int i = 0; i < 3; i++) SpawnHarvester(1, Fields[4], JupiterAt + new Vector3(-12f, 0, 3f), 0.1f + i * 0.3f);
    }

    private void World(string name, Vector3 at, float radius, Color low, Color high, int owner, params string[] buildings) =>
        World(name, at, radius, low, high, owner, 0f, buildings);

    private void World(string name, Vector3 at, float radius, Color low, Color high, int owner, float bands, params string[] buildings)
    {
        var planet = BoardKit.Planet(radius, low, high, name.Length * 31 + name[0], bands);
        planet.Position = at;
        AddChild(planet);
        if (buildings.Length > 0)
        {
            var b = BoardKit.SurfaceBase(radius, owner, buildings, radius * 0.16f, seed: name.Length);
            b.Position = at;
            AddChild(b);
        }
        var colour = owner < 0 ? new Color(0.8f, 0.82f, 0.86f) : Palette.TeamColor(owner).Lightened(0.4f);
        Name3D(owner < 0 ? name : $"{name} ({(owner == 0 ? "vous" : "Chine")})", at + new Vector3(0, radius + 1.6f, 0), colour, 19);
        Landmarks.Add((at, owner < 0 ? low : Palette.TeamColor(owner), radius));
    }

    private void AddStation(Vector3 at, int owner)
    {
        Holders.Add(owner);
        var s = BoardKit.Station(owner, 1.6f);
        s.Position = at with { Y = 0.8f };
        s.RotationDegrees = new Vector3(12, 0, 0);
        AddChild(s);
        Landmarks.Add((at, Palette.TeamColor(owner), 1.6f));
    }

    protected override void Animate(float dt) => _swarm.RotateY(dt * 0.02f);
}
