namespace Kardashev.Client.Render.Models;

/// <summary>Navette de retour (trained at the Forge, seen only as an icon): built by art/models/return_shuttle.py.</summary>
public sealed class ReturnShuttleModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.ReturnShuttleKey, ModelKind.Unit, 0.7f, 1, (owner, seed) => new ReturnShuttleModel(owner, seed));

    private ReturnShuttleModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.ReturnShuttleKey, owner, seed) { }
}
