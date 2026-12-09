using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Graine d'essaim (age 3 content, trained at the orbital Dock, seen only as an icon): built by art/models/swarm_seed.py.
/// A bud of folded mirror petals round a core in the owner's colour, turning slowly on its propulsion ring.
/// </summary>
public sealed class SwarmSeedModel : GlbModel
{
    /// <summary>One gallery pose: it neither moves nor fires.</summary>
    private static readonly ModelPose[] Still = [new("Repos", ModelState.Default, 6f)];

    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.SwarmSeedKey, ModelKind.Unit, 0.7f, 1, (owner, seed) => new SwarmSeedModel(owner, seed), Still);

    private readonly Node3D? _bud;

    private SwarmSeedModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.SwarmSeedKey, owner, seed) =>
        _bud = Part("Bud");

    public override void Animate(in ModelState s)
    {
        if (_bud != null) _bud.Rotation = new Vector3(0, s.Time * 0.3f, 0);
    }
}
