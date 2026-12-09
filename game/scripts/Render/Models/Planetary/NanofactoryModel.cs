namespace Kardashev.Client.Render.Models;

/// <summary>Nanofabrique (3x3): built by art/models/nanofactory.py.</summary>
public sealed class NanofactoryModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.NanofactoryKey, ModelKind.Building, 1.8f, 3, (owner, seed) => new NanofactoryModel(owner, seed), Poses(2f));

    private NanofactoryModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.NanofactoryKey, owner, seed) { }

    protected override void Run(in ModelState s) { }
}
