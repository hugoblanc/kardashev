using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Prototypes.Space;
using Kardashev.Client.Prototypes.Space.Boards;
using Kardashev.Client.Ui;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;
using Gen = Kardashev.Sim.World.SolarMapGenerator;

namespace Kardashev.Client.Render;

/// <summary>
/// Draws the solar system (age 3) in place of <see cref="TerrainBuilder"/>, after the mock-up Hugo approved
/// (<c>game/prototypes/space/Boards/SolarBoard.cs</c>): the Sun, the capture ring with each seat's arc, its Segment slots
/// and Great Beam slot, a territory disc and the seat's name around each start zone, the named planets and moons, the
/// asteroid belt and the Earth as a landmark. Everything is read from the real map (<see cref="SolarMapGenerator"/>, its
/// sites and start zones): nothing here places a slot or a body on its own. The Forges, Segments, deposits and ships are
/// entities, drawn by <see cref="WorldView"/> under the fog like on any map; the board only shows what the map is.
/// </summary>
public static class SolarBoard
{
    private static readonly Vector3 Sun = new(Gen.Centre, 0, Gen.Centre);
    private const float EarthOrbit = 44f, BeltInner = Gen.BeltDistance - 5, BeltOuter = Gen.BeltDistance + 5;
    private static readonly Color Flux = StockStyle.Flux;
    private static readonly Color BeamGold = new(1f, 0.86f, 0.4f, 0.95f);
    private static readonly Color LabelColour = new(0.86f, 0.88f, 0.92f);

    /// <summary>
    /// Planet names by gap, in the design's order (section 1.2), then real asteroids and hypothetical planets past four
    /// gaps. The duel keeps the mock-up's: Mars and Jupiter in the east gap, Venus and Saturn in the west one.
    /// </summary>
    private static readonly string[] Rockies = ["Mercure", "Mars", "Cérès", "Vénus", "Vesta", "Pallas", "Hygie", "Vulcain"];
    private static readonly string[] Giants = ["Jupiter", "Saturne", "Uranus", "Neptune", "Tyché", "Planète Neuf", "Phaéton", "Nibiru"];

    /// <summary>A seat of the ring as the map lays it out: its player, the angle of its arc's axis and its Forge's centre.</summary>
    public readonly record struct Seat(int Player, float Angle, Vector3 Forge);

    /// <param name="names">How each player is named to the one who looks (<c>Texts.PlayerName</c>).</param>
    public static Node3D Build(Theatre theatre, int viewer, Func<int, string> names)
    {
        var map = theatre.Map;
        var size = new Vector2(map.Width, map.Height);
        var root = new Node3D { Name = "SolarBoard" };
        root.AddChild(SpaceBoard.Plate(size));
        var seats = Seats(theatre);
        float half = HalfArc(seats.Count);
        AddSun(root);
        foreach (var radius in new[] { EarthOrbit, Gen.RockyDistance, Gen.GiantDistance })
            root.AddChild(Orbit(radius, new Color(0.6f, 0.68f, 0.85f, 0.13f), 0.16f));
        AddRing(root, seats, half);
        for (int i = 0; i < theatre.Sites.Count; i++) root.AddChild(Slot(theatre.Sites[i], i, viewer));
        foreach (var seat in seats) AddSeat(root, seat, names(seat.Player));
        var bodies = Gen.Bodies(seats.Count);
        foreach (var body in bodies.Where(b => b.Kind != SolarBodyKind.Sun)) root.AddChild(Body(body, seats.Count));
        AddBelt(root, seats);
        AddEarth(root, theatre, seats.Count);
        return root;
    }

    /// <summary>Each seat of the ring, read from its start zone: the axis of its arc goes from the Sun through its Forge.</summary>
    public static List<Seat> Seats(Theatre theatre) =>
        theatre.StartZones.Select((z, p) =>
        {
            var forge = new Vector3(z.AnchorX + Gen.ForgeSize / 2f, 0, z.AnchorY + Gen.ForgeSize / 2f);
            var d = forge - Sun;
            return new Seat(p, Mathf.Atan2(d.Z, d.X), forge);
        }).ToList();

    /// <summary>Names of the rocky planet and the giant of gap k, as labelled on the board.</summary>
    public static (string Rocky, string Giant) GapNames(int gap, int players) => players == 2
        ? (gap == 0 ? "Mars" : "Vénus", gap == 0 ? "Jupiter" : "Saturne")
        : (Rockies[gap % Rockies.Length], Giants[gap % Giants.Length]);

    // The Sun and the capture ring ------------------------------------------------------------------------------

    private static void AddSun(Node3D root)
    {
        root.AddChild(new MeshInstance3D
        {
            Name = "Sun", Mesh = new SphereMesh { Radius = 8.5f, Height = 17 }, Position = Sun,
            MaterialOverride = SpaceKit.Emissive(new Color(1f, 0.78f, 0.4f), 3f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        var halo = SpaceKit.Glow(36, new Color(1f, 0.68f, 0.32f, 0.75f));
        halo.Position = Sun;
        root.AddChild(halo);
        root.AddChild(new OmniLight3D { Position = Sun + new Vector3(0, 8, 0), OmniRange = 400, OmniAttenuation = 0.15f, LightEnergy = 2.2f, LightColor = new Color(1f, 0.93f, 0.82f) });
        // Nothing crosses the Sun: the edge of what ships may enter.
        root.AddChild(Orbit(Gen.SunRadius, new Color(1f, 0.55f, 0.25f, 0.55f), 0.3f));
    }

    /// <summary>The ring's two edges in the Flux colour, and each seat's arc filled with its colour.</summary>
    private static void AddRing(Node3D root, List<Seat> seats, float half)
    {
        root.AddChild(Orbit(Gen.RingInner, Flux with { A = 0.35f }, 0.18f));
        root.AddChild(Orbit(Gen.RingOuter, Flux with { A = 0.35f }, 0.18f));
        float margin = 1.2f / Gen.RingOuter;
        foreach (var seat in seats)
        {
            var team = Palette.TeamColor(seat.Player);
            float from = seat.Angle - half + margin, to = seat.Angle + half - margin;
            root.AddChild(Arc(Gen.RingInner, Gen.RingOuter, from, to, team with { A = 0.09f }));
            root.AddChild(Arc(Gen.RingOuter - 0.25f, Gen.RingOuter + 0.25f, from, to, team with { A = 0.6f }));
            root.AddChild(Arc(Gen.RingInner - 0.2f, Gen.RingInner + 0.2f, from, to, team with { A = 0.45f }));
        }
    }

    /// <summary>
    /// A marked slot: a Segment slot is a square in its seat's colour with a dark centre, turned along the ring; the Great
    /// Beam's is bigger, with a gold rim and a star, and named on the viewer's own.
    /// </summary>
    private static Node3D Slot(TheatreSite site, int index, int viewer)
    {
        var at = new Vector3(site.TileX + site.Size / 2f, 0, site.TileY + site.Size / 2f);
        var d = at - Sun;
        float angle = Mathf.Atan2(d.Z, d.X);
        var team = Palette.TeamColor(site.Seat);
        bool beam = site.Kind == SiteKind.GreatBeam;
        var square = Square(at, angle, site.Size, team, beam ? BeamGold : null);
        square.Name = $"Site{site.Kind}{index}";
        if (!beam) return square;
        var star = SpaceKit.Glow(2.2f, new Color(1f, 0.86f, 0.4f, 0.9f));
        star.Position = new Vector3(0, 0.2f, 0);
        square.AddChild(star);
        if (site.Seat == viewer)
        {
            var label = Label("Votre Grand Faisceau", new Color(1f, 0.88f, 0.5f), 13);
            // Above the Grand Faisceau's model (4 high), so the name never sits on the building once it stands.
            label.Position = new Vector3(0, 5f, 0);
            label.Offset = new Vector2(0, 10);
            square.AddChild(label);
        }
        return square;
    }

    /// <summary>The seat's sector: a soft disc in its colour around the start zone, and its name beyond the Forge, away from the Sun.</summary>
    private static void AddSeat(Node3D root, Seat seat, string name)
    {
        var team = Palette.TeamColor(seat.Player);
        var disc = SpaceKit.Ring(Gen.ZoneSize * 0.27f, Gen.ZoneSize * 0.54f, team with { A = 0.07f }, 96);
        disc.Position = seat.Forge with { Y = 0.01f };
        root.AddChild(disc);
        var rim = SpaceKit.Ring(Gen.ZoneSize * 0.54f, 0.35f, team with { A = 0.45f }, 128);
        rim.Position = seat.Forge with { Y = 0.02f };
        root.AddChild(rim);
        var outward = new Vector3(Mathf.Cos(seat.Angle), 0, Mathf.Sin(seat.Angle));
        var label = Label(name, team.Lightened(0.45f), 16);
        label.Name = $"Seat{seat.Player}";
        label.Position = seat.Forge + outward * (Gen.ZoneSize * 0.54f + 2.5f);
        root.AddChild(label);
    }

    // Planets, belt and Earth ---------------------------------------------------------------------------------

    private static Node3D Body(SolarBody body, int players)
    {
        var at = SimBridge.ToWorld(body.Centre);
        if (body.Kind == SolarBodyKind.Moon)
        {
            var moon = BoardKit.Planet(body.Radius * 1.3f, new Color(0.5f, 0.5f, 0.52f), new Color(0.78f, 0.76f, 0.72f), 7 + body.Gap * 13 + (int)at.X);
            moon.Name = "Moon";
            moon.Position = at;
            return moon;
        }
        var (rockyName, giantName) = GapNames(body.Gap, players);
        bool giant = body.Kind == SolarBodyKind.Giant;
        string name = giant ? giantName : rockyName;
        var (low, high) = giant ? GiantTones(name) : RockyTones(name);
        // A touch bigger than the blocked disk, as on the mock-up: the edge of the tiles reads under the sphere's limb.
        float radius = body.Radius + (giant ? 0.5f : 0.2f);
        var root = new Node3D { Name = name, Position = at };
        root.AddChild(BoardKit.Planet(radius, low, high, name.Length * 31 + name[0], giant ? 12f : 0f));
        if (name == "Saturne")
        {
            var rings = SpaceKit.Ring(radius + 2.9f, 3f, new Color(0.85f, 0.78f, 0.6f, 0.45f), 128);
            rings.RotationDegrees = new Vector3(8, 0, 4);
            root.AddChild(rings);
        }
        var label = Above(Label(name, LabelColour, 18), radius);
        label.Name = "Label";
        root.AddChild(label);
        return root;
    }

    private static (Color, Color) RockyTones(string name) => name switch
    {
        "Mars" => (new Color(0.55f, 0.25f, 0.14f), new Color(0.85f, 0.5f, 0.3f)),
        "Vénus" => (new Color(0.78f, 0.6f, 0.36f), new Color(0.95f, 0.86f, 0.6f)),
        "Cérès" or "Vesta" => (new Color(0.4f, 0.4f, 0.42f), new Color(0.66f, 0.64f, 0.62f)),
        "Vulcain" => (new Color(0.5f, 0.3f, 0.2f), new Color(0.82f, 0.6f, 0.4f)),
        _ => (new Color(0.45f, 0.42f, 0.4f), new Color(0.68f, 0.64f, 0.6f)),
    };

    private static (Color, Color) GiantTones(string name) => name switch
    {
        "Jupiter" or "Tyché" => (new Color(0.62f, 0.45f, 0.32f), new Color(0.93f, 0.85f, 0.72f)),
        "Saturne" or "Phaéton" => (new Color(0.75f, 0.65f, 0.45f), new Color(0.95f, 0.88f, 0.66f)),
        "Uranus" or "Nibiru" => (new Color(0.45f, 0.72f, 0.78f), new Color(0.7f, 0.9f, 0.92f)),
        _ => (new Color(0.22f, 0.36f, 0.75f), new Color(0.5f, 0.66f, 0.95f)),
    };

    /// <summary>
    /// The belt as a band of small dim rocks: decor only. Its deposits are entities, drawn by the view, so that the player
    /// tells what can be mined from the scenery. Its name sits on the belt across the Sun from the first seat, a quarter
    /// of an arc aside: off the planets' names, and low on screen, where the widest zoom keeps it clear of the HUD.
    /// </summary>
    private static void AddBelt(Node3D root, List<Seat> seats)
    {
        root.AddChild(BoardKit.Rocks(1100, Sun, BeltInner, BeltOuter, 0.2f, 0.9f, new Color(0.36f, 0.34f, 0.32f), 11));
        float half = HalfArc(seats.Count);
        var label = Label("Ceinture d'astéroïdes", new Color(0.85f, 0.75f, 0.6f), 16);
        label.Position = Polar(BeltOuter + 2.5f, (seats.Count > 0 ? seats[0].Angle : 0f) + Mathf.Pi + half * 0.5f);
        root.AddChild(label);
    }

    /// <summary>
    /// The Earth: a landmark on its orbit, neither obstacle nor deposit, beside one gap's planets. Of the spots on either
    /// side of each gap, the one farthest from every Great Beam slot (the allies' gap in 2v2), so that it never crowds a
    /// slot or its name.
    /// </summary>
    private static void AddEarth(Node3D root, Theatre theatre, int players)
    {
        float offset = Mathf.Min(0.3f, HalfArc(players) * 0.4f);
        var beams = theatre.Sites.Where(s => s.Kind == SiteKind.GreatBeam)
            .Select(s => new Vector3(s.TileX + s.Size / 2f, 0, s.TileY + s.Size / 2f)).ToList();
        var at = Enumerable.Range(0, players).SelectMany(g => new[] { -1f, 1f }.Select(side => Polar(EarthOrbit, GapAngle(g, players) + side * offset)))
            .MaxBy(p => beams.Count == 0 ? 0f : beams.Min(b => b.DistanceTo(p)));
        const float radius = 2.6f;
        var earth = new Earth(radius, (Sun - at).Normalized(), clouds: true, regions: false, detail: 4) { Name = "Earth", Position = at };
        earth.RotationDegrees = new Vector3(-40, 80, 0);
        root.AddChild(earth);
        var label = Above(Label("Terre", new Color(0.6f, 0.8f, 1f), 15), radius);
        label.Position += at;
        root.AddChild(label);
    }

    /// <summary>Angle of gap k on the board, in radians, from the generator's thousandths of a degree.</summary>
    private static float GapAngle(int gap, int players) => Mathf.DegToRad(Gen.GapAngle(gap, players) / 1000f);

    /// <summary>Half the angle of one seat's arc of the ring, in radians.</summary>
    private static float HalfArc(int players) => Mathf.Pi / Math.Max(2, players);

    // Minimap -------------------------------------------------------------------------------------------------

    /// <summary>
    /// One pixel per tile, bright enough to read under the minimap's fog: blue-grey space, the ring in Flux gold with
    /// each seat's slots in its colour and the Great Beams in white gold, the belt, the Sun and the planets.
    /// </summary>
    public static Image MinimapImage(Theatre theatre)
    {
        var map = theatre.Map;
        var img = Image.CreateEmpty(map.Width, map.Height, false, Image.Format.Rgba8);
        var space = new Color(0.09f, 0.13f, 0.22f);
        var grid = new Color(0.14f, 0.2f, 0.32f);
        var ring = new Color(0.3f, 0.27f, 0.17f);
        var belt = new Color(0.22f, 0.21f, 0.23f);
        var bodies = Gen.Bodies(theatre.StartZones.Count);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var c = x % 10 == 0 || y % 10 == 0 ? grid : space;
                float r = new Vector2(x + 0.5f - Gen.Centre, y + 0.5f - Gen.Centre).Length();
                if (r >= Gen.RingInner && r <= Gen.RingOuter) c = ring;
                else if (r >= BeltInner && r <= BeltOuter) c = belt;
                bool edge = x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1;
                if (!edge && map.GetTerrain(x, y) != Terrain.Grass) c = BodyColour(bodies, x, y);
                img.SetPixel(x, y, c);
            }
        foreach (var site in theatre.Sites)
        {
            var c = site.Kind == SiteKind.GreatBeam ? new Color(1f, 0.92f, 0.6f) : Palette.TeamColor(site.Seat).Darkened(0.15f);
            img.FillRect(new Rect2I(site.TileX, site.TileY, site.Size, site.Size), c);
        }
        return img;
    }

    /// <summary>The colour of the body that covers this tile: a rocky planet, a giant, a moon, else the Sun.</summary>
    private static Color BodyColour(List<SolarBody> bodies, int x, int y)
    {
        var tile = FixVec2.TileCenter(x, y);
        var body = bodies.Where(b => b.Kind != SolarBodyKind.Sun)
            .FirstOrDefault(b => FixVec2.DistanceSquared(tile, b.Centre) <= Fix.FromInt((b.Radius + 1) * (b.Radius + 1)));
        return body.Kind switch
        {
            SolarBodyKind.Rocky => new Color(0.8f, 0.5f, 0.32f),
            SolarBodyKind.Giant => new Color(0.9f, 0.78f, 0.58f),
            SolarBodyKind.Moon => new Color(0.62f, 0.63f, 0.66f),
            _ => new Color(1f, 0.78f, 0.35f),
        };
    }

    // Drawing helpers ------------------------------------------------------------------------------------------

    private static Vector3 Polar(float radius, float angle) => Sun + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;

    private static MeshInstance3D Orbit(float radius, Color colour, float width)
    {
        var ring = SpaceKit.Ring(radius, width, colour, 256);
        ring.Position = Sun with { Y = 0.02f };
        return ring;
    }

    private static Label3D Label(string text, Color colour, int size) => SpaceKit.Label(text, colour, size);

    /// <summary>
    /// A name just above a sphere of <paramref name="radius"/> on screen: anchored by its bottom edge on the sphere's
    /// top and north side, so that it clears the sphere's outline under the RTS camera's tilt at every zoom.
    /// </summary>
    private static Label3D Above(Label3D label, float radius)
    {
        label.VerticalAlignment = VerticalAlignment.Bottom;
        label.Position = new Vector3(0, radius + 0.3f, -(radius + 0.3f));
        label.Offset = new Vector2(0, 3);
        return label;
    }

    /// <summary>A slot on the board: a coloured square with a dark centre, turned along the ring.</summary>
    private static Node3D Square(Vector3 at, float angle, float size, Color team, Color? rim)
    {
        var root = new Node3D { Position = at with { Y = 0.04f }, Rotation = new Vector3(0, -angle, 0) };
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(size, size) }, MaterialOverride = SpaceKit.Flat(rim ?? team with { A = 0.75f }), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        float inner = size - (rim != null ? 0.5f : 0.45f);
        root.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(inner, inner) },
            MaterialOverride = SpaceKit.Flat(team.Darkened(0.6f) with { A = 0.85f }),
            Position = new Vector3(0, 0.01f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        return root;
    }

    /// <summary>A flat annular sector, from angle <paramref name="from"/> to <paramref name="to"/>, centred on the Sun.</summary>
    private static MeshInstance3D Arc(float inner, float outer, float from, float to, Color colour)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int segments = Math.Max(8, (int)((to - from) * 40));
        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.Lerp(from, to, (float)i / segments), a1 = Mathf.Lerp(from, to, (float)(i + 1) / segments);
            Vector3 Dir(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 i0 = Dir(a0) * inner, o0 = Dir(a0) * outer, i1 = Dir(a1) * inner, o1 = Dir(a1) * outer;
            foreach (var p in new[] { i0, o0, o1, i0, o1, i1 }) st.AddVertex(p);
        }
        return new MeshInstance3D
        {
            Mesh = st.Commit(),
            MaterialOverride = SpaceKit.Flat(colour),
            Position = Sun with { Y = 0.03f },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }
}
