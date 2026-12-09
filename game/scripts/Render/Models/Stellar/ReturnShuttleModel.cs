namespace Kardashev.Client.Render.Models;

/// <summary>
/// Navette de retour (trained at the Forge, seen only as an icon): built by art/models/return_shuttle.py. A stubby
/// delta-winged shuttle, ceramic belly and back in the owner's colour. Motionless: it never flies on a map.
/// </summary>
public sealed class ReturnShuttleModel : GlbModel
{
    /// <summary>One gallery pose: it neither moves nor fires.</summary>
    private static readonly ModelPose[] Still = [new("Repos", ModelState.Default, 6f)];

    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.ReturnShuttleKey, ModelKind.Unit, 0.55f, 1, (owner, seed) => new ReturnShuttleModel(owner, seed), Still);

    private ReturnShuttleModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.ReturnShuttleKey, owner, seed) { }
}
