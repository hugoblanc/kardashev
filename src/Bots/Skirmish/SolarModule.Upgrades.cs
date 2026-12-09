using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The upgrades of the system's buildings (design-age3-stellaire.md, section 4), bought once the economy stands: the
/// neutral one of each building first, then, for a Virtuous or a Predator bot, its side of the exclusive pair, as its
/// stance does on the Earth. A Balanced bot keeps to the neutral ones: picking a side by its Cohesion made the side
/// depend on the nation and gave one seat of four most wins in free-for-all (critique-gameplay-age3.md). No bot buys a
/// Cohesion loss that would bring strikes.
/// </summary>
internal sealed partial class SolarModule
{
    /// <summary>One upgrade per think, on an idle complete building of the system, paid from what the yard, the Lances and the fleet leave.</summary>
    private void Upgrade(BotContext c, SolarProfile p)
    {
        if (!p.Upgrades || CompleteSegments < EconomyFirst) return;
        var wanted = WantedSide(c);
        for (int pass = 0; pass < (wanted == EthicsTag.Neutral ? 1 : 2); pass++)
            foreach (var b in _buildings)
            {
                if (!b.IsComplete || b.ResearchQueue.Count > 0) continue;
                string key = c.Sim.BuildingDef(b).Key;
                foreach (var tech in c.Sim.Content.Techs.All)
                {
                    if (tech.Building != key || tech.Age != 3 || !tech.IsUpgrade) continue;
                    if (tech.Tag != (pass == 0 ? EthicsTag.Neutral : wanted) || c.Me.HasTech(tech.Index)) continue;
                    if (System.Array.IndexOf(c.ForbiddenTechs, tech.Key) >= 0 || BringsStrikes(c, tech)) continue;
                    var cost = c.Sim.TechCost(c.Player, tech);
                    if (!Affordable(c, cost) || c.Sim.ResearchBlocker(c.Player, b, tech) != null) continue;
                    c.Issue(Command.Research(c.Player, b.Id, tech.Index));
                    c.Reserve(cost);
                    return;
                }
            }
    }

    /// <summary>
    /// A Cohesion loss that would take the target under the strike threshold, counted on the planning target (research
    /// under way, climate tiers to come) so that two predatory upgrades are not each judged on the same target.
    /// </summary>
    private static bool BringsStrikes(BotContext c, TechDef tech)
    {
        double loss = SystemValuation.CohesionPoints(tech.Modifiers);
        return loss < 0 && SystemValuation.PlanningTarget(c) + loss < c.Sim.Content.Rules.StrikesBelow;
    }

    private static EthicsTag WantedSide(BotContext c) => c.Stance switch
    {
        BotProfile.Virtuous => EthicsTag.Virtuous,
        BotProfile.Predator => EthicsTag.Predatory,
        _ => EthicsTag.Neutral,
    };
}
