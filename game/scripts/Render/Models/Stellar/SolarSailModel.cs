using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Voile photonique: built by art/models/solar_sail.py. The pinwheel sail turns slowly like a spinning solar sail,
/// faster and leaning toward the heading when it flies.
/// </summary>
public sealed class SolarSailModel : StellarShip
{
    public static readonly ModelSpec Spec = new(StellarModels.Sail, ModelKind.Unit, 0.7f, 1, (owner, seed) => new SolarSailModel(owner, seed), ShipPoses()) { Machine = true };

    private readonly Node3D? _sail;
    private float _spin, _tilt;

    private SolarSailModel(int owner, int seed) : base(StellarModels.Sail, owner, seed)
    {
        _sail = Part("Sail");
        _spin = seed * 0.7f;
    }

    protected override void Fly(in ModelState s)
    {
        if (_sail == null) return;
        _tilt = Mathf.Lerp(_tilt, s.Moving ? 0.25f : 0f, 1f - Mathf.Exp(-s.Dt * 3f));
        _spin = Mathf.PosMod(_spin + s.Dt * (s.Moving ? 1.2f : 0.35f), Mathf.Tau);
        // Leans toward +X (the heading) like a sail filled from behind, and spins about its own mast.
        _sail.Quaternion = new Quaternion(Vector3.Back, -_tilt) * new Quaternion(Vector3.Up, _spin);
    }
}
