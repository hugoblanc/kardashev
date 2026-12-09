namespace Kardashev.Client.Render.Models;

/// <summary>Chasseur orbital: built by art/models/fighter.py.</summary>
public sealed class FighterModel : StellarShip
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.FighterKey, ModelKind.Unit, 0.55f, 1, (owner, seed) => new FighterModel(owner, seed), ShipPoses()) { Machine = true };

    private FighterModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.FighterKey, owner, seed) { }
}
