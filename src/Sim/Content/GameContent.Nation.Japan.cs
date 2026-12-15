using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Japan (docs/design/civilisations/japan.md): robotics and precision, an army that shoots from afar, paid in Materials
/// rather than Food, and buildings that take the disasters the others suffer. Names of real people and countries come from
/// <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string PrecisionAndroidKey = "precision_android";
    public const string PrecisionTorpedoKey = "precision_torpedo";
    public const string AssemblySwarmKey = "assembly_swarm";
    public const string CrewlessSentinelKey = "crewless_sentinel";

    private static void DefineJapan(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "japan_genius", Name = RealWorldNames.JapanGeniusName, Title = RealWorldNames.JapanGeniusTitle,
            Inspiration = RealWorldNames.JapanGeniusInspiration,
            Description = "Chaînes robotisées : unités de combat formées 15 % plus vite, Complexes industriels -5 MW. Après 2 lancements, les contrats de reconstruction : +1,5 Crédit/s, 150 Crédits à chaque catastrophe sur la Terre et Centres de données +10 % de Calcul. Vallée de l'étrange : Cohésion -3.",
            HostCost = new(0, 0, 275),
            Accelerator = GeniusCondition.Buildings, AcceleratorBuilding = "factory", AcceleratorCount = 2,
            Modifiers = [new(Stat.MilitaryProductionSpeed, 15), new(Stat.BuildingEnergy, 5, Building: "factory"), new(Stat.CohesionTarget, -3)],
            SignatureLaunches = 2,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 150), new(Stat.DisasterIncome, 150), new(Stat.BuildingOutput, 10, Building: DataCenterKey)],
            // Not the Nuée d'assemblage (japan.md, section 5): a cheaper swarm that also repairs itself would stack too much.
            Age3Modifiers = [new(Stat.BuildingCost, -20, Building: SolarFoundryKey)],
            Age3Description = "Âge 3 : fonderies automatisées, Fonderies solaires -20 %.",
        });
        c.Add(new NationDef
        {
            Key = "japan", Name = RealWorldNames.JapanName, Genius = "japan_genius",
            Identity = "Robotique et précision : une armée qui tire de loin, payée en Matériaux plutôt qu'en Nourriture, et des bâtiments qui encaissent les catastrophes.",
            Description = "Kaizen et normes parasismiques : Matériaux +5 %, dégâts des catastrophes -20 %. Peu de terres arables : Fermes -10 %.",
            Modifiers = [new(Stat.MaterialsGather, 5), new(Stat.DisasterDamage, -20), new(Stat.FarmYield, -10)],
            UniqueUnits =
            [
                new(PrecisionAndroidKey, "barracks", Replaces: true),
                new(PrecisionTorpedoKey, OrbitalDockKey, Replaces: true),
                new(AssemblySwarmKey, StellarYardKey, Replaces: true),
                // The design adds it beside the Sentinelle; an addition is refused in the galaxy (GABARIT.md, section 11).
                new(CrewlessSentinelKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 60, Harass: 100, Timing: 140, Boom: 100, UniqueSharePercent: 50),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 10, AiAlignmentPercent = 10,
            AiRace = "Robotique et prudence : capacité de l'IA +10 %, alignement +10 %.",
        });
    }

    private static void AddJapanUnique(GameContent c)
    {
        // The Tireur d'élite's place: the same gun, more hit points so that one enemy marksman's shot no longer kills it,
        // paid in Materials and one MW rather than Food, slower to walk and to train.
        c.Add(new UnitDef
        {
            Key = PrecisionAndroidKey, Name = "Androïde de précision", Nation = "japan", BaseUnit = SniperKey,
            Description = "Tireur d'élite robotisé payé en Matériaux et en électricité : il survit à un tir de Tireur d'élite de même niveau, mais reste sans effet contre les véhicules.",
            Cost = new(0, 65, 45), Hp = 60, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(180), Damage = 16, Range = Fix.FromInt(9), AttackCooldownTicks = 35,
            Bonuses = [new(ArmorClass.Infantry, 200), new(ArmorClass.Civilian, 100), new(ArmorClass.Vehicle, -75), new(ArmorClass.Air, -60),
                       new(ArmorClass.Siege, -50), new(ArmorClass.Building, -80)],
            TrainTicks = Seconds(24), EnergyUpkeep = 1, SightTiles = 10,
        });
        // The Torpilleur cinétique's place at the Dock: one tile more reach, still under the defences, a frailer hull.
        c.Add(new UnitDef
        {
            Key = PrecisionTorpedoKey, Name = "Torpilleur de précision", Nation = "japan", BaseUnit = TorpedoKey, Theatre = OrbitTheatre, Age = 2,
            Description = "Torpilleur à rail de visée : il porte une case plus loin et voit plus loin, mais sa coque est plus fragile, il tire moins vite et coûte plus de Calcul.",
            Cost = new(0, 0, 0, Compute: 35, AdvancedMaterials: 60, OrbitalMass: 120), Hp = 180, Armor = ArmorClass.Torpedo,
            Speed = TilesPerSecond(220), Radius = Fix.Cents(55), Damage = 45, Range = Fix.FromInt(9), AttackCooldownTicks = 55,
            Bonuses = [new(ArmorClass.Ship, 75), new(ArmorClass.Building, 75), new(ArmorClass.Fighter, -50)],
            TrainTicks = Seconds(30), Pop = 2, SightTiles = 12,
        });
        // The Nuée de drones' place: a little dearer and slower to train, but it rebuilds itself out of combat (generic
        // regeneration). The design's damage 9 left it outside its triangle's bounds in one fight (1.36 against the Frégate).
        c.Add(new UnitDef
        {
            Key = AssemblySwarmKey, Name = "Nuée d'assemblage", Nation = "japan", BaseUnit = DroneSwarmKey, Theatre = SolarTheatre, Age = 3,
            Description = "Nuée qui se réassemble : un peu plus chère et plus lente à former, elle regagne ses PV après 8 s hors du combat.",
            Cost = new(0, 0, 0, Compute: 40, AdvancedMaterials: 30, Flux: 35), Hp = 100, Armor = ArmorClass.Drone,
            Speed = TilesPerSecond(450), Radius = Fix.Cents(55), Damage = 10, Range = Fix.FromInt(3), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Ship, 150), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(24), Pop = 2, SightTiles = 9,
            RegenPerSecond = 3, RegenDelayTicks = Seconds(8),
        });
        // The Sentinelle's place (the design's addition is refused in the galaxy). The design's population 0 was meant for
        // a screen beside the Sentinelle; as its replacement every Sentinelle would escape the cap, unmeasured: the design's
        // fallback (population 1, the Sentinelle's hit points) until Hugo decides (review, finding 1).
        c.Add(new UnitDef
        {
            Key = CrewlessSentinelKey, Name = "Sentinelle sans équipage", Nation = "japan", BaseUnit = SentinelKey, Theatre = GalaxyTheatre, Age = 4,
            Description = "Sentinelle robotisée : plus rapide et formée plus vite, mais elle coûte plus de Matière exotique.",
            Cost = new(0, 0, 0, Flux: 80, ExoticMatter: 12), Hp = 160, Armor = ArmorClass.Fighter,
            Speed = TilesPerSecond(620), Radius = Fix.Cents(40), Damage = 10, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Torpedo, 50), new(ArmorClass.Siege, 150), new(ArmorClass.Civilian, 50), new(ArmorClass.Building, -50)],
            TrainTicks = Seconds(16), SightTiles = 11,
        });
    }
}
