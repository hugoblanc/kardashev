namespace Kardashev.Client.Render.Models;

/// <summary>Module de station: built by art/models/station_module.py.</summary>
public sealed class StationModuleModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.StationModuleKey, ModelKind.Unit, 0.8f, 1, (owner, seed) => new StationModuleModel(owner, seed));

    private StationModuleModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.StationModuleKey, owner, seed) { }
}
