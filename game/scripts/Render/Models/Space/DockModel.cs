using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>The orbital Dock: a hub in the owner's colour inside a slowly turning ring, on four spokes.</summary>
public sealed class DockModel : Model
{
    private readonly Node3D _ring;

    public DockModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.OrbitalDockKey, owner, seed)
    {
        Cyl(Root, 0.9f, 1.1f, 1.4f, new Vector3(0, 0.7f, 0), OrbitModels.Hull, 16);
        Cyl(Root, 0.6f, 0.9f, 0.5f, new Vector3(0, 1.65f, 0), Team(owner), 16);
        Sphere(Root, 0.22f, new Vector3(0, 2.0f, 0), TeamGlow(owner), 8, 4);
        _ring = Pivot(Root, "Ring", new Vector3(0, 0.7f, 0));
        var torus = new MeshInstance3D { Mesh = CachedTorus(1.85f, 2.25f), MaterialOverride = OrbitModels.Dark };
        _ring.AddChild(torus);
        for (int i = 0; i < 4; i++)
        {
            var spoke = Pivot(_ring, $"Spoke{i}");
            spoke.Rotation = new Vector3(0, i * Mathf.Pi / 2, 0);
            Box(spoke, new Vector3(1.0f, 0.12f, 0.12f), new Vector3(1.45f, 0, 0), OrbitModels.Hull);
        }
    }

    public override void Animate(in ModelState s)
    {
        Grow(Root, s);
        _ring.Rotation = new Vector3(0, s.Time * 0.15f, 0);
    }
}
