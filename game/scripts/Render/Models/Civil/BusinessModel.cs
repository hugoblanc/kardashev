using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Centre d'affaires (3x3).</summary>
public sealed class BusinessModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("business", ModelKind.Building, 3.5f, 3, (owner, seed) => new BusinessModel(owner, seed));

    private BusinessModel(int owner, int seed) : base("business", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var glow = Glow;
        Box(r, new Vector3(2.9f, 0.08f, 2.9f), new Vector3(0, 0.04f, 0), Palette.Mat(new Color(0.72f, 0.72f, 0.7f)));
        var glass = Palette.Mat(new Color(0.2f, 0.34f, 0.46f), 0.22f, 0.45f);
        Box(r, new Vector3(1.3f, 2.9f, 1.3f), new Vector3(-0.35f, 1.53f, -0.35f), glass);
        for (int i = 0; i < 9; i++)
            Box(r, new Vector3(1.34f, 0.04f, 1.34f), new Vector3(-0.35f, 0.4f + i * 0.32f, -0.35f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(1.36f, 0.16f, 1.36f), new Vector3(-0.35f, 3.03f, -0.35f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(0.9f, 0.18f, 0.9f), new Vector3(-0.35f, 3.18f, -0.35f), Palette.Mat(Palette.ConcreteDark));
        Box(r, new Vector3(1.38f, 0.05f, 1.38f), new Vector3(-0.35f, 3.1f, -0.35f), glow);
        Cyl(r, 0.02f, 0.02f, 0.4f, new Vector3(-0.35f, 3.42f, -0.35f), Palette.Mat(Palette.MetalLight), 6);
        Box(r, new Vector3(1.0f, 0.65f, 1.7f), new Vector3(0.85f, 0.4f, 0.35f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(1.02f, 0.2f, 1.72f), new Vector3(0.85f, 0.5f, 0.35f), glass);
        Box(r, new Vector3(1.04f, 0.06f, 1.74f), new Vector3(0.85f, 0.76f, 0.35f), team);
    }
}
