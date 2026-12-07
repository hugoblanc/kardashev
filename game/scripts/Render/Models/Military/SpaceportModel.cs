using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Centre spatial (4x4).</summary>
public sealed class SpaceportModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("spaceport", ModelKind.Building, 3.4f, 4, (owner, seed) => new SpaceportModel(owner, seed));

    private SpaceportModel(int owner, int seed) : base("spaceport", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var glow = Glow;
        var white = Palette.Mat(new Color(0.93f, 0.93f, 0.92f), 0.4f);
        Box(r, new Vector3(3.9f, 0.08f, 3.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.Concrete));
        Cyl(r, 1.0f, 1.15f, 0.28f, new Vector3(0.45f, 0.22f, 0.35f), Palette.Mat(Palette.ConcreteDark), 20);
        Cyl(r, 0.22f, 0.22f, 2.3f, new Vector3(0.45f, 1.5f, 0.35f), white, 14);
        Cyl(r, 0.0f, 0.22f, 0.55f, new Vector3(0.45f, 2.92f, 0.35f), team, 14);
        Cyl(r, 0.23f, 0.23f, 0.12f, new Vector3(0.45f, 2.1f, 0.35f), team, 14);
        foreach (var dz in new[] { -0.3f, 0.3f })
        {
            Cyl(r, 0.1f, 0.1f, 1.3f, new Vector3(0.45f, 1.0f, 0.35f + dz), white, 10);
            Cyl(r, 0.0f, 0.1f, 0.25f, new Vector3(0.45f, 1.77f, 0.35f + dz), white, 10);
        }
        Box(r, new Vector3(0.28f, 3.0f, 0.28f), new Vector3(-0.2f, 1.6f, 0.35f), Palette.Mat(Palette.Metal, 0.5f, 0.6f));
        Box(r, new Vector3(0.45f, 0.06f, 0.08f), new Vector3(0.05f, 2.4f, 0.35f), Palette.Mat(Palette.Metal, 0.5f, 0.6f));
        Sphere(r, 0.05f, new Vector3(-0.2f, 3.15f, 0.35f), glow);
        Box(r, new Vector3(1.1f, 0.6f, 0.85f), new Vector3(-1.2f, 0.38f, -1.25f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(1.12f, 0.18f, 0.87f), new Vector3(-1.2f, 0.45f, -1.25f), Palette.Mat(Palette.Glass, 0.1f, 0.6f));
        Box(r, new Vector3(1.14f, 0.07f, 0.89f), new Vector3(-1.2f, 0.7f, -1.25f), team);
    }
}
