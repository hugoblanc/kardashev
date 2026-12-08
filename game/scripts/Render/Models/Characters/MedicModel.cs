using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Infirmier: built by art/models/medic.py. Unarmed; a heal is reported like a shot (Action Attack, SinceShot since
/// the last heal, AimYaw toward the patient), so it kneels and bandages while heals keep coming, facing its patient.
/// </summary>
public sealed class MedicModel : GlbModel
{
    public static readonly ModelSpec Spec = new("medic", ModelKind.Unit, 0.95f, 1, (owner, seed) => new MedicModel(owner, seed),
    [
        new("Repos", ModelState.Default, 2f),
        new("Marche", ModelState.Default with { Speed = WalkSpeed }, 0.5f),
        new("Soin", ModelState.Default with { Action = UnitAction.Attack, SinceShot = 0.1f, Aiming = true, AimYaw = 0.5f }, 1f),
        new("Entre deux soins", ModelState.Default with { Action = UnitAction.Attack, SinceShot = 1.7f, Aiming = true, AimYaw = 0.5f }, 2f),
    ]);

    /// <summary>World speed (m/s) at which the walk clip plays at 1x: the medic's speed in the content.</summary>
    private const float WalkSpeed = 2.2f;
    /// <summary>Seconds after a heal during which the medic keeps bandaging (one heal per second).</summary>
    private const float HealWindow = 1.4f;

    private float _lastSinceShot = float.MaxValue;
    private float _turn;

    private MedicModel(int owner, int seed) : base("medic", owner, seed) => Show("bandage", false);

    public override void Animate(in ModelState s)
    {
        string clip = s.Moving ? "walk"
            : s.Action == UnitAction.Attack && s.SinceShot < HealWindow ? "heal"
            : "idle";
        float speed = s.Moving ? Mathf.Clamp(s.Speed / WalkSpeed, 0.5f, 1.6f) : 1f;
        Play(clip, s.Dt, speed);
        Show("bandage", clip == "heal");
        if (clip == "heal" && s.SinceShot < _lastSinceShot && Player != null) Player.Seek(s.SinceShot, true);
        _lastSinceShot = s.SinceShot;
        TurnTowardPatient(s);
    }

    /// <summary>A medic at work faces its patient; walking, it faces where it goes.</summary>
    private void TurnTowardPatient(in ModelState s)
    {
        float goal = s.Aiming && !s.Moving ? s.AimYaw : 0f;
        _turn = s.Dt > 0f ? Mathf.LerpAngle(_turn, goal, 1f - Mathf.Exp(-s.Dt * 12f)) : _turn;
        Scene.Rotation = new Vector3(0, _turn, 0);
    }
}
