using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Nigeria (docs/design/civilisations/nigeria.md): numbers and movement, a fast start on cheap workers and a cheaper
/// Market, and a light army that raids rather than holds a line. Names of real people and countries come from
/// <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string MotoRiflemanKey = "moto_rifleman";
    public const string HarmattanFighterKey = "harmattan_fighter";
    public const string MicroSwarmKey = "micro_swarm";
    public const string StarCourierKey = "star_courier";

    private static void DefineNigeria(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "nigeria_genius", Name = RealWorldNames.NigeriaGeniusName, Title = RealWorldNames.NigeriaGeniusTitle,
            Inspiration = RealWorldNames.NigeriaGeniusInspiration,
            Description = "Ciment national : bâtiments -10 %. Raffinerie géante : combustible des Centrales thermiques -30 %. Après 3 lancements, le ciment monte en orbite : +3 Crédits/s, Projet planétaire -10 % et Centres de données +15 % de Calcul. Monopole : Cohésion -4.",
            HostCost = new(0, 0, 250), Accelerator = GeniusCondition.ThreeMines,
            Modifiers = [new(Stat.BuildingCost, -10), new(Stat.FossilFuel, -30), new(Stat.CohesionTarget, -4)],
            SignatureLaunches = 3,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 300), new(Stat.PlanetaryCost, -10), new(Stat.BuildingOutput, 15, Building: DataCenterKey)],
            Age3Modifiers = [new(Stat.BuildingCost, 10, Building: SwarmSegmentKey)],
            Age3Description = "Âge 3 : le ciment ne monte pas jusqu'au Soleil, les Segments d'essaim perdent son rabais (+10 %).",
        });
        c.Add(new NationDef
        {
            Key = "nigeria", Name = RealWorldNames.NigeriaName, Genius = "nigeria_genius",
            Identity = "Le nombre et le mouvement : un démarrage rapide sur des ouvriers bon marché, et une armée légère qui frappe partout à la fois.",
            Description = "Jeunesse active : Ouvriers -20 %. Paiement mobile : commission du Marché 24 % au lieu de 30 %. Pétrole du delta : Centrales thermiques +10 % de MW.",
            // TradeFee: points added to the Market's commission (30 % - 6 = 24 %), read by the market rule of lot C.
            Modifiers = [new(Stat.UnitCost, -20, Unit: WorkerKey), new(Stat.TradeFee, -6), new(Stat.FossilOutput, 10)],
            UniqueUnits =
            [
                new(MotoRiflemanKey, "barracks", Replaces: false),
                new(HarmattanFighterKey, OrbitalDockKey, Replaces: true),
                new(MicroSwarmKey, StellarYardKey, Replaces: true),
                new(StarCourierKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 100, Harass: 140, Timing: 72, Boom: 88, UniqueSharePercent: 45),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 5, AiAlignmentPercent = 5,
            AiRace = "Modèles importés, talents locaux : capacité et alignement de l'IA +5 %.",
        });
    }

    private static void AddNigeriaUnique(GameContent c)
    {
        // Beside the Fantassin: a raider on a motorbike, fast enough to catch workers and to close the artillery's minimum
        // range, a little shorter-ranged, so a Fantassin line still beats it at equal cost.
        c.Add(new UnitDef
        {
            Key = MotoRiflemanKey, Name = "Voltigeur à moto", Nation = "nigeria", BaseUnit = "infantry",
            Description = "Fantassin à moto : rapide, il frappe l'artillerie et les arrières ennemis, mais ne tient pas une ligne.",
            Cost = new(45, 0, 30), Hp = 60, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(340), Damage = 6, Range = Fix.Cents(350), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Air, 50), new(ArmorClass.Civilian, 100), new(ArmorClass.Siege, 50), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)],
            TrainTicks = Seconds(17),
        });
        // In place of the Chasseur orbital: cheaper, faster, sees further, more fragile: a little less value per cost.
        c.Add(new UnitDef
        {
            Key = HarmattanFighterKey, Name = "Intercepteur Harmattan", Nation = "nigeria", BaseUnit = FighterKey, Age = 2, Theatre = OrbitTheatre,
            Description = "Chasseur plus rapide et moins cher, qui voit plus loin : il traque les Cargos et les Torpilleurs.",
            Cost = new(0, 0, 0, AdvancedMaterials: 36, OrbitalMass: 72), Hp = 76, Armor = ArmorClass.Fighter,
            Speed = TilesPerSecond(690), Radius = Fix.Cents(40), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Civilian, 150), new(ArmorClass.Torpedo, 100)], TrainTicks = Seconds(16), SightTiles = 12,
        });
        // In place of the Nuée de drones: no Compute at all, paid in Flux, so the Compute goes to the age 3 research; more
        // fragile, so that the Compute saved is its whole advantage.
        c.Add(new UnitDef
        {
            Key = MicroSwarmKey, Name = "Nuée de microdrones", Nation = "nigeria", BaseUnit = DroneSwarmKey, Age = 3, Theatre = SolarTheatre,
            Description = "Nuée sans Calcul, payée en Flux : un peu plus fragile, elle se remplace vite.",
            Cost = new(0, 0, 0, AdvancedMaterials: 35, Flux: 55), Hp = 85, Armor = ArmorClass.Drone,
            Speed = TilesPerSecond(495), Radius = Fix.Cents(55), Damage = 10, Range = Fix.FromInt(3), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Ship, 150), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(18), Pop = 2, SightTiles = 9,
        });
        // In place of the Sentinelle (an addition is refused in the galaxy, GABARIT.md section 11): it keeps the Sentinelle's
        // bonuses against the Brise-coque and the Lanceur, faster and further-sighted, more fragile, half the exotic matter.
        c.Add(new UnitDef
        {
            Key = StarCourierKey, Name = "Coursière stellaire", Nation = "nigeria", BaseUnit = SentinelKey, Age = 4, Theatre = GalaxyTheatre,
            Description = "Sentinelle légère et rapide, qui voit loin : elle chasse les Réplicateurs et les Sondes.",
            Cost = new(0, 0, 0, Flux: 77, ExoticMatter: 7), Hp = 125, Armor = ArmorClass.Fighter,
            Speed = TilesPerSecond(690), Radius = Fix.Cents(40), Damage = 10, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Torpedo, 50), new(ArmorClass.Siege, 150), new(ArmorClass.Civilian, 150), new(ArmorClass.Building, -50)],
            TrainTicks = Seconds(18), SightTiles = 13,
        });
    }
}
