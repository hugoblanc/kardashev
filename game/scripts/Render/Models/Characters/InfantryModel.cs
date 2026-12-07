using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Fantassin: built by art/models/infantry.py. Rifle across the chest at rest and on the move,
/// shouldered when it fights: the "fire" clip restarts on every shot so the recoil lands with the tracer.
/// </summary>
public sealed class InfantryModel : GlbModel
{
    public static readonly ModelSpec Spec = new("infantry", ModelKind.Unit, 0.95f, 1, (owner, seed) => new InfantryModel(owner, seed),
    [
        new("Repos", ModelState.Default, 2f),
        new("Marche", ModelState.Default with { Speed = WalkSpeed }, 0.5f),
        new("Tir", ModelState.Default with { Action = UnitAction.Attack, SinceShot = 0.05f, Aiming = true, AimYaw = 0.5f }, 1f),
        new("Visée", ModelState.Default with { Action = UnitAction.Attack, SinceShot = 3f, Aiming = true }, 2f),
    ]);

    /// <summary>World speed (m/s) at which the walk clip plays at 1x: the infantry's speed in the content.</summary>
    private const float WalkSpeed = 2.2f;
    /// <summary>Seconds after a shot during which the soldier keeps firing rather than just aiming (cooldown is 1 s).</summary>
    private const float FireWindow = 1.4f;

    private float _lastSinceShot = float.MaxValue;
    private float _turn;

    private InfantryModel(int owner, int seed) : base("infantry", owner, seed) { }

    public override void Animate(in ModelState s)
    {
        string clip = s.Moving ? "walk"
            : s.Action == UnitAction.Attack ? (s.SinceShot < FireWindow ? "fire" : "aim")
            : "idle";
        float speed = s.Moving ? Mathf.Clamp(s.Speed / WalkSpeed, 0.5f, 1.6f) : 1f;
        Play(clip, s.Dt, speed);
        if (clip == "fire" && s.SinceShot < _lastSinceShot && Player != null) Player.Seek(s.SinceShot, true);
        _lastSinceShot = s.SinceShot;
        TurnTowardTarget(s);
    }

    /// <summary>Standing soldiers square up to their target; walking ones keep facing where they go.</summary>
    private void TurnTowardTarget(in ModelState s)
    {
        float goal = s.Aiming && !s.Moving ? s.AimYaw : 0f;
        _turn = s.Dt > 0f ? Mathf.LerpAngle(_turn, goal, 1f - Mathf.Exp(-s.Dt * 12f)) : _turn;
        Scene.Rotation = new Vector3(0, _turn, 0);
    }
}
