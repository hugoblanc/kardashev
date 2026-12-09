namespace Kardashev.Client.Render.Models;

/// <summary>Cargo: built by art/models/cargo.py.</summary>
public sealed class CargoModel : StellarShip
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.CargoKey, ModelKind.Unit, 0.7f, 1, (owner, seed) => new CargoModel(owner, seed), ShipPoses()) { Machine = true };

    private CargoModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.CargoKey, owner, seed) { }
}
