namespace Kardashev.Client.Render.Models;

/// <summary>Frégate à bouclier de glace: built by art/models/stellar_frigate.py. A broad hull behind a faceted ice bow, a twin turret.</summary>
public sealed class StellarFrigateModel : StellarShip
{
    public static readonly ModelSpec Spec = new(StellarModels.Frigate, ModelKind.Unit, 0.65f, 1, (owner, seed) => new StellarFrigateModel(owner, seed), ShipPoses()) { Machine = true };

    private StellarFrigateModel(int owner, int seed) : base(StellarModels.Frigate, owner, seed) { }
}
