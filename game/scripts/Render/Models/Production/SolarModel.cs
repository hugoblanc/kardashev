using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Parc solaire (3x3).</summary>
public sealed class SolarModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("solar", ModelKind.Building, 0.8f, 3, (owner, seed) => new SolarModel(owner, seed));

    private SolarModel(int owner, int seed) : base("solar", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        Box(r, new Vector3(2.9f, 0.04f, 2.9f), new Vector3(0, 0.02f, 0), Palette.Mat(new Color(0.48f, 0.5f, 0.42f)));
        var panel = Palette.Mat(Palette.Solar, 0.15f, 0.6f);
        var frame = Palette.Mat(Palette.MetalLight);
        for (int ix = 0; ix < 3; ix++)
            for (int iz = 0; iz < 3; iz++)
            {
                var at = new Vector3(-0.92f + ix * 0.92f, 0.3f, -0.9f + iz * 0.88f);
                Box(r, new Vector3(0.05f, 0.28f, 0.05f), at + new Vector3(0, -0.14f, 0), frame);
                var p = Box(r, new Vector3(0.82f, 0.04f, 0.6f), at, panel);
                p.RotationDegrees = new Vector3(28, 0, 0);
            }
        Box(r, new Vector3(0.3f, 0.3f, 0.25f), new Vector3(1.25f, 0.15f, 1.3f), team);
    }
}
