using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>What the solar board is set up for: the guided tour of the four maps, a still map, or a raid on the ring.</summary>
public enum SolarScene { Tour, Map, Battle }

/// <summary>
/// Age 3 board, laid out as docs/design/design-age3-stellaire.md section 1 says: the Sun in the middle, the capture
/// ring where each player owns an arc of Segment slots and a Great Beam slot, each player's Stellar Forge just beyond,
/// and in every gap between two neighbours a rocky planet and a gas giant; the asteroid belt around, the Earth as a
/// landmark only. Two seats: mirror symmetry, north against south. Three or four: rotational symmetry, and in 2v2 the
/// allies sit side by side. Nothing orbits: a board must keep still.
/// </summary>
public sealed partial class SolarBoard : Board
{
    public static readonly Vector3 Sun = new(120, 0, 120);
    public const float SunRadius = 12f, RingInner = 16f, RingOuter = 30f, ForgeOrbit = 36f, EarthOrbit = 44f;
    public const float RockyOrbit = 56f, BeltInner = 70f, BeltOuter = 80f, BeltMiddle = 75f, GiantOrbit = 95f;
    private const float SlotPitch = 3f, BeamRadius = 23.5f;
    // Three rows of 2 x 2 slots inside the 16-30 ring, 24 per player: 7, 8 and 9 from the inside out.
    private static readonly (float Radius, int Count)[] Rows = [(19.5f, 7), (23.5f, 8), (27.5f, 9)];
    private static readonly string[] Rockies = ["Mercure", "Mars", "Cérès", "Vénus"];
    private static readonly string[] Giants = ["Jupiter", "Saturne", "Uranus", "Neptune"];
    private static readonly Color Flux = new(1f, 0.92f, 0.55f);

    // Duel landmarks, read by the guided tour (--proto space-board): Mars and Jupiter in the east gap.
    public static readonly Vector3 MarsAt = Polar(Sun, RockyOrbit, 0f);
    public static readonly Vector3 JupiterAt = Polar(Sun, GiantOrbit, 0f);
    public static readonly Vector3 EarthAt = Polar(Sun, EarthOrbit, Mathf.Pi + 0.3f);
    public static readonly Vector3 HomeForge = Polar(Sun, ForgeOrbit, -Mathf.Pi / 2);
    public static readonly Vector3 FirstDeposit = Polar(Sun, BeltMiddle, -Mathf.Pi / 2 + DepositSpread(2));
    public static readonly Vector3 TourFleetAt = MarsAt + new Vector3(-6f, 0, -16f);

    /// <summary>A seat of the ring: who sits there, its team (allies sit side by side) and the angle of its arc.</summary>
    public sealed record Seat(int Owner, string Name, int Team, float Angle);

    private sealed class Slot
    {
        public required Vector3 Position { get; init; }
        public required float Angle { get; init; }
        public required int Owner { get; init; }
        public Node3D? Built { get; set; }
        public float Hull { get; set; } = 1f;
    }

    private readonly SolarScene _scene;
    private readonly Seat[] _seats;
    private readonly List<Slot> _slots = new();
    private readonly List<Craft> _raiders = new();
    private Node3D _sunHalo = null!;
    private float _clock;

    public SolarBoard() : this(2, SolarScene.Tour) { }

    /// <summary>A board for 2 to 4 seats; with <paramref name="twoTeams"/> and 4 seats, a 2v2 with the allies side by side.</summary>
    public SolarBoard(int seats, SolarScene scene, bool twoTeams = false)
    {
        _scene = scene;
        int[] owners = seats == 4 && twoTeams ? [0, 2, 1, 3] : Enumerable.Range(0, seats).ToArray();
        _seats = owners.Select((o, k) => new Seat(o, SeatName(o), twoTeams ? k / 2 : k, SeatAngle(k, seats))).ToArray();
    }

    public IReadOnlyList<Seat> Seats => _seats;

    /// <summary>Team of each owner, indexed by owner: the game's per-side colours (allies green, enemies red) come from it.</summary>
    public int[] TeamsByOwner => _seats.OrderBy(s => s.Owner).Select(s => s.Team).ToArray();
    public override int Age => 3;
    public override string MapName => "Système solaire";
    public override Vector2 Size => new(240, 240);
    public override float MinZoom => 16f;
    public override float MaxZoom => 270f;
    public override float ShipSpeed => 12f;
    public override string ShipName => "corvette";
    public override (string Name, Color Colour)[] Resources =>
    [
        ("Flux", Flux), ("Mat. avancés", StockStyle.AdvancedMaterials), ("Hélium-3", StockStyle.Helium3), ("Calcul", StockStyle.Compute),
    ];

    /// <summary>Share of the Sun the player captures: 1 % per Segment standing.</summary>
    public int SunShare => _slots.Count(s => s.Owner == 0 && s.Built != null);

    public static string SeatName(int owner) => owner switch
    {
        0 => "Vous",
        1 => "Chine",
        _ => $"{(owner % 2 == 0 ? "États-Unis" : "Chine")} {owner + 1}",
    };

    private int N => _seats.Length;
    private float Half => Mathf.Pi / N;
    private static float SeatAngle(int k, int n) => -Mathf.Pi / 2 + k * Mathf.Tau / n;
    private static float DepositSpread(int n) => 0.55f * Mathf.Pi / n;
    private float GapAngle(int k) => _seats[k].Angle + Half;

    /// <summary>Which edge of its arc faces an enemy neighbour: +1 towards the next seat, -1 towards the previous one.</summary>
    private int BeamSide(int k)
    {
        if (N == 2) return k == 0 ? 1 : -1; // mirror: both beams face the east gap, as their arcs mirror each other
        bool nextEnemy = _seats[(k + 1) % N].Team != _seats[k].Team;
        return nextEnemy ? 1 : -1;
    }

    protected override void Build()
    {
        Stock["Flux"] = 1840;
        Stock["Mat. avancés"] = 960;
        Stock["Hélium-3"] = 310;
        Stock["Calcul"] = 420;
        BuildSun();
        Orbit(EarthOrbit, new Color(0.45f, 0.7f, 1f, 0.22f), 0.22f);
        Orbit(RockyOrbit, new Color(0.6f, 0.68f, 0.85f, 0.13f), 0.16f);
        Orbit(GiantOrbit, new Color(0.6f, 0.68f, 0.85f, 0.13f), 0.16f);
        BuildRing();
        for (int k = 0; k < N; k++) BuildSeat(k);
        for (int k = 0; k < N; k++) BuildGap(k);
        BuildBelt();
        BuildEarth();
        switch (_scene)
        {
            case SolarScene.Tour: BuildTour(); break;
            case SolarScene.Map: BuildFleets(); break;
            case SolarScene.Battle: BuildRaid(); break;
        }
    }

    // The Sun and the capture ring ------------------------------------------------------------------------------

    private void BuildSun()
    {
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 8.5f, Height = 17 }, Position = Sun, MaterialOverride = SpaceKit.Emissive(new Color(1f, 0.78f, 0.4f), 3f) });
        _sunHalo = SpaceKit.Glow(36, new Color(1f, 0.68f, 0.32f, 0.75f));
        _sunHalo.Position = Sun;
        AddChild(_sunHalo);
        AddChild(new OmniLight3D { Position = Sun + new Vector3(0, 8, 0), OmniRange = 400, OmniAttenuation = 0.15f, LightEnergy = 2.2f, LightColor = new Color(1f, 0.93f, 0.82f) });
        // Nothing crosses the Sun: the edge of what ships may enter, rayon 12.
        Orbit(SunRadius, new Color(1f, 0.55f, 0.25f, 0.55f), 0.3f);
        Landmarks.Add((Sun, new Color(1f, 0.8f, 0.4f), SunRadius));
    }

    private void BuildRing()
    {
        Orbit(RingInner, Flux with { A = 0.35f }, 0.18f);
        Orbit(RingOuter, Flux with { A = 0.35f }, 0.18f);
        for (int k = 0; k < N; k++)
        {
            var team = Palette.TeamColor(_seats[k].Owner);
            float a = _seats[k].Angle, margin = 1.2f / RingOuter;
            AddChild(Arc(RingInner, RingOuter, a - Half + margin, a + Half - margin, team with { A = 0.09f }));
            AddChild(Arc(RingOuter - 0.25f, RingOuter + 0.25f, a - Half + margin, a + Half - margin, team with { A = 0.6f }));
            AddChild(Arc(RingInner - 0.2f, RingInner + 0.2f, a - Half + margin, a + Half - margin, team with { A = 0.45f }));
        }
    }

    /// <summary>The gap that no Great Beam faces (the west in a duel, the allies' gap in 2v2), or the last one: the Earth's.</summary>
    private int FreeGap => Enumerable.Range(0, N).Where(g => BeamSide(g) != 1 && BeamSide((g + 1) % N) != -1).DefaultIfEmpty(N - 1).First();

    private void BuildSeat(int k)
    {
        var seat = _seats[k];
        int side = BeamSide(k);
        var team = Palette.TeamColor(seat.Owner);
        // The slots huddle in the middle of the arc, shifted away from the Great Beam's edge.
        float shift = -side * 2.5f;
        int index = 0;
        foreach (var (radius, count) in Rows)
        {
            float step = SlotPitch / radius;
            for (int i = 0; i < count; i++)
            {
                float a = seat.Angle + shift / radius + (i - (count - 1) / 2f) * step;
                var slot = new Slot { Position = Polar(Sun, radius, a), Angle = a, Owner = seat.Owner };
                _slots.Add(slot);
                AddChild(Square(slot.Position, a, 2f, team, empty: true));
                if (Builds(index++, radius)) BuildSegment(slot);
            }
        }
        float beamAngle = seat.Angle + side * (Half - 4.2f / BeamRadius);
        var beam = Polar(Sun, BeamRadius, beamAngle);
        AddChild(Square(beam, beamAngle, 4f, team, empty: true, rim: new Color(1f, 0.86f, 0.4f, 0.95f)));
        var star = SpaceKit.Glow(2.2f, new Color(1f, 0.86f, 0.4f, 0.9f));
        star.Position = beam + new Vector3(0, 0.2f, 0);
        AddChild(star);
        if (seat.Owner == 0)
        {
            var beamName = Name3D("Votre Grand Faisceau", beam + new Vector3(0, 0.4f, 0), new Color(1f, 0.88f, 0.5f), 13);
            beamName.Offset = new Vector2(0, 18);
        }

        var forge = Polar(Sun, ForgeOrbit, seat.Angle);
        Holders.Add(seat.Owner);
        Territory(forge, 6.5f, seat.Owner);
        var station = BoardKit.Station(seat.Owner, 2.6f);
        station.Position = forge with { Y = 1.2f };
        station.RotationDegrees = new Vector3(14, Mathf.RadToDeg(-seat.Angle), 0);
        AddChild(station);
        Landmarks.Add((forge, team, 3.2f));
        // Away from the ring on screen: above the northern Forge, below every other one, never across the station.
        bool northern = -Mathf.Sin(seat.Angle) > 0.7f;
        var label = Name3D($"Forge stellaire\n{seat.Name}", forge + (northern ? new Vector3(0, 0, -6f) : new Vector3(Mathf.Cos(seat.Angle) * 4f, 0, 10f)), team.Lightened(0.45f), 16);
        label.Offset = new Vector2(0, 8);
    }

    /// <summary>How much of the swarm stands already: a third of the slots on the map, most of them in the raid.</summary>
    private bool Builds(int index, float radius) => _scene switch
    {
        SolarScene.Battle => radius > 20f,
        _ => radius > 20f && radius < 25f || radius > 25f && index % 3 == 0,
    };

    private void BuildSegment(Slot slot)
    {
        var root = new Node3D { Position = slot.Position with { Y = 0.15f } };
        var frame = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(2f, 0.12f, 2f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.TeamColor(slot.Owner), Roughness = 0.5f },
            Rotation = new Vector3(0, -slot.Angle, 0),
        };
        root.AddChild(frame);
        // A hexagonal mirror tilted towards the Sun, the brightest thing on the ring after the Sun itself.
        var mirror = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.62f, BottomRadius = 0.62f, Height = 0.08f, RadialSegments = 6 },
            MaterialOverride = SpaceKit.Emissive(new Color(1f, 0.9f, 0.62f), 0.45f),
            Position = new Vector3(0, 0.35f, 0),
        };
        var toSun = (Sun - slot.Position).Normalized();
        mirror.Basis = new Basis(toSun.Cross(Vector3.Up).Normalized(), -0.55f);
        root.AddChild(mirror);
        AddChild(root);
        slot.Built = root;
        Landmarks.Add((slot.Position, Palette.TeamColor(slot.Owner).Lightened(0.2f), 0.9f));
    }

    // Planets, belt and Earth ---------------------------------------------------------------------------------

    private void BuildGap(int k)
    {
        float g = GapAngle(k);
        var radial = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g));
        var tangent = new Vector3(-radial.Z, 0, radial.X);
        (string rocky, string giant) = N == 2 ? (k == 0 ? ("Mars", "Jupiter") : ("Vénus", "Saturne")) : (Rockies[k % 4], Giants[k % 4]);

        var rockyAt = Sun + radial * RockyOrbit;
        var (rLow, rHigh) = RockyTones(rocky);
        Body(rocky, rockyAt, 3.2f, rLow, rHigh, 0f);
        foreach (float s in new[] { -1f, 1f })
        foreach (float r in new[] { -0.45f, 0.45f })
        {
            float a = s * (Mathf.Pi / 2 + r);
            Deposit(rockyAt + (radial * Mathf.Cos(a) + tangent * Mathf.Sin(a)) * 5.6f, "Mat. avancés", StockStyle.AdvancedMaterials, (int)(a * 10));
        }

        var giantAt = Sun + radial * GiantOrbit;
        var (gLow, gHigh) = GiantTones(giant);
        Body(giant, giantAt, 7.5f, gLow, gHigh, 12f);
        if (giant == "Saturne")
        {
            var rings = SpaceKit.Ring(10.4f, 3f, new Color(0.85f, 0.78f, 0.6f, 0.45f), 128);
            rings.Position = giantAt;
            rings.RotationDegrees = new Vector3(8, 0, 4);
            AddChild(rings);
        }
        // Two moons, one on each side, so that both neighbours stand as far from the helium-3.
        foreach (float s in new[] { -1f, 1f })
        {
            var moon = giantAt + tangent * s * 9.6f - radial * 2f;
            var m = BoardKit.Planet(1.3f, new Color(0.5f, 0.5f, 0.52f), new Color(0.78f, 0.76f, 0.72f), (int)(s * 7) + k * 13);
            m.Position = moon;
            AddChild(m);
            var gas = new Field { Position = moon - radial * 2.6f, Resource = "Hélium-3" };
            Fields.Add(gas);
            var cloud = SpaceKit.Glow(6.5f, StockStyle.Helium3 with { A = 0.75f });
            cloud.Position = gas.Position;
            AddChild(cloud);
            Landmarks.Add((gas.Position, StockStyle.Helium3, 1.2f));
        }
    }

    private void Body(string name, Vector3 at, float radius, Color low, Color high, float bands)
    {
        var planet = BoardKit.Planet(radius, low, high, name.Length * 31 + name[0], bands);
        planet.Position = at;
        AddChild(planet);
        var label = Name3D(name, at + new Vector3(0, radius + 1.6f, 0), new Color(0.86f, 0.88f, 0.92f), 18);
        label.Offset = new Vector2(0, 6 + radius * 2f);
        Landmarks.Add((at, low.Lerp(high, 0.5f), radius));
    }

    private static (Color, Color) RockyTones(string name) => name switch
    {
        "Mars" => (new Color(0.55f, 0.25f, 0.14f), new Color(0.85f, 0.5f, 0.3f)),
        "Vénus" => (new Color(0.78f, 0.6f, 0.36f), new Color(0.95f, 0.86f, 0.6f)),
        "Cérès" => (new Color(0.4f, 0.4f, 0.42f), new Color(0.66f, 0.64f, 0.62f)),
        _ => (new Color(0.45f, 0.42f, 0.4f), new Color(0.68f, 0.64f, 0.6f)),
    };

    private static (Color, Color) GiantTones(string name) => name switch
    {
        "Jupiter" => (new Color(0.62f, 0.45f, 0.32f), new Color(0.93f, 0.85f, 0.72f)),
        "Saturne" => (new Color(0.75f, 0.65f, 0.45f), new Color(0.95f, 0.88f, 0.66f)),
        "Uranus" => (new Color(0.45f, 0.72f, 0.78f), new Color(0.7f, 0.9f, 0.92f)),
        _ => (new Color(0.22f, 0.36f, 0.75f), new Color(0.5f, 0.66f, 0.95f)),
    };

    private void BuildBelt()
    {
        AddChild(BoardKit.Rocks(1500, Sun, BeltInner, BeltOuter, 0.25f, 1.3f, new Color(0.5f, 0.46f, 0.42f), 11));
        // The same three rich deposits in front of each sector.
        foreach (var seat in _seats)
        foreach (float f in new[] { -1f, 0f, 1f })
            Deposit(Polar(Sun, BeltMiddle, seat.Angle + f * DepositSpread(N)), "Mat. avancés", StockStyle.AdvancedMaterials, (int)(seat.Angle * 10 + f * 3));
        float at = _seats[0].Angle + Mathf.Pi + Half * 0.5f;
        Name3D("Ceinture d'astéroïdes", Polar(Sun, BeltOuter + 2.5f, at), new Color(0.85f, 0.75f, 0.6f), 16);
    }

    private void Deposit(Vector3 at, string resource, Color colour, int seed)
    {
        Fields.Add(new Field { Position = at, Resource = resource });
        var d = BoardKit.Deposit(colour, seed);
        d.Position = at;
        d.Scale = Vector3.One * 1.5f;
        AddChild(d);
        Landmarks.Add((at, colour, 0.8f));
    }

    private void BuildEarth()
    {
        var at = Polar(Sun, EarthOrbit, GapAngle(FreeGap) + 0.3f);
        var earth = new Space.Earth(2.6f, (Sun - at).Normalized(), clouds: true, regions: false, detail: 4) { Position = at };
        earth.RotationDegrees = new Vector3(-40, 80, 0);
        AddChild(earth);
        Landmarks.Add((at, new Color(0.35f, 0.6f, 0.95f), 2.6f));
        Name3D("Terre", at + new Vector3(0, 4f, 0), new Color(0.6f, 0.8f, 1f), 15);
    }

    // Units of each scene ---------------------------------------------------------------------------------------

    private void BuildFleets()
    {
        foreach (var seat in _seats)
        {
            var forge = Polar(Sun, ForgeOrbit, seat.Angle);
            var deposit = Fields.MinBy(f => f.Position.DistanceSquaredTo(Polar(Sun, BeltMiddle, seat.Angle)))!;
            for (int i = 0; i < 3; i++) SpawnHarvester(seat.Owner, deposit, forge, 0.15f + i * 0.3f);
            var outward = new Vector3(Mathf.Cos(seat.Angle), 0, Mathf.Sin(seat.Angle));
            var across = new Vector3(-outward.Z, 0, outward.X);
            for (int i = 0; i < 4; i++)
                Spawn(seat.Owner, CraftRole.Warship, forge + outward * 9f + across * ((i - 1.5f) * 2.6f), 1.1f).Face(outward, 1f);
        }
    }

    private void BuildTour()
    {
        foreach (var seat in _seats)
        {
            var forge = Polar(Sun, ForgeOrbit, seat.Angle);
            foreach (float f in new[] { -1f, 0f, 1f })
            {
                var deposit = Fields.MinBy(x => x.Position.DistanceSquaredTo(Polar(Sun, BeltMiddle, seat.Angle + f * DepositSpread(2))))!;
                for (int i = 0; i < 2; i++) SpawnHarvester(seat.Owner, deposit, forge, 0.2f + i * 0.4f + f * 0.1f);
            }
        }
        // The player's main fleet waits north of Mars, China's guards Jupiter from the south.
        for (int i = 0; i < 9; i++) Spawn(0, CraftRole.Warship, TourFleetAt + new Vector3(i % 3 * 2.6f, 0, i / 3 * 2.6f), 1.1f);
        for (int i = 0; i < 7; i++) Spawn(1, CraftRole.Warship, JupiterAt + new Vector3(-8 - i % 3 * 2.6f, 0, 11 + i / 3 * 2.6f), 1.1f);
        AddPortal(EarthAt + new Vector3(0, 0, 5f), 1, "Descendre : orbite terrestre (âge 2)");
    }

    /// <summary>A Chinese raid on the east part of the player's swarm, and the Forge's corvettes coming to meet it.</summary>
    private void BuildRaid()
    {
        var mine = _slots.Where(s => s.Owner == 0 && s.Built != null).OrderByDescending(s => s.Angle).ToList();
        // The first Segments of the east edge already fell: scorched slots.
        foreach (var s in mine.Where((_, i) => i % 4 == 0).Take(3)) Wreck(s, instant: true);
        var forge = Polar(Sun, ForgeOrbit, _seats[0].Angle);
        for (int i = 0; i < 5; i++)
        {
            var raider = Spawn(1, CraftRole.Warship, Polar(Sun, 31.5f + i % 2 * 2.2f, -1.02f + i * 0.07f), 0.95f);
            raider.Speed = ShipSpeed * 1.5f;
            raider.SinceShot = i * 0.14f;
            _raiders.Add(raider);
        }
        for (int i = 0; i < 4; i++)
        {
            var escort = Spawn(1, CraftRole.Warship, Polar(Sun, 41f + i / 2 * 2.6f, -0.62f + i % 2 * 0.07f), 1.15f);
            escort.Target = Polar(Sun, 36.5f + i / 2 * 2.6f, -0.86f + i % 2 * 0.07f);
        }
        for (int i = 0; i < 6; i++)
        {
            var defender = Spawn(0, CraftRole.Warship, forge + new Vector3(-9f + i % 3 * 2.6f, 0, -7f + i / 3 * 2.6f), 1.1f);
            defender.Target = Polar(Sun, 37f + i / 3 * 2.6f, -1.2f + i % 3 * 0.07f);
            defender.Selected = true;
        }
        var deposit = Fields.MinBy(f => f.Position.DistanceSquaredTo(Polar(Sun, BeltMiddle, -Mathf.Pi / 2)))!;
        for (int i = 0; i < 3; i++) SpawnHarvester(0, deposit, forge, 0.2f + i * 0.3f);
    }

    protected override void Animate(float dt)
    {
        _clock += dt;
        _sunHalo.Scale = Vector3.One * (1f + Mathf.Sin(_clock * 1.7f) * 0.02f);
        foreach (var raider in _raiders.Where(r => r.Health > 0 && r.IsInsideTree()))
        {
            var prey = _slots.Where(s => s.Owner == 0 && s.Built != null).MinBy(s => s.Position.DistanceSquaredTo(raider.Position));
            if (prey == null) continue;
            var outward = (prey.Position - Sun).Normalized();
            if (raider.Position.DistanceTo(prey.Position) > 6.5f)
            {
                raider.Target = prey.Position + outward * 4.5f + new Vector3(raider.Size, 0, 0);
                continue;
            }
            raider.Target = null;
            raider.Face((prey.Position - raider.Position).Normalized(), dt);
            raider.SinceShot += dt;
            if (raider.SinceShot < 0.7f) continue;
            raider.SinceShot = 0;
            Beam(raider.Position, prey.Position + new Vector3(0, 0.4f, 0), Palette.TeamColor(1).Lightened(0.45f));
            prey.Hull -= 0.12f;
            if (prey.Hull <= 0) Wreck(prey, instant: false);
        }
    }

    private void Wreck(Slot slot, bool instant)
    {
        if (slot.Built == null) return;
        slot.Built.QueueFree();
        slot.Built = null;
        Landmarks.RemoveAll(l => l.Position == slot.Position && l.Radius < 1f);
        var scorch = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(1.6f, 1.6f) },
            MaterialOverride = SpaceKit.Flat(new Color(0.12f, 0.08f, 0.06f, 0.9f)),
            Position = slot.Position with { Y = 0.06f },
            Rotation = new Vector3(0, -slot.Angle + 0.4f, 0),
        };
        AddChild(scorch);
        if (!instant) Effect(SpaceKit.Glow(5f, new Color(1f, 0.65f, 0.3f)), slot.Position, 0.9f, grow: true);
        else
        {
            var ember = SpaceKit.Glow(2.4f, new Color(1f, 0.45f, 0.2f, 0.6f));
            ember.Position = slot.Position with { Y = 0.3f };
            AddChild(ember);
        }
    }

    // Drawing helpers ------------------------------------------------------------------------------------------

    private void Orbit(float radius, Color colour, float width)
    {
        var ring = SpaceKit.Ring(radius, width, colour, 256);
        ring.Position = Sun with { Y = 0.02f };
        AddChild(ring);
    }

    /// <summary>A slot on the board: a team-coloured square with a dark centre, turned along the ring.</summary>
    private static Node3D Square(Vector3 at, float angle, float size, Color team, bool empty, Color? rim = null)
    {
        var root = new Node3D { Position = at with { Y = 0.04f }, Rotation = new Vector3(0, -angle, 0) };
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(size, size) }, MaterialOverride = SpaceKit.Flat(rim ?? team with { A = 0.75f }) });
        if (empty)
        {
            float inner = size - (rim != null ? 0.5f : 0.45f);
            root.AddChild(new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(inner, inner) },
                MaterialOverride = SpaceKit.Flat(team.Darkened(0.6f) with { A = 0.85f }),
                Position = new Vector3(0, 0.01f, 0),
            });
        }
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
