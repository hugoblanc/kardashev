using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The United States (docs/design/civilisations/usa.md): research and the private space race, an army of fewer, dearer and
/// tougher soldiers. Names of real people and countries come from <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string MarineKey = "marine";

    private static void DefineUsa(GameContent c)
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
            // Age 3 (design-age3-stellaire.md, section 8): cheap launchers.
            Age3Modifiers = [new(Stat.UnitCost, -25, Unit: ReturnShuttleKey), new(Stat.UnitCost, -25, Unit: SolarSailKey)],
            Age3Description = "Âge 3 : lanceurs à bas prix, Voiles photoniques et Navettes de retour -25 %.",
        });
        c.Add(new NationDef
        {
            Key = "usa", Name = RealWorldNames.UsaName, Genius = "usa_genius",
            Identity = "Puissance de feu et course à l'espace : peu de soldats, chers et solides, et la recherche la plus rapide.",
            Description = "Innovation privée : recherche +10 %.",
            Modifiers = [new(Stat.ResearchSpeed, 10)],
            UniqueUnits = [new(MarineKey, "barracks", Replaces: true)],
            Ai = new NationAi(Rush: 80, Harass: 100, Timing: 130, Boom: 90),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 20, AiAlignmentPercent = 0,
            AiRace = "Laboratoires d'IA de pointe : capacité de l'IA +20 %.",
        });
    }

    private static void AddUsaUnique(GameContent c)
    {
        // The Fantassin's place at the Base militaire: a third dearer, a third tougher, slower to train. Same bonuses, so the
        // same counters, and every infantry upgrade (BaseUnit).
        c.Add(new UnitDef
        {
            Key = MarineKey, Name = "Marine", Nation = "usa", BaseUnit = "infantry",
            Description = "Fantassin d'élite : plus cher et plus long à former, mais plus solide et mieux armé.",
            Cost = new(65, 0, 35), Hp = 80, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(220), Damage = 7, Range = Fix.FromInt(4), AttackCooldownTicks = 20, SightTiles = 8,
            Bonuses = [new(ArmorClass.Air, 100), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)], TrainTicks = Seconds(18),
        });
    }
}
