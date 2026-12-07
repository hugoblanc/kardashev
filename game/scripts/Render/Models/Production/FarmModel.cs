using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Ferme (3x3).</summary>
public sealed class FarmModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("farm", ModelKind.Building, 1.2f, 3, (owner, seed) => new FarmModel(owner, seed));

    private FarmModel(int owner, int seed) : base("farm", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        Box(r, new Vector3(2.9f, 0.06f, 2.9f), new Vector3(0, 0.03f, 0), Palette.Mat(Palette.Soil));
        for (int i = 0; i < 7; i++)
        {
            var c = i % 2 == 0 ? Palette.CropGreen : Palette.Crop;
            Box(r, new Vector3(1.75f, 0.16f, 0.22f), new Vector3(-0.45f, 0.1f, -1.13f + i * 0.375f), Palette.Mat(c));
        }
        Box(r, new Vector3(0.75f, 0.5f, 0.95f), new Vector3(0.95f, 0.3f, -0.7f), Palette.Mat(new Color(0.88f, 0.86f, 0.8f)));
        Prism(r, new Vector3(0.85f, 0.35f, 1.05f), new Vector3(0.95f, 0.72f, -0.7f), team);
        Cyl(r, 0.26f, 0.26f, 1.05f, new Vector3(1.0f, 0.55f, 0.6f), Palette.Mat(Palette.MetalLight, 0.4f, 0.5f), 12);
        Hemisphere(r, 0.26f, new Vector3(1.0f, 1.07f, 0.6f), Palette.Mat(Palette.MetalLight, 0.4f, 0.5f));
    }
}
