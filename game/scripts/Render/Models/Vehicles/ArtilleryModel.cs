using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Artillerie: six-wheel self-propelled gun built by art/models/artillery.py. On the road the very long barrel lies
/// over the cab, parked it is half raised (the slanted tube is its silhouette); once it fires it goes into battery:
/// spade down, barrel raised high, mount turned to the target.
/// It stays in battery between shots, and the long barrel recoils hard with the whole truck rocking back.
/// </summary>
public sealed class ArtilleryModel : GlbModel
{
    public static readonly ModelSpec Spec = new("artillery", ModelKind.Unit, 1.0f, 1, (owner, seed) => new ArtilleryModel(owner, seed),
    [
        new("Garde", ModelState.Default, 1f),
        new("Roulement", ModelState.Default with { Speed = DriveSpeed }, Mathf.Tau * WheelRadius * EntityVisual.UnitScale / DriveSpeed / 4f),
        new("En batterie", Shot(3f), 1.2f),
        new("Tir, départ", Shot(0.02f), 1.2f),
        new("Tir, recul", Shot(0.15f), 1.2f),
        new("Tir, retour", Shot(0.6f), 1.2f),
        new("Endommagé", ModelState.Default with { Health = 0.2f }, 1.2f),
    ]) { Machine = true };

    /// <summary>World speed of the artillery in the content (1.2 tiles per second).</summary>
    private const float DriveSpeed = 1.2f;
    private const float WheelRadius = 0.1f;
    /// <summary>Barrel elevation on the road (resting on the cab's travel lock), parked and in battery, in radians.</summary>
    private const float TravelPitch = -0.01f, GuardPitch = 0.4f, BatteryPitch = 0.75f;
    /// <summary>Spade folded up against the rear out of battery (it is modelled dug in).</summary>
    private const float SpadeStowed = -2.6f;
    /// <summary>Seconds after a shot during which it stays in battery: longer than its reload.</summary>
    private const float BatteryHold = 5f;
    private const float HalfLength = 0.55f;

    private readonly VehicleMotion.Recoil _recoil = new(Distance: 0.26f, Rock: 0.06f, Kick: 0.04f, Return: 0.8f);
    private readonly Node3D? _turret, _cradle, _barrel, _flash, _spade;
    private readonly Node3D?[] _wheels = new Node3D?[6];
    private readonly Vector3 _barrelRest;
    private float _battery, _guard, _yaw, _wheel;
    private bool _fresh = true;

    private ArtilleryModel(int owner, int seed) : base("artillery", owner, seed)
    {
        _turret = Part("Turret");
        _cradle = Part("Cradle");
        _barrel = Part("Barrel");
        _flash = Part("Flash");
        _spade = Part("Spade");
        _barrelRest = _barrel?.Position ?? default;
        for (int i = 0; i < 3; i++)
        {
            _wheels[i] = Part($"wheel_l{i}");
            _wheels[3 + i] = Part($"wheel_r{i}");
        }
        if (_flash != null) _flash.Visible = false;
        // Parked pose right away (HUD icons never animate), still free to snap to another posture on the first frame.
        Animate(ModelState.Default with { Dt = 0f });
        _fresh = true;
    }

    private static ModelState Shot(float since) =>
        ModelState.Default with { Action = UnitAction.Attack, Aiming = true, AimYaw = 0.5f, SinceShot = since };

    public override void Animate(in ModelState s)
    {
        // A model created mid-fight (or a gallery pose) starts in its posture instead of unfolding from the road.
        float dt = _fresh ? 10f : s.Dt;
        _fresh = false;

        float travel = s.Dt * s.Speed / EntityVisual.UnitScale;
        _wheel = Mathf.PosMod(_wheel - travel / WheelRadius, Mathf.Tau);
        foreach (var w in _wheels) if (w != null) w.Rotation = new Vector3(0, 0, _wheel);

        bool inBattery = !s.Moving && (s.Aiming || s.SinceShot < BatteryHold);
        _battery = Mathf.MoveToward(_battery, inBattery ? 1f : 0f, dt * 1.1f);
        float deploy = Mathf.SmoothStep(0f, 1f, _battery);
        if (s.Aiming) _yaw = s.AimYaw;
        float yawTarget = inBattery && _battery > 0.6f ? _yaw : 0f;

        if (_turret != null)
            _turret.Rotation = new Vector3(0, Mathf.LerpAngle(_turret.Rotation.Y, yawTarget, 1f - Mathf.Exp(-dt * 3f)), 0);
        _guard = Mathf.MoveToward(_guard, s.Moving ? 0f : 1f, dt * 0.8f);
        float rest = Mathf.Lerp(TravelPitch, GuardPitch, Mathf.SmoothStep(0f, 1f, _guard));
        if (_cradle != null) _cradle.Rotation = new Vector3(0, 0, Mathf.Lerp(rest, BatteryPitch, deploy));
        if (_spade != null) _spade.Rotation = new Vector3(0, 0, Mathf.Lerp(SpadeStowed, 0f, deploy));
        float since = s.SinceShot;
        if (_barrel != null) _barrel.Position = _barrelRest - new Vector3(_recoil.Slide(since), 0, 0);
        if (_flash != null) _flash.Visible = since < 0.08f;

        Scene.Quaternion = _recoil.Tilt(since, _turret?.Rotation.Y ?? 0f);
        Scene.Position = new Vector3(0, _recoil.Lift(since, HalfLength), 0);
    }
}
