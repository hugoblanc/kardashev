using System.Collections.Generic;
using System.Linq;

namespace Kardashev.Sim.Content;

/// <summary>
/// The end of the galaxy's content (lot 6e of plan-technique-age4.md; design-age4-galactique.md, sections 4, 8 and 9): the
/// upgrades of its buildings (a neutral one, then an exclusive virtuous or predatory one, as in ages 1 to 3; one or two
/// neutral ones on the Condenseur, the Portail and the Bastion, which have no natural ethical path), the rules of the
/// Siphon stellaire (Simulation.Siphon.cs) and the age 4 effect of each genius. Paid in Flux and Exotic matter, the two
/// stocks of the galaxy. Registered after every other definition, so that no older index moves.
/// </summary>
public sealed partial class GameContent
{
    /// <summary>The deposit a star leaves when its siphon runs dry (design, section 4.2), a node of the dead stars' kind.</summary>
    public const string ExtinctStarMatterKey = "extinct_star_matter";

    /// <summary>Seconds of siphon a star holds before it goes out (design, section 4.2): the same whatever the Collectors there.</summary>
    public int SiphonReserveSeconds { get; init; } = 900;
    /// <summary>Flux the Collectors of a star being siphoned make on top of their own, in percent.</summary>
    public int SiphonFluxPercent { get; init; } = 60;
    /// <summary>Cohesion target per star a player siphoned (going or gone out)(design, section 4.2).</summary>
    public int SiphonCohesionPerStar { get; init; } = -1;
    /// <summary>The most Cohesion target the stars a player siphoned cost it in all.</summary>
    public int SiphonCohesionMax { get; init; } = -5;
    /// <summary>Exotic matter in the deposit a star leaves when it goes out.</summary>
    public const int ExtinctStarMatter = 500;

    private static void AddAge4Techs(GameContent c)
    {
        c.Add(new ResourceNodeDef
        {
            Key = ExtinctStarMatterKey, Name = "Matière d'étoile éteinte", Kind = NodeKind.Ore, Gives = ResourceKind.ExoticMatter,
            Amount = ExtinctStarMatter, MaxGatherers = 3,
        });
        AddCitadelUpgrades(c);
        AddCollectorUpgrades(c);
        AddRefineryUpgrades(c);
        AddCondenserUpgrades(c);
        AddGalacticYardUpgrades(c);
        AddPortalUpgrades(c);
        AddBastionUpgrades(c);
        AddAge4Geniuses(c);
    }

    private static void Upgrade4(GameContent c, string building, string key, string name, EthicsTag tag, string description,
                                 Cost cost, int seconds, Modifier[] modifiers, string? excludes = null) =>
        c.Add(new TechDef
        {
            Key = key, Name = name, Tag = tag, Description = description, Cost = cost, ResearchTicks = Seconds(seconds),
            Building = building, IsUpgrade = true, Modifiers = modifiers, Excludes = excludes, Age = 4,
        });

    // The three prices of the age: the neutral upgrade asks the most Flux, the virtuous one more Exotic matter and time,
    // the predatory one is the cheapest and quickest, as in ages 1 to 3.
    private static readonly Cost NeutralPrice = new(0, 0, 0, Flux: 300, ExoticMatter: 100);
    private static readonly Cost VirtuousPrice = new(0, 0, 0, Flux: 250, ExoticMatter: 120);
    private static readonly Cost PredatoryPrice = new(0, 0, 0, ExoticMatter: 120);

    /// <summary>
    /// The Citadel's guns reach 14 tiles (12 + 17 %), still short of the Lanceur's 15 (lot 6b); its two ways of making
    /// Replicators are the dilemma of the age's workers.
    /// </summary>
    private static void AddCitadelUpgrades(GameContent c)
    {
        Upgrade4(c, CitadelKey, "citadel_guns", "Canons stellaires", EthicsTag.Neutral,
            $"Des canons alimentés par l'étoile du foyer : Citadelles portée +17 % ({CitadelRange} à 14 cases), toujours moins loin qu'un Lanceur relativiste.",
            NeutralPrice, 45, [new(Stat.BuildingRange, 17, Building: CitadelKey)]);
        Upgrade4(c, CitadelKey, "citadel_hospitality", "Hospitalité", EthicsTag.Virtuous,
            "Chaque nouveau monde accueille ceux qui arrivent : Réplicateurs -20 % de coût, Cohésion +3.",
            VirtuousPrice, 40, [new(Stat.UnitCost, -20, Unit: ReplicatorKey), new(Stat.CohesionTarget, 3)], excludes: "citadel_conscription");
        Upgrade4(c, CitadelKey, "citadel_conscription", "Conscription des sondes", EthicsTag.Predatory,
            "Des Réplicateurs tirés à la chaîne, sans réserve ni réparation : Réplicateurs -40 % de coût et -30 % de PV, Cohésion -4.",
            PredatoryPrice, 25, [new(Stat.UnitCost, -40, Unit: ReplicatorKey), new(Stat.UnitHealth, -30, Unit: ReplicatorKey), new(Stat.CohesionTarget, -4)]);
    }

    /// <summary>
    /// The Collector's upgrades raise its own Flux (<see cref="Stat.BuildingOutput"/>), never the system's Segments. The
    /// predatory one is « Coques nues » (decision I1 of the review): the Siphon, the age's real dilemma, is an order.
    /// </summary>
    private static void AddCollectorUpgrades(GameContent c)
    {
        Upgrade4(c, StellarCollectorKey, "collector_mirrors", "Miroirs adaptatifs", EthicsTag.Neutral,
            "Des miroirs qui suivent l'étoile au lieu de la viser : Collecteurs stellaires +20 % de Flux.",
            NeutralPrice, 45, [new(Stat.BuildingOutput, 20, Building: StellarCollectorKey)]);
        Upgrade4(c, StellarCollectorKey, "collector_preserved", "Étoiles préservées", EthicsTag.Virtuous,
            "On prend la lumière sans abîmer l'étoile : Collecteurs stellaires +10 % de Flux, Cohésion +1 par 5 étoiles tenues (au plus +4).",
            VirtuousPrice, 40, [new(Stat.BuildingOutput, 10, Building: StellarCollectorKey), new(Stat.CohesionPerHeldStars, 1)],
            excludes: "collector_bare");
        Upgrade4(c, StellarCollectorKey, "collector_bare", "Coques nues", EthicsTag.Predatory,
            "Des Collecteurs sans blindage ni marge, posés à bas prix : Collecteurs stellaires -30 % de coût et -30 % de PV, Cohésion -3.",
            PredatoryPrice, 25,
            [new(Stat.BuildingCost, -30, Building: StellarCollectorKey), new(Stat.BuildingHealth, -30, Building: StellarCollectorKey), new(Stat.CohesionTarget, -3)]);
    }

    private static void AddRefineryUpgrades(GameContent c)
    {
        Upgrade4(c, ExoticRefineryKey, "refinery_tanks", "Réservoirs renforcés", EthicsTag.Neutral,
            "Des Réplicateurs qui rapportent plus à chaque voyage : récolte de Matière exotique +25 %.",
            NeutralPrice, 40, [new(Stat.ExoticMatterGather, 25)]);
        Upgrade4(c, ExoticRefineryKey, "refinery_measured", "Extraction raisonnée", EthicsTag.Virtuous,
            "On laisse à chaque gisement le temps de durer : vos Réplicateurs épuisent les gisements de Matière exotique 30 % moins vite, et le gisement partagé dure plus longtemps pour tous. Cohésion +2.",
            VirtuousPrice, 35, [new(Stat.ExoticMatterDepletion, -30), new(Stat.CohesionTarget, 2)], excludes: "refinery_deep");
        Upgrade4(c, ExoticRefineryKey, "refinery_deep", "Forage profond", EthicsTag.Predatory,
            "On creuse l'étoile morte jusqu'au coeur, tant pis pour les suivants : récolte de Matière exotique +50 %, Cohésion -3.",
            PredatoryPrice, 25, [new(Stat.ExoticMatterGather, 50), new(Stat.CohesionTarget, -3)]);
    }

    /// <summary>« Débit »: both flows of the Condenseur, so its rate of ten Flux for one stays the same.</summary>
    private static void AddCondenserUpgrades(GameContent c) =>
        Upgrade4(c, CondenserKey, "condenser_fine", "Condensation fine", EthicsTag.Neutral,
            "Une condensation plus serrée : Condenseurs +25 % de débit (ils changent 25 % de Flux en plus, au même taux).",
            new(0, 0, 0, Flux: 300, ExoticMatter: 50), 40,
            [new(Stat.BuildingInput, 25, Building: CondenserKey), new(Stat.BuildingOutput, 25, Building: CondenserKey)]);

    /// <summary>The Chantier galactique's upgrades, as the Chantier stellaire's (age 3): its ships, each by its key.</summary>
    private static void AddGalacticYardUpgrades(GameContent c)
    {
        var ships = GalacticYardShips(c);
        Upgrade4(c, GalacticYardKey, "galactic_yard_modular", "Coques modulaires", EthicsTag.Neutral,
            "Des coques assemblées comme des briques : Chantiers galactiques -20 % de temps de production.",
            NeutralPrice, 45, [new(Stat.UnitProductionSpeed, 25, Building: GalacticYardKey)]);
        Upgrade4(c, GalacticYardKey, "galactic_yard_volunteers", "Équipages volontaires", EthicsTag.Virtuous,
            "Des équipages qui ont choisi de partir si loin : vaisseaux du Chantier galactique +15 % de PV, Cohésion +2.",
            VirtuousPrice, 40, [.. ships.Select(s => new Modifier(Stat.UnitHealth, 15, Unit: s)), new(Stat.CohesionTarget, 2)],
            excludes: "galactic_yard_contract");
        Upgrade4(c, GalacticYardKey, "galactic_yard_contract", "Pilotes sous contrat", EthicsTag.Predatory,
            "Des mercenaires payés au saut, sans retour prévu : vaisseaux du Chantier galactique -25 % de coût, Cohésion -4.",
            PredatoryPrice, 25, [.. ships.Select(s => new Modifier(Stat.UnitCost, -25, Unit: s)), new(Stat.CohesionTarget, -4)]);
    }

    private static List<string> GalacticYardShips(GameContent c) => c.Buildings[GalacticYardKey].Trains.Where(c.Units.Contains).ToList();

    /// <summary>Transit rapide (design, section 4.1): 5 s to 3 s, read by the routing as well as by the transit itself.</summary>
    private static void AddPortalUpgrades(GameContent c) =>
        Upgrade4(c, PortalKey, "portal_fast", "Transit rapide", EthicsTag.Neutral,
            "Un passage plus court dans le réseau : transit par vos Portails -40 % (5 s à 3 s).",
            new(0, 0, 0, Flux: 200, ExoticMatter: 150), 45, [new(Stat.PortalTransit, -40)]);

    /// <summary>The Bastion has two neutral upgrades only, like the Lance-faisceau: a defense has no natural ethical path.</summary>
    private static void AddBastionUpgrades(GameContent c)
    {
        Upgrade4(c, BastionKey, "bastion_armour", "Blindage stellaire", EthicsTag.Neutral,
            "Un blindage tiré des coques d'étoiles mortes : Bastions +30 % de PV.",
            NeutralPrice, 40, [new(Stat.BuildingHealth, 30, Building: BastionKey)]);
        ArmorClass[] ships = [ArmorClass.Fighter, ArmorClass.Torpedo, ArmorClass.Ship, ArmorClass.Siege];
        Upgrade4(c, BastionKey, "bastion_aim", "Visée stellaire", EthicsTag.Neutral,
            "Le tir suit les vaisseaux au lieu de balayer : Bastions +25 % de dégâts contre les vaisseaux.",
            NeutralPrice, 45, [.. ships.Select(a => new Modifier(Stat.BuildingDamage, 25, Building: BastionKey, Against: a))]);
    }

    /// <summary>
    /// The age 4 effect of each genius (design, section 9): one item of the galaxy, 15 to 25 % off, the rule of the age 3
    /// effects (GABARIT.md). The design names those of the United States and China; the others follow each genius' trade.
    /// </summary>
    private static void AddAge4Geniuses(GameContent c)
    {
        void Set(string genius, string description, Modifier[] modifiers)
        {
            c.Geniuses[genius].Age4Modifiers = modifiers;
            c.Geniuses[genius].Age4Description = description;
        }
        // Building time -25 %: a building speed of +33 % (100 / 133).
        Set("usa_genius", "Âge 4 : le réseau de transport, Portails -25 % de coût et de temps de construction.",
            [new(Stat.BuildingCost, -25, Building: PortalKey), new(Stat.BuildSpeed, 33, Building: PortalKey)]);
        Set("china_genius", "Âge 4 : stockage d'énergie en masse, Collecteurs stellaires -15 %, mais la planification ne suit plus à cette échelle, chantiers 10 % plus lents.", [new(Stat.BuildingCost, -15, Building: StellarCollectorKey), new(Stat.BuildSpeed, -10)]);
        Set("nigeria_genius", "Âge 4 : béton d'étoile morte, Bastions -20 %.", [new(Stat.BuildingCost, -20, Building: BastionKey)]);
        Set("russia_genius", "Âge 4 : l'héritier de la fusée, Lanceurs relativistes -15 %.", [new(Stat.UnitCost, -15, Unit: RelativisticLauncherKey)]);
        Set("france_genius", "Âge 4 : la matière condensée comme un combustible, Condenseurs -20 %.", [new(Stat.BuildingCost, -20, Building: CondenserKey)]);
        Set("india_genius", "Âge 4 : des abonnés dans tout le bras, Habitats galactiques -25 %.", [new(Stat.BuildingCost, -25, Building: GalacticHabitatKey)]);
        Set("japan_genius", "Âge 4 : des robots qui se copient eux-mêmes, Réplicateurs -15 %.", [new(Stat.UnitCost, -15, Unit: ReplicatorKey)]);
        Set("brazil_genius", "Âge 4 : des biosphères loin de la Terre, Habitats galactiques -20 %.", [new(Stat.BuildingCost, -20, Building: GalacticHabitatKey)]);
        Set("south_korea_genius", "Âge 4 : chantiers navals galactiques, Chantier galactique -20 %.", [new(Stat.BuildingCost, -20, Building: GalacticYardKey)]);
        Set("saudi_genius", "Âge 4 : la rente change encore de puits, Raffineries exotiques -20 %.", [new(Stat.BuildingCost, -20, Building: ExoticRefineryKey)]);
    }
}
