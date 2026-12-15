using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// India (docs/design/civilisations/india.md): numbers and endurance, an economy that grows on cheap workers, a numerous
/// and light army, fleets that are repaired rather than replaced. Names of real people and countries come from
/// <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string TerritorialKey = "territorial";
    public const string SoftwareTorpedoKey = "software_torpedo";
    public const string RepairTenderKey = "repair_tender";
    public const string SeriesSentinelKey = "series_sentinel";

    private static void DefineIndia(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "india_genius", Name = RealWorldNames.IndiaGeniusName, Title = RealWorldNames.IndiaGeniusTitle,
            Inspiration = RealWorldNames.IndiaGeniusInspiration,
            Description = "Données à prix cassé : Cohésion +5, +1 Crédit/s. Tout passe par le groupe : Quartiers résidentiels +10 %. À 30 ouvriers, cent millions d'abonnés : +1,5 Crédit/s, mais le monopole inquiète, Cohésion -5.",
            // "A mass market": the gauge runs faster with 20 living workers on the Earth, within reach of the bots from the Easy
            // level (their workers stop at 24 to 40); the signature at 30, which the Hard and Extreme bots reach.
            HostCost = new(0, 0, 250), Accelerator = GeniusCondition.Workers, AcceleratorCount = 20,
            // The flaw hits where the nation is weak: its light army takes more places, and the group builds the housing.
            Modifiers = [new(Stat.CohesionTarget, 5), new(Stat.CreditsCentiPerSecond, 100), new(Stat.BuildingCost, 10, Building: "housing")],
            SignatureWorkers = 30,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 150), new(Stat.CohesionTarget, -5)],
            Age3Modifiers = [new(Stat.BuildingCost, -25, Building: SolarHabitatKey)],
            Age3Description = "Âge 3 : le groupe loge ses abonnés en orbite, Anneaux d'habitat -25 %.",
        });
        c.Add(new NationDef
        {
            Key = "india", Name = RealWorldNames.IndiaName, Genius = "india_genius",
            Identity = "Le nombre et la durée : une économie qui grossit vite, une armée nombreuse et bon marché, des flottes qu'on répare au lieu de les remplacer.",
            Description = "Formation de masse : Ouvriers -20 %. Parcs informatiques : Centres de données +15 % de Calcul.",
            Modifiers = [new(Stat.UnitCost, -20, Unit: WorkerKey), new(Stat.BuildingOutput, 15, Building: DataCenterKey)],
            ExtraStartingWorkers = 0,
            UniqueUnits =
            [
                new(TerritorialKey, "barracks", Replaces: true),
                new(SoftwareTorpedoKey, OrbitalDockKey, Replaces: true),
                // The system's bots train a weaponless repairer of their yard beside the line (SolarModule.Roles.cs).
                new(RepairTenderKey, StellarYardKey, Replaces: false),
                new(SeriesSentinelKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 120, Harass: 80, Timing: 80, Boom: 120, UniqueSharePercent: 50),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 5, AiAlignmentPercent = 10,
            AiRace = "Ingénieurs du numérique : capacité de l'IA +5 %, alignement +10 %.",
        });
    }

    private static void AddIndiaUnique(GameContent c)
    {
        // The Fantassin's place: lighter and cheaper, more bodies for the same price. A tank shell or a sniper's shot
        // kills one at a time, where a Fantassin takes two.
        c.Add(new UnitDef
        {
            Key = TerritorialKey, Name = "Recrue territoriale", Nation = "india", BaseUnit = "infantry",
            Description = "Infanterie de masse : moins chère et plus vite formée que le Fantassin, mais un obus de Blindé ou une balle de Tireur d'élite la met à terre bien plus vite.",
            Cost = new(35, 0, 10), Hp = 35, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(220), Damage = 4, Range = Fix.FromInt(4), AttackCooldownTicks = 18,
            Bonuses = [new(ArmorClass.Air, 100), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)], TrainTicks = Seconds(11),
        });
        // The Torpilleur cinétique's place at the Dock: one tile more reach, fewer hit points, paid in Compute rather than matter.
        c.Add(new UnitDef
        {
            Key = SoftwareTorpedoKey, Name = "Torpilleur à guidage logiciel", Nation = "india", BaseUnit = TorpedoKey, Theatre = OrbitTheatre, Age = 2,
            Description = "Torpilleur payé en Calcul plutôt qu'en matière : une case de portée en plus, une coque plus mince.",
            Cost = new(0, 0, 0, Compute: 50, AdvancedMaterials: 45, OrbitalMass: 90), Hp = 170, Armor = ArmorClass.Torpedo,
            Speed = TilesPerSecond(220), Radius = Fix.Cents(55), Damage = 45, Range = Fix.FromInt(9), AttackCooldownTicks = 50,
            Bonuses = [new(ArmorClass.Ship, 75), new(ArmorClass.Building, 75), new(ArmorClass.Fighter, -50)],
            TrainTicks = Seconds(28), Pop = 2, SightTiles = 12,
        });
        // Beside the yard's warships: the system's only repairer, a weaponless medic of the line. The light hull of its
        // family (the Corvette), so the Frégates' close defence burns it; it mends the heavy hulls only (line, siege,
        // swarms), never a light one, so two tenders never keep each other alive.
        c.Add(new UnitDef
        {
            Key = RepairTenderKey, Name = "Vaisseau-atelier", Nation = "india", BaseUnit = CorvetteKey, Theatre = SolarTheatre, Age = 3,
            Description = "Sans arme : répare de 8 PV par seconde le gros vaisseau allié le plus abîmé à 4 cases (Frégate, Remorqueur, Nuée). Les Frégates le brûlent.",
            Cost = new(0, 0, 0, Compute: 20, AdvancedMaterials: 60, Flux: 90), Hp = 150, Armor = ArmorClass.Fighter,
            Speed = TilesPerSecond(400), Radius = Fix.Cents(45), Damage = 0,
            RepairPerSecond = 8, RepairRange = Fix.FromInt(4), HealArmor = [ArmorClass.Ship, ArmorClass.Siege, ArmorClass.Drone],
            TrainTicks = Seconds(25), Pop = 2, SightTiles = 10,
        });
        // The Sentinelle's place at the Chantier galactique: a mass-produced hull that halves the Exotic matter of the light line.
        c.Add(new UnitDef
        {
            Key = SeriesSentinelKey, Name = "Sentinelle de série", Nation = "india", BaseUnit = SentinelKey, Theatre = GalaxyTheatre, Age = 4,
            Description = "Sentinelle sortie d'une chaîne : moins solide, deux fois moins de Matière exotique, formée plus vite.",
            Cost = new(0, 0, 0, Flux: 60, ExoticMatter: 5), Hp = 100, Armor = ArmorClass.Fighter,
            Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Torpedo, 50), new(ArmorClass.Siege, 150), new(ArmorClass.Civilian, 50), new(ArmorClass.Building, -50)],
            TrainTicks = Seconds(13), SightTiles = 11,
        });
    }
}
