using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Blindé: built by art/models/tank.py. The track cleats scroll and the road wheels turn with the ground speed,
/// the turret follows its target, the gun recoils with a muzzle flash and the hull rocks back away from the shot.
/// </summary>
public sealed class TankModel : GlbModel
{
    public static readonly ModelSpec Spec = new("tank", ModelKind.Unit, 0.7f, 1, (owner, seed) => new TankModel(owner, seed),
    [
        new("Repos", ModelState.Default, 1f),
        new("Roulement", ModelState.Default with { Speed = DriveSpeed }, VehicleMotion.TreadPeriod(CleatPitch, DriveSpeed)),
        new("Visée", ModelState.Default with { Aiming = true, AimYaw = 0.9f }, 1.2f),
        new("Tir, départ", Shot(0.02f), 1.2f),
        new("Tir, recul", Shot(0.12f), 1.2f),
        new("Tir, retour", Shot(0.35f), 1.2f),
        new("Endommagé", ModelState.Default with { Health = 0.2f }, 1.2f),
    ]) { Machine = true };

    /// <summary>World speed of the tank in the content (1.7 tiles per second).</summary>
    private const float DriveSpeed = 1.7f;
    /// <summary>Spacing of the cleats in art/models/tank.py: the tread group slides one pitch, then jumps back.</summary>
    private const float CleatPitch = 0.076f;
    private const float WheelRadius = 0.068f;

    private const float HalfLength = 0.5f;

    private readonly VehicleMotion.Recoil _recoil = new(Distance: 0.11f, Rock: 0.05f);
    private readonly Node3D? _turret, _barrel, _flash, _treads;
    private readonly Node3D?[] _wheels;
    private readonly Vector3 _barrelRest, _treadsRest;
    private float _cleat, _wheel, _bob;

    private TankModel(int owner, int seed) : base("tank", owner, seed)
    {
        _turret = Part("Turret");
        _barrel = Part("Barrel");
        _flash = Part("Flash");
        _treads = Part("Treads");
        _barrelRest = _barrel?.Position ?? default;
        _treadsRest = _treads?.Position ?? default;
        _wheels = new Node3D?[10];
        for (int i = 0; i < 5; i++)
        {
            _wheels[i] = Part($"wheel_l{i}");
            _wheels[5 + i] = Part($"wheel_r{i}");
        }
        if (_flash != null) _flash.Visible = false;
    }

    private static ModelState Shot(float since) =>
        ModelState.Default with { Action = UnitAction.Attack, Aiming = true, AimYaw = 0.6f, SinceShot = since };

    public override void Animate(in ModelState s)
    {
        float travel = s.Dt * s.Speed / EntityVisual.UnitScale;
        _cleat = Mathf.PosMod(_cleat + travel, CleatPitch);
        if (_treads != null) _treads.Position = _treadsRest + new Vector3(_cleat, 0, 0);
        _wheel = Mathf.PosMod(_wheel - travel / WheelRadius, Mathf.Tau);
        foreach (var w in _wheels) if (w != null) w.Rotation = new Vector3(0, 0, _wheel);

        if (_turret != null) Turrets.Aim(_turret, s);
        float yaw = _turret?.Rotation.Y ?? 0f;
        float since = s.SinceShot;
        if (_barrel != null) _barrel.Position = _barrelRest - new Vector3(_recoil.Slide(since), 0, 0);
        if (_flash != null) _flash.Visible = since < 0.07f;

        // Rolling: a slight pitch from the suspension, in step with the distance driven.
        _bob = Mathf.PosMod(_bob + travel * 18f, Mathf.Tau);
        float bob = s.Moving ? Mathf.Sin(_bob) * 0.008f : 0f;
        Scene.Quaternion = _recoil.Tilt(since, yaw) * new Quaternion(Vector3.Back, bob);
        Scene.Position = new Vector3(0, _recoil.Lift(since, HalfLength) + Mathf.Abs(bob) * HalfLength, 0);
    }
}
