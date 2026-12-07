using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Blindé: hull, tracks and a turret that turns towards its target.</summary>
public sealed class TankModel : Model
{
    public static readonly ModelSpec Spec = new("tank", ModelKind.Unit, 0.8f, 1, (owner, seed) => new TankModel(owner, seed));

    private readonly Node3D _turret;

    private TankModel(int owner, int seed) : base("tank", owner, seed)
    {
        var r = Root;
        var team = Team(owner);
        var dark = Palette.Mat(Palette.Asphalt);
        foreach (var z in new[] { -0.3f, 0.3f })
            Box(r, new Vector3(1.05f, 0.24f, 0.18f), new Vector3(0, 0.13f, z), dark);
        Box(r, new Vector3(0.98f, 0.24f, 0.56f), new Vector3(0, 0.3f, 0), team);
        Prism(r, new Vector3(0.2f, 0.16f, 0.56f), new Vector3(0.52f, 0.25f, 0), team).RotationDegrees = new Vector3(0, 0, -90);
        _turret = Pivot(r, "Turret", new Vector3(-0.08f, 0.5f, 0));
        Box(_turret, new Vector3(0.5f, 0.18f, 0.44f), Vector3.Zero, Palette.Mat(new Color(0.35f, 0.38f, 0.34f)));
        Box(_turret, new Vector3(0.52f, 0.04f, 0.46f), new Vector3(0, 0.1f, 0), team);
        var barrel = Cyl(_turret, 0.035f, 0.045f, 0.65f, new Vector3(0.55f, 0.02f, 0), Palette.Mat(Palette.Metal, 0.4f, 0.6f), 8);
        barrel.RotationDegrees = new Vector3(0, 0, -90);
        Box(_turret, new Vector3(0.08f, 0.05f, 0.08f), new Vector3(-0.15f, 0.12f, 0.12f), TeamGlow(owner));
    }

    public override void Animate(in ModelState s) => Turrets.Aim(_turret, s);
}

/// <summary>Turret behaviour shared by vehicles: follow the target, come back to the front when idle.</summary>
public static class Turrets
{
    public static void Aim(Node3D turret, in ModelState s)
    {
        float aim = s.Aiming ? s.AimYaw : 0f;
        turret.Rotation = new Vector3(0, Mathf.LerpAngle(turret.Rotation.Y, aim, 1f - Mathf.Exp(-s.Dt * 8f)), 0);
    }
}
