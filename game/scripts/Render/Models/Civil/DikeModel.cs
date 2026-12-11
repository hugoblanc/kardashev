namespace Kardashev.Client.Render.Models;

/// <summary>
/// Digue (2x2): built by art/models/dike.py. A concrete flood wall on a grassy levee with high water behind it,
/// a sluice gate, a pumping station and sandbags. Static once built: it only rises during construction.
/// </summary>
public sealed class DikeModel : GlbModel
{
    public static readonly ModelSpec Spec = new("dike", ModelKind.Building, 1.2f, 2, (owner, seed) => new DikeModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("En service", ModelState.Default),
    ]);

    private DikeModel(int owner, int seed) : base("dike", owner, seed) { }

    public override void Animate(in ModelState s) => ModelKit.Grow(Root, s);
}
