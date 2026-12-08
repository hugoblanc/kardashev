using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Substrat de calcul (3x3): built by art/models/compute_substrate.py. While it computes, the green seams between the
/// layers flicker like a working processor; a strike leaves them almost dark.
/// </summary>
public sealed class ComputeSubstrateModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(StellarModels.Substrate, ModelKind.Building, 2.4f, 3, (owner, seed) => new ComputeSubstrateModel(owner, seed), Poses(Cycle));

    private const float Cycle = 1.5f;
    private readonly StandardMaterial3D? _seams;
    private readonly float _glow;
    private float _phase;

    private ComputeSubstrateModel(int owner, int seed) : base(StellarModels.Substrate, owner, seed)
    {
        _seams = StellarModels.OwnMaterial(Scene, "data_glow");
        _glow = _seams?.EmissionEnergyMultiplier ?? 1f;
        _phase = seed % 5 / 5f;
    }

    protected override void Run(in ModelState s)
    {
        if (_seams == null) return;
        _phase = (_phase + s.Dt * Drive / Cycle) % 1f;
        // Two beats of different lengths: the glow never settles into a plain pulse.
        float t = _phase * Mathf.Tau;
        float flicker = 0.75f + 0.15f * Mathf.Sin(t * 3f) + 0.1f * Mathf.Sin(t * 7f);
        _seams.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.08f, flicker, Drive);
    }
}
