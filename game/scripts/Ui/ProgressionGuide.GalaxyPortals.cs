using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The Portals in the "Prochaine étape" guide (lot 6d of plan-technique-age4.md): once three stars are held and a fleet
/// flies, two Portals far apart, so that the fleet crosses the arm in seconds. Null otherwise, so that the guide of the
/// galaxy (ProgressionGuide.Galaxy.cs) goes on with its own steps.
/// </summary>
public static partial class ProgressionGuide
{
    /// <summary>Stars held from which the guide offers the Portals: the territory is wide enough for the trip to count.</summary>
    private const int PortalsFromStars = 3;

    private static GuideStep? GalaxyPortalStep(Simulation sim, int player, int galaxy, MapStep step)
    {
        if (!sim.Content.Buildings.Contains(GameContent.PortalKey) || sim.StarsHeld(player) < PortalsFromStars) return null;
        var def = sim.Content.Buildings[GameContent.PortalKey];
        int portals = sim.Entities.Count(e => e.Alive && e.Owner == player && e.Theatre == galaxy && e.Kind == EntityKind.Building && e.DefIndex == def.Index);
        if (portals >= 2 || !sim.Entities.Any(e => e.Alive && e.Owner == player && e.Theatre == galaxy && e.Kind == EntityKind.Unit && Match.MatchStats.IsMilitary(sim.UnitDef(e))))
            return null;
        return BuildStep(sim, player, GameContent.PortalKey, portals == 0
            ? "Deux Portails loin l'un de l'autre, et vos ordres lointains passent par eux tout seuls : 5 secondes au lieu d'une longue traversée."
            : "Un Portail seul ne mène nulle part : posez le second loin du premier, près d'une étoile à défendre.", step);
    }
}
