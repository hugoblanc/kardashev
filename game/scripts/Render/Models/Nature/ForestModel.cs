using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Forêt: one tree per node, built by art/models/forest.py, or by forest_&lt;biome&gt;.py on a map of that climate
/// (<see cref="BiomeModels"/>). The seed picks one of the file's species, its size, heading and leaf shade; the tree sways in the wind, shudders when an axe takes wood (the amount drops), and gives way
/// to a stump with a felled log when the node is nearly exhausted.
/// </summary>
public sealed class ForestModel : GlbModel
{
    public static readonly ModelSpec Spec = SpecOf("forest");
    public static readonly ModelSpec Desert = SpecOf("forest_desert");
    public static readonly ModelSpec Tundra = SpecOf("forest_tundra");
    public static readonly ModelSpec Jungle = SpecOf("forest_jungle");
    public static readonly ModelSpec Savanna = SpecOf("forest_savanna");

    private static ModelSpec SpecOf(string key) => new(key, ModelKind.Node, 1.4f, 1, (owner, seed) => new ForestModel(key, owner, seed),
    [
        new("Plein", ModelState.Default, 4f),
        new("À moitié", ModelState.Default with { Progress = 0.5f }, 4f),
        new("Souche", ModelState.Default with { Progress = 0.1f }, 4f),
        new("Ouvrier derrière", ModelState.Default with { Screening = true }, 4f),
    ]);

    private const float StumpBelow = 0.2f;
    /// <summary>Leaf shades applied on top of the palette, so neighbouring trees of one species differ.</summary>
    private static readonly float[] Shades = [0.88f, 0.96f, 1.04f, 1.12f];
    private static readonly Dictionary<(string, int), Material> Tinted = new();

    private readonly Node3D? _tree;
    private readonly Node3D? _stump;
    private readonly float _phase, _scale;
    private readonly List<GeometryInstance3D> _meshes = new();
    private float _lastProgress = -1f, _shake, _scaledAt = -1f, _fade;
    /// <summary>How see-through the tree gets while a worker cuts it from behind (north, hidden from the camera).</summary>
    private const float ScreenFade = 0.55f;

    private ForestModel(string key, int owner, int seed) : base(key, owner, seed)
    {
        uint h = Hash((uint)seed);
        // Each file has its own number of species (four to six).
        int species = 0;
        while (Scene.FindChild($"tree_{species}", true, false) != null) species++;
        int kept = species == 0 ? 0 : (int)(h % (uint)species);
        for (int i = 0; i < species; i++)
            if (i != kept) Scene.FindChild($"tree_{i}", true, false)?.Free();
        species = kept;
        _tree = Part($"tree_{species}");
        _stump = Part("stump");
        if (_stump != null) _stump.Visible = false;

        _scale = 0.86f + (h >> 8) % 100 / 100f * 0.28f;
        _phase = (h >> 16) % 628 / 100f;
        Scene.Rotation = new Vector3(0, (h >> 4) % 360 * Mathf.Pi / 180f, 0);
        Scene.Position = new Vector3(((int)(h >> 12 & 0xff) % 21 - 10) / 100f, 0, ((int)(h >> 20 & 0xff) % 21 - 10) / 100f);
        if (_tree == null) return;
        _tree.Scale = Vector3.One * _scale;
        foreach (var n in _tree.FindChildren("*", "GeometryInstance3D", true, false)) _meshes.Add((GeometryInstance3D)n);
        if (_tree is GeometryInstance3D self) _meshes.Add(self);
        Shade(_tree, (int)((h >> 24) % (uint)Shades.Length));
    }

    public override void Animate(in ModelState s)
    {
        if (_lastProgress >= 0f && s.Progress < _lastProgress - 1e-4f) _shake = 1f;
        _lastProgress = s.Progress;
        _shake = Mathf.Max(0f, _shake - s.Dt * 2.5f);

        if (_tree == null || !Root.IsVisibleInTree()) return;  // fog or missing model: nothing to sway
        bool stump = s.Progress < StumpBelow;
        _tree.Visible = !stump;
        if (_stump != null) _stump.Visible = stump;
        if (stump) return;
        Fade(s);

        // Wind: two slow sines per axis, out of phase between trees; an axe blow adds a short, fast shudder.
        float t = s.Time + _phase;
        float swayX = 0.022f * Mathf.Sin(t * 1.1f) + 0.008f * Mathf.Sin(t * 2.7f + 1f);
        float swayZ = 0.016f * Mathf.Sin(t * 0.8f + 2f) + 0.006f * Mathf.Sin(t * 3.1f);
        swayX += 0.06f * _shake * Mathf.Sin(s.Time * 45f);
        _tree.Rotation = new Vector3(swayX, 0, swayZ);
        // A grove being cut loses a little volume before it falls.
        if (s.Progress != _scaledAt)
        {
            _scaledAt = s.Progress;
            _tree.Scale = Vector3.One * _scale * (0.9f + 0.1f * s.Progress);
        }
    }

    /// <summary>
    /// Eases the tree toward see-through while a worker stands behind it, so the gatherer stays readable;
    /// it keeps casting its full shadow.
    /// </summary>
    private void Fade(in ModelState s)
    {
        float goal = s.Screening ? ScreenFade : 0f;
        if (_fade == goal) return;
        _fade = s.Dt > 0f ? Mathf.MoveToward(_fade, goal, s.Dt * 2.5f) : goal;
        foreach (var m in _meshes) m.Transparency = _fade;
    }

    /// <summary>Darkens or lightens the leaves of this tree with a shared, cached copy of the palette material.</summary>
    private static void Shade(Node node, int shade)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } mi)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (mesh.SurfaceGetMaterial(i) is StandardMaterial3D m && m.ResourceName.StartsWith("leaves"))
                    mi.SetSurfaceOverrideMaterial(i, Tint(m, shade));
        foreach (var c in node.GetChildren()) Shade(c, shade);
    }

    private static Material Tint(StandardMaterial3D m, int shade)
    {
        if (Tinted.TryGetValue((m.ResourceName, shade), out var t)) return t;
        var copy = (StandardMaterial3D)m.Duplicate();
        var c = m.AlbedoColor;
        float k = Shades[shade];
        // Lighter shades also drift toward yellow, darker ones toward blue-green: closer to real canopies than plain brightness.
        copy.AlbedoColor = new Color(c.R * k * (k > 1f ? 1.06f : 0.94f), c.G * k, c.B * k * (k > 1f ? 0.9f : 1.05f), c.A);
        Tinted[(m.ResourceName, shade)] = copy;
        return copy;
    }

    /// <summary>Spreads consecutive entity ids over the whole range, so neighbouring nodes differ.</summary>
    internal static uint Hash(uint x)
    {
        x ^= x >> 16; x *= 0x7feb352d;
        x ^= x >> 15; x *= 0x846ca68b;
        x ^= x >> 16;
        return x;
    }
}
