namespace Kardashev.Client.Render.Models;

/// <summary>Pas de tir (3x3): built by art/models/launch_pad.py.</summary>
public sealed class LaunchPadModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.LaunchPadKey, ModelKind.Building, 2.6f, 3, (owner, seed) => new LaunchPadModel(owner, seed), Poses(2f));

    private LaunchPadModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.LaunchPadKey, owner, seed) { }

    protected override void Run(in ModelState s) { }
}
