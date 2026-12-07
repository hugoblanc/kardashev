using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>
/// Age 2 board: the Earth and its orbits seen from above. The globe sits in the middle of the plate like a
/// mountain; around it, orbital lanes where stations are built, a debris ring to recycle, the Moon at the edge
/// with its helium-3, and the L1 Lagrange point both sides fight for.
/// </summary>
public sealed partial class OrbitBoard : Board
{
    public static readonly Vector3 EarthCentre = new(70, 0, 116);
    public const float EarthRadius = 20f, Sink = 11f;
    public static readonly Vector3 MoonAt = new(174, 0, 100);
    public static readonly Vector3 L1 = new(132, 0, 106);
    /// <summary>Where the player's region (the age-1 map) faces on the globe.</summary>
    private static readonly Vector3 RegionDir = new Vector3(0.05f, 0.85f, 0.52f).Normalized();

    public override int Age => 2;
    public override string MapName => "Orbite terrestre";
    public override Vector2 Size => new(220, 200);
    public override float MinZoom => 14f;
    public override float MaxZoom => 170f;
    public override float ShipSpeed => 9f;
    public override (string Name, Color Colour)[] Resources =>
        [("Énergie orbitale", UiTheme.Credits), ("Matériaux recyclés", UiTheme.Materials), ("Hélium-3", UiTheme.Energy)];

    /// <summary>The player's region on the globe, where one descends to the age-1 map.</summary>
    public static Vector3 Region => EarthCentre + new Vector3(0, -Sink, 0) + RegionDir * EarthRadius * 1.02f;

    private Earth _earth = null!;

    protected override void Build()
    {
        Stock["Énergie orbitale"] = 2600;
        Stock["Matériaux recyclés"] = 940;
        Stock["Hélium-3"] = 120;
        AddChild(SpaceKit.Sun(new Vector3(-1f, 1.4f, 0.6f), 1.6f));

        _earth = new Earth(EarthRadius, new Vector3(-1f, 1.4f, 0.6f).Normalized(), clouds: true, regions: true, detail: 5, relief: 0.6f)
        {
            Position = EarthCentre + new Vector3(0, -Sink, 0),
        };
        var regionLocal = EarthMap.Direction(EarthMap.PlayerRegion.X, EarthMap.PlayerRegion.Y);
        _earth.Quaternion = new Quaternion(regionLocal, RegionDir);
        AddChild(_earth);
        Landmarks.Add((EarthCentre, new Color(0.3f, 0.55f, 0.9f), 17f));
        AddPortal(Region, 0, "Descendre : États-Unis (âge 1)");

        Lane(27f, "Orbite basse");
        Lane(37f, "Orbite moyenne");
        Lane(49f, "Orbite géostationnaire");

        // The player's side of the orbits (towards the Moon), China's on the far side.
        var dock = EarthCentre + Dir(-0.35f) * 27f;
        Station(dock, 0, 2.2f);
        Station(EarthCentre + Dir(0.55f) * 37f, 0, 1.6f);
        var lift = EarthCentre + Dir(0.35f) * 49f;
        Station(lift, 0, 2.4f);
        Name3D("Fil d'Horizon (ascenseur spatial)", lift + new Vector3(0, 3.2f, 0), new Color(0.85f, 0.92f, 1f), 17);
        AddChild(SpaceKit.Segment(Region, lift with { Y = 0.8f }, 0.22f, SpaceKit.Emissive(new Color(0.8f, 0.9f, 1f), 1.4f)));
        for (int i = 0; i < 7; i++) SolarSatellite(EarthCentre + Dir(-1.25f + i * 0.2f) * 49f, 0);
        Station(EarthCentre + Dir(2.6f) * 27f, 1, 2.2f);
        Station(EarthCentre + Dir(1.9f) * 49f, 1, 2f);
        for (int i = 0; i < 5; i++) SolarSatellite(EarthCentre + Dir(2.2f + i * 0.25f) * 49f, 1);

        // Debris ring: dead satellites of the 20th century, recycled into materials.
        AddChild(BoardKit.Rocks(420, EarthCentre, 31f, 34f, 0.12f, 0.45f, new Color(0.6f, 0.6f, 0.62f), 5, -1.9f, 0.1f));
        var debris = new Field { Position = EarthCentre + Dir(-1.2f) * 32.5f, Resource = "Matériaux recyclés" };
        Fields.Add(debris);
        Name3D("Débris orbitaux", debris.Position + new Vector3(0, 1.5f, 0), new Color(0.8f, 0.82f, 0.86f), 16).Offset = new Vector2(0, -22);
        for (int i = 0; i < 3; i++) SpawnHarvester(0, debris, dock, i * 0.33f, size: 0.8f);

        BuildMoon(dock);

        // L1: the contested point between Earth and Moon.
        var l1 = SpaceKit.Ring(4f, 0.2f, new Color(1f, 0.9f, 0.5f, 0.55f), 64);
        l1.Position = L1 with { Y = 0.05f };
        AddChild(l1);
        Name3D("Point de Lagrange L1 (contesté)", L1 + new Vector3(0, 1f, 0), new Color(1f, 0.9f, 0.55f), 17).Offset = new Vector2(0, 30);
        for (int i = 0; i < 6; i++) Spawn(0, CraftRole.Warship, L1 + new Vector3(-16 + i % 3 * 2.6f, 0, 10 + i / 3 * 2.6f));
        for (int i = 0; i < 5; i++) Spawn(1, CraftRole.Warship, L1 + new Vector3(10 + i % 3 * 2.6f, 0, -9 + i / 3 * 2.6f));
    }

    private void BuildMoon(Vector3 earthDock)
    {
        var moon = BoardKit.Planet(8f, new Color(0.45f, 0.45f, 0.47f), new Color(0.78f, 0.77f, 0.75f), 17, relief: 0.05f);
        moon.Position = MoonAt + new Vector3(0, -3f, 0);
        AddChild(moon);
        var b = BoardKit.SurfaceBase(8f, 0, ["mine", "solar", "solar", "spaceport"], 0.7f, 0.5f, 2);
        b.Position = moon.Position;
        AddChild(b);
        Landmarks.Add((MoonAt, new Color(0.7f, 0.7f, 0.7f), 8f));
        Holders.Add(0);
        Name3D("Lune - base lunaire (vous)", MoonAt + new Vector3(0, 8f, 0), Palette.TeamColor(0).Lightened(0.4f), 19);
        var helium = new Field { Position = MoonAt + new Vector3(-12f, 0, 7f), Resource = "Hélium-3" };
        Fields.Add(helium);
        var deposit = BoardKit.Deposit(new Color(0.45f, 0.9f, 1f), 4);
        deposit.Position = helium.Position;
        AddChild(deposit);
        Name3D("Régolithe à hélium-3", helium.Position + new Vector3(0, 1.4f, 0), new Color(0.6f, 0.92f, 1f), 15).Offset = new Vector2(0, -30);
        // Cargo route: haulers carry the helium-3 to the low-orbit dock, as age-1 workers carry ore to the HQ.
        for (int i = 0; i < 5; i++) SpawnHarvester(0, helium, earthDock, i * 0.2f, CraftRole.Cargo, 1.2f);
        var route = SpaceKit.Flat(new Color(0.6f, 0.9f, 1f, 0.35f));
        var from = earthDock + new Vector3(0, 0.3f, 0);
        var to = helium.Position + new Vector3(0, 0.3f, 0);
        for (int i = 0; i < 40; i += 2) AddChild(SpaceKit.Segment(from.Lerp(to, i / 40f), from.Lerp(to, (i + 1) / 40f), 0.18f, route));
    }

    private static Vector3 Dir(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));

    private void Lane(float radius, string name)
    {
        var ring = SpaceKit.Ring(radius, 0.18f, new Color(0.55f, 0.75f, 1f, 0.28f), 200);
        ring.Position = EarthCentre;
        AddChild(ring);
        Name3D(name, EarthCentre + Dir(1.2f) * radius + new Vector3(0, 0.5f, 0), new Color(0.6f, 0.75f, 0.95f, 0.85f), 14);
    }

    private void Station(Vector3 at, int owner, float size)
    {
        Holders.Add(owner);
        var s = BoardKit.Station(owner, size);
        s.Position = at with { Y = 0.8f };
        s.RotationDegrees = new Vector3(14, 0, 0);
        AddChild(s);
        Landmarks.Add((at, Palette.TeamColor(owner), 2f));
    }

    private void SolarSatellite(Vector3 at, int owner)
    {
        var root = new Node3D { Position = at with { Y = 0.7f } };
        var team = Palette.TeamColor(owner);
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.5f, 0.5f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = team } });
        var panel = SpaceKit.Emissive(new Color(0.25f, 0.45f, 0.85f), 0.5f);
        foreach (float side in new[] { -1f, 1f })
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.05f, 0.7f) }, Position = new Vector3(side * 1.1f, 0, 0), MaterialOverride = panel });
        root.RotationDegrees = new Vector3(0, Mathf.RadToDeg(Mathf.Atan2(at.X - EarthCentre.X, at.Z - EarthCentre.Z)), 0);
        AddChild(root);
    }

    protected override void Animate(float dt) => _earth.Spin(dt);
}
