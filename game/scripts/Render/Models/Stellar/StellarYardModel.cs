using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Chantier stellaire (4x4): built by art/models/stellar_yard.py. While a ship is in production, its keel shows in the
/// bay, the crane runs back and forth along the girders and the welding points flicker.
/// </summary>
public sealed class StellarYardModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(StellarModels.Yard, ModelKind.Building, 3.0f, 4, (owner, seed) => new StellarYardModel(owner, seed),
    [
        .. Poses(CraneSeconds),
        new("En production", ModelState.Default with { Producing = true }, CraneSeconds),
    ]);

    private const float CraneSeconds = 6f, CraneReach = 0.9f;
    private readonly Node3D? _crane;
    private readonly Vector3 _craneRest;
    private float _phase;

    private StellarYardModel(int owner, int seed) : base(StellarModels.Yard, owner, seed)
    {
        _crane = Part("Crane");
        _craneRest = _crane?.Position ?? Vector3.Zero;
        Show("Keel", false);
        Show("Sparks", false);
    }

    protected override void Run(in ModelState s)
    {
        bool building = s.Producing && Drive > 0.5f;
        if (building) _phase = Mathf.PosMod(_phase + s.Dt * Mathf.Tau / CraneSeconds, Mathf.Tau);
        if (_crane != null) _crane.Position = _craneRest + new Vector3(Mathf.Sin(_phase) * CraneReach, 0, 0);
        Show("Keel", s.Producing && s.Complete);
        Show("Sparks", building && Mathf.PosMod(s.Time * 7f + Seed, 1f) < 0.55f);
    }
}
