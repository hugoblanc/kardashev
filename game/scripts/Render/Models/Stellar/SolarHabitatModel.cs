using Godot;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Anneau d'habitat (3x3), built by art/models/solar_habitat.py: a ceramic Stanford torus under a golden mirror that
/// sends sunlight into it. Lived in, the ring turns slowly and its glazing is lit; under construction or during a
/// strike the ring stops and the glazing goes dim.
/// </summary>
public sealed class SolarHabitatModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(GameContent.SolarHabitatKey, ModelKind.Building, 2.1f, 3, (owner, seed) => new SolarHabitatModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }, 8f),
        new("Habité", ModelState.Default, 8f),
        new("Grève", ModelState.Default with { OnStrike = true }, 8f),
        new("En feu", ModelState.Default with { Health = 0.2f }, 8f),
    ]);

    private readonly Node3D? _ring;
    private readonly StandardMaterial3D? _glass;
    private readonly float _glow;
    private float _turn;

    private SolarHabitatModel(int owner, int seed) : base(GameContent.SolarHabitatKey, owner, seed)
    {
        _ring = Part("Ring");
        _glass = StellarModels.OwnMaterial(Scene, "window_lit");
        _glow = _glass?.EmissionEnergyMultiplier ?? 1f;
        _turn = seed % 11 / 11f * Mathf.Tau;
    }

    protected override void Run(in ModelState s)
    {
        _turn = Mathf.PosMod(_turn + s.Dt * Drive * 0.2f, Mathf.Tau);
        if (_ring != null) _ring.Basis = new Basis(Vector3.Up, _turn);
        if (_glass != null) _glass.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.05f, 1f, Drive);
    }
}
