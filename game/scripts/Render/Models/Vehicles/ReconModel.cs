using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Éclaireur: light open 4x4 built by art/models/recon.py. The wheels turn with the ground speed, the body bounces and
/// rolls on its soft suspension, the whip antenna bends back with speed, and the pintle machine gun follows its
/// target and fires a three-round burst per shot, each round with a small kick and a muzzle flash.
/// </summary>
public sealed class ReconModel : GlbModel
{
    public static readonly ModelSpec Spec = new("recon", ModelKind.Unit, 0.6f, 1, (owner, seed) => new ReconModel(owner, seed),
    [
        new("Repos", ModelState.Default, 1.6f),
        new("Roulement", ModelState.Default with { Speed = DriveSpeed }, Mathf.Tau * WheelRadius * EntityVisual.UnitScale / DriveSpeed / 4f),
        new("Visée", ModelState.Default with { Aiming = true, AimYaw = 0.9f }, 1.2f),
        new("Tir, départ", Shot(0.01f), 0.8f),
        new("Tir, rafale", Shot(0.11f), 0.8f),
        new("Tir, retour", Shot(0.4f), 0.8f),
        new("Endommagé", ModelState.Default with { Health = 0.2f }, 1.2f),
    ]) { Machine = true };

    /// <summary>World speed of the scout car in the content (3.6 tiles per second).</summary>
    private const float DriveSpeed = 3.6f;
    private const float WheelRadius = 0.09f;
    /// <summary>One shot of the simulation is a burst of <see cref="Rounds"/> rounds, <see cref="RoundGap"/> seconds apart.</summary>
    private const int Rounds = 3;
    private const float RoundGap = 0.1f;
    private const float HalfLength = 0.42f;

    private readonly VehicleMotion.Recoil _round = new(Distance: 0.035f, Rock: 0f, Kick: 0.015f, Return: 0.07f);
    private readonly VehicleMotion.Recoil _burst = new(Distance: 0f, Rock: 0.015f);
    private readonly Node3D? _turret, _barrel, _flash, _antenna;
    private readonly Node3D?[] _wheels = new Node3D?[4];
    private readonly Vector3 _barrelRest;
    private float _wheel, _bob, _lean;

    private ReconModel(int owner, int seed) : base("recon", owner, seed)
    {
        _turret = Part("Turret");
        _barrel = Part("Barrel");
        _flash = Part("Flash");
        _antenna = Part("Antenna");
        _barrelRest = _barrel?.Position ?? default;
        for (int i = 0; i < 2; i++)
        {
            _wheels[i] = Part($"wheel_l{i}");
            _wheels[2 + i] = Part($"wheel_r{i}");
        }
        if (_flash != null) _flash.Visible = false;
    }

    private static ModelState Shot(float since) =>
        ModelState.Default with { Action = UnitAction.Attack, Aiming = true, AimYaw = 0.7f, SinceShot = since };

    public override void Animate(in ModelState s)
    {
        float travel = s.Dt * s.Speed / EntityVisual.UnitScale;
        _wheel = Mathf.PosMod(_wheel - travel / WheelRadius, Mathf.Tau);
        foreach (var w in _wheels) if (w != null) w.Rotation = new Vector3(0, 0, _wheel);

        if (_turret != null) Turrets.Aim(_turret, s);
        float since = s.SinceShot;
        int round = Mathf.Clamp(Mathf.FloorToInt(since / RoundGap), 0, Rounds - 1);
        float sinceRound = since - round * RoundGap;
        if (_barrel != null) _barrel.Position = _barrelRest - new Vector3(_round.Slide(sinceRound), 0, 0);
        if (_flash != null) _flash.Visible = sinceRound < 0.04f;

        // Light, nervous suspension: quick pitch and roll in step with the distance driven.
        _bob = Mathf.PosMod(_bob + travel * 30f, Mathf.Tau * 10f);
        float pitch = s.Moving ? Mathf.Sin(_bob) * 0.014f : 0f;
        float roll = s.Moving ? Mathf.Sin(_bob * 0.7f + 1f) * 0.018f : 0f;
        Scene.Quaternion = _burst.Tilt(since, _turret?.Rotation.Y ?? 0f) * new Quaternion(Vector3.Back, pitch) * new Quaternion(Vector3.Right, roll);
        Scene.Position = new Vector3(0, _burst.Lift(since, HalfLength) + Mathf.Abs(pitch) * HalfLength, 0);

        // The whip bends back with speed and keeps quivering; a burst shakes it too.
        _lean = Mathf.Lerp(_lean, s.Moving ? 0.22f : 0f, 1f - Mathf.Exp(-s.Dt * 4f));
        float quiver = (s.Moving ? 0.05f : 0.015f) * Mathf.Sin(s.Time * 11f) + (since < 0.5f ? 0.06f * (1f - since * 2f) * Mathf.Sin(since * 60f) : 0f);
        if (_antenna != null) _antenna.Rotation = new Vector3(roll * 3f, 0, _lean + quiver);
    }
}
