using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Tireur d'élite: built by art/models/sniper.py. Rifle on the shoulder at rest and on the move, kneels to aim and fire:
/// the "fire" clip restarts on every shot so the heavy recoil lands with the tracer, then the bolt is worked.
/// </summary>
public sealed class SniperModel : GlbModel
{
    public static readonly ModelSpec Spec = new("sniper", ModelKind.Unit, 0.95f, 1, (owner, seed) => new SniperModel(owner, seed),
    [
        new("Repos", ModelState.Default, 2f),
        new("Marche", ModelState.Default with { Speed = WalkSpeed }, 0.5f),
        new("Tir", ModelState.Default with { Action = UnitAction.Attack, SinceShot = 0.08f, Aiming = true, AimYaw = 0.5f }, 1.75f),
        new("Visée", ModelState.Default with { Action = UnitAction.Attack, SinceShot = 1.9f, Aiming = true }, 2f),
    ]);

    /// <summary>World speed (m/s) at which the walk clip plays at 1x: the sniper's speed in the content.</summary>
    private const float WalkSpeed = 2.0f;
    /// <summary>Seconds after a shot during which the sniper keeps the fire clip: just past the 1.75 s cooldown, so a
    /// missing next shot shows the aim pose instead of a looped recoil (EntityVisual reports Attack for 2 s).</summary>
    private const float FireWindow = 1.8f;

    private float _lastSinceShot = float.MaxValue;
    private float _turn;

    private SniperModel(int owner, int seed) : base("sniper", owner, seed) { }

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

    /// <summary>Kneeling snipers square up to their target; walking ones keep facing where they go.</summary>
    private void TurnTowardTarget(in ModelState s)
    {
        float goal = s.Aiming && !s.Moving ? s.AimYaw : 0f;
        _turn = s.Dt > 0f ? Mathf.LerpAngle(_turn, goal, 1f - Mathf.Exp(-s.Dt * 12f)) : _turn;
        Scene.Rotation = new Vector3(0, _turn, 0);
    }
}
