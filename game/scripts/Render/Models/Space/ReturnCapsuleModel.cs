namespace Kardashev.Client.Render.Models;

/// <summary>Capsule de retour: built by art/models/return_capsule.py.</summary>
public sealed class ReturnCapsuleModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.ReturnCapsuleKey, ModelKind.Unit, 0.7f, 1, (owner, seed) => new ReturnCapsuleModel(owner, seed));

    private ReturnCapsuleModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.ReturnCapsuleKey, owner, seed) { }
}
