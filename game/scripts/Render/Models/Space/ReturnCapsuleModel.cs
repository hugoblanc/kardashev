namespace Kardashev.Client.Render.Models;

/// <summary>
/// Capsule de retour: built by art/models/return_capsule.py. A squat cone in the owner's colour on a scorched heat shield,
/// parachute pack on top, service module below. Motionless: seen mostly as an icon in the orbital Dock's queue.
/// </summary>
public sealed class ReturnCapsuleModel : GlbModel
{
    /// <summary>One gallery pose: it neither moves nor fires.</summary>
    private static readonly ModelPose[] Still = [new("Repos", ModelState.Default, 6f)];

    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.ReturnCapsuleKey, ModelKind.Unit, 0.65f, 1, (owner, seed) => new ReturnCapsuleModel(owner, seed), Still);

    private ReturnCapsuleModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.ReturnCapsuleKey, owner, seed) { }
}
