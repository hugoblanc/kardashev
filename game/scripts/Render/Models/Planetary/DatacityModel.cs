namespace Kardashev.Client.Render.Models;

/// <summary>Datacité (3x3): built by art/models/datacity.py.</summary>
public sealed class DatacityModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.DatacityKey, ModelKind.Building, 2.4f, 3, (owner, seed) => new DatacityModel(owner, seed), Poses(2f));

    private DatacityModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.DatacityKey, owner, seed) { }

    protected override void Run(in ModelState s) { }
}
