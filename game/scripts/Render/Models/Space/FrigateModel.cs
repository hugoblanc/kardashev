namespace Kardashev.Client.Render.Models;

/// <summary>Frégate laser: built by art/models/frigate.py.</summary>
public sealed class FrigateModel : StellarShip
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.FrigateKey, ModelKind.Unit, 0.75f, 1, (owner, seed) => new FrigateModel(owner, seed), ShipPoses()) { Machine = true };

    private FrigateModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.FrigateKey, owner, seed) { }
}
