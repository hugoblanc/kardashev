using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Complexe industriel (4x4).</summary>
public sealed class FactoryModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("factory", ModelKind.Building, 2.0f, 4, (owner, seed) => new FactoryModel(owner, seed));

    private FactoryModel(int owner, int seed) : base("factory", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var glow = Glow;
        var wall = Palette.Mat(Palette.MetalLight, 0.6f, 0.3f);
        var roof = Palette.Mat(Palette.Metal, 0.5f, 0.5f);
        Box(r, new Vector3(3.9f, 0.08f, 3.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.Asphalt));
        Box(r, new Vector3(2.9f, 1.0f, 2.3f), new Vector3(-0.35f, 0.58f, -0.5f), wall);
        for (int i = 0; i < 4; i++)
            Prism(r, new Vector3(0.725f, 0.42f, 2.3f), new Vector3(-1.44f + i * 0.725f, 1.29f, -0.5f), roof);
        Box(r, new Vector3(2.94f, 0.12f, 2.34f), new Vector3(-0.35f, 0.98f, -0.5f), team);
        Box(r, new Vector3(1.1f, 0.72f, 0.05f), new Vector3(-0.35f, 0.44f, 0.66f), Palette.Mat(Palette.Asphalt));
        Box(r, new Vector3(1.0f, 0.06f, 0.06f), new Vector3(-0.35f, 0.83f, 0.68f), glow);
        Cyl(r, 0.12f, 0.16f, 1.9f, new Vector3(1.45f, 1.0f, -1.3f), Palette.Mat(Palette.ConcreteDark), 10);
        Smoke(r, new Vector3(1.45f, 2.0f, -1.3f), new Color(0.4f, 0.4f, 0.42f, 0.5f), 0.2f);
        Cyl(r, 0.3f, 0.3f, 0.7f, new Vector3(1.4f, 0.43f, 0.55f), Palette.Mat(Palette.Concrete, 0.4f, 0.3f), 12);
        Cyl(r, 0.3f, 0.3f, 0.7f, new Vector3(1.4f, 0.43f, 1.25f), Palette.Mat(Palette.Concrete, 0.4f, 0.3f), 12);
    }
}
