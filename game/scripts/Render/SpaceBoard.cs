using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Prototypes.Space;
using Kardashev.Client.Prototypes.Space.Boards;
using Kardashev.Sim.World;

namespace Kardashev.Client.Render;

/// <summary>
/// Draws a space theatre (the orbit at age 2) in place of <see cref="TerrainBuilder"/>: a dark plate with a faint
/// grid, a starry sky, and the celestial bodies found on the map. The simulation marks a body as tiles nobody can
/// cross (plan-technique-age2.md, section 6): the biggest such patch is drawn as the Earth of the mock-up
/// (<c>game/prototypes/space</c>) with its orbit lanes, the others as moons. Nothing here reads a coordinate
/// from the content: the drawing follows the map, whatever the generator puts on it.
/// </summary>
public static class SpaceBoard
{
    /// <summary>A body found on the map: centre and radius in tiles.</summary>
    public readonly record struct Body(Vector2 Centre, float Radius, int Tiles);

    /// <summary>Where the light comes from, as on the mock-up's orbit board.</summary>
    private static readonly Vector3 SunDirection = new Vector3(-1f, 1.4f, 0.6f).Normalized();
    /// <summary>The globe is sunk into the plate like a relief: its cut at the plate matches the blocked tiles.</summary>
    private const float SinkRatio = 0.55f;

    /// <param name="viewer">The local player: its own Petal yard is named as such.</param>
    /// <param name="name">A player's name for the other Petal yards ("Chine").</param>
    public static Node3D Build(Map map, IReadOnlyList<TheatreSite> sites, int viewer, System.Func<int, string> name)
    {
        var root = new Node3D { Name = "SpaceBoard" };
        var size = new Vector2(map.Width, map.Height);
        root.AddChild(Plate(size));
        var bodies = Bodies(map);
        for (int i = 0; i < bodies.Count; i++) root.AddChild(i == 0 ? Globe(bodies[i]) : Moon(bodies[i], i));
        if (bodies.Count > 0) AddLanes(root, bodies[0]);
        foreach (var site in sites)
        {
            var square = Site(site);
            if (SiteLabel(site, viewer, name) is { } label) square.AddChild(label);
            root.AddChild(square);
        }
        return root;
    }

    /// <summary>The text of a site's label, null for the Sunshade's square (nothing to build there yet).</summary>
    public static string? SiteName(TheatreSite site, int viewer, System.Func<int, string> name) => site.Kind switch
    {
        SiteKind.Geostationary => "Orbite géostationnaire",
        SiteKind.LagrangePetal => site.Seat == viewer ? "Votre chantier du Pétale" : $"Chantier du Pétale ({name(site.Seat)})",
        _ => null,
    };

    /// <summary>
    /// A bare translucent square read as a bug in play (retours-partie-hugo.md, point 8): each site says what it is for. The
    /// Petal yard's name stands above the Petal's model, like the Grand Faisceau's in the system; a geostationary slot's
    /// hangs under its square, small, since eight of them ring the globe.
    /// </summary>
    private static Label3D? SiteLabel(TheatreSite site, int viewer, System.Func<int, string> name)
    {
        if (SiteName(site, viewer, name) is not { } text) return null;
        if (site.Kind == SiteKind.Geostationary)
        {
            var slot = SpaceKit.Label(text, new Color(0.62f, 0.86f, 1f, 0.85f), 11);
            slot.Name = "SiteLabel";
            slot.VerticalAlignment = VerticalAlignment.Top;
            slot.Position = new Vector3(0, 0.05f, site.Size / 2f + 0.4f);
            return slot;
        }
        bool own = site.Seat == viewer;
        var label = SpaceKit.Label(text, own ? new Color(1f, 0.88f, 0.5f) : new Color(1f, 0.88f, 0.5f, 0.7f), own ? 13 : 11);
        label.Name = "SiteLabel";
        label.Position = new Vector3(0, 5f, 0);
        label.Offset = new Vector2(0, 10);
        return label;
    }

    /// <summary>The space sky, ambient light and glow of the mock-up's boards, swapped in while a space theatre is shown.</summary>
    public static Godot.Environment Environment()
    {
        var node = SpaceKit.SpaceEnvironment(0.16f);
        var env = node.Environment;
        node.Free();
        return env;
    }

    /// <summary>
    /// Connected patches of impassable terrain that do not touch the edge of the map (the edge is a rock border, not
    /// a body), biggest first. Ties keep the order of discovery, row by row: the same map always gives the same bodies.
    /// </summary>
    public static List<Body> Bodies(Map map)
    {
        int w = map.Width, h = map.Height;
        var seen = new bool[w * h];
        var bodies = new List<Body>();
        var stack = new Stack<(int X, int Y)>();
        for (int y0 = 0; y0 < h; y0++)
            for (int x0 = 0; x0 < w; x0++)
            {
                if (seen[y0 * w + x0] || map.GetTerrain(x0, y0) == Terrain.Grass) continue;
                long sx = 0, sy = 0;
                int count = 0;
                bool edge = false;
                seen[y0 * w + x0] = true;
                stack.Push((x0, y0));
                while (stack.Count > 0)
                {
                    var (x, y) = stack.Pop();
                    sx += x; sy += y; count++;
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1) edge = true;
                    foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                    {
                        if (!map.InBounds(nx, ny) || seen[ny * w + nx] || map.GetTerrain(nx, ny) == Terrain.Grass) continue;
                        seen[ny * w + nx] = true;
                        stack.Push((nx, ny));
                    }
                }
                if (!edge && count >= 4)
                    bodies.Add(new Body(new Vector2(sx / (float)count + 0.5f, sy / (float)count + 0.5f), Mathf.Sqrt(count / Mathf.Pi), count));
            }
        return bodies.OrderByDescending(b => b.Tiles).ToList();
    }

    /// <summary>
    /// One pixel per tile, bright enough to read under the minimap's fog: blue-grey space, a line every ten tiles, the
    /// orbit lanes around the globe, the globe in blue and the moons in grey.
    /// </summary>
    public static Image MinimapImage(Map map)
    {
        var img = Image.CreateEmpty(map.Width, map.Height, false, Image.Format.Rgba8);
        var space = new Color(0.09f, 0.13f, 0.22f);
        var grid = new Color(0.14f, 0.2f, 0.32f);
        var lane = new Color(0.24f, 0.36f, 0.55f);
        var earth = new Color(0.32f, 0.58f, 0.95f);
        var moon = new Color(0.62f, 0.63f, 0.66f);
        var bodies = Bodies(map);
        var globe = bodies.Count > 0 ? bodies[0] : (Body?)null;
        var lanes = new[] { OrbitMapGenerator.LowOrbitRadius, OrbitMapGenerator.MediumOrbitRadius, OrbitMapGenerator.GeostationaryRadius };
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                bool edge = x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1;
                var c = x % 10 == 0 || y % 10 == 0 ? grid : space;
                if (globe is { } g)
                {
                    float d = new Vector2(x + 0.5f, y + 0.5f).DistanceTo(g.Centre) * OrbitMapGenerator.EarthRadius / g.Radius;
                    if (lanes.Any(r => Mathf.Abs(d - r) < 0.7f)) c = lane;
                }
                if (!edge && map.GetTerrain(x, y) != Terrain.Grass)
                    c = globe is { } gl && new Vector2(x + 0.5f, y + 0.5f).DistanceTo(gl.Centre) <= gl.Radius + 1.5f ? earth : moon;
                img.SetPixel(x, y, c);
            }
        return img;
    }

    private static Node3D Globe(Body b)
    {
        float radius = b.Radius / Mathf.Sqrt(1f - SinkRatio * SinkRatio);
        return new Earth(radius, SunDirection, clouds: true, regions: false, detail: 5, relief: 0.6f)
        {
            Name = "Earth",
            Position = new Vector3(b.Centre.X, -radius * SinkRatio, b.Centre.Y),
        };
    }

    private static Node3D Moon(Body b, int seed)
    {
        float radius = b.Radius / Mathf.Sqrt(1f - SinkRatio * SinkRatio);
        var moon = BoardKit.Planet(radius, new Color(0.45f, 0.45f, 0.47f), new Color(0.78f, 0.77f, 0.75f), 17 + seed, relief: 0.05f);
        moon.Name = $"Moon{seed}";
        moon.Position = new Vector3(b.Centre.X, -radius * SinkRatio, b.Centre.Y);
        return moon;
    }

    /// <summary>
    /// The low, medium and geostationary orbits around the globe, as faint rings. Their radii are the orbit map's
    /// (OrbitMapGenerator), in proportion to the globe found (the same, on the orbit of lot 3).
    /// </summary>
    private static void AddLanes(Node3D root, Body earth)
    {
        float globe = OrbitMapGenerator.EarthRadius;
        foreach (int r in new[] { OrbitMapGenerator.LowOrbitRadius, OrbitMapGenerator.MediumOrbitRadius, OrbitMapGenerator.GeostationaryRadius })
        {
            var ring = SpaceKit.Ring(earth.Radius * r / globe, 0.18f, new Color(0.55f, 0.75f, 1f, 0.28f), 200);
            ring.Name = "Lane";
            ring.Position = new Vector3(earth.Centre.X, 0.02f, earth.Centre.Y);
            root.AddChild(ring);
        }
    }

    /// <summary>
    /// A site the map reserves (geostationary slot, L1): a faint square, gold for L1, so it reads as a place to build.
    /// The Sunshade's square at the centre of L1 has nothing to build yet: dimmer still, and dark enough that the
    /// space sky's glow does not turn it into a bright block.
    /// </summary>
    private static Node3D Site(TheatreSite site)
    {
        var colour = site.Kind switch
        {
            SiteKind.Geostationary => new Color(0.45f, 0.8f, 1f, 0.22f),
            SiteKind.LagrangeCentre => new Color(0.5f, 0.42f, 0.2f, 0.1f),
            _ => new Color(1f, 0.8f, 0.35f, 0.22f),
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };
        return new MeshInstance3D
        {
            Name = $"Site{site.Kind}",
            Mesh = new PlaneMesh { Size = new Vector2(site.Size, site.Size) },
            MaterialOverride = mat,
            Position = new Vector3(site.TileX + site.Size / 2f, 0.03f, site.TileY + site.Size / 2f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>
    /// The board itself: a dark see-through plate with a faint 10-tile grid, so the map reads as a playing surface over
    /// the stars; the galaxy's has no grid (retours de partie 13). It writes no depth: the fog of war finds the plate by casting
    /// the view ray onto y = 0 (FogOfWar).
    /// </summary>
    internal static MeshInstance3D Plate(Vector2 size, bool grid = true)
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform vec2 size;
uniform vec3 tint;
uniform float line_alpha;
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
    vec2 p = wpos.xz;
    vec2 g = abs(fract(p / 10.0 - 0.5) - 0.5) * 10.0;
    float w = fwidth(p.x) * 1.2;
    float line = 1.0 - smoothstep(0.0, w, min(g.x, g.y));
    vec2 e = min(p, size - p);
    float inside = smoothstep(0.0, 3.0, min(e.x, e.y));
    float border = 1.0 - smoothstep(0.0, w * 2.0, abs(min(e.x, e.y)));
    ALBEDO = tint;
    ALPHA = inside * (0.05 + line * line_alpha) + border * 0.5;
}",
        };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("size", size);
        mat.SetShaderParameter("tint", new Color(0.45f, 0.65f, 0.95f));
        mat.SetShaderParameter("line_alpha", grid ? 0.10f : 0f);
        return new MeshInstance3D
        {
            Name = "Plate",
            Mesh = new PlaneMesh { Size = size + new Vector2(2, 2) },
            Position = new Vector3(size.X / 2, -0.02f, size.Y / 2),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }
}
