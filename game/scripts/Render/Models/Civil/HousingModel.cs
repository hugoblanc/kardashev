using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Quartier résidentiel (2x2).</summary>
public sealed class HousingModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("housing", ModelKind.Building, 2.1f, 2, (owner, seed) => new HousingModel(owner, seed));

    private HousingModel(int owner, int seed) : base("housing", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var glow = Glow;
        var glass = Palette.Mat(Palette.Glass, 0.15f, 0.5f);
        Box(r, new Vector3(1.9f, 0.08f, 1.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.ConcreteDark));
        Tower(r, new Vector3(-0.42f, 0, -0.38f), new Vector3(0.82f, 1.9f, 0.82f), Palette.Mat(Palette.Concrete), glass, team);
        Tower(r, new Vector3(0.45f, 0, 0.42f), new Vector3(0.8f, 1.25f, 0.72f), Palette.Mat(new Color(0.86f, 0.83f, 0.76f)), glass, team);
        Box(r, new Vector3(0.05f, 0.05f, 0.7f), new Vector3(0.86f, 0.6f, 0.42f), glow);
    }

    private static void Tower(Node3D r, Vector3 at, Vector3 size, Material wall, Material glass, Material roof)
    {
        Box(r, size, at + new Vector3(0, size.Y / 2 + 0.08f, 0), wall);
        int floors = (int)(size.Y / 0.3f) - 1;
        for (int i = 0; i < floors; i++)
            Box(r, new Vector3(size.X + 0.02f, 0.11f, size.Z + 0.02f), at + new Vector3(0, 0.36f + i * 0.3f, 0), glass);
        Box(r, new Vector3(size.X + 0.04f, 0.08f, size.Z + 0.04f), at + new Vector3(0, size.Y + 0.12f, 0), roof);
    }
}
