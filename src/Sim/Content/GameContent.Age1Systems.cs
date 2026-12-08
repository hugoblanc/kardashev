namespace Kardashev.Sim.Content;

/// <summary>
/// Age 1 game systems (docs/design/GDD.md, "MVP"): technologies, decrees, climate tiers,
/// nations and geniuses. Kept apart from the units and buildings so each can evolve on its own.
/// </summary>
public sealed partial class GameContent
{
    public Registry<TechDef> Techs { get; } = new();
    public Registry<DecreeDef> Decrees { get; } = new();
    public Registry<NationDef> Nations { get; } = new();
    public Registry<GeniusDef> Geniuses { get; } = new();
    public System.Collections.Generic.List<ClimateTierDef> ClimateTiers { get; } = new();
    public SystemRules Rules { get; init; } = new();

    public void Add(TechDef def) => def.Index = Techs.Add(def.Key, def);
    public void Add(DecreeDef def) => def.Index = Decrees.Add(def.Key, def);
    public void Add(NationDef def) => def.Index = Nations.Add(def.Key, def);
    public void Add(GeniusDef def) => def.Index = Geniuses.Add(def.Key, def);

    private static void AddAge1Systems(GameContent c)
    {
        TagEnergySources(c);
        AddTechs(c);
        AddFusionPlant(c);
        AddDecrees(c);
        AddClimateTiers(c);
        AddGeniuses(c);
        AddNations(c);
        AddUpgrades(c);
    }

    private static void TagEnergySources(GameContent c)
    {
        c.Buildings["thermal"].Source = EnergySource.Fossil;
        c.Buildings["thermal"].FuelCentiPerSecond = 60;
        c.Buildings["solar"].Source = EnergySource.Renewable;
    }

    private static void AddTechs(GameContent c)
    {
        c.Add(new TechDef
        {
            Key = "solar_learning", Name = "Courbe d'apprentissage solaire", Tag = EthicsTag.Virtuous,
            Description = "Parcs solaires 30 % moins chers et 20 % plus productifs.",
            Cost = new(0, 150, 150), ResearchTicks = Seconds(45), Building = "hq",
            Modifiers = [new(Stat.RenewableCost, -30), new(Stat.RenewableOutput, 20)],
        });
        c.Add(new TechDef
        {
            Key = "fracking", Name = "Fracturation hydraulique", Tag = EthicsTag.Predatory,
            Description = "Centrales thermiques +25 % de MW, émissions +20 %, Cohésion -5.",
            Cost = new(0, 0, 150), ResearchTicks = Seconds(30), Building = "hq",
            Modifiers = [new(Stat.FossilOutput, 25), new(Stat.Emissions, 20), new(Stat.CohesionTarget, -5)],
        });
        c.Add(new TechDef
        {
            Key = "agroecology", Name = "Agroécologie", Tag = EthicsTag.Virtuous,
            Description = "Fermes +15 %, Cohésion +5, pertes agricoles dues au climat divisées par deux.",
            Cost = new(100, 0, 100), ResearchTicks = Seconds(40), Building = "hq",
            Modifiers = [new(Stat.FarmYield, 15), new(Stat.CohesionTarget, 5), new(Stat.ClimateFarmResilience, 50)],
        });
        c.Add(new TechDef
        {
            Key = "fertilizers", Name = "Engrais de synthèse avancés", Tag = EthicsTag.Predatory,
            Description = "Fermes +30 %, puis 3 points de moins par minute : nul après 10 min, -30 % après 20 (sols épuisés).",
            Cost = new(0, 0, 150), ResearchTicks = Seconds(30), Building = "hq",
            Modifiers = [new(Stat.FarmYield, 30, PerMinute: -3, Cap: -60)],
        });
        c.Add(new TechDef
        {
            Key = "reusable_launchers", Name = "Lanceurs réutilisables",
            Description = "Lancements 40 % moins chers. Requis pour le Projet planétaire.",
            Cost = new(0, 300, 300), ResearchTicks = Seconds(60), Building = "spaceport",
            Modifiers = [new(Stat.LaunchCost, -40)],
        });
        c.Add(new TechDef
        {
            Key = "fusion", Name = "Fusion compacte (expérimentale)",
            Description = "Débloque la Centrale à fusion : 120 MW sans émission.",
            Cost = new(0, 500, 500), ResearchTicks = Seconds(90), Building = "hq",
        });
        c.Add(new TechDef
        {
            Key = "launch", Name = "Lancement de satellite", Repeatable = true, IsLaunch = true,
            Description = "Met un satellite en orbite. Il en faut 3 pour le Projet planétaire.",
            Cost = new(0, 250, 250), ResearchTicks = Seconds(30), Building = "spaceport",
        });
    }

    private static void AddFusionPlant(GameContent c) => c.Add(new BuildingDef
    {
        Key = "fusion", Name = "Centrale à fusion", Cost = new(0, 600, 0), Hp = 1500, Size = 3, BuildTicks = Seconds(60),
        EnergyDelta = 120, RequiresTech = "fusion", Source = EnergySource.Fusion,
    });

    private static void AddDecrees(GameContent c)
    {
        var statusQuo = new DecreeOption { Name = "Statu quo", Description = "Aucun effet." };
        c.Add(new DecreeDef
        {
            Key = "tax", Name = "Fiscalité", CooldownTicks = Seconds(60),
            Options =
            [
                statusQuo,
                new DecreeOption
                {
                    Name = "Impôt progressif", Tag = EthicsTag.Virtuous, Description = "+1,5 Crédit/s, Cohésion +10.",
                    Modifiers = [new(Stat.CreditsCentiPerSecond, 150), new(Stat.CohesionTarget, 10)],
                },
                new DecreeOption
                {
                    Name = "Paradis fiscal", Tag = EthicsTag.Predatory, Description = "+2,5 Crédits/s, Centres d'affaires +25 %, Cohésion -15.",
                    Modifiers = [new(Stat.CreditsCentiPerSecond, 250), new(Stat.BusinessIncome, 25), new(Stat.CohesionTarget, -15)],
                },
            ],
        });
        c.Add(new DecreeDef
        {
            Key = "labor", Name = "Droit du travail", CooldownTicks = Seconds(60),
            Options =
            [
                statusQuo,
                new DecreeOption
                {
                    Name = "Semaine de 4 jours", Tag = EthicsTag.Virtuous, Description = "Collecte -5 %, Cohésion +15.",
                    Modifiers = [new(Stat.GatherRate, -5), new(Stat.CohesionTarget, 15)],
                },
                new DecreeOption
                {
                    Name = "Dérégulation", Tag = EthicsTag.Predatory, Description = "Collecte +15 %, Cohésion -10 puis -1 par minute (jusqu'à -40).",
                    Modifiers = [new(Stat.GatherRate, 15), new(Stat.CohesionTarget, -10, PerMinute: -1, Cap: -30)],
                },
            ],
        });
    }

    private static void AddClimateTiers(GameContent c)
    {
        c.ClimateTiers.Add(new ClimateTierDef
        {
            Name = "Canicules", Description = "+1,5 °C : Fermes -10 % pour tous.",
            ThresholdNanoDeg = 1_500_000_000, FarmPenalty = 10,
        });
        c.ClimateTiers.Add(new ClimateTierDef
        {
            Name = "Inondations", Description = "+2,0 °C : toutes les 3 minutes, un bâtiment de chaque pays est détruit. Cohésion -5 pour tous.",
            ThresholdNanoDeg = 2_000_000_000, FarmPenalty = 10, FloodIntervalTicks = Seconds(180),
            Modifiers = [new(Stat.CohesionTarget, -5)],
        });
        c.ClimateTiers.Add(new ClimateTierDef
        {
            Name = "Sécheresses", Description = "+2,5 °C : Fermes -25 % pour tous. Cohésion -5 de plus.",
            ThresholdNanoDeg = 2_500_000_000, FarmPenalty = 25,
            Modifiers = [new(Stat.CohesionTarget, -5)],
        });
    }

    private static void AddGeniuses(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "usa_genius", Name = RealWorldNames.UsaGeniusName, Title = RealWorldNames.UsaGeniusTitle,
            Inspiration = RealWorldNames.UsaGeniusInspiration,
            Description = $"Lancements -25 %, Centres d'affaires +25 %. Après 3 lancements, la {RealWorldNames.ConstellationName} donne +3 Crédits/s et Projet planétaire -20 %. Ego : Cohésion -5.",
            HostCost = new(0, 0, 300), Accelerator = GeniusCondition.HasSpaceport,
            Modifiers = [new(Stat.LaunchCost, -25), new(Stat.BusinessIncome, 25), new(Stat.CohesionTarget, -5)],
            SignatureLaunches = 3,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 300), new(Stat.PlanetaryCost, -20)],
        });
        c.Add(new GeniusDef
        {
            Key = "china_genius", Name = RealWorldNames.ChinaGeniusName, Title = RealWorldNames.ChinaGeniusTitle,
            Inspiration = RealWorldNames.ChinaGeniusInspiration,
            Description = "Batteries de réseau : Parcs solaires +25 % de MW et -15 % de coût, véhicules -30 % de consommation. Dès l'orbite ouverte (âge 2), ses batteries s'exportent : +2 Crédits/s.",
            HostCost = new(0, 0, 250), Accelerator = GeniusCondition.ThreeRenewableParks,
            Modifiers = [new(Stat.RenewableOutput, 25), new(Stat.RenewableCost, -15), new(Stat.VehicleUpkeep, -30)],
            // The age 2 counterpart of the American Constellation (+3 Credits/s, with Business centres +25 %): from the orbit
            // on, Credits buy Advanced materials (Nanofabrique). Without it the United States won 78 % of the Hard games and
            // 70 % of the Normal ones against China from the orbit start; with 2 Credits/s, 59 % and 40 % (critique-gameplay-age2.md).
            SignatureAge = 2,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 200)],
        });
    }

    private static void AddNations(GameContent c)
    {
        c.Add(new NationDef
        {
            Key = "usa", Name = RealWorldNames.UsaName, Genius = "usa_genius",
            Description = "Innovation privée : recherche +10 %.",
            Modifiers = [new(Stat.ResearchSpeed, 10)],
        });
        c.Add(new NationDef
        {
            Key = "china", Name = RealWorldNames.ChinaName, Genius = "china_genius",
            Description = "Planification : construction +15 % plus rapide.",
            Modifiers = [new(Stat.BuildSpeed, 15)], ExtraStartingWorkers = 0,
        });
    }
}
