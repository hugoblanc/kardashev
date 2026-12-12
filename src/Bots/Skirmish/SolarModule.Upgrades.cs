using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The upgrades of the system's buildings (design-age3-stellaire.md, section 4), bought once the economy stands: the
/// neutral one of each building first, then, for a Virtuous or a Predator bot, its side of the exclusive pair, as its
/// stance does on the Earth. A Balanced bot keeps to the neutral ones: picking a side by its Cohesion made the side
/// depend on the nation and gave one seat of four most wins in free-for-all (critique-gameplay-age3.md). No bot buys a
/// Cohesion loss that would bring strikes. The galaxy buys its own the same way (<see cref="MapUpgrades"/>).
/// </summary>
internal sealed partial class SolarModule
{
    /// <summary>One upgrade per think, on an idle complete building of the system, paid from what the yard, the Lances and the fleet leave.</summary>
    private void Upgrade(BotContext c, SolarProfile p)
    {
        if (!p.Upgrades || CompleteSegments < EconomyFirst) return;
        MapUpgrades.BuyOne(c, _buildings, 3);
    }
}

/// <summary>The upgrades of one map's buildings, for the modules of the system and the galaxy: neutral first, then the bot's side.</summary>
internal static class MapUpgrades
{
    /// <summary>Researches one upgrade of this age on an idle complete building of the list, if one is wanted and affordable.</summary>
    /// <param name="countQueued">
    /// Weigh the Cohesion of the research already queued in these buildings too (the galaxy, lot 7b):
    /// <see cref="SystemValuation.PlanningTarget"/> reads the Earth's queues only, so two predatory upgrades started a few
    /// seconds apart were each judged on the same target and the predator fell into strikes. Left off for the system,
    /// whose matches stay as they were (the same gap there is a question of the lot 7b report).
    /// </param>
    public static void BuyOne(BotContext c, List<Entity> buildings, int age, bool countQueued = false)
    {
        double queued = 0;
        if (countQueued)
            foreach (var b in buildings)
                foreach (int t in b.ResearchQueue) queued += SystemValuation.CohesionPoints(c.Sim.Content.Techs[t].Modifiers);
        var wanted = WantedSide(c);
        for (int pass = 0; pass < (wanted == EthicsTag.Neutral ? 1 : 2); pass++)
            foreach (var b in buildings)
            {
                if (!b.IsComplete || b.ResearchQueue.Count > 0) continue;
                string key = c.Sim.BuildingDef(b).Key;
                foreach (var tech in c.Sim.Content.Techs.All)
                {
                    if (tech.Building != key || tech.Age != age || !tech.IsUpgrade) continue;
                    if (tech.Tag != (pass == 0 ? EthicsTag.Neutral : wanted) || c.Me.HasTech(tech.Index)) continue;
                    if (System.Array.IndexOf(c.ForbiddenTechs, tech.Key) >= 0 || BringsStrikes(c, SystemValuation.CohesionPoints(tech.Modifiers), queued)) continue;
                    var cost = c.Sim.TechCost(c.Player, tech);
                    if (!c.Me.CanAfford(cost) || !c.CanAfford(cost) || c.Sim.ResearchBlocker(c.Player, b, tech) != null) continue;
                    c.Issue(Command.Research(c.Player, b.Id, tech.Index));
                    c.Reserve(cost);
                    return;
                }
            }
    }

    /// <summary>
    /// A Cohesion loss that would take the target under the strike threshold, counted on the planning target (research
    /// under way, climate tiers to come) so that two predatory upgrades are not each judged on the same target. Also for
    /// the Siphon's point per star and a plunder (lot 7b).
    /// </summary>
    /// <param name="pending">Cohesion already on its way that the planning target does not count (research queued off the Earth).</param>
    public static bool BringsStrikes(BotContext c, double loss, double pending = 0) =>
        loss < 0 && SystemValuation.PlanningTarget(c) + pending + loss < c.Sim.Content.Rules.StrikesBelow;

    private static EthicsTag WantedSide(BotContext c) => c.Stance switch
    {
        BotProfile.Virtuous => EthicsTag.Virtuous,
        BotProfile.Predator => EthicsTag.Predatory,
        _ => EthicsTag.Neutral,
    };
}
