using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Dock orbital (5x5), built by art/models/orbital_dock.py: a stacked hub inside a slowly turning habitat ring, solar
/// wings on a cross truss, and a docking pier toward the camera. Running, the ring turns; while it trains a ship or
/// researches an upgrade (Producing), the pier's guide lights flash. A strike stops the ring and dims the lights.
/// Upgrades: robotic arms on the truss (neutral), a shared greenhouse lab under a white pennant (virtuous), or a
/// drilled asteroid moored to the pier under the owner's flag (predatory).
/// </summary>
public sealed class DockModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.OrbitalDockKey, ModelKind.Building, 2.25f, 5, (owner, seed) => new DockModel(owner, seed),
        [.. Poses(Chase), new("Production", ModelState.Default with { Producing = true }, Chase)]);

    private const float Chase = 1.2f;  // seconds per flash of the guide lights
    private readonly Node3D? _ring;
    private readonly StandardMaterial3D? _lamp;
    private readonly float _glow;
    private float _turn, _phase;

    private DockModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.OrbitalDockKey, owner, seed)
    {
        _ring = Part("Ring");
        _lamp = StellarModels.OwnMaterial(Scene, "lamp");
        _glow = _lamp?.EmissionEnergyMultiplier ?? 1f;
        _turn = seed % 11 / 11f * Mathf.Tau;
    }

    protected override void Run(in ModelState s)
    {
        _turn = Mathf.PosMod(_turn + s.Dt * Drive * 0.18f, Mathf.Tau);
        if (_ring != null) _ring.Basis = new Basis(Vector3.Up, _turn);
        if (_lamp == null) return;
        _phase = (_phase + s.Dt / Chase) % 1f;
        float level = s.Producing ? 0.35f + 0.9f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(_phase * Mathf.Tau), 3f) : 0.6f;
        _lamp.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.08f, level, Drive);
    }
}
