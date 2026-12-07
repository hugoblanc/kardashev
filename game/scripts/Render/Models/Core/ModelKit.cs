using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Shared toolbox for models: cached primitives, team materials, smoke, construction scaffold.
/// Meshes and materials are cached, so hundreds of entities share a handful of GPU resources.
/// Model files use it with <c>using static Kardashev.Client.Render.Models.ModelKit;</c>.
/// </summary>
public static class ModelKit
{
    private static readonly Dictionary<string, Mesh> MeshCache = new();

    /// <summary>The owner's colour: vests, roofs, stripes. Neutral grey when there is no owner.</summary>
    public static StandardMaterial3D Team(int owner) => Palette.TeamMat(owner);

    /// <summary>Emissive owner colour for small lights and strips that must read from afar.</summary>
    public static StandardMaterial3D TeamGlow(int owner) => Palette.TeamGlow(owner);

    /// <summary>An empty pivot that animations rotate or move.</summary>
    public static Node3D Pivot(Node3D parent, string name, Vector3 pos = default)
    {
        var n = new Node3D { Name = name, Position = pos };
        parent.AddChild(n);
        return n;
    }

    /// <summary>A building rising out of the ground while under construction (the scaffold is drawn around it by the caller).</summary>
    public static void Grow(Node3D root, in ModelState s) =>
        root.Scale = s.Complete ? Vector3.One : new Vector3(1f, Mathf.Max(0.04f, s.Progress), 1f);

    // Primitives ---------------------------------------------------------------------------------

    public static MeshInstance3D Box(Node3D parent, Vector3 size, Vector3 pos, Material mat)
    {
        var key = $"box{size}";
        if (!MeshCache.TryGetValue(key, out var mesh)) MeshCache[key] = mesh = new BoxMesh { Size = size };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Cyl(Node3D parent, float top, float bottom, float height, Vector3 pos, Material mat, int segments = 12)
    {
        var key = $"cyl{top},{bottom},{height},{segments}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new CylinderMesh { TopRadius = top, BottomRadius = bottom, Height = height, RadialSegments = segments, Rings = 1 };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Sphere(Node3D parent, float radius, Vector3 pos, Material mat, int segments = 12, int rings = 6)
    {
        var key = $"sph{radius},{segments},{rings}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = segments, Rings = rings };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Hemisphere(Node3D parent, float radius, Vector3 pos, Material mat)
    {
        var key = $"hemi{radius}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new SphereMesh { Radius = radius, Height = radius, IsHemisphere = true, RadialSegments = 16, Rings = 6 };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Prism(Node3D parent, Vector3 size, Vector3 pos, Material mat)
    {
        var key = $"prism{size}";
        if (!MeshCache.TryGetValue(key, out var mesh)) MeshCache[key] = mesh = new PrismMesh { Size = size };
        return Add(parent, mesh, pos, mat);
    }

    public static Mesh CachedTorus(float inner, float outer)
    {
        var key = $"torus{inner},{outer}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new TorusMesh { InnerRadius = inner, OuterRadius = outer, Rings = 32, RingSegments = 4 };
        return mesh;
    }

    private static MeshInstance3D Add(Node3D parent, Mesh mesh, Vector3 pos, Material mat)
    {
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos, MaterialOverride = mat };
        parent.AddChild(mi);
        return mi;
    }

    // Effects ------------------------------------------------------------------------------------

    /// <summary>A smoke plume, named "Smoke": <see cref="BuildingModel"/> switches it off while under construction.</summary>
    public static void Smoke(Node3D r, Vector3 at, Color color, float size)
    {
        var p = new CpuParticles3D
        {
            Name = "Smoke", Position = at, Amount = 10, Lifetime = 3.0f, Preprocess = 3.0f,
            Direction = Vector3.Up, Spread = 12f, InitialVelocityMin = 0.35f, InitialVelocityMax = 0.55f,
            Gravity = new Vector3(0.12f, 0.05f, 0.04f), ScaleAmountMin = 0.8f, ScaleAmountMax = 1.2f,
            LocalCoords = false,
        };
        var mesh = new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 8, Rings = 4 };
        var mat = Palette.Unshaded(color);
        mat.VertexColorUseAsAlbedo = true;
        mesh.Material = mat;
        p.Mesh = mesh;
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, 0.4f));
        curve.AddPoint(new Vector2(1, 1.6f));
        p.ScaleAmountCurve = curve;
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(1, 1, 1, color.A));
        ramp.SetColor(1, new Color(1, 1, 1, 0));
        p.ColorRamp = ramp;
        p.Color = new Color(color.R, color.G, color.B, 1);
        p.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        r.AddChild(p);
    }

    /// <summary>Construction site: corner poles, level rings and safety stripes around the footprint.</summary>
    public static Node3D Scaffold(int size, float height)
    {
        var root = new Node3D { Name = "Scaffold" };
        var pole = Palette.Mat(new Color(0.95f, 0.72f, 0.18f), 0.6f, 0.2f);
        var beam = Palette.Mat(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.4f);
        float h = size / 2f - 0.08f;
        foreach (var (x, z) in new[] { (-h, -h), (h, -h), (-h, h), (h, h) })
            Box(root, new Vector3(0.07f, height, 0.07f), new Vector3(x, height / 2, z), pole);
        int levels = Mathf.Max(2, (int)(height / 0.6f));
        for (int i = 1; i <= levels; i++)
        {
            float y = height * i / levels;
            Box(root, new Vector3(size - 0.12f, 0.04f, 0.04f), new Vector3(0, y, -h), beam);
            Box(root, new Vector3(size - 0.12f, 0.04f, 0.04f), new Vector3(0, y, h), beam);
            Box(root, new Vector3(0.04f, 0.04f, size - 0.12f), new Vector3(-h, y, 0), beam);
            Box(root, new Vector3(0.04f, 0.04f, size - 0.12f), new Vector3(h, y, 0), beam);
        }
        Box(root, new Vector3(size - 0.05f, 0.03f, size - 0.05f), new Vector3(0, 0.015f, 0), Palette.Mat(new Color(0.55f, 0.46f, 0.34f)));
        return root;
    }

    /// <summary>Triangle count of the visible meshes under a node: the gallery prints it against the face budget.</summary>
    public static int Triangles(Node node)
    {
        int n = 0;
        if (node is Node3D { Visible: false }) return 0;
        if (node is MeshInstance3D { Mesh: { } m }) n += m.GetFaces().Length / 3;
        foreach (var c in node.GetChildren()) n += Triangles(c);
        return n;
    }
}
