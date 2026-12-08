using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Segment d'essaim (2x2): built by art/models/swarm_segment.py. While it collects, the golden mirror sways a little,
/// as if it tracked the Sun; it stops during a strike. Dozens stand side by side: each sways on its own clock.
/// </summary>
public sealed class SwarmSegmentModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(StellarModels.Segment, ModelKind.Building, 1.0f, 2, (owner, seed) => new SwarmSegmentModel(owner, seed), Poses(Sway));

    private const float Sway = 5f;
    private readonly Node3D? _mirror;
    private readonly Quaternion _rest;
    private float _phase;

    private SwarmSegmentModel(int owner, int seed) : base(StellarModels.Segment, owner, seed)
    {
        _mirror = Part("Mirror");
        _rest = _mirror?.Quaternion ?? Quaternion.Identity;
        _phase = seed % 17 / 17f * Mathf.Tau;
    }

    protected override void Run(in ModelState s)
    {
        if (_mirror == null) return;
        _phase = Mathf.PosMod(_phase + s.Dt * Drive * Mathf.Tau / Sway, Mathf.Tau);
        _mirror.Quaternion = new Quaternion(Vector3.Right, Mathf.Sin(_phase) * 0.06f) * new Quaternion(Vector3.Back, Mathf.Cos(_phase) * 0.06f) * _rest;
    }
}
