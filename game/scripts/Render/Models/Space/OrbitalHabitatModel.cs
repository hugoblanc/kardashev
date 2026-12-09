using Godot;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Habitat orbital (3x3), built by art/models/orbital_habitat.py: an upright habitat wheel around a docking hub, so it
/// does not read as the Dock's flat ring. Lived in, the wheel turns slowly about the hub and its portholes are lit;
/// under construction or during a strike the wheel stops and the portholes go dim.
/// </summary>
public sealed class OrbitalHabitatModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(GameContent.OrbitalHabitatKey, ModelKind.Building, 2.3f, 3, (owner, seed) => new OrbitalHabitatModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }, 8f),
        new("Habité", ModelState.Default, 8f),
        new("Grève", ModelState.Default with { OnStrike = true }, 8f),
        new("En feu", ModelState.Default with { Health = 0.2f }, 8f),
    ]);

    private readonly Node3D? _wheel;
    private readonly StandardMaterial3D? _windows;
    private readonly float _glow;
    private float _turn;

    private OrbitalHabitatModel(int owner, int seed) : base(GameContent.OrbitalHabitatKey, owner, seed)
    {
        _wheel = Part("Wheel");
        _windows = StellarModels.OwnMaterial(Scene, "window_lit");
        _glow = _windows?.EmissionEnergyMultiplier ?? 1f;
        _turn = seed % 13 / 13f * Mathf.Tau;
    }

    // The wheel's axis is Blender's Y, Godot's Z.
    protected override void Run(in ModelState s)
    {
        _turn = Mathf.PosMod(_turn + s.Dt * Drive * 0.25f, Mathf.Tau);
        if (_wheel != null) _wheel.Basis = new Basis(Vector3.Back, _turn);
        if (_windows != null) _windows.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.05f, 1f, Drive);
    }
}
