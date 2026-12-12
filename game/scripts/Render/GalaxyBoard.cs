using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Prototypes.Space;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// Draws the galactic arm (age 4, lot 5a of plan-technique-age4.md) in place of <see cref="TerrainBuilder"/>, in the
/// spirit of <see cref="SolarBoard"/>: the black hole in the middle and its accretion disk, the stars by type (colour,
/// size, halo) each with its capture disk in a gradient, the dead stars, the nebulae and the ruins, over a faint band
/// of background stars. Everything is read from the theatre (<see cref="Theatre.Stars"/>, <see cref="GalaxyGeometry"/>,
/// its ruin sites), and nothing tells the players apart: no coloured zone, no name, no grid (decision 78,
/// retours de partie 13 and 16). The whole board lies under the black fog until a ship sees it, like an Age of map one explores.
/// </summary>
public static class GalaxyBoard
{
    private static readonly Color HoleGlow = new(1f, 0.62f, 0.28f);
    private static readonly Color RuinGlow = new(0.35f, 0.95f, 0.85f);
    /// <summary>One muted family, far from the players' colours: a violet, a dusk blue, a grey teal.</summary>
    private static readonly Color[] NebulaTones =
    [
        new(0.52f, 0.42f, 0.78f),
        new(0.38f, 0.5f, 0.78f),
        new(0.4f, 0.62f, 0.66f),
    ];

    /// <summary>The colour of a star of this kind, on the board and on the minimap.</summary>
    public static Color StarColour(StarKind kind) => kind switch
    {
        StarKind.RedDwarf => new Color(1f, 0.46f, 0.3f),
        StarKind.BlueGiant => new Color(0.62f, 0.78f, 1f),
        _ => new Color(1f, 0.84f, 0.5f),
    };

    public static Node3D Build(Theatre theatre)
    {
        var map = theatre.Map;
        var g = theatre.Galaxy ?? throw new InvalidOperationException("The galaxy board needs the galaxy's geometry.");
        var hole = new Vector3(theatre.Hub.X, 0, theatre.Hub.Y);
        var root = new Node3D { Name = "GalaxyBoard" };
        root.AddChild(SpaceBoard.Plate(new Vector2(map.Width, map.Height), grid: false));
        root.AddChild(Backdrop(map, hole, theatre.Stars.Count > 0 ? theatre.Stars[0].Centre.TileX * 131 + theatre.Stars[0].Centre.TileY : 0));
        var blackHole = new Node3D { Name = "BlackHoleGroup" };
        AddBlackHole(blackHole, hole, g);
        root.AddChild(Gated(blackHole, hole, g.AccretionOuter));
        for (int i = 0; i < theatre.Stars.Count; i++)
        {
            var star = Star(theatre.Stars[i], i);
            root.AddChild(Gated(star, star.Position, theatre.Stars[i].Outer));
        }
        for (int i = 0; i < g.DeadStars.Count; i++)
        {
            var dead = DeadStar(g.DeadStars[i], i);
            root.AddChild(Gated(dead, dead.Position, g.DeadStars[i].Radius + 1));
        }
        // The generator lists each exit's nebulae in turn: the rank within its exit picks the tone, so that the same
        // nebula looks the same to every player and no exit's are told apart by colour.
        int perSeat = Math.Max(1, g.Nebulae.Count / Math.Max(1, theatre.Exits.Count));
        for (int i = 0; i < g.Nebulae.Count; i++)
        {
            var nebula = Nebula(g.Nebulae[i], i, i % perSeat);
            root.AddChild(Gated(nebula, nebula.Position, g.Nebulae[i].Radius));
        }
        int ruin = 0;
        foreach (var site in theatre.Sites.Where(s => s.Kind == SiteKind.Ruin))
        {
            var node = Ruin(site, ruin++);
            root.AddChild(Gated(node, node.Position, site.Size));
        }
        return root;
    }

    /// <summary>Meta key of a piece of scenery drawn only once the player has explored part of it (WorldView).</summary>
    public const string SeenWithin = "seen_within";

    /// <summary>
    /// Hides a piece of scenery until a tile of the disk of <paramref name="radius"/> tiles around <paramref name="at"/>
    /// has been explored (<see cref="WorldView"/> reveals it). The fog already draws black over it, but its thin bright
    /// edges still showed through as specks at the widest zoom, and would tell where every star lies (decision 78).
    /// </summary>
    private static Node3D Gated(Node3D node, Vector3 at, float radius)
    {
        node.SetMeta(SeenWithin, new Vector3(at.X, at.Z, radius));
        node.Visible = false;
        return node;
    }

    // The black hole ---------------------------------------------------------------------------------------------

    /// <summary>
    /// A black sphere over the blocked tiles, a thin bright photon ring at its edge, and the accretion disk where its
    /// deposits lie: white-hot at the inner edge, cooling to a dark red at the outer one.
    /// </summary>
    private static void AddBlackHole(Node3D root, Vector3 hole, GalaxyGeometry g)
    {
        var disk = new Node3D { Name = "AccretionDisk", Position = hole };
        float middle = (g.AccretionInner + g.AccretionOuter) / 2f;
        disk.AddChild(Annulus(g.AccretionInner, middle, new Color(1f, 0.92f, 0.74f, 0.62f), new Color(1f, 0.55f, 0.24f, 0.4f), 0.03f));
        disk.AddChild(Annulus(middle, g.AccretionOuter, new Color(1f, 0.55f, 0.24f, 0.4f), new Color(0.6f, 0.12f, 0.08f, 0f), 0.03f));
        // The gap between the horizon and the disk: a faint glow, so the hole reads as a hole and not a black planet.
        disk.AddChild(Annulus(g.BlackHoleRadius, g.AccretionInner, HoleGlow with { A = 0.3f }, new Color(1f, 0.9f, 0.7f, 0.55f), 0.02f));
        root.AddChild(disk);
        root.AddChild(new MeshInstance3D
        {
            // Flattened: seen from the camera's tilt, a full sphere would hide the far half of the photon ring like a planet.
            Name = "BlackHole", Mesh = new SphereMesh { Radius = g.BlackHoleRadius + 0.3f, Height = 0.7f * g.BlackHoleRadius, RadialSegments = 96, Rings = 24 }, Position = hole,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0, 0, 0), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        var photon = SpaceKit.Ring(g.BlackHoleRadius + 0.6f, 0.7f, new Color(1f, 0.86f, 0.62f, 0.9f), 192);
        photon.Name = "PhotonRing";
        photon.Position = hole with { Y = 0.05f };
        root.AddChild(photon);
        root.AddChild(new OmniLight3D { Position = hole + new Vector3(0, 6, 0), OmniRange = g.AccretionOuter + 14, OmniAttenuation = 0.6f, LightEnergy = 1.4f, LightColor = HoleGlow });
    }

    // Stars ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// A star: its glowing body (a touch bigger than its blocked tiles), a halo by type, and its capture disk, two edges
    /// and a fill that fades outward as a Collector's yield falls from the inner edge to the outer one.
    /// </summary>
    private static Node3D Star(StarDisk star, int index)
    {
        var colour = StarColour(star.Kind);
        var root = new Node3D { Name = $"Star{index}", Position = SimBridge.ToWorld(star.Centre) };
        float body = star.Body + 0.35f;
        root.AddChild(new MeshInstance3D
        {
            Name = "Body", Mesh = new SphereMesh { Radius = body, Height = 2 * body, RadialSegments = 24, Rings = 12 },
            MaterialOverride = SpaceKit.Emissive(colour, 1.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        var glow = SpaceKit.Glow(body * 5f + 3f, colour with { A = 0.5f });
        glow.Name = "Glow";
        root.AddChild(glow);
        var inner = SpaceKit.Ring(star.Inner, 0.14f, colour with { A = 0.4f }, 96);
        inner.Name = "DiskInner";
        inner.Position = new Vector3(0, 0.02f, 0);
        root.AddChild(inner);
        var outer = SpaceKit.Ring(star.Outer, 0.14f, colour with { A = 0.32f }, 128);
        outer.Name = "DiskOuter";
        outer.Position = new Vector3(0, 0.02f, 0);
        root.AddChild(outer);
        var fill = Annulus(star.Inner, star.Outer, colour with { A = 0.17f }, colour with { A = 0.04f }, 0.03f);
        fill.Name = "Fill";
        root.AddChild(fill);
        root.AddChild(new OmniLight3D { Name = "Light", Position = new Vector3(0, 3, 0), OmniRange = star.Outer + 8, OmniAttenuation = 0.8f, LightEnergy = 1.2f, LightColor = colour });
        return root;
    }

    /// <summary>
    /// A star's look as its siphon goes (lot 6e, Simulation.Siphon.cs): its disk edges in the warning red while it is
    /// siphoned, and once out a cold cinder like the dead stars, without light, glow or disk fill. Every player sees it:
    /// a star goes out for everyone.
    /// </summary>
    public static void ShowSiphon(Node3D board, int index, StarDisk star, bool extinct)
    {
        if (board.GetNodeOrNull<Node3D>($"Star{index}") is not { } root) return;
        var colour = extinct ? new Color(0.45f, 0.5f, 0.62f) : new Color(1f, 0.3f, 0.22f);
        if (root.GetNodeOrNull<MeshInstance3D>("DiskInner") is { } inner) inner.MaterialOverride = SpaceKit.Flat(colour with { A = extinct ? 0.18f : 0.55f });
        if (root.GetNodeOrNull<MeshInstance3D>("DiskOuter") is { } outer) outer.MaterialOverride = SpaceKit.Flat(colour with { A = extinct ? 0.12f : 0.45f });
        foreach (var name in new[] { "Glow", "Fill", "Light" })
            if (root.GetNodeOrNull<Node3D>(name) is { } part) part.Visible = !extinct;
        if (root.GetNodeOrNull<MeshInstance3D>("Body") is { } body)
            body.MaterialOverride = extinct ? DeadStarMaterial() : SpaceKit.Emissive(StarColour(star.Kind), 1.5f);
    }

    private static StandardMaterial3D DeadStarMaterial() => new()
    {
        AlbedoColor = new Color(0.16f, 0.16f, 0.2f), Roughness = 0.85f,
        EmissionEnabled = true, Emission = new Color(0.25f, 0.3f, 0.55f), EmissionEnergyMultiplier = 0.35f,
        RimEnabled = true, Rim = 0.8f, RimTint = 0.6f,
    };

    /// <summary>A dead star: a dark, cold cinder with a dim blue rim, where its deposits of matter lie around it.</summary>
    private static Node3D DeadStar(TileDisk dead, int index)
    {
        var root = new Node3D { Name = $"DeadStar{index}", Position = SimBridge.ToWorld(dead.Centre) };
        float r = dead.Radius - 0.4f;
        root.AddChild(new MeshInstance3D
        {
            Name = "Body", Mesh = new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 20, Rings = 10 },
            MaterialOverride = DeadStarMaterial(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        var rim = SpaceKit.Ring(r + 0.5f, 0.18f, new Color(0.55f, 0.62f, 0.95f, 0.45f), 64);
        rim.Position = new Vector3(0, 0.03f, 0);
        root.AddChild(rim);
        root.AddChild(SpaceKit.Glow(r * 4f, new Color(0.45f, 0.5f, 0.9f, 0.25f)));
        return root;
    }

    // Nebulae and ruins ----------------------------------------------------------------------------------------

    /// <summary>
    /// A nebula: soft overlapping clouds lying flat on the board, dense enough at the edge of its slow tiles to show
    /// where ships slow down, without a hard line; a few specks of dust inside.
    /// </summary>
    private static Node3D Nebula(TileDisk nebula, int index, int rank)
    {
        var tone = NebulaTones[rank % NebulaTones.Length];
        var root = new Node3D { Name = $"Nebula{index}", Position = SimBridge.ToWorld(nebula.Centre) };
        var rng = new RandomNumberGenerator { Seed = (ulong)(977 + rank * 131 + nebula.Radius) };
        float r = nebula.Radius + 0.5f;
        root.AddChild(Cloud(r * 1.15f, tone with { A = 0.34f }, Vector3.Zero));
        for (int i = 0; i < 3; i++)
        {
            float a = rng.RandfRange(0, Mathf.Tau), d = rng.RandfRange(0.2f, 0.45f) * r;
            var shade = tone.Lerp(NebulaTones[(rank + 1 + i) % NebulaTones.Length], 0.35f);
            root.AddChild(Cloud(r * rng.RandfRange(0.55f, 0.8f), shade with { A = 0.3f }, new Vector3(Mathf.Cos(a) * d, 0.01f * (i + 1), Mathf.Sin(a) * d)));
        }
        root.AddChild(Specks(rng, r * 0.9f, tone.Lightened(0.5f), (int)(r * r * 1.2f)));
        return root;
    }

    /// <summary>
    /// A ruin: the broken ring of an older civilisation's station, a few dark fragments around a faint cyan glyph.
    /// Nameless, and the same for every ruin: the start zone it belongs to is not drawn.
    /// </summary>
    private static Node3D Ruin(TheatreSite site, int index)
    {
        var root = new Node3D { Name = $"Ruin{index}", Position = new Vector3(site.TileX + site.Size / 2f, 0, site.TileY + site.Size / 2f) };
        var rng = new RandomNumberGenerator { Seed = (ulong)(4243 + index * 71) };
        var metal = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.38f, 0.42f), Metallic = 0.6f, Roughness = 0.55f };
        float radius = site.Size / 2f + 0.1f;
        const int pieces = 9;
        for (int i = 0; i < pieces; i++)
        {
            if (i % 4 == 3) continue; // the gaps of a broken ring
            float a = Mathf.Tau * i / pieces + rng.RandfRange(-0.1f, 0.1f);
            var piece = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(rng.RandfRange(0.7f, 1.1f), rng.RandfRange(0.25f, 0.6f), 0.32f) },
                MaterialOverride = metal,
                Position = new Vector3(Mathf.Cos(a) * radius, rng.RandfRange(0.15f, 0.4f), Mathf.Sin(a) * radius),
                Rotation = new Vector3(rng.RandfRange(-0.4f, 0.4f), -a + Mathf.Pi / 2, rng.RandfRange(-0.5f, 0.5f)),
            };
            root.AddChild(piece);
        }
        root.AddChild(new MeshInstance3D
        {
            Name = "Core", Mesh = new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.6f, Height = 0.5f, RadialSegments = 6 },
            MaterialOverride = SpaceKit.Emissive(RuinGlow, 1.6f), Position = new Vector3(0, 0.25f, 0),
        });
        var glyph = SpaceKit.Ring(radius - 0.55f, 0.12f, RuinGlow with { A = 0.6f }, 6);
        glyph.Position = new Vector3(0, 0.04f, 0);
        root.AddChild(glyph);
        root.AddChild(SpaceKit.Glow(site.Size * 2.2f, RuinGlow with { A = 0.35f }));
        return root;
    }

    // The arm behind the board ------------------------------------------------------------------------------------

    /// <summary>
    /// The arm itself, under the see-through plate: thousands of faint background stars, denser along a band that
    /// crosses the map through the black hole, and a few dust clouds on it (after the mock-up's arm, ArmBoard).
    /// Drawn below the board, never in the way of a click; under the fog like the rest.
    /// </summary>
    private static Node3D Backdrop(Map map, Vector3 hole, int seed)
    {
        var root = new Node3D { Name = "Backdrop" };
        // Drawn from the map itself (its first star), so the band changes with the match's seed.
        var rng = new RandomNumberGenerator { Seed = (ulong)(map.Width * 7919 + seed) };
        float w = map.Width, h = map.Height;
        float slope = rng.RandfRange(-0.6f, 0.6f);
        float Band(float x) => hole.Z + slope * (x - hole.X) + h * 0.06f * Mathf.Sin(x / (w * 0.2f));
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new SphereMesh { Radius = 0.07f, Height = 0.14f, RadialSegments = 6, Rings = 3 },
            InstanceCount = (int)(w * h / 28f),
        };
        for (int i = 0; i < mm.InstanceCount; i++)
        {
            float x = rng.RandfRange(0, w);
            float z = i % 3 == 0 ? rng.RandfRange(0, h) : Band(x) + rng.Randfn(0, h * 0.16f);
            float s = rng.RandfRange(0.6f, 1.4f);
            mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * s), new Vector3(x, rng.RandfRange(-6f, -2f), Mathf.Clamp(z, 0, h))));
            var tint = new Color(0.72f, 0.8f, 1f).Lerp(new Color(1f, 0.86f, 0.72f), rng.Randf());
            mm.SetInstanceColor(i, tint * rng.RandfRange(0.3f, 0.85f));
        }
        root.AddChild(new MultiMeshInstance3D
        {
            // Without depth, like the clouds: an opaque speck below the plate gave the fog its own tile, explored, while
            // perspective drew it over a tile never seen, a white dot in the black.
            Name = "ArmStars", Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            },
        });
        int clouds = Mathf.Max(8, (int)(w / 24f));
        for (int i = 0; i < clouds; i++)
        {
            float x = w * (i + 0.5f) / clouds;
            var dust = Cloud(rng.RandfRange(28f, 46f), new Color(0.32f, 0.38f, 0.66f, 0.16f), new Vector3(x, -7f, Mathf.Clamp(Band(x), 0, h)));
            root.AddChild(dust);
        }
        return root;
    }

    // Minimap -------------------------------------------------------------------------------------------------

    /// <summary>
    /// One pixel per tile, bright enough to read under the minimap's fog: dark blue space without a grid, the nebulae
    /// in violet, the accretion disk from white-hot to red around the black hole, each star in its colour with its disk
    /// faintly tinted, the dead stars in grey and the ruins in cyan.
    /// </summary>
    public static Image MinimapImage(Theatre theatre)
    {
        var map = theatre.Map;
        var g = theatre.Galaxy!;
        var img = Image.CreateEmpty(map.Width, map.Height, false, Image.Format.Rgba8);
        var space = new Color(0.07f, 0.09f, 0.17f);
        var nebula = new Color(0.36f, 0.22f, 0.52f);
        var (hx, hy) = theatre.Hub;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var c = map.IsSlow(x, y) ? nebula : space;
                float r = new Vector2(x + 0.5f - hx, y + 0.5f - hy).Length();
                if (r <= g.BlackHoleRadius) c = new Color(0.02f, 0.02f, 0.02f);
                else if (r <= g.AccretionInner) c = new Color(0.55f, 0.3f, 0.12f);
                else if (r <= g.AccretionOuter) c = new Color(1f, 0.85f, 0.6f).Lerp(new Color(0.42f, 0.14f, 0.08f), (r - g.AccretionInner) / (g.AccretionOuter - g.AccretionInner));
                img.SetPixel(x, y, c);
            }
        foreach (var star in theatre.Stars) PaintStar(img, map, star);
        foreach (var dead in g.DeadStars) PaintDisk(img, map, SimBridge.ToWorld(dead.Centre), dead.Radius, (_, _) => new Color(0.45f, 0.46f, 0.55f));
        foreach (var site in theatre.Sites.Where(s => s.Kind == SiteKind.Ruin))
            for (int y = site.TileY; y < site.TileY + site.Size; y++)
                for (int x = site.TileX; x < site.TileX + site.Size; x++)
                    if (map.InBounds(x, y)) img.SetPixel(x, y, new Color(0.3f, 0.85f, 0.78f));
        return img;
    }

    private static void PaintStar(Image img, Map map, StarDisk star)
    {
        var colour = StarColour(star.Kind);
        var at = SimBridge.ToWorld(star.Centre);
        PaintDisk(img, map, at, star.Outer, (x, y) =>
        {
            float r = new Vector2(x + 0.5f - at.X, y + 0.5f - at.Z).Length();
            var under = img.GetPixel(x, y);
            if (r <= star.Body + 0.5f) return colour;
            return r >= star.Inner ? under.Lerp(colour, Mathf.Lerp(0.32f, 0.12f, (r - star.Inner) / Mathf.Max(1f, star.Outer - star.Inner))) : under.Lerp(colour, 0.2f);
        });
    }

    private static void PaintDisk(Image img, Map map, Vector3 centre, int radius, Func<int, int, Color> colour)
    {
        for (int y = (int)centre.Z - radius - 1; y <= (int)centre.Z + radius + 1; y++)
            for (int x = (int)centre.X - radius - 1; x <= (int)centre.X + radius + 1; x++)
            {
                if (!map.InBounds(x, y)) continue;
                if (new Vector2(x + 0.5f - centre.X, y + 0.5f - centre.Z).LengthSquared() > radius * radius) continue;
                img.SetPixel(x, y, colour(x, y));
            }
    }

    // Drawing helpers ------------------------------------------------------------------------------------------

    private static GradientTexture2D? _cloudTexture;

    /// <summary>A soft round cloud lying flat on the board: dense to two thirds of its radius, then fading out.</summary>
    private static MeshInstance3D Cloud(float radius, Color colour, Vector3 at)
    {
        _cloudTexture ??= new GradientTexture2D
        {
            Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f), Width = 128, Height = 128,
            Gradient = new Gradient { Offsets = [0f, 0.55f, 0.85f, 1f], Colors = [new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.7f), new Color(1, 1, 1, 0.22f), new Color(1, 1, 1, 0)] },
        };
        return new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(2 * radius, 2 * radius) },
            Position = at with { Y = at.Y + 0.01f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = _cloudTexture, AlbedoColor = colour,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static MultiMeshInstance3D Specks(RandomNumberGenerator rng, float radius, Color colour, int count)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 4, Rings = 2 }, InstanceCount = count,
        };
        for (int i = 0; i < count; i++)
        {
            float a = rng.RandfRange(0, Mathf.Tau), d = Mathf.Sqrt(rng.Randf()) * radius;
            mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3(Mathf.Cos(a) * d, rng.RandfRange(0.05f, 0.8f), Mathf.Sin(a) * d)));
            mm.SetInstanceColor(i, colour * rng.RandfRange(0.5f, 1f));
        }
        // Additive and without depth: a speck only adds light to its cloud, never punches a dark dot through it.
        return new MultiMeshInstance3D
        {
            Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            },
        };
    }

    /// <summary>
    /// A flat ring from <paramref name="inner"/> to <paramref name="outer"/> tiles around the parent's origin, its colour
    /// fading smoothly from <paramref name="from"/> at the inner edge to <paramref name="to"/> at the outer one.
    /// </summary>
    private static MeshInstance3D Annulus(float inner, float outer, Color from, Color to, float y)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int segments = Mathf.Clamp((int)(outer * 6), 48, 160);
        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.Tau * i / segments, a1 = Mathf.Tau * (i + 1) / segments;
            Vector3 Dir(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 i0 = Dir(a0) * inner, o0 = Dir(a0) * outer, i1 = Dir(a1) * inner, o1 = Dir(a1) * outer;
            foreach (var (p, edge) in new[] { (i0, from), (o0, to), (o1, to), (i0, from), (o1, to), (i1, from) })
            {
                st.SetColor(edge);
                st.AddVertex(p);
            }
        }
        var material = SpaceKit.Flat(Colors.White);
        material.VertexColorUseAsAlbedo = true;
        return new MeshInstance3D
        {
            Mesh = st.Commit(), MaterialOverride = material, Position = new Vector3(0, y, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }
}
