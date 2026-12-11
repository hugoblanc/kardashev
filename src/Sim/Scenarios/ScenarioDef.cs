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

    /// <summary>The start of every age 2 test and capture: no twenty minutes of age 1 before the orbit opens.</summary>
    public static readonly ScenarioDef Orbit = EndOfAge1 with
    {
        Key = "orbite", Name = "Orbite", Description = "Projet planétaire achevé chez chacun : orbite ouverte, Dock orbital et deux Cargos. Âge maximal 2 au moins.",
        Stock = new(1000, 2000, 1500),
        PlanetaryStarted = false, OrbitOpen = true, MinAge = 2,
    };

    /// <summary>
    /// The start of every age 3 test, capture and measure (plan-technique-age3.md, section 4): no forty minutes of
    /// ages 1 and 2 before the system opens. The Petal stands on each L1 slot, done.
    /// </summary>
    public static readonly ScenarioDef SolarSystem = Orbit with
    {
        Key = "systeme", Name = "Système solaire",
        Description = "Premier Pétale achevé chez chacun : système solaire ouvert, Forge stellaire et deux Essaims de construction. Âge maximal 3.",
        SystemOpen = true, MinAge = 3,
    };

    /// <summary>
    /// The start of every age 4 test, capture and measure (plan-technique-age4.md, section 4): the Grand Faisceau stands
    /// done in each capture disk and the galaxy is open to all, at tick 0 for everyone (no late arrival, no catch-up).
    /// </summary>
    public static readonly ScenarioDef Galaxy = SolarSystem with
    {
        Key = "galaxie", Name = "Galaxie",
        Description = "Grand Faisceau achevé chez chacun : bras galactique ouvert, Citadelle et deux Réplicateurs. Âge maximal 4.",
        GalaxyOpen = true, MinAge = 4,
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
