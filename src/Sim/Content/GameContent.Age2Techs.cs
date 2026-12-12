namespace Kardashev.Sim.Content;

/// <summary>
/// The end of age 2 (plan-technique-age2.md, lot 6c; design-age2-planetaire.md, sections 3 and 8): the First Petal,
/// a wonder raised by Cargos on the player's L1 slot, and the age 2 upgrades, Age of Empires style like those of
/// age 1 (GameContent.Upgrades.cs): a neutral one and an exclusive choice between a virtuous and a predatory one on
/// the Dock and on each age 2 building of the Earth. They are paid in the age 2 stocks, which gives Compute a use.
/// Added after every other definition, so that no index of age 1 or of lots 3 to 6a moves.
/// </summary>
public sealed partial class GameContent
{
    public const string PetalKey = "first_petal";

    /// <summary>
    /// Countdown once the Petal stands complete, as the timer of an Age of Empires wonder: the opponent sees it and
    /// can still destroy it. The design's 4 minutes.
    /// </summary>
    public int PetalCountdownTicks { get; init; } = Seconds(240);

    private static void AddAge2Techs(GameContent c)
    {
        AddPetal(c);
        AddDockUpgrades(c);
        AddNanofactoryUpgrades(c);
        AddDataCenterUpgrades(c);
        AddCaptiveStarUpgrades(c);
        AddLaunchPadUpgrades(c);
    }

    /// <summary>
    /// The design's price (3 000 Advanced materials, 1 500 Compute) scaled to the economy of lot 6a, where one
    /// Nanofabrique makes 120 Advanced materials and one Centre de données 60 Compute per minute. Building it takes three
    /// minutes of one Cargo's work, as long as a Centre de gouvernement; Cargos together go faster. Lot E2 moved 400
    /// Advanced materials to Orbital mass (same total): the orbit's own asteroids pay most of its wonder.
    /// </summary>
    private static void AddPetal(GameContent c) =>
        c.Add(new BuildingDef
        {
            Key = PetalKey, Name = "Premier Pétale", Theatre = OrbitTheatre, Age = 2,
            Cost = new(0, 0, 0, Compute: 400, AdvancedMaterials: 800, OrbitalMass: 1000), Hp = 6000,
            Size = World.OrbitMapGenerator.PetalSiteSize, BuildTicks = Seconds(180), SightTiles = 10,
        });

    private static void Upgrade2(GameContent c, string building, string key, string name, EthicsTag tag, string description,
                                 Cost cost, int seconds, Modifier[] modifiers, string? excludes = null) =>
        c.Add(new TechDef
        {
            Key = key, Name = name, Tag = tag, Description = description, Cost = cost, ResearchTicks = Seconds(seconds),
            Building = building, IsUpgrade = true, Modifiers = modifiers, Excludes = excludes, Age = 2,
        });

    private static void AddDockUpgrades(GameContent c)
    {
        Upgrade2(c, OrbitalDockKey, "dock_arms", "Bras robotisés", EthicsTag.Neutral,
            "Les Cargos se chargent sans sortie extravéhiculaire : récolte des Cargos +20 %.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 100, OrbitalMass: 50), 40, [new(Stat.OrbitalGather, 20)]);
        Upgrade2(c, OrbitalDockKey, "dock_treaty", "Traité de l'espace", EthicsTag.Virtuous,
            "La Lune et les astéroïdes restent un bien commun, exploité sous contrôle international : récolte des Cargos +10 %, Cohésion +3.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 75), 35, [new(Stat.OrbitalGather, 10), new(Stat.CohesionTarget, 3)],
            excludes: "dock_rush");
        Upgrade2(c, OrbitalDockKey, "dock_rush", "Ruée minière", EthicsTag.Predatory,
            "Premier arrivé, premier servi : on plante un drapeau et on creuse. Récolte des Cargos +25 %, Cohésion -5.",
            new(0, 0, 0, AdvancedMaterials: 100), 25, [new(Stat.OrbitalGather, 25), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddNanofactoryUpgrades(GameContent c)
    {
        Upgrade2(c, NanofactoryKey, "nano_assembly", "Assemblage moléculaire", EthicsTag.Neutral,
            "Nanofabriques : +20 % de Matériaux avancés pour les mêmes Crédits.",
            new(0, 0, 0, Compute: 120, AdvancedMaterials: 100), 45, [new(Stat.BuildingOutput, 20, Building: NanofactoryKey)]);
        Upgrade2(c, NanofactoryKey, "nano_circular", "Économie circulaire", EthicsTag.Virtuous,
            "Les Nanofabriques recyclent les déchets de la ville : elles consomment 30 % de moins pour la même production, Cohésion +2.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 100), 40, [new(Stat.BuildingInput, -30, Building: NanofactoryKey), new(Stat.CohesionTarget, 2)],
            excludes: "nano_conflict");
        Upgrade2(c, NanofactoryKey, "nano_conflict", "Minerais de conflit", EthicsTag.Predatory,
            "Le cobalt vient de mines tenues par des milices, mais il est moins cher : Nanofabriques +35 % de Matériaux avancés, Cohésion -5.",
            new(0, 0, 0, AdvancedMaterials: 100), 25, [new(Stat.BuildingOutput, 35, Building: NanofactoryKey), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddDataCenterUpgrades(GameContent c)
    {
        Upgrade2(c, DataCenterKey, "data_neuromorphic", "Puces neuromorphiques", EthicsTag.Neutral,
            "Centres de données : +20 % de Calcul.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 150), 45, [new(Stat.BuildingOutput, 20, Building: DataCenterKey)]);
        Upgrade2(c, DataCenterKey, "data_reversible", "Calcul réversible", EthicsTag.Virtuous,
            "Des circuits qui effacent sans chauffer : Centres de données -100 % d'émissions et 20 MW consommés de moins, Cohésion +2.",
            new(0, 0, 0, Compute: 150, AdvancedMaterials: 100), 50,
            [new(Stat.Emissions, -100, Building: DataCenterKey), new(Stat.BuildingEnergy, 20, Building: DataCenterKey), new(Stat.CohesionTarget, 2)],
            excludes: "data_harvest");
        Upgrade2(c, DataCenterKey, "data_harvest", "Collecte massive de données", EthicsTag.Predatory,
            "Les données des citoyens nourrissent les modèles, sans leur demander : Centres de données +35 % de Calcul, Cohésion -6.",
            new(0, 0, 0, AdvancedMaterials: 100), 25, [new(Stat.BuildingOutput, 35, Building: DataCenterKey), new(Stat.CohesionTarget, -6)]);
    }

    private static void AddCaptiveStarUpgrades(GameContent c)
    {
        Upgrade2(c, CaptiveStarKey, "star_magnets", "Aimants à haute température", EthicsTag.Neutral,
            "Étoiles captives : +20 % de MW.",
            new(0, 0, 0, Compute: 120, AdvancedMaterials: 150), 45, [new(Stat.BuildingOutput, 20, Building: CaptiveStarKey)]);
        Upgrade2(c, CaptiveStarKey, "star_frugal", "Combustion sobre", EthicsTag.Virtuous,
            "Étoiles captives : -40 % d'Hélium-3 brûlé, Cohésion +2.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 100), 40, [new(Stat.BuildingInput, -40, Building: CaptiveStarKey), new(Stat.CohesionTarget, 2)],
            excludes: "star_waiver");
        Upgrade2(c, CaptiveStarKey, "star_waiver", "Dérogations de sûreté", EthicsTag.Predatory,
            "Les marges de sûreté sont jugées excessives : Étoiles captives +35 % de MW, Cohésion -5.",
            new(0, 0, 0, AdvancedMaterials: 100), 25, [new(Stat.BuildingOutput, 35, Building: CaptiveStarKey), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddLaunchPadUpgrades(GameContent c)
    {
        Upgrade2(c, LaunchPadKey, "pad_reuse", "Premiers étages récupérés", EthicsTag.Neutral,
            "Pas de tir : +25 % de Masse orbitale pour les mêmes Matériaux avancés.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 100), 40, [new(Stat.BuildingOutput, 25, Building: LaunchPadKey)]);
        Upgrade2(c, LaunchPadKey, "pad_green", "Ergols de synthèse", EthicsTag.Virtuous,
            "Carburant fabriqué avec de l'électricité propre : Pas de tir +10 % de Masse orbitale, Cohésion +3.",
            new(0, 0, 0, Compute: 100, AdvancedMaterials: 75), 35, [new(Stat.BuildingOutput, 10, Building: LaunchPadKey), new(Stat.CohesionTarget, 3)],
            excludes: "pad_cadence");
        Upgrade2(c, LaunchPadKey, "pad_cadence", "Cadence infernale", EthicsTag.Predatory,
            "Un tir par heure, les riverains et les oiseaux s'habitueront : Pas de tir +40 % de Masse orbitale, Cohésion -5.",
            new(0, 0, 0, AdvancedMaterials: 75), 25, [new(Stat.BuildingOutput, 40, Building: LaunchPadKey), new(Stat.CohesionTarget, -5)]);
    }
}
