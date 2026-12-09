namespace Kardashev.Client.Render.Models;

/// <summary>Torpilleur cinétique: built by art/models/torpedo.py.</summary>
public sealed class TorpedoModel : StellarShip
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.TorpedoKey, ModelKind.Unit, 0.7f, 1, (owner, seed) => new TorpedoModel(owner, seed), ShipPoses()) { Machine = true };

    private TorpedoModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.TorpedoKey, owner, seed) { }
}
