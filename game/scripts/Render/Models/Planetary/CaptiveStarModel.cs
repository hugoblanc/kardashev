namespace Kardashev.Client.Render.Models;

/// <summary>Étoile captive (4x4): built by art/models/captive_star.py.</summary>
public sealed class CaptiveStarModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.CaptiveStarKey, ModelKind.Building, 3.0f, 4, (owner, seed) => new CaptiveStarModel(owner, seed), Poses(2f));

    private CaptiveStarModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.CaptiveStarKey, owner, seed) { }

    protected override void Run(in ModelState s) { }
}
