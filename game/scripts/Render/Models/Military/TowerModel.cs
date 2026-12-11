using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Tourelle de défense (2x2), built by art/models/tower.py: a concrete pillbox ringed with sandbags, its turret on top.
/// The turret follows its target; without one it sweeps slowly, so a tower at rest still reads as on watch. A shot shows
/// the muzzle flash for a moment; the beacon blinks while it aims, and the team flag flies once it stands.
/// </summary>
public sealed class TowerModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.TowerKey, ModelKind.Building, 1.9f, 2, (owner, seed) => new TowerModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }),
        new("Veille", ModelState.Default, 4f),
        new("Visée", ModelState.Default with { Aiming = true, AimYaw = -0.9f }, 1.2f),
        new("Tir", ModelState.Default with { Aiming = true, AimYaw = 0.5f, Action = UnitAction.Attack, SinceShot = 0.03f }, 1.2f),
        new("En feu", ModelState.Default with { Health = 0.2f }),
    ]);

    private readonly Node3D? _gun, _flash, _flag, _beacon;

    private TowerModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.TowerKey, owner, seed)
    {
        _gun = Part("Gun");
        _flash = Part("Flash");
        _flag = Part("Flag");
        _beacon = Part("Beacon");
        if (_flash != null) _flash.Visible = false;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        if (_flash != null) _flash.Visible = s.SinceShot < 0.08f;
        if (_beacon != null) _beacon.Visible = !s.Aiming || Mathf.PosMod(s.Time + Seed * 0.17f, 0.5f) < 0.3f;
        if (_flag != null)
        {
            float t = s.Time + Seed * 0.7f;
            _flag.Rotation = s.Complete ? new Vector3(0, 0.25f * Mathf.Sin(t * 1.9f) + 0.08f * Mathf.Sin(t * 4.1f), 0) : Vector3.Zero;
        }
        if (_gun == null) return;
        var aim = s;
        if (!s.Aiming && s.Complete)
        {
            aim.Aiming = true;
            aim.AimYaw = 1.1f * Mathf.Sin(s.Time * 0.3f + Seed);
        }
        Turrets.Aim(_gun, aim);
    }
}
