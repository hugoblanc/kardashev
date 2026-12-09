using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// A ship of the orbit or the solar system, drawn in Blender at its hover height with the parts every ship shares: Body (bobs in
/// place), Engines (nozzles that stretch with thrust), Thrust (flames shown only in flight), Gun (turns toward the target) and Flash (shown for a moment
/// after a shot). Each ship adds its own motion in <see cref="Fly"/>.
/// </summary>
public abstract class StellarShip : GlbModel
{
    protected Node3D? Body { get; }
    private readonly Node3D? _gun, _flash, _engines, _flames;
    private readonly Vector3 _bodyRest;
    private float _thrust;

    protected StellarShip(string key, int owner, int seed) : base(key, owner, seed)
    {
        Body = Part("Body");
        _gun = Part("Gun");
        _flash = Part("Flash");
        _engines = Part("Engines");
        _flames = Part("Thrust");
        _bodyRest = Body?.Position ?? Vector3.Zero;
        if (_flash != null) _flash.Visible = false;
        if (_flames != null) _flames.Visible = false;  // HUD icons are never animated: a ship at rest shows no flame
    }

    /// <summary>The gallery's unit poses, with a shot seen just after the trigger.</summary>
    protected static ModelPose[] ShipPoses(params ModelPose[] extra) =>
    [
        new("Repos", ModelState.Default, 2.8f),
        new("Vol", ModelState.Default with { Speed = 3f }, 1.2f),
        new("Tir", ModelState.Default with { Action = UnitAction.Attack, Aiming = true, AimYaw = 0.6f, SinceShot = 0.03f }, 1.2f),
        .. extra,
    ];

    public sealed override void Animate(in ModelState s)
    {
        float bob = Mathf.Sin(s.Time * 1.8f + Seed) * 0.03f;
        if (Body != null) Body.Position = _bodyRest + new Vector3(0, bob, 0);
        if (_gun != null) Turrets.Aim(_gun, s);
        if (_flash != null) _flash.Visible = s.SinceShot < 0.08f;
        _thrust = Mathf.Lerp(_thrust, s.Moving ? 1f : 0f, 1f - Mathf.Exp(-s.Dt * 4f));
        if (_engines != null)
        {
            float flicker = 1f + 0.08f * Mathf.Sin(s.Time * 29f + Seed);
            _engines.Scale = new Vector3((1f + 1.4f * _thrust) * flicker, flicker, flicker);
        }
        if (_flames != null)
        {
            _flames.Visible = _thrust > 0.1f;
            _flames.Scale = new Vector3(_thrust * (1f + 0.15f * Mathf.Sin(s.Time * 23f + Seed)), 1f, 1f);
        }
        Fly(s);
    }

    /// <summary>The ship's own moving parts (sail, orbiting drones, payload).</summary>
    protected virtual void Fly(in ModelState s) { }
}
