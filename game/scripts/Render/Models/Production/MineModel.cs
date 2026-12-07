using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Mine (2x2).</summary>
public sealed class MineModel : BuildingModel
{
    public static readonly ModelSpec Spec = new("mine", ModelKind.Building, 1.9f, 2, (owner, seed) => new MineModel(owner, seed));

    private readonly Node3D _wheel;

    private MineModel(int owner, int seed) : base("mine", owner, seed)
    {
        var r = Root;
        var team = TeamMat;
        var metal = Palette.Mat(Palette.Metal, 0.5f, 0.6f);
        Box(r, new Vector3(1.9f, 0.08f, 1.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.Asphalt));
        foreach (var (x, z) in new[] { (-0.55f, -0.65f), (-0.05f, -0.65f), (-0.55f, -0.15f), (-0.05f, -0.15f) })
            Box(r, new Vector3(0.08f, 1.55f, 0.08f), new Vector3(x, 0.85f, z), metal);
        for (int i = 0; i < 3; i++)
            Box(r, new Vector3(0.58f, 0.05f, 0.58f), new Vector3(-0.3f, 0.5f + i * 0.45f, -0.4f), metal);
        _wheel = new Node3D { Name = "Wheel", Position = new Vector3(-0.3f, 1.72f, -0.4f) };
        r.AddChild(_wheel);
        var w = Cyl(_wheel, 0.3f, 0.3f, 0.07f, Vector3.Zero, Palette.Mat(Palette.MetalLight, 0.4f, 0.6f), 10);
        w.RotationDegrees = new Vector3(90, 0, 0);
        Box(_wheel, new Vector3(0.56f, 0.05f, 0.09f), Vector3.Zero, metal);
        Box(r, new Vector3(0.75f, 0.5f, 0.65f), new Vector3(0.5f, 0.33f, 0.45f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(0.79f, 0.1f, 0.69f), new Vector3(0.5f, 0.6f, 0.45f), team);
        var pile = Sphere(r, 0.35f, new Vector3(-0.45f, 0.08f, 0.5f), Palette.Mat(new Color(0.55f, 0.38f, 0.22f)), 7, 4);
        pile.Scale = new Vector3(1.2f, 0.6f, 1f);
        var belt = Box(r, new Vector3(0.9f, 0.05f, 0.14f), new Vector3(-0.35f, 0.55f, 0.05f), metal);
        belt.RotationDegrees = new Vector3(0, 90, 35);
    }

    public override void Animate(in ModelState s)
    {
        base.Animate(s);
        if (s.Complete) _wheel.RotateZ(s.Dt * 2.5f);
    }
}
