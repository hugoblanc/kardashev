using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The victories of the galaxy in the "Prochaine étape" guide (lot 6c of plan-technique-age4.md). On every map, an enemy's
/// running countdown comes first (break its Type III, destroy or dispute its Cerveau en couches), then our own to defend.
/// In the galaxy, once its economy has nothing to ask (ProgressionGuide.Galaxy.cs), the way to a victory: lay the Cerveau
/// en couches when it may be laid, else hold more stars toward the Type III threshold.
/// </summary>
public static partial class ProgressionGuide
{
    /// <summary>A countdown of the galaxy running, an enemy's or ours: what to do about it, on any map; null when none runs.</summary>
    private static GuideStep? RunningGalaxyVictory(Simulation sim, int player, MapStep step)
    {
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        if (galaxy < 0) return null;
        var me = sim.Players[player];
        var foes = sim.Players.Where(f => !f.Defeated && sim.AreEnemies(player, f.Index)).ToList();
        if (foes.Where(f => f.LayeredBrainActive).OrderBy(f => sim.LayeredBrainTicksRemaining(f.Index)).FirstOrDefault() is { } brainFoe)
        {
            string name = Texts.PlayerName(sim, brainFoe.Index, player);
            string clock = SystemsInfo.Clock(sim.LayeredBrainWaiting(brainFoe.Index) ? sim.LayeredBrainWaitLeft(brainFoe.Index) : sim.LayeredBrainTicksRemaining(brainFoe.Index));
            return step(sim.LayeredBrainWaiting(brainFoe.Index) ? $"Cerveau en couches de {name} : décompte dans {clock}" : $"Détruisez le Cerveau en couches de {name} : {clock}",
                "Un seul Collecteur achevé dans le disque de son étoile suspend son décompte ; le détruire annule tout. Prendre une de ses cartes l'arrête aussi.",
                GuideAction.ShowMap, null, galaxy);
        }
        if (foes.Where(f => f.TypeIIIActive).OrderBy(f => sim.TypeIIITicksRemaining(f.Index)).FirstOrDefault() is { } starFoe)
        {
            string name = Texts.PlayerName(sim, starFoe.Index, player);
            string clock = SystemsInfo.Clock(sim.TypeIIIWaiting(starFoe.Index) ? sim.TypeIIIWaitLeft(starFoe.Index) : sim.TypeIIITicksRemaining(starFoe.Index));
            return step($"Brisez le type III de {name} : {clock}",
                $"Il tient {sim.StarsHeld(starFoe.Index)} étoiles sur {sim.GalaxyStars} : un Collecteur à vous dans le disque d'une d'elles la dispute, et son décompte repart de zéro sous le seuil.",
                GuideAction.ShowMap, null, galaxy);
        }
        if (me.LayeredBrainActive)
            return sim.LayeredBrainStarDisputed(player)
                ? step("Libérez l'étoile de votre Cerveau en couches", "Un Collecteur ennemi achevé dans son disque suspend le décompte : rasez-le.", GuideAction.SelectBuilding, GameContent.LayeredBrainKey, galaxy)
                : step($"Défendez votre Cerveau en couches : {SystemsInfo.Clock(sim.LayeredBrainWaiting(player) ? sim.LayeredBrainWaitLeft(player) : sim.LayeredBrainTicksRemaining(player))}",
                    sim.LayeredBrainWaiting(player) ? $"Il attend que les adversaires soient dans la galaxie depuis {SystemsInfo.Duration(sim.Content.GreatBeamGraceTicks)}, puis compte {SystemsInfo.Duration(sim.Content.LayeredBrainCountdownTicks)}."
                        : "Détruit, il perd tout ; une carte perdue ou son étoile disputée l'arrête.", GuideAction.SelectBuilding, GameContent.LayeredBrainKey, galaxy);
        if (me.TypeIIIActive)
            return step($"Gardez vos {sim.StarsHeld(player)} étoiles : type III dans {SystemsInfo.Clock(sim.TypeIIIWaiting(player) ? sim.TypeIIIWaitLeft(player) + sim.TypeIIITicksRemaining(player) : sim.TypeIIITicksRemaining(player))}",
                $"Sous {sim.TypeIIIThreshold} étoiles, le décompte repart de zéro : défendez vos Collecteurs, et vos cartes.", GuideAction.ShowMap, null, galaxy);
        return null;
    }

    /// <summary>The way to a victory in the galaxy: lay the Cerveau en couches, else hold more stars. Null when neither applies.</summary>
    private static GuideStep? GalaxyVictoryStep(Simulation sim, int player, int galaxy, MapStep step)
    {
        if (!sim.Players[player].InTheatre(galaxy)) return null;
        var c = sim.Content;
        if (sim.FindLayeredBrain(player) is { IsComplete: false } site)
            return step($"Cerveau en couches en construction : {site.BuildProgress.ToIntFloor() * 100 / c.Buildings[GameContent.LayeredBrainKey].BuildTicks} %",
                "Des Réplicateurs en plus le finissent plus vite. Achevé, il attend les adversaires puis lance un décompte que chacun voit.", GuideAction.SelectBuilding, GameContent.LayeredBrainKey, galaxy);
        int held = sim.StarsHeld(player), threshold = sim.TypeIIIThreshold;
        if (sim.LayeredBrainBlocker(player) == null)
        {
            var def = c.Buildings[GameContent.LayeredBrainKey];
            var cost = sim.BuildingCost(player, def);
            string missing = SystemsInfo.Missing(sim.Players[player], cost);
            string path = sim.LayeredBrainPathFor(player) == LayeredBrainPath.Choir ? "Voie du Choeur" : $"Voie de l'Avaleur (+{c.LayeredBrainSwallowerPercent - 100} %)";
            return step("Bâtissez le Cerveau en couches",
                $"Dans le disque d'une étoile que vous tenez ; achevé, il gagne après {SystemsInfo.Duration(c.LayeredBrainCountdownTicks)} de décompte. {path} : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."),
                missing.Length > 0 ? GuideAction.None : GuideAction.Build, GameContent.LayeredBrainKey, galaxy);
        }
        if (held == 0) return null;
        string brain = held < c.LayeredBrainStars ? $" ; à {c.LayeredBrainStars}, le Cerveau en couches." : ".";
        return step($"Tenez plus d'étoiles : {held}/{threshold}",
            $"Un Collecteur achevé dans le disque d'une étoile libre la tient. À {threshold}, le décompte du type III commence{brain}", GuideAction.Build, GameContent.StellarCollectorKey, galaxy);
    }
}
