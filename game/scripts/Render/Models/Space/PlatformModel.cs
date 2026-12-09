namespace Kardashev.Client.Render.Models;

/// <summary>Plateforme de défense (3x3): built by art/models/defense_platform.py.</summary>
public sealed class PlatformModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.DefensePlatformKey, ModelKind.Building, 1.4f, 3, (owner, seed) => new PlatformModel(owner, seed));

    private PlatformModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.DefensePlatformKey, owner, seed) { }

    public override void Animate(in ModelState s) => ModelKit.Grow(Root, s);
}
