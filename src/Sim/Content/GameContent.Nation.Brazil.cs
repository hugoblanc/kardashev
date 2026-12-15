using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Brazil (docs/design/civilisations/brazil.md): an agro-power that feeds a numerous, mobile infantry hiding in the forests,
/// with a choice of its own on the map, the forest kept standing for its genius or cleared for the Front pionnier. Names of
/// real people and countries come from <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string JungleFighterKey = "jungle_fighter";
    public const string EquatorialFighterKey = "equatorial_fighter";
    public const string SymbioticSwarmKey = "symbiotic_swarm";
    public const string ForestShipKey = "forest_ship";
    public const string PioneerFrontTechKey = "pioneer_front";

    private static void DefineBrazil(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "brazil_genius", Name = RealWorldNames.BrazilGeniusName, Title = RealWorldNames.BrazilGeniusTitle,
            Inspiration = RealWorldNames.BrazilGeniusInspiration,
            Description = "Bioéconomie : +1 Crédit/s, Cohésion +5, pertes agricoles climatiques divisées par deux. Dès l'orbite ouverte (âge 2), le Sommet de la forêt debout : +1 Crédit/s, et les émissions de tous -5 % (déclaration non contraignante), mais ses engagements divisent : Cohésion -2.",
            HostCost = new(0, 0, 250),
            // Doubled while 60 % of the trees that stood within 16 tiles of the Centre de gouvernement still stand.
            Accelerator = GeniusCondition.ForestStanding, AcceleratorCount = 60, AcceleratorRadiusTiles = 16,
            Modifiers = [new(Stat.CreditsCentiPerSecond, 100), new(Stat.CohesionTarget, 5), new(Stat.ClimateFarmResilience, 50)],
            SignatureAge = 2,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 100), new(Stat.AllEmissions, -5), new(Stat.CohesionTarget, -2)],
            Age3Modifiers = [new(Stat.BuildingCost, -20, Building: SolarHabitatKey)],
            Age3Description = "Âge 3 : biosphères embarquées, Anneaux d'habitat -20 %.",
        });
        c.Add(new NationDef
        {
            Key = "brazil", Name = RealWorldNames.BrazilName, Genius = "brazil_genius",
            Identity = "Agro-puissance : des fermes qui nourrissent une infanterie nombreuse et mobile, cachée dans les forêts, et un choix entre la forêt debout et la forêt rasée.",
            Description = "Agro-puissance : Fermes +10 %. Bioéthanol : centrales thermiques -20 % de combustible et -10 % d'émissions. Matières premières : Centres d'affaires -10 %.",
            Modifiers = [new(Stat.FarmYield, 10), new(Stat.FossilFuel, -20), new(Stat.Emissions, -10, Building: "thermal"), new(Stat.BusinessIncome, -10)],
            UniqueUnits =
            [
                new(JungleFighterKey, "barracks", Replaces: true),
                new(EquatorialFighterKey, OrbitalDockKey, Replaces: true),
                new(SymbioticSwarmKey, StellarYardKey, Replaces: true),
                new(ForestShipKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 60, Harass: 140, Timing: 80, Boom: 120),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 0, AiAlignmentPercent = 15,
            AiRace = "Régulation et débat public : alignement de l'IA +15 %.",
        });
    }

    private static void AddBrazilUnique(GameContent c)
    {
        // The Fantassin's place: the same gun, a little tougher and faster, paid in food rather than Credits, and hidden near
        // the trees while it stands still (the generic camouflage, Simulation.Camouflage.cs).
        c.Add(new UnitDef
        {
            Key = JungleFighterKey, Name = "Combattant de selva", Nation = "brazil", BaseUnit = "infantry",
            Description = "Fantassin de jungle : un peu plus solide et plus rapide, payé en nourriture ; immobile près des arbres, l'ennemi ne le voit qu'à 4 cases.",
            Cost = new(55, 0, 15), Hp = 63, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(242), Damage = 6, Range = Fix.FromInt(4), AttackCooldownTicks = 20, SightTiles = 9,
            Bonuses = [new(ArmorClass.Air, 100), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)], TrainTicks = Seconds(15),
            CamouflageForestTiles = 2, CamouflageSpotTiles = 4, CamouflageRevealTicks = Seconds(3),
        });
        // The Chasseur orbital's place: launched from the equator, less mass to lift, a little less armour. The design's
        // -25 % of Orbital mass made it about 1.3 times a Chasseur at equal cost (more ships, squared): -12.5 % instead.
        c.Add(new UnitDef
        {
            Key = EquatorialFighterKey, Name = "Chasseur équatorial", Nation = "brazil", BaseUnit = FighterKey, Theatre = OrbitTheatre, Age = 2,
            Description = "Chasseur lancé depuis l'équateur : moins de Masse orbitale et plus vite formé, un peu moins de blindage.",
            Cost = new(0, 0, 0, AdvancedMaterials: 40, OrbitalMass: 70), Hp = 81, Armor = ArmorClass.Fighter,
            Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Civilian, 100), new(ArmorClass.Torpedo, 100)], TrainTicks = Seconds(16), SightTiles = 10,
        });
        // The Nuée de drones' place: less Compute, more Flux, slower, and it heals itself once out of the fire.
        c.Add(new UnitDef
        {
            Key = SymbioticSwarmKey, Name = "Nuée symbiotique", Nation = "brazil", BaseUnit = DroneSwarmKey, Theatre = SolarTheatre, Age = 3,
            Description = "Nuée de drones biosynthétiques : moins de Calcul, plus de Flux, plus lente ; elle se répare seule 4 s après le dernier coup reçu.",
            Cost = new(0, 0, 0, Compute: 30, AdvancedMaterials: 30, Flux: 40), Hp = 100,
            Armor = ArmorClass.Drone, Speed = TilesPerSecond(405), Radius = Fix.Cents(55), Damage = 10, Range = Fix.FromInt(3), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Ship, 150), new(ArmorClass.Fighter, -50)], TrainTicks = Seconds(22), Pop = 2, SightTiles = 9,
            RegenPerSecond = 2, RegenDelayTicks = Seconds(4),
        });
        // The Vaisseau-monde's place: less exotic matter, more Flux and time, a little more hull that its forest mends.
        c.Add(new UnitDef
        {
            Key = ForestShipKey, Name = "Vaisseau-forêt", Nation = "brazil", BaseUnit = WorldShipKey, Theatre = GalaxyTheatre, Age = 4,
            Description = "Vaisseau-monde qui porte une forêt sous ses dômes : moins de matière exotique, plus long à bâtir ; il répare sa coque 6 s après le dernier coup reçu.",
            Cost = new(0, 0, 0, Flux: 240, ExoticMatter: 64), Hp = 935,
            Armor = ArmorClass.Ship, Speed = TilesPerSecond(200), Radius = Fix.Cents(90), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Fighter, 200)], TrainTicks = Seconds(52), Pop = 4, SightTiles = 11,
            RegenPerSecond = 3, RegenDelayTicks = Seconds(6),
        });

        // Brazil's own dilemma (brazil.md, section 4): materials now, or the genius later. The design wanted the genius to
        // resign; its fallback is taken, the two exclude each other (TechDef.ExcludesGenius).
        c.Add(new TechDef
        {
            Key = PioneerFrontTechKey, Name = "Front pionnier", Nation = "brazil", Tag = EthicsTag.Predatory, ExcludesGenius = true,
            Description = $"Ouvre la forêt aux exploitants : matériaux récoltés +20 %, fermes +10 %, émissions +15 %, Cohésion -5. {RealWorldNames.BrazilGeniusName} refuse alors de venir : le Projet planétaire ne demande plus que la jauge d'émergence pleine. Le communiqué parle de développement durable.",
            Cost = new(0, 0, 150), ResearchTicks = Seconds(30), Building = "hq",
            Modifiers = [new(Stat.MaterialsGather, 20), new(Stat.FarmYield, 10), new(Stat.Emissions, 15), new(Stat.CohesionTarget, -5)],
        });
    }
}
