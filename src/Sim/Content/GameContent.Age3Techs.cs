using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Content;

/// <summary>
/// The end of age 3 (plan-technique-age3.md, lot 6c; design-age3-stellaire.md, sections 4, 6 and 8): the Grand
/// Faisceau, wonder and victory of the age, the upgrades of the system's buildings (a neutral one, then an exclusive
/// virtuous or predatory one, as in ages 1 and 2) and the age 3 effect of each genius. Registered after every other
/// definition, so that no index of ages 1 and 2 nor of the other age 3 lots moves.
/// Registered after the fleet of lot 6b, whose Chantier, Lance-faisceau and Voile it upgrades.
/// </summary>
public sealed partial class GameContent
{
    /// <summary>The predatory Segment upgrade: it shades the others, and rules out the Arche path of the Grand Faisceau.</summary>
    public const string LightCurtainKey = "segment_curtain";

    /// <summary>Countdown of a complete Grand Faisceau, seen by every player (design, section 6.2): 5 minutes.</summary>
    public int GreatBeamCountdownTicks { get; init; } = Seconds(300);
    /// <summary>
    /// Grace left to the last living enemy (lot 0 of plan-technique-age4.md): a complete Grand Faisceau only counts down
    /// once every one of them has been in the system this long, so that the second to arrive has time to raise a fleet.
    /// </summary>
    public int GreatBeamGraceTicks { get; init; } = Seconds(480);
    /// <summary>
    /// The safety valve of that wait: once its Grand Faisceau has waited this long in all, the countdown runs whoever is
    /// missing, so that an enemy who stays away (or can no longer come) blocks nobody's victory for ever.
    /// </summary>
    public int GreatBeamRivalWaitTicks { get; init; } = Seconds(600);
    /// <summary>Segments standing needed to lay the Grand Faisceau: 20 % of the Sun captured.</summary>
    public int GreatBeamSegments { get; init; } = 20;
    /// <summary>The Arche path (the cheaper one) needs at least this Cohesion, and no Light curtain.</summary>
    public int GreatBeamArcheCohesion { get; init; } = 50;
    /// <summary>Price of the Conquest path, in percent of the Arche's.</summary>
    public int GreatBeamConquestPercent { get; init; } = 150;

    private static void AddAge3Techs(GameContent c)
    {
        AddGreatBeam(c);
        AddForgeUpgrades(c);
        AddSegmentUpgrades(c);
        AddScoopUpgrades(c);
        AddSubstrateUpgrades(c);
        AddYardUpgrades(c);
        AddLanceUpgrades(c);
        AddAge3Geniuses(c);
    }

    /// <summary>
    /// The Arche's price (design, section 6.2); the Conquest path pays <see cref="GreatBeamConquestPercent"/> of it
    /// (Simulation.BuildingCost). Three minutes of one Essaim, as the First Petal for one Cargo.
    /// </summary>
    private static void AddGreatBeam(GameContent c) =>
        c.Add(new BuildingDef
        {
            Key = GreatBeamKey, Name = "Grand Faisceau", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, Compute: 600, AdvancedMaterials: 1500, Flux: 2000), Hp = 6000,
            Size = SolarMapGenerator.GreatBeamSize, BuildTicks = Seconds(180), SightTiles = 10,
        });

    private static void Upgrade3(GameContent c, string building, string key, string name, EthicsTag tag, string description,
                                 Cost cost, int seconds, Modifier[] modifiers, string? excludes = null) =>
        c.Add(new TechDef
        {
            Key = key, Name = name, Tag = tag, Description = description, Cost = cost, ResearchTicks = Seconds(seconds),
            Building = building, IsUpgrade = true, Modifiers = modifiers, Excludes = excludes, Age = 3,
        });

    private static void AddForgeUpgrades(GameContent c)
    {
        Upgrade3(c, StellarForgeKey, "forge_foundry", "Fonderie autonome", EthicsTag.Neutral,
            "Les Essaims fondent le minerai en vol : récolte des Essaims de construction +20 %.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 150, Flux: 100), 45, [new(Stat.GatherRate, 20, Unit: ConstructionSwarmKey)]);
        Upgrade3(c, StellarForgeKey, "forge_recycling", "Recyclage intégral", EthicsTag.Virtuous,
            "Chaque Essaim usé redevient un Essaim neuf : Essaims de construction -20 % de coût, Cohésion +3.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 120), 40, [new(Stat.UnitCost, -20, Unit: ConstructionSwarmKey), new(Stat.CohesionTarget, 3)],
            excludes: "forge_disposable");
        Upgrade3(c, StellarForgeKey, "forge_disposable", "Main-d'oeuvre jetable", EthicsTag.Predatory,
            "Des Essaims bon marché, conçus pour ne pas durer : Essaims de construction -40 % de coût et -30 % de PV, Cohésion -4.",
            new(0, 0, 0, AdvancedMaterials: 100), 25,
            [new(Stat.UnitCost, -40, Unit: ConstructionSwarmKey), new(Stat.UnitHealth, -30, Unit: ConstructionSwarmKey), new(Stat.CohesionTarget, -4)]);
    }

    /// <summary>
    /// The Segment's upgrades raise the Flux of every Flux maker of the player (<see cref="Stat.FluxYield"/>: the Segments,
    /// and the Forge's small trickle with them). The Light curtain is the dilemma of the age: +40 % for itself, and the
    /// Flux of every other player in the system -10 %, like the climate (design, section 4).
    /// </summary>
    private static void AddSegmentUpgrades(GameContent c)
    {
        Upgrade3(c, SwarmSegmentKey, "segment_mirrors", "Miroirs autonettoyants", EthicsTag.Neutral,
            "La poussière solaire glisse sur les capteurs : Flux +20 %.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 150, Flux: 100), 45, [new(Stat.FluxYield, 20)]);
        Upgrade3(c, SwarmSegmentKey, "segment_inclined", "Orbites inclinées", EthicsTag.Virtuous,
            "L'essaim s'écarte du plan des planètes pour ne pas les priver de lumière : Flux +10 %, Cohésion +1 par 5 Segments debout (au plus +4).",
            new(0, 0, 0, Compute: 120, AdvancedMaterials: 120), 40,
            [new(Stat.FluxYield, 10), new(Stat.CohesionPerBuildings, 1, Building: SwarmSegmentKey)], excludes: LightCurtainKey);
        Upgrade3(c, SwarmSegmentKey, LightCurtainKey, "Rideau de lumière", EthicsTag.Predatory,
            "L'essaim se resserre entre le Soleil et les autres : Flux +40 %, mais les Segments de tous les autres joueurs du système perdent 10 % de Flux (un seul Rideau suffit, plusieurs ne se cumulent pas). Cohésion -5. Ferme la Voie de l'Arche du Grand Faisceau.",
            new(0, 0, 0, AdvancedMaterials: 150), 30, [new(Stat.FluxYield, 40), new(Stat.OthersFluxYield, -10), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddScoopUpgrades(GameContent c)
    {
        Upgrade3(c, ScoopStationKey, "scoop_reinforced", "Écopes renforcées", EthicsTag.Neutral,
            "Des écopes qui plongent plus bas sans fondre : récolte d'Hélium-3 +25 %.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 150, Flux: 100), 40, [new(Stat.Helium3Gather, 25)]);
        Upgrade3(c, ScoopStationKey, "scoop_quotas", "Quotas d'écopage", EthicsTag.Virtuous,
            "Chacun prend sa part et pas plus : vos récolteurs épuisent les gisements d'Hélium-3 30 % moins vite, et le gisement partagé dure plus longtemps pour tous. Cohésion +2.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 100), 35, [new(Stat.Helium3Depletion, -30), new(Stat.CohesionTarget, 2)],
            excludes: "scoop_deep");
        Upgrade3(c, ScoopStationKey, "scoop_deep", "Écopage profond", EthicsTag.Predatory,
            "On racle la géante jusqu'au fond, tant pis pour les suivants : récolte d'Hélium-3 +50 %, Cohésion -3.",
            new(0, 0, 0, AdvancedMaterials: 120), 25, [new(Stat.Helium3Gather, 50), new(Stat.CohesionTarget, -3)]);
    }

    private static void AddSubstrateUpgrades(GameContent c)
    {
        Upgrade3(c, ComputeSubstrateKey, "substrate_droplets", "Radiateurs à gouttelettes", EthicsTag.Neutral,
            "Une pluie de métal fondu évacue la chaleur dans le vide : Substrats de calcul +30 % de Calcul.",
            new(0, 0, 0, AdvancedMaterials: 150, Flux: 150), 45, [new(Stat.BuildingOutput, 30, Building: ComputeSubstrateKey)]);
        Upgrade3(c, ComputeSubstrateKey, "substrate_citizens", "Esprits citoyens", EthicsTag.Virtuous,
            "Les esprits téléchargés ont des droits et votent : Substrats de calcul +10 % de Calcul, Cohésion +4.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 120), 40,
            [new(Stat.BuildingOutput, 10, Building: ComputeSubstrateKey), new(Stat.CohesionTarget, 4)], excludes: "substrate_copies");
        Upgrade3(c, ComputeSubstrateKey, "substrate_copies", "Copies servantes", EthicsTag.Predatory,
            "Des copies d'esprits qui travaillent sans fin et sans salaire : Substrats de calcul x2 de Calcul, Cohésion -6 (et donc grèves plus probables).",
            new(0, 0, 0, AdvancedMaterials: 120), 25, [new(Stat.BuildingOutput, 100, Building: ComputeSubstrateKey), new(Stat.CohesionTarget, -6)]);
    }

    /// <summary>The Chantier's upgrades touch the ships it trains, each by its key: the other maps' units stay as they are.</summary>
    private static void AddYardUpgrades(GameContent c)
    {
        var ships = YardShips(c);
        Upgrade3(c, StellarYardKey, "yard_modular", "Coques modulaires", EthicsTag.Neutral,
            "Des coques assemblées comme des briques : Chantiers stellaires -20 % de temps de production.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 150, Flux: 100), 45, [new(Stat.UnitProductionSpeed, 25, Building: StellarYardKey)]);
        Upgrade3(c, StellarYardKey, "yard_volunteers", "Équipages volontaires", EthicsTag.Virtuous,
            "Des équipages engagés et formés, qui savent pourquoi ils partent : vaisseaux du Chantier +15 % de PV, Cohésion +2.",
            new(0, 0, 0, Compute: 120, AdvancedMaterials: 120), 40,
            [.. ships.Select(s => new Modifier(Stat.UnitHealth, 15, Unit: s)), new(Stat.CohesionTarget, 2)], excludes: "yard_contract");
        Upgrade3(c, StellarYardKey, "yard_contract", "Pilotes sous contrat", EthicsTag.Predatory,
            "Des mercenaires payés à la mission, sans retraite ni questions : vaisseaux du Chantier -25 % de coût, Cohésion -4.",
            new(0, 0, 0, AdvancedMaterials: 120), 25,
            [.. ships.Select(s => new Modifier(Stat.UnitCost, -25, Unit: s)), new(Stat.CohesionTarget, -4)]);
    }

    private static List<string> YardShips(GameContent c) => c.Buildings[StellarYardKey].Trains.Where(c.Units.Contains).ToList();

    /// <summary>
    /// The Lance-faisceau has two neutral upgrades only: a defense has no natural ethical path (design, section 4).
    /// "Against the ships": every armour class of the system's fleet.
    /// </summary>
    private static void AddLanceUpgrades(GameContent c)
    {
        Upgrade3(c, BeamLanceKey, "lance_optics", "Optique adaptative", EthicsTag.Neutral,
            "Des miroirs qui corrigent la turbulence du faisceau : Lance-faisceaux +20 % de portée.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 150, Flux: 100), 40, [new(Stat.BuildingRange, 20, Building: BeamLanceKey)]);
        ArmorClass[] ships = [ArmorClass.Fighter, ArmorClass.Ship, ArmorClass.Siege, ArmorClass.Drone];
        Upgrade3(c, BeamLanceKey, "lance_aim", "Pointage fin", EthicsTag.Neutral,
            "Le faisceau suit sa cible au lieu de balayer : Lance-faisceaux +25 % de dégâts contre les vaisseaux.",
            new(0, 0, 0, Compute: 120, AdvancedMaterials: 150, Flux: 100), 45,
            [.. ships.Select(a => new Modifier(Stat.BuildingDamage, 25, Building: BeamLanceKey, Against: a))]);
    }

    /// <summary>
    /// Each existing genius gains an age 3 effect (design, section 8, the simplest proposal), as the Chinese genius gained
    /// its +2 Credits/s at age 2: active while hosted, once the player reached age 3.
    /// </summary>
    private static void AddAge3Geniuses(GameContent c)
    {
        var usa = c.Geniuses["usa_genius"];
        usa.Age3Modifiers = [new(Stat.UnitCost, -25, Unit: ReturnShuttleKey), new(Stat.UnitCost, -25, Unit: SolarSailKey)];
        usa.Age3Description = "Âge 3 : lanceurs à bas prix, Voiles photoniques et Navettes de retour -25 %.";

        var china = c.Geniuses["china_genius"];
        china.Age3Modifiers = [new(Stat.BuildingCost, -15, Building: SwarmSegmentKey)];
        china.Age3Description = "Âge 3 : stockage d'énergie en masse, Segments d'essaim -15 %.";
    }
}
