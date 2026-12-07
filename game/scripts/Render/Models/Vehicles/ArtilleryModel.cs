using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Artillerie: six-wheel truck with a long raised barrel.</summary>
public sealed class ArtilleryModel : Model
{
    public static readonly ModelSpec Spec = new("artillery", ModelKind.Unit, 0.95f, 1, (owner, seed) => new ArtilleryModel(owner, seed));

    private readonly Node3D _turret;

    private ArtilleryModel(int owner, int seed) : base("artillery", owner, seed)
    {
        var r = Root;
        var dark = Palette.Mat(Palette.Asphalt);
        foreach (var z in new[] { -0.3f, 0.3f })
            for (int i = 0; i < 3; i++)
            {
                var w = Cyl(r, 0.13f, 0.13f, 0.1f, new Vector3(-0.3f + i * 0.3f, 0.13f, z), dark, 10);
                w.RotationDegrees = new Vector3(90, 0, 0);
            }
        Box(r, new Vector3(1.0f, 0.2f, 0.5f), new Vector3(0, 0.3f, 0), Team(owner));
        Box(r, new Vector3(0.28f, 0.26f, 0.48f), new Vector3(0.38f, 0.52f, 0), Palette.Mat(new Color(0.35f, 0.38f, 0.34f)));
        Box(r, new Vector3(0.05f, 0.1f, 0.4f), new Vector3(0.53f, 0.55f, 0), Palette.Mat(Palette.Glass, 0.1f, 0.5f));
        _turret = Pivot(r, "Turret", new Vector3(-0.2f, 0.48f, 0));
        Box(_turret, new Vector3(0.36f, 0.18f, 0.36f), Vector3.Zero, Palette.Mat(new Color(0.35f, 0.38f, 0.34f)));
        var barrel = Cyl(_turret, 0.04f, 0.055f, 1.15f, new Vector3(0.45f, 0.3f, 0), Palette.Mat(Palette.Metal, 0.4f, 0.6f), 8);
        barrel.RotationDegrees = new Vector3(0, 0, -62);
        Box(_turret, new Vector3(0.08f, 0.05f, 0.08f), new Vector3(-0.12f, 0.12f, 0.1f), TeamGlow(owner));
    }

    public override void Animate(in ModelState s) => Turrets.Aim(_turret, s);
}
