using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Nanofabrique (3x3): built by art/models/nanofactory.py. While it runs, the violet molecule floating in the open
/// assembler turns and the violet of the Advanced materials (halo, core, crate bands) pulses; a strike winds both down.
/// Upgrades: an orange robot arm serving the assembler (neutral), green sorting bins (virtuous), or a heap of black ore
/// and the khaki armoured truck that brought it (predatory).
/// </summary>
public sealed class NanofactoryModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.NanofactoryKey, ModelKind.Building, 1.55f, 3, (owner, seed) => new NanofactoryModel(owner, seed), Poses(Pulse));

    private const float Pulse = 1.4f;
    private readonly Node3D? _molecule;
    private readonly StandardMaterial3D? _plasma;
    private readonly float _glow;
    private float _phase;

    private NanofactoryModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.NanofactoryKey, owner, seed)
    {
        _molecule = Part("Molecule");
        _plasma = StellarModels.OwnMaterial(Scene, "plasma");
        _glow = _plasma?.EmissionEnergyMultiplier ?? 1f;
        _phase = seed % 11 / 11f;
    }

    protected override void Run(in ModelState s)
    {
        _molecule?.RotateY(s.Dt * Drive * 1.1f);
        _phase = (_phase + s.Dt * Drive / Pulse) % 1f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_phase * Mathf.Tau);
        if (_plasma != null) _plasma.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.1f, 0.6f + 0.6f * pulse, Drive);
    }
}
