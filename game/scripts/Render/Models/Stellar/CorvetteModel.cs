namespace Kardashev.Client.Render.Models;

/// <summary>Corvette à laser: built by art/models/corvette.py. A needle hull, a twin dorsal laser, two engines.</summary>
public sealed class CorvetteModel : StellarShip
{
    public static readonly ModelSpec Spec = new(StellarModels.Corvette, ModelKind.Unit, 0.55f, 1, (owner, seed) => new CorvetteModel(owner, seed), ShipPoses()) { Machine = true };

    private CorvetteModel(int owner, int seed) : base(StellarModels.Corvette, owner, seed) { }
}
