using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Centrale thermique (3x3).</summary>
public sealed class ThermalModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("thermal", ModelKind.Building, 2.4f, 3, (owner, seed) => new ThermalModel(owner, seed));

    private ThermalModel(int owner, int seed) : base("thermal", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var concrete = Palette.Mat(Palette.Concrete);
        Box(r, new Vector3(2.9f, 0.08f, 2.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.ConcreteDark));
        foreach (var (x, z) in new[] { (-0.7f, -0.55f), (0.35f, -0.85f) })
        {
            Cyl(r, 0.42f, 0.62f, 1.1f, new Vector3(x, 0.63f, z), concrete, 16);
            Cyl(r, 0.5f, 0.42f, 0.6f, new Vector3(x, 1.48f, z), concrete, 16);
            Cyl(r, 0.44f, 0.44f, 0.02f, new Vector3(x, 1.78f, z), Palette.Mat(Palette.Metal), 16);
            Smoke(r, new Vector3(x, 1.8f, z), new Color(0.95f, 0.95f, 0.95f, 0.55f), 0.45f);
        }
        Box(r, new Vector3(1.3f, 0.7f, 0.85f), new Vector3(0.55f, 0.43f, 0.75f), Palette.Mat(Palette.MetalLight));
        Box(r, new Vector3(1.34f, 0.14f, 0.89f), new Vector3(0.55f, 0.72f, 0.75f), team);
        Cyl(r, 0.08f, 0.12f, 2.1f, new Vector3(1.15f, 1.1f, -0.1f), concrete, 10);
        Cyl(r, 0.085f, 0.09f, 0.25f, new Vector3(1.15f, 1.95f, -0.1f), team, 10);
        Smoke(r, new Vector3(1.15f, 2.2f, -0.1f), new Color(0.35f, 0.35f, 0.37f, 0.5f), 0.18f);
    }
}
