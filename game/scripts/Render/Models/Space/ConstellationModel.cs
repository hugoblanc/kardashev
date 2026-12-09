using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Constellation: built by art/models/constellation.py. Three satellites in formation, immobile in low orbit: the
/// whole formation turns slowly about its centre, each constellation at its own phase (the seed).
/// </summary>
public sealed class ConstellationModel : GlbModel
{
    /// <summary>One gallery pose: it neither moves nor fires.</summary>
    private static readonly ModelPose[] Still = [new("Repos", ModelState.Default, 6f)];

    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.ConstellationKey, ModelKind.Unit, 0.65f, 1, (owner, seed) => new ConstellationModel(owner, seed), Still);

    private readonly Node3D? _formation;

    private ConstellationModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.ConstellationKey, owner, seed) =>
        _formation = Part("Formation");

    public override void Animate(in ModelState s)
    {
        if (_formation != null) _formation.Rotation = new Vector3(0, s.Time * 0.25f + Seed * 0.9f, 0);
    }
}
