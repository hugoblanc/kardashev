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
/// (<c>game/prototypes/space/Boards/SolarBoard.cs</c>): the Sun, the capture disk around it where the Segments and the
/// Great Beam stand (brighter toward the Sun, where a Segment yields more Flux), the planets and moons, and the asteroid
/// belt. Since lot E1 the system is drawn from the seed: everything here is read from the theatre (its hub and
/// <see cref="SolarGeometry"/>), and nothing tells the players apart, neither a zone nor a name (retours de partie, 17):
/// the start zones lie under the fog until a ship sees them. The Forges, Segments, deposits and ships are entities,
/// drawn by <see cref="WorldView"/> under the fog like on any map; the board only shows what the map is.
/// </summary>
public static class SolarBoard
{
    private static readonly Color Flux = StockStyle.Flux;
    /// <summary>Half the width of the asteroid belt's band of decor, in tiles.</summary>
    private const float BeltHalf = 5f;

    public static Node3D Build(Theatre theatre)
    {
        var map = theatre.Map;
        var geometry = theatre.Solar ?? throw new InvalidOperationException("The solar board needs the system's geometry.");
        var sun = SunAt(theatre);
        var root = new Node3D { Name = "SolarBoard" };
        root.AddChild(SpaceBoard.Plate(new Vector2(map.Width, map.Height)));
        AddSun(root, sun);
        AddCaptureDisk(root, sun, geometry);
        var bodies = geometry.Bodies.Where(b => b.Kind != SolarBodyKind.Sun).ToList();
        foreach (var radius in bodies.Where(b => b.Kind != SolarBodyKind.Moon).Select(b => SimBridge.ToWorld(b.Centre).DistanceTo(sun)).Distinct())
            root.AddChild(Orbit(sun, radius, new Color(0.6f, 0.68f, 0.85f, 0.1f), 0.14f));
        for (int i = 0; i < bodies.Count; i++) root.AddChild(Body(bodies[i], i));
        root.AddChild(BoardKit.Rocks(1100, sun, geometry.BeltRadius - BeltHalf, geometry.BeltRadius + BeltHalf, 0.2f, 0.9f, new Color(0.36f, 0.34f, 0.32f), 11));
        return root;
    }

    private static Vector3 SunAt(Theatre theatre) => new(theatre.Hub.X, 0, theatre.Hub.Y);

    // The Sun and the capture disk ------------------------------------------------------------------------------

    private static void AddSun(Node3D root, Vector3 sun)
    {
        root.AddChild(new MeshInstance3D
        {
            Name = "Sun", Mesh = new SphereMesh { Radius = 8.5f, Height = 17 }, Position = sun,
            MaterialOverride = SpaceKit.Emissive(new Color(1f, 0.78f, 0.4f), 3f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        var halo = SpaceKit.Glow(36, new Color(1f, 0.68f, 0.32f, 0.75f));
        halo.Position = sun;
        root.AddChild(halo);
        root.AddChild(new OmniLight3D { Position = sun + new Vector3(0, 8, 0), OmniRange = 400, OmniAttenuation = 0.15f, LightEnergy = 2.2f, LightColor = new Color(1f, 0.93f, 0.82f) });
        // Nothing crosses the Sun: the edge of what ships may enter.
        root.AddChild(Orbit(sun, Gen.SunRadius, new Color(1f, 0.55f, 0.25f, 0.55f), 0.3f));
    }

    /// <summary>
    /// The capture disk: its two edges in the Flux colour, and a fill that fades from the inner edge to the outer one,
    /// as a Segment's yield falls from 150 % to 60 % (Simulation.SegmentYieldPercent). No seat owns any part of it.
    /// </summary>
    private static void AddCaptureDisk(Node3D root, Vector3 sun, SolarGeometry g)
    {
        var inner = Orbit(sun, g.CaptureInner, Flux with { A = 0.45f }, 0.2f);
        inner.Name = "CaptureInner";
        root.AddChild(inner);
        var outer = Orbit(sun, g.CaptureOuter, Flux with { A = 0.45f }, 0.2f);
        outer.Name = "CaptureOuter";
        root.AddChild(outer);
        const int bands = 8;
        float step = (g.CaptureOuter - g.CaptureInner) / (float)bands;
        for (int i = 0; i < bands; i++)
        {
            float from = g.CaptureInner + i * step;
            var band = Annulus(sun, from, from + step, Flux with { A = Mathf.Lerp(0.16f, 0.04f, i / (float)(bands - 1)) });
            band.Name = $"CaptureBand{i}";
            root.AddChild(band);
        }
    }

    // Planets ----------------------------------------------------------------------------------------------

    /// <summary>A planet or a moon, nameless on the board: the tones follow its kind and its rank, for variety.</summary>
    private static Node3D Body(SolarBody body, int index)
    {
        var at = SimBridge.ToWorld(body.Centre);
        if (body.Kind == SolarBodyKind.Moon)
        {
            var moon = BoardKit.Planet(body.Radius * 1.3f, new Color(0.5f, 0.5f, 0.52f), new Color(0.78f, 0.76f, 0.72f), 7 + index * 13);
            moon.Name = $"Moon{index}";
            moon.Position = at;
            return moon;
        }
        bool giant = body.Kind == SolarBodyKind.Giant;
        var (low, high) = giant ? GiantTones[index % GiantTones.Length] : RockyTones[index % RockyTones.Length];
        // A touch bigger than the blocked disk, as on the mock-up: the edge of the tiles reads under the sphere's limb.
        float radius = body.Radius + (giant ? 0.5f : 0.2f);
        var root = new Node3D { Name = $"{body.Kind}{index}", Position = at };
        root.AddChild(BoardKit.Planet(radius, low, high, 31 * index + (giant ? 5 : 3), giant ? 12f : 0f));
        if (giant && index % 3 == 1)
        {
            var rings = SpaceKit.Ring(radius + 2.9f, 3f, new Color(0.85f, 0.78f, 0.6f, 0.45f), 128);
            rings.RotationDegrees = new Vector3(8, 0, 4);
            root.AddChild(rings);
        }
        return root;
    }

    private static readonly (Color, Color)[] RockyTones =
    [
        (new Color(0.55f, 0.25f, 0.14f), new Color(0.85f, 0.5f, 0.3f)),
        (new Color(0.78f, 0.6f, 0.36f), new Color(0.95f, 0.86f, 0.6f)),
        (new Color(0.4f, 0.4f, 0.42f), new Color(0.66f, 0.64f, 0.62f)),
        (new Color(0.5f, 0.3f, 0.2f), new Color(0.82f, 0.6f, 0.4f)),
    ];

    private static readonly (Color, Color)[] GiantTones =
    [
        (new Color(0.62f, 0.45f, 0.32f), new Color(0.93f, 0.85f, 0.72f)),
        (new Color(0.75f, 0.65f, 0.45f), new Color(0.95f, 0.88f, 0.66f)),
        (new Color(0.45f, 0.72f, 0.78f), new Color(0.7f, 0.9f, 0.92f)),
        (new Color(0.22f, 0.36f, 0.75f), new Color(0.5f, 0.66f, 0.95f)),
    ];

    // Minimap -------------------------------------------------------------------------------------------------

    /// <summary>
    /// One pixel per tile, bright enough to read under the minimap's fog: blue-grey space, the capture disk in Flux gold
    /// (brighter toward the Sun), the belt, the Sun and the planets.
    /// </summary>
    public static Image MinimapImage(Theatre theatre)
    {
        var map = theatre.Map;
        var g = theatre.Solar!;
        var img = Image.CreateEmpty(map.Width, map.Height, false, Image.Format.Rgba8);
        var space = new Color(0.09f, 0.13f, 0.22f);
        var grid = new Color(0.14f, 0.2f, 0.32f);
        var near = new Color(0.42f, 0.36f, 0.18f);
        var belt = new Color(0.22f, 0.21f, 0.23f);
        var bodies = g.Bodies;
        var (hx, hy) = theatre.Hub;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var c = x % 10 == 0 || y % 10 == 0 ? grid : space;
                float r = new Vector2(x + 0.5f - hx, y + 0.5f - hy).Length();
                if (r >= g.CaptureInner && r <= g.CaptureOuter) c = near.Lerp(space, 0.6f * (r - g.CaptureInner) / (g.CaptureOuter - g.CaptureInner));
                else if (Mathf.Abs(r - g.BeltRadius) <= BeltHalf) c = belt;
                bool edge = x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1;
                if (!edge && map.GetTerrain(x, y) != Terrain.Grass) c = BodyColour(bodies, x, y);
                img.SetPixel(x, y, c);
            }
        return img;
    }

    /// <summary>The colour of the body that covers this tile: a rocky planet, a giant, a moon, else the Sun.</summary>
    private static Color BodyColour(IReadOnlyList<SolarBody> bodies, int x, int y)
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

    private static MeshInstance3D Orbit(Vector3 sun, float radius, Color colour, float width)
    {
        var ring = SpaceKit.Ring(radius, width, colour, 256);
        ring.Position = sun with { Y = 0.02f };
        return ring;
    }

    /// <summary>A flat ring from <paramref name="inner"/> to <paramref name="outer"/> tiles around the Sun.</summary>
    private static MeshInstance3D Annulus(Vector3 sun, float inner, float outer, Color colour)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int segments = 160;
        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.Tau * i / segments, a1 = Mathf.Tau * (i + 1) / segments;
            Vector3 Dir(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 i0 = Dir(a0) * inner, o0 = Dir(a0) * outer, i1 = Dir(a1) * inner, o1 = Dir(a1) * outer;
            foreach (var p in new[] { i0, o0, o1, i0, o1, i1 }) st.AddVertex(p);
        }
        return new MeshInstance3D
        {
            Mesh = st.Commit(),
            MaterialOverride = SpaceKit.Flat(colour),
            Position = sun with { Y = 0.03f },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }
}
