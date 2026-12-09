namespace Kardashev.Client.Render.Models;

/// <summary>Premier Pétale (3x3, L1): built by art/models/first_petal.py.</summary>
public sealed class PetalModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.PetalKey, ModelKind.Building, 3.2f, 3, (owner, seed) => new PetalModel(owner, seed));

    private PetalModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.PetalKey, owner, seed) { }

    public override void Animate(in ModelState s) => ModelKit.Grow(Root, s);
}
