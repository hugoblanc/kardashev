using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Base militaire (3x3).</summary>
public sealed class BarracksModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("barracks", ModelKind.Building, 1.6f, 3, (owner, seed) => new BarracksModel(owner, seed));

    private BarracksModel(int owner, int seed) : base("barracks", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var glow = Glow;
        var olive = Palette.Mat(new Color(0.42f, 0.45f, 0.36f));
        Box(r, new Vector3(2.9f, 0.06f, 2.9f), new Vector3(0, 0.03f, 0), Palette.Mat(new Color(0.5f, 0.5f, 0.45f)));
        Box(r, new Vector3(1.9f, 0.7f, 1.1f), new Vector3(-0.35f, 0.4f, -0.75f), olive);
        Box(r, new Vector3(1.94f, 0.14f, 1.14f), new Vector3(-0.35f, 0.62f, -0.75f), team);
        Prism(r, new Vector3(1.0f, 0.55f, 1.2f), new Vector3(0.95f, 0.33f, -0.7f), olive);
        Box(r, new Vector3(0.04f, 0.04f, 1.22f), new Vector3(0.95f, 0.62f, -0.7f), glow);
        Cyl(r, 0.62f, 0.62f, 0.04f, new Vector3(0.45f, 0.08f, 0.65f), Palette.Mat(Palette.Asphalt), 20);
        var ring = new MeshInstance3D { Mesh = CachedTorus(0.42f, 0.48f), MaterialOverride = Palette.Mat(new Color(0.95f, 0.85f, 0.3f)), Position = new Vector3(0.45f, 0.1f, 0.65f) };
        r.AddChild(ring);
        Box(r, new Vector3(0.06f, 1.3f, 0.06f), new Vector3(-1.15f, 0.65f, 0.95f), Palette.Mat(Palette.Metal));
        Box(r, new Vector3(0.4f, 0.25f, 0.4f), new Vector3(-1.15f, 1.38f, 0.95f), olive);
        Box(r, new Vector3(0.44f, 0.05f, 0.44f), new Vector3(-1.15f, 1.52f, 0.95f), team);
        Cyl(r, 0.02f, 0.02f, 1.6f, new Vector3(-0.9f, 1.0f, -1.1f), Palette.Mat(Palette.MetalLight), 6);
        Box(r, new Vector3(0.5f, 0.3f, 0.03f), new Vector3(-0.63f, 1.62f, -1.1f), team);
    }
}
