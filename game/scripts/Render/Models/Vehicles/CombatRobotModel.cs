namespace Kardashev.Client.Render.Models;

/// <summary>Robot de combat: built by art/models/combat_robot.py, a simple stand-in shape (no animation yet).</summary>
public sealed class CombatRobotModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.CombatRobotKey, ModelKind.Unit, 1.15f, 1,
        (owner, seed) => new CombatRobotModel(owner, seed)) { Machine = true };

    private CombatRobotModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.CombatRobotKey, owner, seed) { }
}
