using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Plateforme de défense (3x3), built by art/models/defense_platform.py: a hexagonal deck, three shield pylons and a
/// twin laser turret. The turret follows its target; without one it sweeps the sky slowly, so a platform at rest
/// still reads as on watch. A shot shows the muzzle flash for a moment.
/// </summary>
public sealed class PlatformModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.DefensePlatformKey, ModelKind.Building, 1.2f, 3, (owner, seed) => new PlatformModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }),
        new("Veille", ModelState.Default, 4f),
        new("Visée", ModelState.Default with { Aiming = true, AimYaw = -0.9f }, 1.2f),
        new("Tir", ModelState.Default with { Aiming = true, AimYaw = 0.5f, Action = UnitAction.Attack, SinceShot = 0.03f }, 1.2f),
        new("En feu", ModelState.Default with { Health = 0.2f }),
    ]);

    private readonly Node3D? _gun, _flash;

    private PlatformModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.DefensePlatformKey, owner, seed)
    {
        _gun = Part("Gun");
        _flash = Part("Flash");
        if (_flash != null) _flash.Visible = false;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        if (_flash != null) _flash.Visible = s.SinceShot < 0.08f;
        if (_gun == null) return;
        var aim = s;
        if (!s.Aiming && s.Complete)
        {
            aim.Aiming = true;
            aim.AimYaw = 0.9f * Mathf.Sin(s.Time * 0.35f + Seed);
        }
        Turrets.Aim(_gun, aim);
    }
}
