using Godot;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Fonderie solaire (3x3), built by art/models/solar_foundry.py: a golden dish focusing sunlight on a crucible. While
/// it turns Flux into Advanced materials, the melt and the focal point pulse with heat; a strike lets them cool.
/// </summary>
public sealed class SolarFoundryModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(GameContent.SolarFoundryKey, ModelKind.Building, 2.2f, 3, (owner, seed) => new SolarFoundryModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }, Pulse),
        new("En marche", ModelState.Default, Pulse),
        new("Grève", ModelState.Default with { OnStrike = true }, Pulse),
        new("En feu", ModelState.Default with { Health = 0.2f }, Pulse),
    ]);

    private const float Pulse = 1.8f;
    private readonly StandardMaterial3D? _melt, _focus;
    private readonly float _meltGlow, _focusGlow;
    private float _phase;

    private SolarFoundryModel(int owner, int seed) : base(GameContent.SolarFoundryKey, owner, seed)
    {
        _melt = StellarModels.OwnMaterial(Scene, "beacon");
        _focus = StellarModels.OwnMaterial(Scene, "flux");
        _meltGlow = _melt?.EmissionEnergyMultiplier ?? 1f;
        _focusGlow = _focus?.EmissionEnergyMultiplier ?? 1f;
        _phase = seed % 7 / 7f;
    }

    protected override void Run(in ModelState s)
    {
        _phase = (_phase + s.Dt * Drive / Pulse) % 1f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_phase * Mathf.Tau);
        if (_melt != null) _melt.EmissionEnergyMultiplier = _meltGlow * Mathf.Lerp(0.1f, 0.75f + 0.35f * pulse, Drive);
        if (_focus != null) _focus.EmissionEnergyMultiplier = _focusGlow * Mathf.Lerp(0.05f, 0.6f + 0.6f * pulse, Drive);
    }
}
