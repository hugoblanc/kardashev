using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Centrale à fusion (3x3) : dôme blanc sur un anneau de plasma lumineux, bloc de service aux couleurs de l'équipe.</summary>
public sealed class FusionModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("fusion", ModelKind.Building, 2.6f, 3, (owner, seed) => new FusionModel(owner, seed));

    private FusionModel(int owner, int seed) : base("fusion", owner, seed)
    {
        var r = Root;
        var concrete = Palette.Mat(Palette.Concrete);
        Box(r, new Vector3(2.9f, 0.08f, 2.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.ConcreteDark));
        Cyl(r, 1.05f, 1.15f, 0.9f, new Vector3(-0.2f, 0.53f, -0.15f), concrete, 24);
        Hemisphere(r, 1.05f, new Vector3(-0.2f, 0.98f, -0.15f), Palette.Mat(new Color(0.92f, 0.93f, 0.95f), 0.35f));
        r.AddChild(new MeshInstance3D
        {
            Mesh = CachedTorus(1.1f, 1.32f), Position = new Vector3(-0.2f, 1.02f, -0.15f),
            MaterialOverride = Palette.Mat(new Color(0.35f, 0.8f, 1f), 0.3f, 0f, 2.4f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        Cyl(r, 0.08f, 0.08f, 0.5f, new Vector3(-0.2f, 2.2f, -0.15f), Palette.Mat(Palette.MetalLight), 8);
        Sphere(r, 0.11f, new Vector3(-0.2f, 2.48f, -0.15f), Palette.TeamGlow(owner), 10, 6);
        Box(r, new Vector3(0.9f, 0.75f, 0.7f), new Vector3(0.85f, 0.45f, 0.95f), Palette.Mat(Palette.MetalLight));
        Box(r, new Vector3(0.94f, 0.12f, 0.74f), new Vector3(0.85f, 0.86f, 0.95f), TeamMat);
        foreach (var x in new[] { 0.75f, 1.1f })
            Cyl(r, 0.14f, 0.16f, 0.7f, new Vector3(x, 0.43f, -0.95f), Palette.Mat(Palette.Metal), 12);
    }
}
