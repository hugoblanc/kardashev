namespace Kardashev.Bots.Skirmish;

/// <summary>
/// What separates the levels in orbit (plan-technique-age2.md, lot 7b). Like on the Earth, no level gets extra
/// resources: a harder bot mines with more Cargos, fields a bigger fleet and picks its fights better.
/// </summary>
public sealed record OrbitProfile
{
    /// <summary>Cargos kept mining while the orbit has resources left.</summary>
    public required int Cargos { get; init; }
    /// <summary>Docks held at most: each one adds 10 population on the orbit and a production line.</summary>
    public required int MaxDocks { get; init; }
    /// <summary>Fleet population the bot stops producing at, while the enemy still holds the Earth.</summary>
    public required int FleetPop { get; init; }
    /// <summary>Share of the fleet's value in Frigates; the rest are Fighters (fast, with a bonus against Cargos).</summary>
    public required double FrigateShare { get; init; }
    /// <summary>Minute from which the fleet may strike the enemy Dock.</summary>
    public required int FirstAttackMinute { get; init; }
    /// <summary>Fleet value (sum of costs) needed to strike the enemy Dock.</summary>
    public required int AttackValue { get; init; }
    /// <summary>Required ratio of own to enemy fleet strength before striking (0 = ignore the enemy fleet).</summary>
    public required double AttackAdvantage { get; init; }
    /// <summary>A strike falls back when its local strength drops below this share of the enemy's (0 = never).</summary>
    public required double RetreatRatio { get; init; }

    /// <summary>Beatable: a small fleet, late and blind strikes.</summary>
    public static readonly OrbitProfile Easy = new()
    {
        Cargos = 3, MaxDocks = 1, FleetPop = 6, FrigateShare = 0.5, FirstAttackMinute = 12,
        AttackValue = 700, AttackAdvantage = 0, RetreatRatio = 0,
    };

    public static readonly OrbitProfile Normal = new()
    {
        Cargos = 4, MaxDocks = 2, FleetPop = 14, FrigateShare = 0.6, FirstAttackMinute = 8,
        AttackValue = 1400, AttackAdvantage = 1.1, RetreatRatio = 0.5,
    };

    public static readonly OrbitProfile Hard = new()
    {
        Cargos = 6, MaxDocks = 3, FleetPop = 24, FrigateShare = 0.7, FirstAttackMinute = 5,
        AttackValue = 1700, AttackAdvantage = 1.25, RetreatRatio = 0.7,
    };

    /// <summary>The scripted reference bot: Easy's economy, but it strikes as soon as it has a handful of ships.</summary>
    public static readonly OrbitProfile Basic = Easy with { FirstAttackMinute = 0, AttackValue = 900 };
}
