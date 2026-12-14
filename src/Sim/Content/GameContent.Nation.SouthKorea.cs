using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// South Korea (docs/design/civilisations/south_korea.md): heavy industry on the assembly line, an army and a fleet that
/// come out faster than the others', then a Compute economy that pays for the wars of ages 2 and 3. Names of real people
/// and countries come from <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string ConnectedInfantryKey = "connected_infantry";
    public const string SpHowitzerKey = "sp_howitzer";
    public const string SeriesFrigateKey = "series_frigate";
    public const string SyncedSwarmKey = "synced_swarm";
    public const string YardShipKey = "yard_ship";
    public const string RegulatoryEasingTechKey = "regulatory_easing";

    private static void DefineSouthKorea(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "south_korea_genius", Name = RealWorldNames.SouthKoreaGeniusName, Title = RealWorldNames.SouthKoreaGeniusTitle,
            Inspiration = RealWorldNames.SouthKoreaGeniusInspiration,
            Description = "Vous avez essayé ? Unités du Complexe industriel -15 %, Complexes industriels -25 %. Ego : Cohésion -5. Dès l'orbite ouverte (âge 2), son carnet de commandes de navires rapporte +2,5 Crédits/s. Pour financer son premier chantier naval, il a montré un billet de banque à ses prêteurs, avant d'avoir le chantier.",
            HostCost = new(0, 0, 275),
            Accelerator = GeniusCondition.Buildings, AcceleratorBuilding = "factory", AcceleratorCount = 2,
            // One price cut on everything the Complexe industriel trains (their versions follow, VersionsOf).
            Modifiers =
            [
                new(Stat.UnitCost, -15, Unit: "tank"), new(Stat.UnitCost, -15, Unit: "drone"), new(Stat.UnitCost, -15, Unit: "artillery"),
                new(Stat.UnitCost, -15, Unit: ReconKey), new(Stat.UnitCost, -15, Unit: AntiAirKey),
                new(Stat.UnitCost, -15, Unit: AutonomousSwarmKey), new(Stat.UnitCost, -15, Unit: CombatRobotKey),
                new(Stat.BuildingCost, -25, Building: "factory"), new(Stat.CohesionTarget, -5),
            ],
            SignatureAge = 2,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 250)],
            Age3Modifiers = [new(Stat.BuildingCost, -20, Building: StellarYardKey)],
            Age3Description = "Âge 3 : chantiers navals stellaires, Chantier stellaire -20 %.",
        });
        c.Add(new NationDef
        {
            Key = "south_korea", Name = RealWorldNames.SouthKoreaName, Genius = "south_korea_genius",
            Identity = "Chantiers à la chaîne : des usines moins chères, une armée qui sort plus vite, une flotte de série.",
            Description = "Croissance comprimée : unités militaires formées 10 % plus vite ; Centres de données +15 % de Calcul ; dépend des importations alimentaires : Fermes -10 %.",
            Modifiers = [new(Stat.MilitaryProductionSpeed, 10), new(Stat.BuildingOutput, 15, Building: DataCenterKey), new(Stat.FarmYield, -10)],
            UniqueUnits =
            [
                new(ConnectedInfantryKey, "barracks", Replaces: true),
                new(SpHowitzerKey, "factory", Replaces: true),
                new(SeriesFrigateKey, OrbitalDockKey, Replaces: true),
                new(SyncedSwarmKey, StellarYardKey, Replaces: true),
                new(YardShipKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 88, Harass: 72, Timing: 148, Boom: 92),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 10, AiAlignmentPercent = 5,
            AiRace = "Mémoires et puces : capacité de l'IA +10 %, alignement +5 %.",
        });
    }

    private static void AddSouthKoreaUnique(GameContent c)
    {
        // The Fantassin's place: one tile more of range and three of sight, more fragile and dearer. Same bonuses, so the
        // same counters (Tireur d'élite, Blindé, Artillerie).
        c.Add(new UnitDef
        {
            Key = ConnectedInfantryKey, Name = "Fantassin connecté", Nation = "south_korea", BaseUnit = "infantry",
            Description = "Fantassin relié au réseau : voit et tire plus loin, mais plus fragile et plus cher.",
            Cost = new(55, 0, 25), Hp = 57, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(220), Damage = 6, Range = Fix.FromInt(5), AttackCooldownTicks = 20, SightTiles = 10,
            Bonuses = [new(ArmorClass.Air, 100), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)], TrainTicks = Seconds(17),
        });
        // The Artillerie's place: a lighter shell from a shorter range, on tracks as fast as a Blindé, so it shoots and moves.
        c.Add(new UnitDef
        {
            Key = SpHowitzerKey, Name = "Obusier automoteur", Nation = "south_korea", BaseUnit = "artillery",
            Description = "Artillerie sur chenilles : des obus un peu moins lourds, mais elle se replace aussi vite qu'un Blindé.",
            Cost = new(55, 105, 80), Hp = 120, Armor = ArmorClass.Siege,
            Speed = TilesPerSecond(170), Radius = Fix.Cents(55), Damage = 28, Range = Fix.FromInt(10), AttackCooldownTicks = 70,
            Bonuses = [new(ArmorClass.Building, 300)], TrainTicks = Seconds(33), Pop = 2, SightTiles = 9, EnergyUpkeep = 1,
            MinRange = Fix.FromInt(3), SplashRadius = Fix.Cents(100), SplashEdgePercent = 25, ShellSpeed = TilesPerSecond(600),
        });
        // The Frégate laser's place at the Dock: a little lighter and cheaper, a quarter faster to build. At -5 % of cost it
        // keeps about the Frégate laser's value per cost (review, finding 3): its edge is the yard's output, not the ship.
        c.Add(new UnitDef
        {
            Key = SeriesFrigateKey, Name = "Frégate de série", Nation = "south_korea", BaseUnit = FrigateKey, Theatre = OrbitTheatre, Age = 2,
            Description = "Frégate sortie à la chaîne : un peu moins solide, moins chère, et beaucoup plus vite construite.",
            Cost = new(0, 0, 0, AdvancedMaterials: 76, OrbitalMass: 152), Hp = 290, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(300), Radius = Fix.Cents(60), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 50)], TrainTicks = Seconds(23), Pop = 2, SightTiles = 10,
        });
        // The Nuée de drones' place: paid in Compute rather than in Advanced materials, tougher and faster.
        c.Add(new UnitDef
        {
            Key = SyncedSwarmKey, Name = "Nuée synchronisée", Nation = "south_korea", BaseUnit = DroneSwarmKey, Theatre = SolarTheatre, Age = 3,
            Description = "Nuée pilotée par le Calcul plutôt que par la matière : plus résistante et plus rapide.",
            Cost = new(0, 0, 0, Compute: 60, AdvancedMaterials: 15, Flux: 30), Hp = 115, Armor = ArmorClass.Drone,
            Speed = TilesPerSecond(495), Radius = Fix.Cents(55), Damage = 10, Range = Fix.FromInt(3), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Ship, 150), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(22), Pop = 2, SightTiles = 9,
        });
        // The Vaisseau-monde's place: a little less fire, and it repairs the most damaged ship around while it shoots
        // (generic repair rule, Simulation.Recovery.cs). 18 x 3 still kills a Sentinelle in three shots.
        c.Add(new UnitDef
        {
            Key = YardShipKey, Name = "Vaisseau-chantier", Nation = "south_korea", BaseUnit = WorldShipKey, Theatre = GalaxyTheatre, Age = 4,
            Description = "Vaisseau-monde ouvert comme une cale sèche : il tire un peu moins et répare le vaisseau allié le plus abîmé autour de lui.",
            Cost = new(0, 0, 0, Flux: 220, ExoticMatter: 88), Hp = 850, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(200), Radius = Fix.Cents(90), Damage = 18, Range = Fix.FromInt(6), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Fighter, 200)], TrainTicks = Seconds(50), Pop = 4, SightTiles = 11,
            RepairPerSecond = 6, RepairRange = Fix.FromInt(5), HealArmor = [ArmorClass.Ship],
        });

        // Optional technology (south_korea.md, section 4): a predatory road to Credits, for a nation pushed to the Market by
        // its farms. The design's "Grâce pour l'économie" spoke of convicted leaders pardoned; beside a genius under his real
        // name it could read as a judicial fact about him, so it takes the design's softened name and aims at an institution.
        c.Add(new TechDef
        {
            Key = RegulatoryEasingTechKey, Name = "Assouplissement réglementaire", Nation = "south_korea", Tag = EthicsTag.Predatory,
            Description = "Les règles qui gênaient les grands conglomérats sont assouplies au nom de la croissance : Centres d'affaires +20 %, Cohésion -6.",
            Cost = new(0, 0, 200), ResearchTicks = Seconds(30), Building = "hq",
            Modifiers = [new(Stat.BusinessIncome, 20), new(Stat.CohesionTarget, -6)],
        });
    }
}
