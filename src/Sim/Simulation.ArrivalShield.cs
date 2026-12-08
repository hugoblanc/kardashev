using Kardashev.Sim.Entities;

namespace Kardashev.Sim;

/// <summary>
/// The arrival shield of a way back to a lost map: the Dock of a Station module and the Centre de gouvernement site
/// of a Return capsule take no damage for a while. Without it, a player back on a map starts from nothing against
/// whatever holds it, and the newcomer falls in seconds: two players each holding one map traded returns forever
/// (rapport-age2-lot7b.md). The Dock that the Planetary project opens gets none: both players arrive the same way.
/// The shield drops as soon as the protected entity attacks, so it never shoots from behind it: the Centre de
/// gouvernement of a capsule, once its workers finish it (about 30 s), defends itself and so loses its shield at its
/// first shot. Units neither pick a shielded entity as a target nor keep shooting one.
/// </summary>
public sealed partial class Simulation
{
    public const int ArrivalShieldTicks = 90 * TicksPerSecond;

    public bool IsShielded(Entity e) => Tick < e.ShieldUntilTick;

    private void RaiseArrivalShield(Entity e) => e.ShieldUntilTick = Tick + ArrivalShieldTicks;

    /// <summary>Called before every hit: an attacker loses its own shield; a shielded target takes nothing.</summary>
    private bool ShieldAbsorbs(Entity attacker, Entity target)
    {
        if (IsShielded(attacker)) attacker.ShieldUntilTick = -1;
        return IsShielded(target);
    }
}
