using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The army tiers (M8, GameContent.ArmyTiers.cs), from the Normal level on. A tier is bought for a family only once the
/// bot fields enough of it for the tier to pay (<see cref="ValuePerTierPrice"/> times its price: the combat bench shows a
/// tier repaid at equal price from about that army on), one tier at a time, out of what the army and the other modules
/// leave (it runs after those that reserve, and keeps a margin). The strategy picks the line: an attacking plan sharpens
/// its weapons first, a developing one its armour; then the two lines alternate. The level caps the tier (Normal 2).
/// </summary>
internal sealed class ArmyTierModule
{
    /// <summary>A family's army value (food + materials + credits of its units alive) needed per point of the tier's price.</summary>
    public const int ValuePerTierPrice = 6;
    /// <summary>Stocks kept beyond the tier's price, in percent of it, so that a tier never empties the army's budget.</summary>
    public const int MarginPercent = 100;

    public void Think(BotContext c)
    {
        int max = c.Profile.ArmyTierMax;
        if (max <= 0 || c.Minute < c.Profile.ArmyTierFromMinute || Researching(c)) return;
        // The family the bot fields most first: a tank army sharpens its tanks before its few soldiers.
        GameContent.ArmyFamily? family = null;
        TechDef? tech = null;
        int best = -1;
        foreach (var f in GameContent.ArmyFamilies)
        {
            int value = FamilyValue(c, f);
            if (value <= best || Next(c, f, value, max) is not { } next) continue;
            best = value;
            family = f;
            tech = next;
        }
        if (family == null || tech == null) return;
        foreach (var b in c.Buildings)
        {
            if (!b.IsComplete || b.ResearchQueue.Count > 0 || c.Sim.BuildingDef(b).Key != family.Building) continue;
            if (c.Sim.ResearchBlocker(c.Player, b, tech) != null) continue;
            c.Issue(Kardashev.Sim.Commands.Command.Research(c.Player, b.Id, tech.Index));
            c.Reserve(c.Sim.TechCost(c.Player, tech));
            return;
        }
    }

    /// <summary>The tier to buy next in this family, or null: the line the strategy prefers when both stand level.</summary>
    internal static TechDef? Next(BotContext c, GameContent.ArmyFamily family, int familyValue, int max)
    {
        int attack = Owned(c, family, attack: true), armor = Owned(c, family, attack: false);
        bool attackFirst = c.Strategy.Current != StrategyKind.Boom;
        bool takeAttack = attack < armor || attack == armor && attackFirst;
        int tier = (takeAttack ? attack : armor) + 1;
        if (tier > max) return null;
        var tech = c.Sim.Content.Techs[GameContent.ArmyTierKey(family.Key, takeAttack, tier)];
        // Tier III waits for a Centre spatial: offering it without one would block the other family's tiers.
        if (tech.RequiresBuilding != null && !c.Sim.HasCompletedBuilding(c.Player, tech.RequiresBuilding)) return null;
        var price = c.Sim.TechCost(c.Player, tech);
        if (familyValue < ValuePerTierPrice * BotContext.Value(price)) return null;
        if (System.Array.IndexOf(c.ForbiddenTechs, tech.Key) >= 0) return null;
        return c.CanAfford(price.Percent(100 + MarginPercent)) ? tech : null;
    }

    /// <summary>Tiers of the line already owned.</summary>
    private static int Owned(BotContext c, GameContent.ArmyFamily family, bool attack)
    {
        int n = 0;
        for (int t = 1; t <= 3; t++)
            if (c.Me.HasTech(c.Sim.Content.Techs.IndexOf(GameContent.ArmyTierKey(family.Key, attack, t)))) n = t;
        return n;
    }

    /// <summary>Value of the bot's units trained at the family's building.</summary>
    internal static int FamilyValue(BotContext c, GameContent.ArmyFamily family)
    {
        var trains = c.Sim.Content.Buildings[family.Building].Trains;
        int v = 0;
        foreach (var u in c.Army)
            if (System.Array.IndexOf(trains, c.Sim.UnitDef(u).BaseUnit ?? c.Sim.UnitDef(u).Key) >= 0) v += c.Value(u); // a nation's version counts in its family
        return v;
    }

    /// <summary>One tier at a time: a second waits until the first is done.</summary>
    private static bool Researching(BotContext c)
    {
        foreach (var b in c.Buildings)
            foreach (int t in b.ResearchQueue)
                if (c.Sim.Content.Techs[t].Tier > 0) return true;
        return false;
    }
}
