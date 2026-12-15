using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// France (docs/design/civilisations/france.md): a dense and clean nuclear grid, a cohesion that holds the home front, and
/// a defence that is hardest near its Centre de gouvernement. Names of real people and countries come from
/// <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string AlpineChasseurKey = "alpine_chasseur";
    public const string AvisoKey = "aviso";
    public const string TokamakFrigateKey = "tokamak_frigate";
    public const string StarFortressKey = "star_fortress";
    public const string NuclearPlantKey = "nuclear_plant";

    private static void DefineFrance(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "france_genius", Name = RealWorldNames.FranceGeniusName, Title = RealWorldNames.FranceGeniusTitle,
            Inspiration = RealWorldNames.FranceGeniusInspiration,
            Description = "Centrales nucléaires et à fusion -25 %, export d'électricité +1,5 Crédit/s. Après 3 lancements, Projet planétaire -20 % et Centres de données +15 % de Calcul. Comités de pilotage : recherche -10 %.",
            // france.md asks for a fusion-source plant as the accelerator and the Fusion compacte as the signature; until those
            // generic rules exist, the fallbacks of its sections 5 and 9: the spaceport, and three launches like the United States.
            HostCost = new(0, 0, 275), Accelerator = GeniusCondition.HasSpaceport,
            Modifiers =
            [
                new(Stat.BuildingCost, -25, Building: NuclearPlantKey), new(Stat.BuildingCost, -25, Building: "fusion"),
                new(Stat.CreditsCentiPerSecond, 150), new(Stat.ResearchSpeed, -10),
            ],
            SignatureLaunches = 3,
            SignatureModifiers = [new(Stat.PlanetaryCost, -20), new(Stat.BuildingOutput, 15, Building: DataCenterKey)],
            // Age 3: the fuel of its Frégates à tokamak.
            Age3Modifiers = [new(Stat.BuildingCost, -20, Building: ScoopStationKey)],
            Age3Description = "Âge 3 : Stations d'écopage -20 %, l'Hélium-3 de ses Frégates à tokamak.",
        });
        c.Add(new NationDef
        {
            Key = "france", Name = RealWorldNames.FranceName, Genius = "france_genius",
            Identity = "L'État stratège : une électricité nucléaire dense et propre, une Cohésion qui tient la maison, une défense dure près du Centre de gouvernement.",
            Description = "Parc nucléaire : centrales nucléaires, à fusion et Étoiles captives +15 % de MW. Modèle social : Cohésion +5. Code du travail : collecte -5 %.",
            // The weakness france.md wanted (predatory choices cost half as much cohesion again) is no rule yet: its fallback.
            Modifiers = [new(Stat.FusionOutput, 15), new(Stat.CohesionTarget, 5), new(Stat.GatherRate, -5)],
            UniqueUnits =
            [
                new(AlpineChasseurKey, "barracks", Replaces: false),
                // Beyond the system the bots train a fixed fleet: a version there takes its common ship's place (GABARIT.md, 11).
                new(AvisoKey, OrbitalDockKey, Replaces: true),
                new(TokamakFrigateKey, StellarYardKey, Replaces: true),
                new(StarFortressKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 60, Harass: 60, Timing: 140, Boom: 140, UniqueSharePercent: 50),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 5, AiAlignmentPercent = 20,
            AiRace = "IA de confiance : alignement de l'IA +20 %, capacité +5 %.",
        });
    }

    private static void AddFranceUnique(GameContent c)
    {
        // Beside the Fantassin: a rifleman of position who outranges it, at the same damage per second. No bonus against the
        // drones (the Fantassin keeps that role), a bonus against the guns that come within its range.
        c.Add(new UnitDef
        {
            Key = AlpineChasseurKey, Name = "Chasseur alpin", Nation = "france", BaseUnit = "infantry",
            Description = "Fantassin de position : tire plus loin et voit plus loin, sans bonus contre les drones.",
            Cost = new(60, 0, 45), Hp = 55, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(240), Damage = 9, Range = Fix.FromInt(6), AttackCooldownTicks = 30, SightTiles = 10,
            Bonuses = [new(ArmorClass.Siege, 125), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)], TrainTicks = Seconds(18),
        });
        // The Frégate laser's place at the Dock: a fast escort that sees far and hunts the Chasseurs, lighter in the line.
        c.Add(new UnitDef
        {
            Key = AvisoKey, Name = "Aviso orbital", Nation = "france", BaseUnit = FrigateKey, Theatre = OrbitTheatre, Age = 2,
            Description = "Frégate légère et rapide : voit loin et chasse les Chasseurs, moins solide en ligne.",
            Cost = new(0, 0, 0, AdvancedMaterials: 70, OrbitalMass: 140), Hp = 270, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(400), Radius = Fix.Cents(55), Damage = 17, Range = Fix.FromInt(7), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 100)], TrainTicks = Seconds(26), Pop = 2, SightTiles = 13,
        });
        // The Frégate à bouclier de glace's place: the same line of battle, fuelled with Helium-3 rather than Flux.
        c.Add(new UnitDef
        {
            Key = TokamakFrigateKey, Name = "Frégate à tokamak", Nation = "france", BaseUnit = StellarFrigateKey, Theatre = SolarTheatre, Age = 3,
            Description = "Frégate de ligne payée en Hélium-3 plutôt qu'en Flux : un peu plus solide, un peu plus lente.",
            Cost = new(0, 0, 0, AdvancedMaterials: 90, Helium3: 110, Flux: 20), Hp = 320,
            Armor = ArmorClass.Ship, Speed = TilesPerSecond(270), Radius = Fix.Cents(60), Damage = 17, Range = Fix.FromInt(5), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 110)], TrainTicks = Seconds(32), Pop = 2, SightTiles = 10,
        });
        // The Vaisseau-monde's place: a slower rampart with a heavy gun that outranges the Brise-coques; same prey, the Sentinelles.
        c.Add(new UnitDef
        {
            Key = StarFortressKey, Name = "Forteresse étoilée", Nation = "france", BaseUnit = WorldShipKey, Theatre = GalaxyTheatre, Age = 4,
            Description = "Vaisseau de ligne en étoile : plus lent, il frappe fort et de plus loin.",
            Cost = new(0, 0, 0, Flux: 220, ExoticMatter: 80), Hp = 950,
            Armor = ArmorClass.Ship, Speed = TilesPerSecond(160), Radius = Fix.Cents(90), Damage = 37, Range = Fix.FromInt(8), AttackCooldownTicks = 40,
            Bonuses = [new(ArmorClass.Fighter, 200)], TrainTicks = Seconds(50), Pop = 4, SightTiles = 11,
        });
        // France's own power plant: dense, clean (a fusion-source plant counts for the Transition path), fuelled with Credits.
        c.Add(new BuildingDef
        {
            Key = NuclearPlantKey, Name = "Centrale nucléaire", Nation = "france", Cost = new(0, 300, 150), Hp = 1000, Size = 3,
            BuildTicks = Seconds(50), EnergyDelta = 70, RequiresBuildings = ["factory"], Source = EnergySource.Fusion, FuelCentiPerSecond = 30,
        });
    }
}
