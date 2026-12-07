using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Centre de gouvernement (4x4).</summary>
public sealed class HqModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("hq", ModelKind.Building, 2.9f, 4, (owner, seed) => new HqModel(owner, seed));

    private HqModel(int owner, int seed) : base("hq", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var glow = Glow;
        var concrete = Palette.Mat(Palette.Concrete);
        var glass = Palette.Mat(Palette.Glass, 0.12f, 0.6f);
        Box(r, new Vector3(3.8f, 0.2f, 3.8f), new Vector3(0, 0.1f, 0), Palette.Mat(Palette.ConcreteDark));
        Box(r, new Vector3(3.84f, 0.07f, 3.84f), new Vector3(0, 0.2f, 0), team);
        Box(r, new Vector3(1.6f, 0.12f, 0.5f), new Vector3(0, 0.26f, 1.65f), concrete);
        Box(r, new Vector3(3.0f, 1.1f, 2.2f), new Vector3(0, 0.78f, -0.2f), concrete);
        Box(r, new Vector3(3.04f, 0.28f, 2.24f), new Vector3(0, 0.95f, -0.2f), glass);
        Box(r, new Vector3(1.4f, 1.0f, 2.6f), new Vector3(0, 0.72f, -0.2f), concrete);
        for (int i = 0; i < 6; i++)
            Cyl(r, 0.075f, 0.075f, 1.0f, new Vector3(-1.25f + i * 0.5f, 0.75f, 1.2f), concrete, 8);
        Box(r, new Vector3(3.0f, 0.16f, 0.55f), new Vector3(0, 1.3f, 1.15f), concrete);
        Box(r, new Vector3(3.02f, 0.05f, 0.05f), new Vector3(0, 1.22f, 1.43f), glow);
        Cyl(r, 0.85f, 0.85f, 0.35f, new Vector3(0, 1.5f, -0.2f), concrete, 20);
        Box(r, new Vector3(1.72f, 0.06f, 0.06f), new Vector3(0, 1.66f, 0.65f), glow);
        Hemisphere(r, 0.8f, new Vector3(0, 1.67f, -0.2f), glass);
        Cyl(r, 0.02f, 0.02f, 0.6f, new Vector3(0, 2.6f, -0.2f), Palette.Mat(Palette.MetalLight), 6);
        Sphere(r, 0.06f, new Vector3(0, 2.92f, -0.2f), glow);
        Cyl(r, 0.03f, 0.03f, 2.6f, new Vector3(1.65f, 1.4f, 1.65f), Palette.Mat(Palette.MetalLight), 6);
        Box(r, new Vector3(0.62f, 0.36f, 0.03f), new Vector3(1.96f, 2.5f, 1.65f), team);
    }
}
