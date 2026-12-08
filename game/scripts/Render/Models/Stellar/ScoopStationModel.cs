using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Station d'écopage (3x3): built by art/models/scoop_station.py. Running, the intake crown at the mouth of the scoop
/// turns about the funnel's axis and the Helium-3 rings pulse; a strike stops the crown and dims the bands.
/// </summary>
public sealed class ScoopStationModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(StellarModels.Scoop, ModelKind.Building, 1.7f, 3, (owner, seed) => new ScoopStationModel(owner, seed), Poses(Pulse));

    private const float Pulse = 2f;
    /// <summary>Axis of the funnel in art/models/scoop_station.py (35° toward the camera from +X, raised 25°), in Godot axes.</summary>
    private static readonly Vector3 BoomAxis = new Vector3(
        Mathf.Cos(Mathf.DegToRad(25f)) * Mathf.Cos(Mathf.DegToRad(35f)), Mathf.Sin(Mathf.DegToRad(25f)), Mathf.Cos(Mathf.DegToRad(25f)) * Mathf.Sin(Mathf.DegToRad(35f)));

    private readonly Node3D? _intake;
    private readonly StandardMaterial3D? _helium;
    private readonly float _glow;
    private float _turn, _phase;

    private ScoopStationModel(int owner, int seed) : base(StellarModels.Scoop, owner, seed)
    {
        _intake = Part("Intake");
        _helium = StellarModels.OwnMaterial(Scene, "helium3");
        _glow = _helium?.EmissionEnergyMultiplier ?? 1f;
        _phase = seed % 7 / 7f;
    }

    protected override void Run(in ModelState s)
    {
        _turn = Mathf.PosMod(_turn + s.Dt * Drive * 1.6f, Mathf.Tau);
        if (_intake != null) _intake.Basis = new Basis(BoomAxis, _turn);
        _phase = (_phase + s.Dt * Drive / Pulse) % 1f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_phase * Mathf.Tau);
        if (_helium != null) _helium.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.1f, 0.7f + 0.5f * pulse, Drive);
    }
}
