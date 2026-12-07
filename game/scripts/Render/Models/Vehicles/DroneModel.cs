using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Drone d'attaque: a quadcopter hovering at <see cref="EntityVisual.FlyHeight"/>.</summary>
public sealed class DroneModel : Model
{
    public static readonly ModelSpec Spec = new("drone", ModelKind.Unit, 1.9f, 1, (owner, seed) => new DroneModel(owner, seed));

    private readonly Node3D _body, _rotors;

    private DroneModel(int owner, int seed) : base("drone", owner, seed)
    {
        _body = Pivot(Root, "Body", new Vector3(0, 1.5f, 0));
        Box(_body, new Vector3(0.34f, 0.1f, 0.26f), Vector3.Zero, Team(owner));
        Box(_body, new Vector3(0.16f, 0.06f, 0.12f), new Vector3(0.12f, -0.06f, 0), Palette.Mat(Palette.Metal));
        Sphere(_body, 0.05f, new Vector3(0.0f, -0.07f, 0), TeamGlow(owner), 8, 4);
        var arm = Palette.Mat(Palette.Metal, 0.5f, 0.4f);
        _rotors = Pivot(_body, "Rotors");
        foreach (var a in new[] { 45f, 135f, 225f, 315f })
        {
            var dir = new Vector3(Mathf.Cos(Mathf.DegToRad(a)), 0, Mathf.Sin(Mathf.DegToRad(a)));
            var armMesh = Box(_body, new Vector3(0.32f, 0.03f, 0.04f), dir * 0.2f, arm);
            armMesh.RotationDegrees = new Vector3(0, -a, 0);
            var rotor = Cyl(_rotors, 0.13f, 0.13f, 0.01f, dir * 0.34f + new Vector3(0, 0.05f, 0), Palette.Unshaded(new Color(0.85f, 0.9f, 0.95f, 0.35f)), 12);
            rotor.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            Box(_rotors, new Vector3(0.26f, 0.012f, 0.03f), dir * 0.34f + new Vector3(0, 0.055f, 0), arm);
        }
    }

    public override void Animate(in ModelState s)
    {
        _body.Position = new Vector3(0, 1.5f + Mathf.Sin(s.Time * 2.2f + Seed) * 0.08f, 0);
        _body.Rotation = new Vector3(0, 0, s.Moving ? -0.18f : 0f);
        _rotors.RotateY(s.Dt * 30f);
    }
}
