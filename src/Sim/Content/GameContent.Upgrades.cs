namespace Kardashev.Sim.Content;

/// <summary>
/// Building upgrades, Age of Empires style (docs/design/rapport-ameliorations.md): bought on the building itself,
/// they apply to every building of that type. Each building offers a neutral upgrade and a choice between a
/// virtuous one and a predatory one, which exclude each other: the predatory one pays more at once, the bill
/// comes as Cohesion or climate.
/// </summary>
public sealed partial class GameContent
{
    private static void AddUpgrades(GameContent c)
    {
        AddFarmUpgrades(c);
        AddMineUpgrades(c);
        AddThermalUpgrades(c);
        AddSolarUpgrades(c);
        AddFusionUpgrades(c);
        AddBusinessUpgrades(c);
        AddHousingUpgrades(c);
        AddBarracksUpgrades(c);
        AddFactoryUpgrades(c);
    }

    private static void Upgrade(GameContent c, string building, string key, string name, EthicsTag tag, string description,
                                Cost cost, int seconds, Modifier[] modifiers, string? requires = null, string? excludes = null) =>
        c.Add(new TechDef
        {
            Key = key, Name = name, Tag = tag, Description = description, Cost = cost, ResearchTicks = Seconds(seconds),
            Building = building, IsUpgrade = true, Modifiers = modifiers, Requires = requires, Excludes = excludes,
        });

    private static void AddFarmUpgrades(GameContent c)
    {
        Upgrade(c, "farm", "farm_harvesters", "Moissonneuses autonomes", EthicsTag.Neutral,
            "Fermes +15 %, mais chaque Ferme consomme 1 MW de plus.",
            new(0, 100, 75), 35, [new(Stat.FarmYield, 15), new(Stat.BuildingEnergy, -1, Building: "farm")]);
        Upgrade(c, "farm", "farm_drip", "Irrigation goutte-à-goutte", EthicsTag.Virtuous,
            "Fermes +5 %, pertes agricoles dues au climat -25 %, Cohésion +2.",
            new(0, 75, 50), 30, [new(Stat.FarmYield, 5), new(Stat.ClimateFarmResilience, 25), new(Stat.CohesionTarget, 2)],
            excludes: "farm_megabasins");
        Upgrade(c, "farm", "farm_megabasins", "Méga-bassines", EthicsTag.Predatory,
            "On pompe la nappe pour remplir des bassines privées : Fermes +10 %, pertes dues au climat -50 %, Cohésion -5.",
            new(0, 100, 25), 25, [new(Stat.FarmYield, 10), new(Stat.ClimateFarmResilience, 50), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddMineUpgrades(GameContent c)
    {
        Upgrade(c, "mine", "mine_electric", "Engins électriques", EthicsTag.Neutral,
            "Matériaux récoltés +15 % (forêts et gisements), mais chaque Mine consomme 2 MW de plus.",
            new(0, 100, 50), 30, [new(Stat.MaterialsGather, 15), new(Stat.BuildingEnergy, -2, Building: "mine")]);
        Upgrade(c, "mine", "mine_safety", "Normes de sûreté indépendantes", EthicsTag.Virtuous,
            "Un organisme indépendant certifie les installations : Matériaux récoltés +10 % (forêts et gisements), Cohésion +3.",
            new(0, 50, 100), 30, [new(Stat.MaterialsGather, 10), new(Stat.CohesionTarget, 3)],
            excludes: "mine_tailings");
        Upgrade(c, "mine", "mine_tailings", "Barrage de résidus économique", EthicsTag.Predatory,
            "Le certificat de stabilité est une formalité : Matériaux récoltés +20 % (forêts et gisements), Cohésion -5.",
            new(0, 75, 50), 25, [new(Stat.MaterialsGather, 20), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddThermalUpgrades(GameContent c)
    {
        Upgrade(c, "thermal", "thermal_combined", "Turbines à cycle combiné", EthicsTag.Neutral,
            "Centrales thermiques +15 % de MW et émissions -10 %.",
            new(0, 150, 100), 40, [new(Stat.FossilOutput, 15), new(Stat.Emissions, -10)]);
        Upgrade(c, "thermal", "thermal_capture", "Captage de carbone", EthicsTag.Virtuous,
            "Émissions des centrales thermiques -50 %, mais -15 % de MW (le captage consomme). Cohésion +2.",
            new(0, 200, 150), 50, [new(Stat.Emissions, -50), new(Stat.FossilOutput, -15), new(Stat.CohesionTarget, 2)],
            requires: "thermal_combined", excludes: "thermal_relaxed");
        Upgrade(c, "thermal", "thermal_relaxed", "Normes d'émission assouplies", EthicsTag.Predatory,
            "Combustible -40 %, émissions +25 %, Cohésion -3.",
            new(0, 0, 75), 20, [new(Stat.FossilFuel, -40), new(Stat.Emissions, 25), new(Stat.CohesionTarget, -3)]);
    }

    private static void AddSolarUpgrades(GameContent c)
    {
        Upgrade(c, "solar", "solar_bifacial", "Panneaux bifaciaux", EthicsTag.Neutral,
            "Parcs solaires +15 % de MW.",
            new(0, 100, 100), 40, [new(Stat.RenewableOutput, 15)]);
        Upgrade(c, "solar", "solar_recycling", "Recyclage des panneaux", EthicsTag.Virtuous,
            "Filière de recyclage locale : Parcs solaires -15 % de coût, Cohésion +3.",
            new(0, 75, 75), 30, [new(Stat.RenewableCost, -15), new(Stat.CohesionTarget, 3)],
            excludes: "solar_cheap");
        Upgrade(c, "solar", "solar_cheap", "Silicium au rabais", EthicsTag.Predatory,
            "Chaîne d'approvisionnement opaque, ne posez pas de questions : Parcs solaires -20 % de coût, Cohésion -5.",
            new(0, 0, 100), 20, [new(Stat.RenewableCost, -20), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddFusionUpgrades(GameContent c)
    {
        Upgrade(c, "fusion", "fusion_magnets", "Aimants supraconducteurs", EthicsTag.Neutral,
            "Centrales à fusion +25 % de MW.",
            new(0, 200, 200), 45, [new(Stat.FusionOutput, 25)]);
        Upgrade(c, "fusion", "fusion_open", "Science ouverte", EthicsTag.Virtuous,
            "Les résultats sont publiés : Centrales à fusion +10 % de MW, recherche +10 %, Cohésion +2.",
            new(0, 200, 200), 45, [new(Stat.FusionOutput, 10), new(Stat.ResearchSpeed, 10), new(Stat.CohesionTarget, 2)],
            excludes: "fusion_unsafe");
        Upgrade(c, "fusion", "fusion_unsafe", "Sûreté allégée", EthicsTag.Predatory,
            "Le régulateur n'a plus son mot à dire : Centrales à fusion +30 % de MW, Cohésion -6.",
            new(0, 0, 200), 30, [new(Stat.FusionOutput, 30), new(Stat.CohesionTarget, -6)]);
    }

    private static void AddBusinessUpgrades(GameContent c)
    {
        Upgrade(c, "business", "business_hft", "Trading haute fréquence", EthicsTag.Neutral,
            "Centres d'affaires +25 %, mais chacun consomme 2 MW de plus (serveurs).",
            new(0, 150, 100), 40, [new(Stat.BusinessIncome, 25), new(Stat.BuildingEnergy, -2, Building: "business")]);
        Upgrade(c, "business", "business_social", "Économie sociale et solidaire", EthicsTag.Virtuous,
            "Centres d'affaires +10 %, Cohésion +5.",
            new(0, 100, 100), 35, [new(Stat.BusinessIncome, 10), new(Stat.CohesionTarget, 5)],
            excludes: "business_offshore");
        Upgrade(c, "business", "business_offshore", "Optimisation fiscale agressive", EthicsTag.Predatory,
            "Montages offshore parfaitement légaux : Centres d'affaires +30 %, Cohésion -6.",
            new(0, 0, 150), 25, [new(Stat.BusinessIncome, 30), new(Stat.CohesionTarget, -6)]);
    }

    private static void AddHousingUpgrades(GameContent c)
    {
        Upgrade(c, "housing", "housing_raise", "Surélévation", EthicsTag.Neutral,
            "Quartiers résidentiels +5 de population.",
            new(0, 150, 100), 40, [new(Stat.BuildingPop, 5, Building: "housing")]);
        Upgrade(c, "housing", "housing_insulation", "Rénovation thermique", EthicsTag.Virtuous,
            "Quartiers résidentiels : 1 MW consommé au lieu de 2, Cohésion +4.",
            new(0, 100, 75), 35, [new(Stat.BuildingEnergy, 1, Building: "housing"), new(Stat.CohesionTarget, 4)],
            excludes: "housing_cheap");
        Upgrade(c, "housing", "housing_cheap", "Rénovation à bas coût", EthicsTag.Predatory,
            "Même gain pour sept fois moins cher, avec des isolants douteux : 1 MW consommé au lieu de 2, Cohésion -5.",
            new(0, 25, 0), 15, [new(Stat.BuildingEnergy, 1, Building: "housing"), new(Stat.CohesionTarget, -5)]);
    }

    private static void AddBarracksUpgrades(GameContent c)
    {
        Upgrade(c, "barracks", "barracks_vests", "Gilets pare-balles", EthicsTag.Neutral,
            "Infanterie (fantassins, tireurs d'élite, infirmiers) : -20 % de dégâts subis.",
            new(0, 100, 75), 35, [new(Stat.InfantryArmor, 20)]);
        Upgrade(c, "barracks", "barracks_reserve", "Réservistes citoyens", EthicsTag.Virtuous,
            "Près de votre Centre de gouvernement, vos unités font 15 % de dégâts en plus et en subissent 15 % de moins. Cohésion +3.",
            new(100, 0, 75), 35, [new(Stat.HomeDefense, 15), new(Stat.CohesionTarget, 3)],
            excludes: "barracks_contractors");
        Upgrade(c, "barracks", "barracks_contractors", "Sociétés militaires privées", EthicsTag.Predatory,
            "Unités de combat produites 25 % plus vite, Cohésion -6.",
            new(0, 0, 200), 30, [new(Stat.MilitaryProductionSpeed, 25), new(Stat.CohesionTarget, -6)]);
    }

    private static void AddFactoryUpgrades(GameContent c)
    {
        Upgrade(c, "factory", "factory_armor", "Blindage réactif", EthicsTag.Neutral,
            "Véhicules (blindés, éclaireurs, batteries antiaériennes) : -20 % de dégâts subis.",
            new(0, 150, 100), 45, [new(Stat.VehicleArmor, 20)]);
        Upgrade(c, "factory", "factory_electric", "Motorisation électrique", EthicsTag.Virtuous,
            "Véhicules -25 % de consommation de MW, Cohésion +2.",
            new(0, 150, 100), 40, [new(Stat.VehicleUpkeep, -25), new(Stat.CohesionTarget, 2)],
            excludes: "factory_defeat");
        Upgrade(c, "factory", "factory_defeat", "Calibrage optimisé", EthicsTag.Predatory,
            "Le logiciel reconnaît les tests d'homologation : Véhicules -40 % de consommation de MW, Cohésion -4.",
            new(0, 0, 100), 25, [new(Stat.VehicleUpkeep, -40), new(Stat.CohesionTarget, -4)]);
    }
}
