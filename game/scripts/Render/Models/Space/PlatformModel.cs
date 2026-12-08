using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Provisional defence platform (lot 6b, final model in lot 9): a flat hexagonal deck in metal, a band in the owner's
/// colour, and a laser turret that turns toward its target.
/// </summary>
public sealed class PlatformModel : Model
{
    private readonly Node3D _turret;
    private readonly MeshInstance3D _muzzle;

    public PlatformModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.DefensePlatformKey, owner, seed)
    {
        Cyl(Root, 1.3f, 1.3f, 0.3f, new Vector3(0, 0.3f, 0), OrbitModels.Hull, 6);
        Cyl(Root, 1.32f, 1.32f, 0.1f, new Vector3(0, 0.48f, 0), Team(owner), 6);
        Cyl(Root, 0.5f, 0.7f, 0.4f, new Vector3(0, 0.7f, 0), OrbitModels.Dark, 10);
        _turret = Pivot(Root, "Turret", new Vector3(0, 1.0f, 0));
        Box(_turret, new Vector3(0.5f, 0.3f, 0.4f), Vector3.Zero, OrbitModels.Hull);
        Cyl(_turret, 0.06f, 0.08f, 0.9f, new Vector3(0.6f, 0.02f, 0), OrbitModels.Dark).RotationDegrees = new Vector3(0, 0, 90);
        _muzzle = Sphere(_turret, 0.08f, new Vector3(1.06f, 0.02f, 0), TeamGlow(owner), 8, 4);
    }

    public override void Animate(in ModelState s)
    {
        Grow(Root, s);
        if (s.Aiming) _turret.Rotation = new Vector3(0, s.AimYaw, 0);
        else _turret.Rotation = new Vector3(0, s.Time * 0.3f + Seed, 0);
        _muzzle.Scale = Vector3.One * (s.SinceShot < 0.2f ? 2.2f : 1f);
    }
}
