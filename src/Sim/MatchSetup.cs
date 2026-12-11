using System;
using System.Collections.Generic;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Sim;

/// <param name="GatherBonusPercent">
/// Extra gathering speed of this seat, in percent (0 to <see cref="MaxGatherBonusPercent"/>). Only the Extreme AI gets one,
/// and the menu says so: it is the one advantage a level may have, never sight (Hugo, 2026-12-11).
/// </param>
public sealed record PlayerSetup(string Nation, int Team, int GatherBonusPercent = 0)
{
    public const int MaxGatherBonusPercent = 100;
}

/// <summary>What fills the land between the bases. Starts and their resources are the same on every type.</summary>
public enum MapType : byte
{
    /// <summary>Open land with scattered lakes and rocky outcrops.</summary>
    Continent,
    /// <summary>A central lake and many smaller ones: longer walks, water to go around.</summary>
    Lakes,
    /// <summary>Alpine relief: ridges with cliffs between neighbouring bases, crossed by one pass each, a high massif in the middle.</summary>
    Highlands,
    /// <summary>Dunes, mesas with one ramp each (high ground and metal on top), oases of palms, and sandstorms that blind.</summary>
    Desert,
    /// <summary>Snowy hills and lakes that freeze in winter: the frozen lakes open shorter ways until the thaw.</summary>
    Tundra,
    /// <summary>Dense forest on hills, cut into sectors by rivers that are only crossed at their fords.</summary>
    Jungle,
    /// <summary>Open grassland with water holes and sparse acacias around a high rocky outcrop holding the richest metal.</summary>
    Savanna,
    /// <summary>One island per base, joined to its neighbours and to a central island by sandbars waded at a walk.</summary>
    Archipelago,
    /// <summary>Every climate on one continent, the same around each seat: desert, jungle, tundra with freezing lakes, rivers with fords.</summary>
    Pangaea,
}

/// <summary>Starting stock of food, materials and credits, relative to the content's default.</summary>
public enum ResourceLevel : byte { Low, Standard, High }

/// <summary>Everything needed to start the same match on every machine.</summary>
public sealed record MatchSetup
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 8;
    /// <summary>Age of the first map (contemporary Earth).</summary>
    public const int FirstAge = 1;
    /// <summary>
    /// Highest <see cref="MaxAge"/> a match accepts. 4 since lot 1 of plan-technique-age4.md, so that the lots of age 4
    /// create real matches of age 4; until the galaxy's map exists (lot 3), such a match holds the maps of the content
    /// up to age 3 and plays exactly as an age 3 one. The menu offers less while an age is unfinished (the client's
    /// ClientMaxAge, 3 until lot 10); the headless runs and the tests use them all.
    /// </summary>
    public const int MaxSupportedAge = 4;

    public ulong Seed { get; init; } = 1;
    public int MapSize { get; init; } = MapSizes.Small;
    public MapType MapType { get; init; } = MapType.Continent;
    public ResourceLevel StartingResources { get; init; } = ResourceLevel.Standard;
    /// <summary>When false, nobody can launch the Planetary project: conquest is the only way to win.</summary>
    public bool PlanetaryVictory { get; init; } = true;
    /// <summary>
    /// Last age the match can reach. While it is 1, completing the Planetary project wins the match;
    /// above, it opens the orbit instead (plan-technique-age2.md, section 3.8). Likewise the First Petal wins at 2
    /// and opens the solar system at 3 (plan-technique-age3.md, section 3.2), and the Grand Faisceau wins at 3 and will
    /// open the galaxy at 4 (plan-technique-age4.md, lot 4).
    /// </summary>
    public int MaxAge { get; init; } = FirstAge;
    /// <summary>One entry per player, in player index order. Players sharing a team number are allies.</summary>
    public IReadOnlyList<PlayerSetup> Players { get; init; } = [new("usa", 0), new("china", 1)];
    /// <summary>Key of the starting point (see <see cref="ScenarioCatalog"/>): "debut" is the normal start.</summary>
    public string Scenario { get; init; } = ScenarioCatalog.Default;

    /// <summary>Throws when the setup cannot make a playable match.</summary>
    public void Validate()
    {
        if (Players.Count < MinPlayers || Players.Count > MaxPlayers)
            throw new ArgumentException($"{Players.Count} players: a match takes {MinPlayers} to {MaxPlayers}.");
        if (MapSize < MapSizes.MinFor(Players.Count) || MapSize > MapSizes.Huge)
            throw new ArgumentException($"Map size {MapSize} out of range for {Players.Count} players ({MapSizes.MinFor(Players.Count)} to {MapSizes.Huge}).");
        if (MaxAge < FirstAge || MaxAge > MaxSupportedAge)
            throw new ArgumentException($"Max age {MaxAge} not supported ({FirstAge} to {MaxSupportedAge}).");
        if (ScenarioCatalog.Find(Scenario) is { } scenario && scenario.MinAge > MaxAge)
            throw new ArgumentException($"Starting point {Scenario} needs a max age of {scenario.MinAge} at least.");
        if (ScenarioCatalog.Find(Scenario) is { OrbitOpen: true } && !PlanetaryVictory)
            throw new ArgumentException($"Starting point {Scenario} opens the orbit through the Planetary project, which is off.");
        foreach (var p in Players)
        {
            if (p.Team < 0 || p.Team >= MaxPlayers) throw new ArgumentException($"Team {p.Team} out of range (0 to {MaxPlayers - 1}).");
            if (p.GatherBonusPercent < 0 || p.GatherBonusPercent > PlayerSetup.MaxGatherBonusPercent)
                throw new ArgumentException($"Gathering bonus {p.GatherBonusPercent} out of range (0 to {PlayerSetup.MaxGatherBonusPercent}).");
        }
        int firstTeam = Players[0].Team;
        bool twoTeams = false;
        foreach (var p in Players) if (p.Team != firstTeam) twoTeams = true;
        if (!twoTeams) throw new ArgumentException("Every player is on the same team: nobody to fight.");
    }

    /// <summary>Starting stock in percent of the content's default.</summary>
    public int StartingResourcesPercent => StartingResources switch
    {
        ResourceLevel.Low => 50,
        ResourceLevel.High => 300,
        _ => 100,
    };
}

/// <summary>Map side lengths in tiles. Starts sit on a ring, so bigger maps mostly add room between bases.</summary>
public static class MapSizes
{
    public const int Small = 96;
    public const int Medium = 128;
    public const int Large = 160;
    public const int Huge = 208;

    /// <summary>Smallest map where every start kit keeps its full resources (checked by the fairness tests).</summary>
    public static int MinFor(int players) => players <= 4 ? Small : players <= 6 ? Medium : Large;
}
