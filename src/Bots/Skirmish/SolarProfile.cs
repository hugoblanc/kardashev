namespace Kardashev.Bots.Skirmish;

/// <summary>
/// What separates the levels in the solar system (plan-technique-age3.md, lot 7b). As on the other maps, no level gets
/// extra resources: a harder bot keeps more Essaims at work, raises more Segments and fields a bigger fleet.
/// </summary>
public sealed record SolarProfile
{
    /// <summary>Construction swarms kept at work: they mine the belt and the planets, and raise everything.</summary>
    public required int Swarms { get; init; }
    /// <summary>Segments raised at most, on the bot's own slots of the capture ring (20 per seat; 20 standing allow the Great Beam).</summary>
    public required int Segments { get; init; }
    /// <summary>Segment sites rising at once.</summary>
    public required int SegmentSites { get; init; }
    /// <summary>Substrats de calcul, each once the Segments make the Flux it burns twice over.</summary>
    public required int Substrates { get; init; }
    /// <summary>Stations d'écopage by the nearest gas giant, for Helium-3 without the long way back to a Forge.</summary>
    public required int Stations { get; init; }
    /// <summary>Forges held at most: each adds 10 population, the only source of it in the system, and a drop-off.</summary>
    public required int MaxForges { get; init; }
    /// <summary>Anneaux d'habitat raised before another Forge when the population runs short (20 each, lot E2).</summary>
    public required int Habitats { get; init; }
    /// <summary>Fonderies solaires, each raised while Flux piles up unused (decision 75, lot E2).</summary>
    public required int Foundries { get; init; }
    /// <summary>Fleet population the bot stops producing at, while every enemy still holds another map.</summary>
    public required int FleetPop { get; init; }
    /// <summary>Minute from which the fleet may strike an enemy Forge.</summary>
    public required int FirstAttackMinute { get; init; }
    /// <summary>Fleet value (sum of costs) needed to strike an enemy Forge.</summary>
    public required int AttackValue { get; init; }
    /// <summary>Required ratio of own to enemy fleet strength before striking (0 = ignore the enemy fleet).</summary>
    public required double AttackAdvantage { get; init; }
    /// <summary>A strike falls back when its local strength drops below this share of the enemy's (0 = never).</summary>
    public required double RetreatRatio { get; init; }
    /// <summary>Voiles photoniques kept raiding the enemy's Segments and Essaims.</summary>
    public required int Raiders { get; init; }
    /// <summary>Lance-faisceaux between the home Forge and the ring.</summary>
    public required int Lances { get; init; }
    /// <summary>Essaims run back to a Forge when enemy ships come near them.</summary>
    public required bool SwarmsFlee { get; init; }
    /// <summary>Buys the upgrades of the system's buildings (SolarModule.Upgrades.cs).</summary>
    public required bool Upgrades { get; init; }

    /// <summary>
    /// Beatable through its fleet only: it builds the system nearly like Normal, up to the 20 Segments of the Grand
    /// Faisceau, but keeps a few ships, strikes late, never raids and leaves its Essaims in harm's way.
    /// </summary>
    public static readonly SolarProfile Easy = new()
    {
        Swarms = 6, Segments = 20, SegmentSites = 2, Substrates = 1, Stations = 1, MaxForges = 2, Habitats = 1, Foundries = 1, FleetPop = 5,
        FirstAttackMinute = 20, AttackValue = 600, AttackAdvantage = 0, RetreatRatio = 0, SwarmsFlee = false, Raiders = 0, Lances = 0, Upgrades = true,
    };

    public static readonly SolarProfile Normal = new()
    {
        Swarms = 6, Segments = 20, SegmentSites = 2, Substrates = 1, Stations = 1, MaxForges = 2, Habitats = 2, Foundries = 1, FleetPop = 20,
        FirstAttackMinute = 10, AttackValue = 1000, AttackAdvantage = 1.1, RetreatRatio = 0.5, SwarmsFlee = true, Raiders = 2, Lances = 1, Upgrades = true,
    };

    public static readonly SolarProfile Hard = new()
    {
        Swarms = 8, Segments = 20, SegmentSites = 3, Substrates = 2, Stations = 1, MaxForges = 3, Habitats = 3, Foundries = 2, FleetPop = 30,
        FirstAttackMinute = 6, AttackValue = 1400, AttackAdvantage = 1.25, RetreatRatio = 0.7, SwarmsFlee = true, Raiders = 3, Lances = 2, Upgrades = true,
    };
}
