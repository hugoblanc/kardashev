namespace Kardashev.Client.Render.Models;

/// <summary>Graine d'essaim (age 3 content, trained at the orbital Dock, seen only as an icon): built by art/models/swarm_seed.py.</summary>
public sealed class SwarmSeedModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.SwarmSeedKey, ModelKind.Unit, 0.7f, 1, (owner, seed) => new SwarmSeedModel(owner, seed));

    private SwarmSeedModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.SwarmSeedKey, owner, seed) { }
}
