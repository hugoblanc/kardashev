namespace Kardashev.Client.Render.Models;

/// <summary>Constellation: built by art/models/constellation.py.</summary>
public sealed class ConstellationModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.ConstellationKey, ModelKind.Unit, 0.8f, 1, (owner, seed) => new ConstellationModel(owner, seed));

    private ConstellationModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.ConstellationKey, owner, seed) { }
}
