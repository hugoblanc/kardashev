using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Batterie antiaérienne: twin-gun tracked vehicle built by art/models/antiair.py. The search radar spins all the
/// time, the tracks scroll with the ground speed, the turret follows its target and the guns climb steeply while it
/// aims (they never come fully down: raised guns are its silhouette). Each shot fires left then right, each barrel
/// with its own kick and muzzle flash.
/// </summary>
public sealed class AntiAirModel : GlbModel
{
    public static readonly ModelSpec Spec = new("antiair", ModelKind.Unit, 0.85f, 1, (owner, seed) => new AntiAirModel(owner, seed),
    [
        new("Repos", ModelState.Default, Mathf.Tau / RadarSpin),
        new("Roulement", ModelState.Default with { Speed = DriveSpeed }, VehicleMotion.TreadPeriod(CleatPitch, DriveSpeed)),
        new("Visée", ModelState.Default with { Aiming = true, AimYaw = 0.9f }, 1.2f),
        new("Tir, gauche", Shot(0.02f), 1.2f),
        new("Tir, droite", Shot(SecondGun + 0.02f), 1.2f),
        new("Tir, retour", Shot(0.4f), 1.2f),
        new("Endommagé", ModelState.Default with { Health = 0.2f }, 1.2f),
    ]) { Machine = true };

    /// <summary>World speed of the battery in the content (1.8 tiles per second).</summary>
    private const float DriveSpeed = 1.8f;
    /// <summary>Spacing of the cleats in art/models/antiair.py: the tread group slides one pitch, then jumps back.</summary>
    private const float CleatPitch = 0.076f;
    private const float WheelRadius = 0.068f;
    /// <summary>Radar turn rate, radians per second.</summary>
    private const float RadarSpin = 2.4f;
    /// <summary>Gun elevation at rest and while aiming at a drone, in radians.</summary>
    private const float RestPitch = 0.5f, AimPitch = 1.05f;
    /// <summary>Delay of the right gun after the left one, in seconds.</summary>
    private const float SecondGun = 0.12f;
    private const float HalfLength = 0.48f;

    private readonly VehicleMotion.Recoil _gun = new(Distance: 0.07f, Rock: 0f, Kick: 0.02f, Return: 0.2f);
    private readonly VehicleMotion.Recoil _hull = new(Distance: 0f, Rock: 0.02f, Kick: 0.03f, Return: 0.3f);
    private readonly Node3D? _turret, _cradle, _radar, _treads;
    private readonly Node3D?[] _barrels = new Node3D?[2], _flashes = new Node3D?[2];
    private readonly Vector3[] _barrelRest = new Vector3[2];
    private readonly Node3D?[] _wheels = new Node3D?[8];
    private readonly Vector3 _treadsRest;
    private float _cleat, _wheel, _spin, _pitch = RestPitch;
    private bool _fresh = true;

    private AntiAirModel(int owner, int seed) : base("antiair", owner, seed)
    {
        _turret = Part("Turret");
        _cradle = Part("Cradle");
        _radar = Part("Radar");
        _treads = Part("Treads");
        _treadsRest = _treads?.Position ?? default;
        string[] sides = ["L", "R"];
        for (int i = 0; i < 2; i++)
        {
            _barrels[i] = Part("Barrel" + sides[i]);
            _flashes[i] = Part("Flash" + sides[i]);
            _barrelRest[i] = _barrels[i]?.Position ?? default;
            if (_flashes[i] is { } f) f.Visible = false;
        }
        for (int i = 0; i < 4; i++)
        {
            _wheels[i] = Part($"wheel_l{i}");
            _wheels[4 + i] = Part($"wheel_r{i}");
        }
        // Guns raised right away (HUD icons never animate).
        if (_cradle != null) _cradle.Rotation = new Vector3(0, 0, RestPitch);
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

        _spin = Mathf.PosMod(_spin + s.Dt * RadarSpin, Mathf.Tau);
        if (_radar != null) _radar.Rotation = new Vector3(0, _spin, 0);

        if (_turret != null) Turrets.Aim(_turret, s);
        // A model created mid-fight (or a gallery pose) starts with its guns already up.
        float target = s.Aiming ? AimPitch : RestPitch;
        _pitch = _fresh ? target : Mathf.Lerp(_pitch, target, 1f - Mathf.Exp(-s.Dt * 4f));
        _fresh = false;
        if (_cradle != null) _cradle.Rotation = new Vector3(0, 0, _pitch);

        float since = s.SinceShot;
        for (int i = 0; i < 2; i++)
        {
            float local = since - i * SecondGun;
            if (_barrels[i] is { } b) b.Position = _barrelRest[i] - new Vector3(local >= 0f ? _gun.Slide(local) : 0f, 0, 0);
            if (_flashes[i] is { } f) f.Visible = local >= 0f && local < 0.06f;
        }

        Scene.Quaternion = _hull.Tilt(since, _turret?.Rotation.Y ?? 0f);
        Scene.Position = new Vector3(0, _hull.Lift(since, HalfLength), 0);
    }
}
