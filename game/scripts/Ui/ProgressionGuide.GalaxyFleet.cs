using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The galaxy's fleet in the "Prochaine étape" guide (lot 6b of plan-technique-age4.md): a Chantier galactique once two
/// stars are held, the territory worth defending, then a first fleet while none flies. Null otherwise, so that the guide of
/// the galaxy (ProgressionGuide.Galaxy.cs) goes on with its own steps.
/// </summary>
public static partial class ProgressionGuide
{
    /// <summary>Stars held from which the guide offers the Chantier galactique.</summary>
    private const int YardFromStars = 2;

    private static GuideStep? GalaxyFleetStep(Simulation sim, int player, List<Entity> own, MapStep step)
    {
        if (!sim.Content.Buildings.Contains(GameContent.GalacticYardKey)) return null;
        if (SystemsInfo.OwnBuilding(sim, player, GameContent.GalacticYardKey, complete: false) == null)
            return sim.StarsHeld(player) < YardFromStars ? null : BuildStep(sim, player, GameContent.GalacticYardKey,
                "Vos étoiles attireront les flottes adverses : il forme les vaisseaux de guerre, chacun payé en partie en Matière exotique.", step);
        if (SystemsInfo.OwnBuilding(sim, player, GameContent.GalacticYardKey, complete: true) == null
            || own.Any(e => e.Kind == EntityKind.Unit && Match.MatchStats.IsMilitary(sim.UnitDef(e)))) return null;
        return step("Formez une flotte au Chantier galactique",
            "Sentinelles, Brise-coques et Vaisseaux-mondes se battent en triangle ; le Lanceur relativiste abat les Citadelles et les Bastions de plus loin que leurs canons, et les Sentinelles le chassent.",
            GuideAction.SelectBuilding, GameContent.GalacticYardKey);
    }
}
