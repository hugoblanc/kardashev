using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Génie, a unique hero: built by art/models/genius.py. Not on the map yet (no "genius" unit in the content),
/// shown by the gallery so the model is ready when geniuses get a body. Any action plays the "eureka" gesture.
/// </summary>
public sealed class GeniusModel : GlbModel
{
    public static readonly ModelSpec Spec = new("genius", ModelKind.Unit, 0.95f, 1, (owner, seed) => new GeniusModel(owner, seed),
    [
        new("Repos", ModelState.Default, 3f),
        new("Marche", ModelState.Default with { Speed = WalkSpeed }, 14 / 24f),
        new("Idée", ModelState.Default with { Action = UnitAction.Build }, 1.5f),
    ]);

    /// <summary>World speed (m/s) at which the walk clip plays at 1x.</summary>
    private const float WalkSpeed = 1.8f;

    private GeniusModel(int owner, int seed) : base("genius", owner, seed) { }

    public override void Animate(in ModelState s)
    {
        string clip = s.Moving ? "walk" : s.Action == UnitAction.Idle ? "idle" : "eureka";
        Play(clip, s.Dt, s.Moving ? Mathf.Clamp(s.Speed / WalkSpeed, 0.5f, 1.6f) : 1f);
    }
}
