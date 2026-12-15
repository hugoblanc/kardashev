using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// China (docs/design/civilisations/chine.md): fast building sites and batteries, an infantry that draws on the grid to hold
/// against vehicles. Names of real people and countries come from <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string ExosoldierKey = "exosoldier";

    private static void DefineChina(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "china_genius", Name = RealWorldNames.ChinaGeniusName, Title = RealWorldNames.ChinaGeniusTitle,
            Inspiration = RealWorldNames.ChinaGeniusInspiration,
            Description = "Batteries de réseau : Parcs solaires +25 % de MW et -15 % de coût, véhicules -30 % de consommation. Dès l'orbite ouverte (âge 2), ses batteries s'exportent : +1 Crédit/s.",
            HostCost = new(0, 0, 250), Accelerator = GeniusCondition.ThreeRenewableParks,
            Modifiers = [new(Stat.RenewableOutput, 25), new(Stat.RenewableCost, -15), new(Stat.VehicleUpkeep, -30)],
            // The age 2 counterpart of the American Constellation (+3 Credits/s): from the orbit on, Credits buy Advanced
            // materials (Nanofabrique), so without it the United States dominate age 2. Measurements: critique-gameplay-age2.md.
            // +1 since 14/12/2026 (chine.md): at +2 it also won the race to the stars of age 4.
            SignatureAge = 2,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 100)],
            // Age 3 (design-age3-stellaire.md, section 8): mass energy storage.
            Age3Modifiers = [new(Stat.BuildingCost, -8, Building: SwarmSegmentKey)],
            Age3Description = "Âge 3 : stockage d'énergie en masse, Segments d'essaim -8 %.",
        });
        c.Add(new NationDef
        {
            Key = "china", Name = RealWorldNames.ChinaName, Genius = "china_genius",
            Identity = "Bâtisseur électrique : chantiers rapides, énergie abondante, et une infanterie lourde qui tient tête aux blindés.",
            Description = "Planification : construction +10 % plus rapide.",
            Modifiers = [new(Stat.BuildSpeed, 10)], ExtraStartingWorkers = 0,
            UniqueUnits = [new(ExosoldierKey, "barracks", Replaces: false)],
            Ai = new NationAi(Rush: 90, Harass: 80, Timing: 100, Boom: 130, UniqueSharePercent: 40),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 15, AiAlignmentPercent = 0,
            AiRace = "Puissance de calcul planifiée : capacité de l'IA +15 %.",
        });
    }

    private static void AddChinaUnique(GameContent c)
    {
        // Beside the Fantassin at the Base militaire: an infantryman in a powered exoskeleton, slow and dear, that hits
        // vehicles hard and draws 1 MW from the grid. Infantry armour: tanks, marksmen and guns still beat it.
        c.Add(new UnitDef
        {
            Key = ExosoldierKey, Name = "Exosoldat", Nation = "china", BaseUnit = "infantry",
            Description = "Fantassin en exosquelette : lent, il perce les blindés et consomme 1 MW.",
            Cost = new(50, 30, 30), Hp = 120, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(180), Radius = Fix.Cents(35), Damage = 9, Range = Fix.Cents(350), AttackCooldownTicks = 24,
            Bonuses = [new(ArmorClass.Vehicle, 250), new(ArmorClass.Air, 50), new(ArmorClass.Building, -25)],
            TrainTicks = Seconds(22), EnergyUpkeep = 1,
        });
    }
}
