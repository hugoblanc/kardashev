namespace Kardashev.Client.Render.Models;

/// <summary>Dock orbital (5x5): built by art/models/orbital_dock.py.</summary>
public sealed class DockModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.OrbitalDockKey, ModelKind.Building, 2.2f, 5, (owner, seed) => new DockModel(owner, seed), Poses(2f));

    private DockModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.OrbitalDockKey, owner, seed) { }

    protected override void Run(in ModelState s) { }
}
