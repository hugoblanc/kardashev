using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Russia (docs/design/civilisations/russia.md): rent and steamroller, cheap fossil energy and materials in bulk, a slow army
/// that holds the line and breaks what bunches up in front of it. Names of real people and countries come from
/// <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string GrenadierKey = "grenadier";
    public const string ModularFrigateKey = "modular_frigate";
    public const string IcebreakerTugKey = "icebreaker_tug";
    public const string FragmentationLauncherKey = "fragmentation_launcher";
    public const string NorthernRouteTechKey = "northern_sea_route";

    private static void DefineRussia(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "russia_genius", Name = RealWorldNames.RussiaGeniusName, Title = RealWorldNames.RussiaGeniusTitle,
            Inspiration = RealWorldNames.RussiaGeniusInspiration,
            Description = "Centre spatial -20 %, lancements -15 %. Secret d'État : recherche -5 %. Après 3 lancements, ses capsules se louent à l'étranger : +2,5 Crédits/s, et ses calculateurs balistiques aussi : Centres de données +15 % de Calcul.",
            // The design asks for a new condition (a finished Complexe industriel); the shared one of the space programme
            // stands in until a generic condition exists (russia.md, section 5).
            HostCost = new(0, 0, 250), Accelerator = GeniusCondition.HasSpaceport,
            Modifiers = [new(Stat.BuildingCost, -20, Building: "spaceport"), new(Stat.LaunchCost, -15), new(Stat.ResearchSpeed, -5)],
            SignatureLaunches = 3,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 250), new(Stat.BuildingOutput, 15, Building: DataCenterKey)],
            Age3Modifiers = [new(Stat.UnitCost, -15, Unit: IcebreakerTugKey), new(Stat.BuildingCost, -10, Building: SwarmSegmentKey)],
            Age3Description = "Âge 3 : l'héritier de la fusée, Brise-glace d'astéroïdes -15 %, et les segments sortent de chaîne comme des lanceurs, Segments d'essaim -10 %.",
        });
        c.Add(new NationDef
        {
            Key = "russia", Name = RealWorldNames.RussiaName, Genius = "russia_genius",
            Identity = "Rente et rouleau : une énergie fossile abondante, des matériaux en masse, et une armée lente qui tient la ligne puis écrase ce qui s'y entasse.",
            Description = "Gaz et charbon domestiques : Centrales thermiques +10 % de MW, Matériaux récoltés +10 %. Économie de rente : Centres d'affaires -15 %.",
            Modifiers = [new(Stat.FossilOutput, 10), new(Stat.MaterialsGather, 10), new(Stat.BusinessIncome, -15)],
            ExtraStartingWorkers = 0,
            UniqueUnits =
            [
                new(GrenadierKey, "barracks", Replaces: false),
                new(ModularFrigateKey, OrbitalDockKey, Replaces: true),
                new(IcebreakerTugKey, StellarYardKey, Replaces: true),
                new(FragmentationLauncherKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 60, Harass: 52, Timing: 148, Boom: 140, UniqueSharePercent: 40),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 10, AiAlignmentPercent = -10,
            AiRace = "Programme militaire opaque : capacité de l'IA +10 %, alignement -10 %.",
        });
    }

    private static void AddRussiaUnique(GameContent c)
    {
        // Beside the Fantassin, the cheap anti-drone it keeps: a slow grenade that breaks packed infantry and workers, and
        // misses what moves. A shell never reaches a flying unit, so drones harass it unanswered.
        c.Add(new UnitDef
        {
            Key = GrenadierKey, Name = "Grenadier", Nation = "russia", BaseUnit = "infantry",
            Description = "Lance-grenades : ses obus lents brisent l'infanterie en paquet, mais ratent ce qui bouge et n'atteignent jamais un drone.",
            Cost = new(55, 20, 35), Hp = 55, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(200), Damage = 18, Range = Fix.FromInt(6), AttackCooldownTicks = 50, SightTiles = 8,
            MinRange = Fix.FromInt(2), SplashRadius = Fix.Cents(80), SplashEdgePercent = 30, ShellSpeed = TilesPerSecond(500),
            Bonuses = [new(ArmorClass.Civilian, 50), new(ArmorClass.Vehicle, -60), new(ArmorClass.Siege, -25), new(ArmorClass.Building, -25)],
            TrainTicks = Seconds(20),
        });
        // The Frégate laser's place at the Dock: slower and tougher, same triangle role.
        c.Add(new UnitDef
        {
            Key = ModularFrigateKey, Name = "Frégate modulaire", Nation = "russia", BaseUnit = FrigateKey, Theatre = OrbitTheatre, Age = 2,
            Description = "Frégate de modules de station : plus lente et plus solide, elle tient la ligne autour du Dock.",
            Cost = new(0, 0, 0, AdvancedMaterials: 85, OrbitalMass: 180), Hp = 420, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(240), Radius = Fix.Cents(60), Damage = 17, Range = Fix.FromInt(6), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 50)], TrainTicks = Seconds(34), Pop = 2, SightTiles = 10,
        });
        // The Remorqueur's place at the Chantier stellaire: less reach, much more hull, it stays under the anchors' guns.
        c.Add(new UnitDef
        {
            Key = IcebreakerTugKey, Name = "Brise-glace d'astéroïdes", Nation = "russia", BaseUnit = TugKey, Theatre = SolarTheatre, Age = 3,
            Description = "Remorqueur à étrave de brise-glace : moins de portée, beaucoup plus de coque, il assiège sous le feu des Forges.",
            Cost = new(0, 0, 0, AdvancedMaterials: 130, Helium3: 110, Flux: 90), Hp = 380, Armor = ArmorClass.Siege,
            Speed = TilesPerSecond(180), Radius = Fix.Cents(65), Damage = 44, Range = Fix.FromInt(8), AttackCooldownTicks = 60,
            Bonuses = [new(ArmorClass.Building, 200), new(ArmorClass.Fighter, -25), new(ArmorClass.Drone, -25)], TrainTicks = Seconds(38), Pop = 3, SightTiles = 11,
        });
        // The design adds it beside the Lanceur relativiste; the framework refuses an addition in the galaxy (the bots build
        // a fixed fleet there), so it takes the Brise-coque's place instead and keeps its role: it breaks big hulls, a
        // Sentinelle breaks it. Its slow shells burst over a fleet that stands still and miss one that moves.
        c.Add(new UnitDef
        {
            Key = FragmentationLauncherKey, Name = "Lanceur à fragmentation", Nation = "russia", BaseUnit = HullBreakerKey, Theatre = GalaxyTheatre, Age = 4,
            Description = "Brise-coque à salves de zone : il éclate une ligne de vaisseaux à l'arrêt, mais rate une flotte qui bouge.",
            Cost = new(0, 0, 0, Flux: 70, ExoticMatter: 40), Hp = 110, Armor = ArmorClass.Torpedo,
            Speed = TilesPerSecond(380), Radius = Fix.Cents(50), Damage = 30, Range = Fix.FromInt(7), AttackCooldownTicks = 40,
            MinRange = Fix.FromInt(2), SplashRadius = Fix.Cents(150), SplashEdgePercent = 30, ShellSpeed = TilesPerSecond(500),
            Bonuses = [new(ArmorClass.Ship, 200), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(24), Pop = 2, SightTiles = 10,
        });

        // Optional technology (russia.md, section 4): it turns the rent economy's weakness into an ethical choice. 400
        // Credits rather than the design's 200: at 200 the rent malus vanished in the first minutes (review, finding 3).
        c.Add(new TechDef
        {
            Key = NorthernRouteTechKey, Name = "Route maritime du Nord", Nation = "russia", Tag = EthicsTag.Predatory,
            Description = "La banquise recule : vos cargos passent par le nord. Centres d'affaires +25 %, émissions +15 %, Cohésion -3. Plus personne ne demande pourquoi elle recule.",
            Cost = new(0, 0, 400), ResearchTicks = Seconds(60), Building = "hq",
            Modifiers = [new(Stat.BusinessIncome, 25), new(Stat.Emissions, 15), new(Stat.CohesionTarget, -3)],
        });
    }
}
