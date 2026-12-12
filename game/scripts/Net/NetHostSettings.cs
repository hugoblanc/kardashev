using System;
using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Sim;
using Kardashev.Client.Ui;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Network;

/// <summary>
/// What the host of a network match chose: how the humans play (against each other or together), the AIs it runs,
/// the map and the rules. Builds the match once the guests are known: the host is player 0 on seat 0, each guest
/// the next player on its own seat, and the AIs come last, all on the host's seat.
/// </summary>
public sealed record NetHostSettings
{
    /// <summary>Humans in one team against the AIs; otherwise every human and every AI plays for itself.</summary>
    public bool Together { get; init; }
    public int Bots { get; init; }
    public BotLevel BotLevel { get; init; } = BotLevel.Easy;
    public string HostNation { get; init; } = "usa";
    public ulong Seed { get; init; } = 1;
    public int MapSize { get; init; } = MapSizes.Small;
    public MapType MapType { get; init; } = MapType.Continent;
    /// <summary>
    /// "Aléatoire": the match plays the type drawn from <see cref="Seed"/> instead of <see cref="MapType"/>. Drawn here, on
    /// the host only; the guests receive the type in the match setup like any other.
    /// </summary>
    public bool RandomMap { get; init; }
    public ResourceLevel Resources { get; init; } = ResourceLevel.Standard;
    public int MaxAge { get; init; } = MatchSetup.FirstAge;
    public string Scenario { get; init; } = ScenarioCatalog.Default;
    /// <summary>Test runs (--nettest): every machine stops at this tick to compare its final state. 0 = until victory.</summary>
    public int TickLimit { get; init; }

    public const int MaxGuests = 3;

    /// <summary>The match for this many guests, none of them having chosen a nation.</summary>
    public (NetMatch Match, List<BotLevel?> Levels) Build(int guests) => Build(new string?[guests]);

    /// <summary>
    /// The match for these guests, in seat order, each with the nation it chose, and the level of each player (null for the
    /// humans). A guest who left the choice to the host, then each AI, takes the first nation after its seat around the table
    /// that nobody plays yet (its seat's own when every nation is taken): with no choice at all, the nations follow the host's.
    /// </summary>
    public (NetMatch Match, List<BotLevel?> Levels) Build(IReadOnlyList<string?> guestNations)
    {
        int humans = guestNations.Count + 1;
        var nations = new string?[humans + Bots];
        nations[0] = NationAt(0);
        for (int g = 0; g < guestNations.Count; g++) nations[g + 1] = guestNations[g];
        for (int i = 1; i < nations.Length; i++)
            nations[i] ??= Enumerable.Range(i, Ui.NationCatalog.All.Count).Select(NationAt).FirstOrDefault(n => !nations.Contains(n)) ?? NationAt(i);
        var players = new List<PlayerSetup>();
        var slots = new List<PlayerSlot>();
        var levels = new List<BotLevel?>();
        for (int i = 0; i < humans + Bots; i++)
        {
            bool bot = i >= humans;
            int team = Together ? (bot ? 1 : 0) : i;
            players.Add(new PlayerSetup(nations[i]!, team, bot ? BotLevels.GatherBonusPercent(BotLevel) : 0));
            slots.Add(new PlayerSlot(bot ? 0 : i, bot));
            levels.Add(bot ? BotLevel : null);
        }
        var setup = new MatchSetup
        {
            Seed = Seed, MapSize = Math.Max(MapSize, MapSizes.MinFor(players.Count)), MapType = RandomMap ? MapTypeNames.Draw(Seed) : MapType, StartingResources = Resources,
            PlanetaryVictory = true, MaxAge = MaxAge, Scenario = Scenario, Players = players,
        };
        return (new NetMatch { Setup = setup, Slots = slots, SeatCount = humans, TickLimit = TickLimit }, levels);
    }

    /// <summary>Why no match can start with these guests, worded for the host; null when it can.</summary>
    public string? Problem(int guests)
    {
        if (guests < 1) return "En attente d'un autre joueur : donnez-lui l'adresse ci-dessus.";
        if (Together && Bots == 0) return "Ensemble contre l'IA : ajoutez au moins une IA.";
        var (match, _) = Build(guests);
        try { match.Validate(); }
        catch (ArgumentException e) { return $"Partie impossible : {e.Message}"; }
        return null;
    }

    /// <summary>What the guests read while they wait, one line per item, each player with the nation it will play.</summary>
    public string Describe(string hostName, IReadOnlyList<(string Name, string? Nation)> guests)
    {
        var nations = Build(guests.Select(g => g.Nation).ToList()).Match.Setup.Players;
        var lines = new List<string>
        {
            $"Hôte : {hostName} ({Ui.NationCatalog.Name(nations[0].Nation)})",
            guests.Count == 0 ? "Invités : aucun" : $"Invités : {string.Join(", ", guests.Select((g, i) => $"{g.Name} ({Ui.NationCatalog.Name(nations[i + 1].Nation)})"))}",
            (Together ? "Ensemble contre l'IA" : "Chacun pour soi") + (Bots > 0 ? $", {Bots} IA {LevelName(BotLevel)}" : ", sans IA"),
            $"Carte : {(RandomMap ? DrawnMap : MapTypeNames.Name(MapType).ToLowerInvariant())}, {Math.Max(MapSize, MapSizes.MinFor(guests.Count + 1 + Bots))} cases, graine {Seed}",
            $"Âge maximal : {MaxAge}, départ : {ScenarioCatalog.Find(Scenario)?.Name ?? Scenario}",
        };
        return string.Join("\n", lines);
    }

    /// <summary>
    /// Words of the lobby's map line for "Aléatoire". The lobby only sends the guests this text, not the settings: a guest
    /// reads them back (<see cref="SaysDrawn"/>) to announce the type drawn at the start, without a change of protocol.
    /// </summary>
    public const string DrawnMap = "tirée au sort";

    public static bool SaysDrawn(string? hostInfo) => hostInfo != null && hostInfo.Contains($"Carte : {DrawnMap},");

    public static string LevelName(BotLevel level) => BotLevels.Name(level).ToLowerInvariant();

    /// <summary>The host's nation, then the next ones of the content around the table.</summary>
    private string NationAt(int i) => Ui.NationCatalog.AtSeat(HostNation, i);
}
