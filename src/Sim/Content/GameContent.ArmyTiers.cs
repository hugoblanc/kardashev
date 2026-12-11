using System.Linq;

namespace Kardashev.Sim.Content;

/// <summary>
/// Army tiers of age 1 (manques-genre.md, element 8): like the forge of Age of Empires, each military building sells its
/// own units' attack and armour in three paying tiers. The Base militaire improves what it trains (the infantry), the
/// Complexe industriel what it builds (vehicles, drones and artillery). Each tier requires the one before; the third
/// needs a Centre spatial, the end of age 1, since it links the army to the satellites. Armour tiers add to the
/// Gilets pare-balles and the Blindage réactif under the same cap of 50 % (Simulation.UnitArmorPercent). The Tourelle
/// gets none: only the soldiers sheltered in it fire with their own attack tier. Registered after every other definition.
/// </summary>
public sealed partial class GameContent
{
    /// <summary>Damage added by each attack tier, in percent, cumulated.</summary>
    public static readonly System.Collections.Generic.IReadOnlyList<int> AttackTierPercent = [15, 15, 20];
    /// <summary>Damage taken less with each armour tier, in percent, cumulated.</summary>
    public static readonly System.Collections.Generic.IReadOnlyList<int> ArmorTierPercent = [10, 10, 10];

    /// <summary>A family of the army tiers: the building that sells them and its trained units; Name as the HUD writes it after « de ».</summary>
    public sealed record ArmyFamily(string Key, string Building, string Name, bool Food, string[] AttackNames, string[] AttackFlavours,
                                    string[] ArmorNames, string[] ArmorFlavours);

    public static readonly System.Collections.Generic.IReadOnlyList<ArmyFamily> ArmyFamilies =
    [
        new("infantry", "barracks", "l'infanterie", Food: true,
            ["Armement d'infanterie I", "Armement d'infanterie II", "Armement d'infanterie III"],
            ["Lunettes de visée et tir d'entraînement", "Munitions perforantes", "Désignation des cibles par satellite"],
            ["Protection d'infanterie I", "Protection d'infanterie II", "Protection d'infanterie III"],
            ["Casques et plaques en céramique", "Plaques en polyéthylène haute densité", "Tenues en fibres de graphène"]),
        new("vehicles", "factory", "l'armée motorisée", Food: false,
            ["Armement des véhicules I", "Armement des véhicules II", "Armement des véhicules III"],
            ["Conduite de tir numérique", "Obus et roquettes guidés", "Ciblage partagé par satellite"],
            ["Blindage des véhicules I", "Blindage des véhicules II", "Blindage des véhicules III"],
            ["Blindage composite", "Protection active anti-missiles", "Blindage en métamatériaux"]),
    ];

    /// <summary>Key of one tier: "tier_infantry_attack_2".</summary>
    public static string ArmyTierKey(string family, bool attack, int tier) => $"tier_{family}_{(attack ? "attack" : "armor")}_{tier}";

    private static void AddArmyTiers(GameContent c)
    {
        foreach (var f in ArmyFamilies)
        {
            var trained = c.Buildings[f.Building].Trains;
            // The attack reaches the armed units only (a medic heals, it does not shoot); the armour every unit of the family.
            var armed = trained.Where(u => c.Units[u].Damage > 0).ToArray();
            AddTierLine(c, f, attack: true, armed, Stat.UnitDamage, AttackTierPercent);
            AddTierLine(c, f, attack: false, trained, Stat.UnitArmor, ArmorTierPercent);
        }
    }

    private static void AddTierLine(GameContent c, ArmyFamily f, bool attack, string[] units, Stat stat, System.Collections.Generic.IReadOnlyList<int> percents)
    {
        string who = Names(c, units);
        int total = 0;
        for (int tier = 1; tier <= 3; tier++)
        {
            int percent = percents[tier - 1];
            total += percent;
            string effect = attack ? $"dégâts +{percent} %" : $"dégâts subis -{percent} %";
            string sum = tier == 1 ? "" : attack ? $" (+{total} % en tout)" : $" (-{total} % en tout)";
            string flavour = (attack ? f.AttackFlavours : f.ArmorFlavours)[tier - 1];
            c.Add(new TechDef
            {
                Key = ArmyTierKey(f.Key, attack, tier), Name = (attack ? f.AttackNames : f.ArmorNames)[tier - 1], Tier = tier,
                Description = $"{flavour} : {effect}{sum} pour {who}.",
                Cost = TierCost(f.Food, tier), ResearchTicks = Seconds(TierSeconds[tier - 1] + (f.Food ? 0 : 5)), Building = f.Building,
                Modifiers = [.. units.Select(u => new Modifier(stat, percent, Unit: u))],
                Requires = tier == 1 ? null : ArmyTierKey(f.Key, attack, tier - 1),
                RequiresBuilding = tier == 3 ? "spaceport" : null,
            });
        }
    }

    private static readonly int[] TierSeconds = [40, 60, 80];

    /// <summary>Credits for every tier, plus the stock the family's units are made of: food for soldiers, materials for machines.</summary>
    private static Cost TierCost(bool food, int tier)
    {
        int stock = tier switch { 1 => 75, 2 => 150, _ => 250 };
        int credits = tier switch { 1 => 125, 2 => 250, _ => 450 };
        return food ? new Cost(stock, 0, credits) : new Cost(0, stock, credits);
    }

    private static string Names(GameContent c, string[] units)
    {
        var names = units.Select(u => Plural(c.Units[u].Name)).ToList();
        return names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " et " + names[^1];
    }

    /// <summary>French plural of the unit names of age 1 ("Tireur d'élite" makes "tireurs d'élite").</summary>
    private static string Plural(string name)
    {
        string lower = char.ToLowerInvariant(name[0]) + name[1..];
        int space = lower.IndexOf(' ');
        string head = space < 0 ? lower : lower[..space], tail = space < 0 ? "" : lower[space..];
        if (head == "artillerie") return lower; // a mass noun
        // "Batterie antiaérienne" and "Drone d'attaque": the adjective follows the noun.
        if (tail.StartsWith(" anti")) tail += "s";
        return head + (head.EndsWith('s') ? "" : "s") + tail;
    }
}
