using System;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Ui;

/// <summary>
/// The galaxy's economy in the "Prochaine étape" guide (lot 6a of plan-technique-age4.md): the Habitat when the population
/// is full, a ruin to study once one is explored, the Raffinerie once a Collector stands, the Condenseur when Flux piles up
/// and Exotic matter lacks. Null when none applies, so that the guide of the galaxy (lot 5b, ProgressionGuide.Galaxy.cs) gives its own steps.
/// </summary>
public static partial class ProgressionGuide
{
    /// <summary>Flux in stock beyond which the guide offers a Condenseur, and Exotic matter under which it does.</summary>
    private const int CondenserSpareFlux = 1500, CondenserLowExotic = 300;

    /// <summary>Whether the player has seen this ruin plundered (RuinView): one plundered out of sight is still offered.</summary>
    public static Func<int, bool> RuinSeenGone { get; set; } = _ => true;

    private static GuideStep? GalaxyEconomyStep(Simulation sim, int player, int galaxy, MapStep step)
    {
        var me = sim.Players[player];
        if (!me.InTheatre(galaxy)) return null;
        if (HousingStep(sim, player, galaxy, GameContent.GalacticHabitatKey, step) is { } housing) return housing;
        if (RuinStep(sim, player, galaxy, step) is { } ruin) return ruin;
        if (SystemsInfo.OwnBuilding(sim, player, GameContent.StellarCollectorKey, complete: true) != null
            && SystemsInfo.OwnBuilding(sim, player, GameContent.ExoticRefineryKey, complete: false) == null)
            return BuildStep(sim, player, GameContent.ExoticRefineryKey,
                "Posez-la près d'une étoile morte ou du disque d'accrétion : vos Réplicateurs y déposent la Matière exotique sans revenir à la Citadelle.", step);
        var condenser = sim.Content.Buildings[GameContent.CondenserKey];
        if (me.Flux >= Fix.FromInt(CondenserSpareFlux) && me.ExoticMatter < Fix.FromInt(CondenserLowExotic) && sim.BuildLimitBlocker(player, condenser) == null
            && sim.MeetsRequirements(player, condenser) && me.CanAfford(sim.BuildingCost(player, condenser)))
            return BuildStep(sim, player, GameContent.CondenserKey,
                $"Plus de {CondenserSpareFlux} Flux dorment : il en change {condenser.ConsumesPerMinute.Flux} par minute en {condenser.ProducesPerMinute.ExoticMatter} Matière exotique ({condenser.MaxPerPlayer} au plus).", step);
        return null;
    }

    private static GuideStep BuildStep(Simulation sim, int player, string key, string why, MapStep step)
    {
        var def = sim.Content.Buildings[key];
        var cost = sim.BuildingCost(player, def);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        return step($"Construisez : {def.Name}", $"{why} Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."),
            missing.Length > 0 ? GuideAction.None : GuideAction.Build, key);
    }

    /// <summary>An explored ruin the player may study, that none of its Replicators works on yet: the reward of exploring.</summary>
    private static GuideStep? RuinStep(Simulation sim, int player, int galaxy, MapStep step)
    {
        if (sim.Ruins.Any(r => r.WorkerOf(player) != 0)) return null;
        var ruin = sim.Ruins.FirstOrDefault(r => r.Theatre == galaxy && _explored(galaxy, r.Centre.X.ToIntFloor(), r.Centre.Y.ToIntFloor())
            && (r.Pillaged ? !RuinSeenGone(r.Index) && r.StudyEndsTick(player) < 0
                    && !sim.Theatres[galaxy].InOtherStartZone(player, r.Site.TileX, r.Site.TileY, r.Site.Size)
                : sim.RuinBlocker(player, r.Index, pillage: false) == null));
        if (ruin == null || !sim.Entities.Any(e => e.Alive && e.Owner == player && e.Theatre == galaxy && e.Kind == EntityKind.Unit && sim.UnitDef(e).CanBuild)) return null;
        var c = sim.Content;
        return step("Étudiez une ruine",
            $"Amenez un Réplicateur à la ruine découverte, puis « Étudier » (touche {CommandGrid.Label(CommandGrid.RuinStudySlot)}) : {c.RuinStudySeconds} s sur place, puis +{c.RuinStudyPerMinute} Matière exotique par minute pendant {c.RuinStudyMinutes} minutes. « Piller » ({CommandGrid.Label(CommandGrid.RuinPillageSlot)}) en donne {c.RuinPillageAmount} tout de suite, mais la détruit pour tous.");
    }
}
