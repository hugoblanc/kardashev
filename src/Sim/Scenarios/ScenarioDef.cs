using System.Collections.Generic;
using Kardashev.Sim.Content;

namespace Kardashev.Sim.Scenarios;

/// <summary>
/// A named starting point: the state every player gets at tick 0 instead of the bare start
/// (headquarters and a few workers). Lets a tester or an automated check jump straight to a later
/// stage of the match. Part of <see cref="MatchSetup"/>, so every machine builds the same state.
/// </summary>
public sealed record ScenarioDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    /// <summary>Stock at tick 0. A content with bigger starting stocks (--rich) keeps its own.</summary>
    public Cost? Stock { get; init; }
    /// <summary>Completed buildings placed around the headquarters, in this order (one entry per building).</summary>
    public IReadOnlyList<string> Buildings { get; init; } = [];
    /// <summary>Total workers, starting ones included. They are put to work: farms first, then ore, then forest.</summary>
    public int Workers { get; init; }
    /// <summary>How many of the workers left after the farms gather ore (the rest cut wood).</summary>
    public int OreWorkers { get; init; }
    public IReadOnlyList<ArmyGroup> Army { get; init; } = [];
    public IReadOnlyList<string> Techs { get; init; } = [];
    /// <summary>Emergence gauge full: the genius can be hosted right away.</summary>
    public bool GeniusReady { get; init; }
    public bool GeniusHosted { get; init; }
    public int Launches { get; init; }
    /// <summary>The Planetary project is running at the spaceport since tick 0.</summary>
    public bool PlanetaryStarted { get; init; }
    /// <summary>The Planetary project is done and the orbit open to every player, each with its Dock and Cargos.</summary>
    public bool OrbitOpen { get; init; }
    /// <summary>The First Petal is done too and the solar system open to every player, each with its Forge and Essaims.</summary>
    public bool SystemOpen { get; init; }
    /// <summary>The Grand Faisceau is done too and the galaxy open to every player, each with its Citadel and Replicators.</summary>
    public bool GalaxyOpen { get; init; }
    /// <summary>Lowest <see cref="MatchSetup.MaxAge"/> this starting point can be played with.</summary>
    public int MinAge { get; init; } = MatchSetup.FirstAge;
    /// <summary>
    /// Every player gets the common technologies of the ages below this one that are neutral, with no exclusion, no
    /// climate or genius condition (building upgrades included): the virtuous and predatory choices stay the player's.
    /// 0 gives none, 2 those of age 1.
    /// </summary>
    public int NeutralTechsBelowAge { get; init; }
    /// <summary>Army tiers (M8) researched in every line up to this rank, 0 for none.</summary>
    public int ArmyTier { get; init; }
    /// <summary>Completed buildings in the orbit, near the Dock, once it is open (ages 3 and 4: the orbit already developed).</summary>
    public IReadOnlyList<string> OrbitBuildings { get; init; } = [];
    /// <summary>Units in the orbit beside the Dock, by common key (the nation's version takes its place, see <see cref="Buildings"/>).</summary>
    public IReadOnlyList<ArmyGroup> OrbitUnits { get; init; } = [];
    /// <summary>Completed buildings in the solar system: near the Forge, or in the capture disk for a Segment.</summary>
    public IReadOnlyList<string> SolarBuildings { get; init; } = [];
    public IReadOnlyList<ArmyGroup> SolarUnits { get; init; } = [];

    /// <summary>The age a match from this point is played in from tick 0: the last map it opens.</summary>
    public int StartAge => GalaxyOpen ? 4 : SystemOpen ? 3 : OrbitOpen ? 2 : MatchSetup.FirstAge;
}

public readonly record struct ArmyGroup(string Unit, int Count);

/// <summary>The catalogue of starting points. Each stage contains the previous one.</summary>
public static class ScenarioCatalog
{
    public const string Default = "debut";

    public static readonly ScenarioDef Debut = new()
    {
        Key = Default, Name = "Début", Description = "Départ normal : Centre de gouvernement et cinq ouvriers.",
    };

    /// <summary>What a steady player has around minute 8.</summary>
    public static readonly ScenarioDef Eco = new()
    {
        Key = "eco", Name = "Économie", Description = "Vers 8 minutes : 16 ouvriers au travail, fermes, mine, parcs solaires, centre d'affaires.",
        Stock = new(400, 400, 300),
        Buildings = ["housing", "farm", "farm", "mine", "solar", "solar", "business"],
        Workers = 16, OreWorkers = 5,
    };

    public static readonly ScenarioDef Military = Eco with
    {
        Key = "militaire", Name = "Militaire", Description = "Économie montée, Base militaire, Complexe industriel et une petite armée.",
        Stock = new(600, 600, 400),
        Buildings = [.. Eco.Buildings, "housing", "housing", "solar", "barracks", "factory"],
        Workers = 18, OreWorkers = 6,
        Army = [new("infantry", 8), new("tank", 2), new("drone", 2)],
    };

    /// <summary>Enough for three launches, the genius and the Planetary project (Transition path) within minutes.</summary>
    public static readonly ScenarioDef Space = Military with
    {
        Key = "spatial", Name = "Spatial", Description = "Centre spatial, Lanceurs réutilisables, 3 centrales à fusion (425 MW), génie prêt à accueillir, ressources pour les lancements et le Projet planétaire.",
        Stock = new(1000, 3000, 3000),
        Buildings = [.. Military.Buildings, "spaceport", "fusion", "fusion", "fusion"],
        Techs = ["fusion", "reusable_launchers"],
        GeniusReady = true,
    };

    public static readonly ScenarioDef EndOfAge1 = Space with
    {
        Key = "fin-age1", Name = "Fin de l'âge 1", Description = "Génie accueilli, 3 satellites en orbite, Projet planétaire en cours chez chacun (3 minutes).",
        Stock = new(1000, 1000, 1000),
        GeniusHosted = true, Launches = 3, PlanetaryStarted = true,
    };

    /// <summary>
    /// The age 2 start (menu « Âge de départ », --start-age 2) and the start of every age 2 test and capture: a good match
    /// the moment its orbit opens, with no twenty minutes of age 1 before. Calibrated below what bots own at that moment
    /// (--checkpoint-probe 2, rapport-depart-age.md): about 30 workers, two of each military building, a small army, the
    /// neutral technologies of age 1 and the first army tiers. The genius is hosted: the Planetary project requires it.
    /// </summary>
    public static readonly ScenarioDef Orbit = EndOfAge1 with
    {
        Key = "orbite", Name = "Orbite",
        Description = "Âge 2 : Projet planétaire achevé chez chacun, orbite ouverte avec Dock orbital et deux Cargos ; sur Terre, 30 ouvriers, deux bases militaires, une petite armée, les technologies neutres de l'âge 1 et le premier palier d'armée.",
        Stock = new(1000, 2000, 1500),
        Buildings = [.. EndOfAge1.Buildings, "housing", "housing", "housing", "housing", "housing", "farm", "farm", "mine", "mine", "barracks", "factory", "business", GameContent.TowerKey, GameContent.TowerKey],
        Workers = 30, OreWorkers = 8,
        Army = [new("infantry", 12), new("tank", 6), new("drone", 4), new(GameContent.SniperKey, 3), new(GameContent.MedicKey, 3), new(GameContent.AntiAirKey, 3), new("artillery", 1)],
        NeutralTechsBelowAge = 2, ArmyTier = 1,
        PlanetaryStarted = false, OrbitOpen = true, MinAge = 2,
    };

    /// <summary>
    /// The age 3 start and the start of every age 3 test, capture and measure (plan-technique-age3.md, section 4): no forty
    /// minutes of ages 1 and 2 before the system opens. The Petal stands on each L1 slot, done; the orbit is developed
    /// (habitats, a defence platform, cargos and a small fleet) and the Earth has its age 2 industry (--checkpoint-probe 3).
    /// </summary>
    public static readonly ScenarioDef SolarSystem = Orbit with
    {
        Key = "systeme", Name = "Système solaire",
        Description = "Âge 3 : Premier Pétale achevé chez chacun, système solaire ouvert avec Forge stellaire et deux Essaims ; orbite développée (habitats, plateforme de défense, dix Cargos, une petite flotte), industrie de l'âge 2 sur Terre, technologies neutres des âges 1 et 2, deuxième palier d'armée.",
        Buildings = [.. Orbit.Buildings, GameContent.NanofactoryKey, GameContent.NanofactoryKey, GameContent.DataCenterKey, GameContent.LaunchPadKey],
        Workers = 34, OreWorkers = 10,
        Army = [new("infantry", 16), new("tank", 10), new("drone", 5), new(GameContent.SniperKey, 6), new(GameContent.MedicKey, 4), new(GameContent.AntiAirKey, 3), new("artillery", 2)],
        OrbitBuildings = [GameContent.OrbitalHabitatKey, GameContent.OrbitalHabitatKey, GameContent.DefensePlatformKey],
        OrbitUnits = [new(GameContent.CargoKey, 8), new(GameContent.TorpedoKey, 3), new(GameContent.FrigateKey, 1), new(GameContent.FighterKey, 2)],
        NeutralTechsBelowAge = 3, ArmyTier = 2,
        SystemOpen = true, MinAge = 3,
    };

    /// <summary>
    /// The age 4 start and the start of every age 4 test, capture and measure (plan-technique-age4.md, section 4): the Grand
    /// Faisceau stands done in each capture disk and the galaxy is open to all, at tick 0 for everyone (no late arrival,
    /// no catch-up). The system is developed too: twelve Segments, a yard, lances, a fleet (--checkpoint-probe 4).
    /// </summary>
    public static readonly ScenarioDef Galaxy = SolarSystem with
    {
        Key = "galaxie", Name = "Galaxie",
        Description = "Âge 4 : Grand Faisceau achevé chez chacun, bras galactique ouvert avec Citadelle et deux Réplicateurs ; système développé (douze Segments, Chantier stellaire, lances, une petite flotte), orbite et Terre comme à l'âge 3, technologies neutres des âges 1 à 3.",
        SolarBuildings =
        [
            GameContent.StellarYardKey, GameContent.BeamLanceKey, GameContent.BeamLanceKey, GameContent.ComputeSubstrateKey, GameContent.ComputeSubstrateKey,
            GameContent.ScoopStationKey, GameContent.SolarFoundryKey, GameContent.SolarHabitatKey, GameContent.SolarHabitatKey,
            .. System.Linq.Enumerable.Repeat(GameContent.SwarmSegmentKey, 12),
        ],
        SolarUnits = [new(GameContent.ConstructionSwarmKey, 8), new(GameContent.CorvetteKey, 4), new(GameContent.DroneSwarmKey, 4), new(GameContent.StellarFrigateKey, 2), new(GameContent.SolarSailKey, 3), new(GameContent.TugKey, 2)],
        NeutralTechsBelowAge = 4,
        GalaxyOpen = true, MinAge = 4,
    };

    /// <summary>The starting point of each age of the menu's « Âge de départ » and of --start-age: the normal start, then the opening of each later map.</summary>
    public static ScenarioDef ForAge(int age) => age switch
    {
        2 => Orbit,
        3 => SolarSystem,
        4 => Galaxy,
        _ => Debut,
    };

    public static IReadOnlyList<ScenarioDef> All { get; } = [Debut, Eco, Military, Space, EndOfAge1, Orbit, SolarSystem, Galaxy];

    public static ScenarioDef? Find(string key)
    {
        foreach (var s in All) if (s.Key == key) return s;
        return null;
    }

    public static ScenarioDef Get(string key) =>
        Find(key) ?? throw new System.ArgumentException($"Unknown scenario \"{key}\" (expected one of: {Keys}).");

    public static string Keys => string.Join(", ", KeyList());

    private static IEnumerable<string> KeyList()
    {
        foreach (var s in All) yield return s.Key;
    }
}
