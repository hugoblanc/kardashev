using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Centre de données (3x3): built by art/models/datacenter.py. While it computes, the green rows of server lights flicker and the
/// three cooling fans on the machine hall turn; a strike stops the fans and dims the lights.
/// Upgrades: a pearl "brain" dome ringed in green on the middle terrace (neutral), a solar shade over the cooling basin
/// (virtuous), or a mast bristling with cameras and listening dishes (predatory).
/// </summary>
public sealed class DataCenterModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.DataCenterKey, ModelKind.Building, 2.4f, 3, (owner, seed) => new DataCenterModel(owner, seed), Poses(1f));

    private readonly Node3D?[] _fans = new Node3D?[3];
    private readonly StandardMaterial3D? _lights;
    private readonly float _glow;
    private float _clock;

    private DataCenterModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.DataCenterKey, owner, seed)
    {
        for (int i = 0; i < _fans.Length; i++) _fans[i] = Part($"Fan{i}");
        _lights = StellarModels.OwnMaterial(Scene, "data_glow");
        _glow = _lights?.EmissionEnergyMultiplier ?? 1f;
        _clock = seed % 17;
    }

    protected override void Run(in ModelState s)
    {
        for (int i = 0; i < _fans.Length; i++) _fans[i]?.RotateY(s.Dt * Drive * (7f + i));
        _clock += s.Dt * Drive;
        // Two beats out of phase read as busy servers rather than a slow breathing light.
        float flicker = 0.75f + 0.15f * Mathf.Sin(_clock * 9f) + 0.1f * Mathf.Sin(_clock * 23f);
        if (_lights != null) _lights.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.08f, flicker, Drive);
    }
}
