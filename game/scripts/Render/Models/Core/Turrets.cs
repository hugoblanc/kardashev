using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>Turret behaviour shared by vehicles: follow the target, come back to the front when idle.</summary>
public static class Turrets
{
    public static void Aim(Node3D turret, in ModelState s)
    {
        float aim = s.Aiming ? s.AimYaw : 0f;
        turret.Rotation = new Vector3(0, Mathf.LerpAngle(turret.Rotation.Y, aim, 1f - Mathf.Exp(-s.Dt * 8f)), 0);
    }
}
