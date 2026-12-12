namespace Kardashev.Bots.Skirmish;

/// <summary>
/// What separates the levels in orbit (plan-technique-age2.md, lot 7b). Like on the Earth, no level gets extra
/// resources: a harder bot mines with more Cargos, fields a bigger fleet and picks its fights better.
/// </summary>
public sealed record OrbitProfile
{
    /// <summary>Nanofabriques on the Earth: each turns 240 Credits into 120 Advanced materials a minute.</summary>
    public required int Nanofactories { get; init; }
    /// <summary>Pas de tir on the Earth: each launches 60 Orbital mass a minute for 120 Advanced materials; past the first, only once the orbit's asteroids run out.</summary>
    public required int LaunchPads { get; init; }
    /// <summary>Cargos kept mining while the orbit has resources left.</summary>
    public required int Cargos { get; init; }
    /// <summary>Docks held at most: each one adds 10 population on the orbit and a production line.</summary>
    public required int MaxDocks { get; init; }
    /// <summary>Habitats orbitaux raised before another Dock when the population runs short (20 each, lot E2).</summary>
    public required int Habitats { get; init; }
    /// <summary>Fleet population the bot stops producing at, while the enemy still holds the Earth.</summary>
    public required int FleetPop { get; init; }
    /// <summary>Share of the fleet's value in Frigates; the rest are Fighters (fast, with a bonus against Cargos).</summary>
    public required double FrigateShare { get; init; }
    /// <summary>
    /// Builds against the enemy fleet (the triangle of lot 6b; the Torpilleurs' Compute comes from the Centre de données that
    /// PetalModule raises); otherwise Frégates and Chasseurs by <see cref="FrigateShare"/>, blind to what the enemy fields.
    /// </summary>
    public required bool Counters { get; init; }
    /// <summary>Defence platforms beside the home Dock.</summary>
    public required int Platforms { get; init; }
    /// <summary>Minute from which the fleet may strike the enemy Dock.</summary>
    public required int FirstAttackMinute { get; init; }
    /// <summary>Fleet value (sum of costs) needed to strike the enemy Dock.</summary>
    public required int AttackValue { get; init; }
    /// <summary>Required ratio of own to enemy fleet strength before striking (0 = ignore the enemy fleet).</summary>
    public required double AttackAdvantage { get; init; }
    /// <summary>A strike falls back when its local strength drops below this share of the enemy's (0 = never).</summary>
    public required double RetreatRatio { get; init; }

    /// <summary>
    /// Beatable through its fleet only: a sound economy, but a small fleet with late and blind strikes. As many Nanofabriques
    /// as Normal: its small army leaves Credits unspent, which go to the Petal and the Segments as Advanced materials.
    /// </summary>
    public static readonly OrbitProfile Easy = new()
    {
        Nanofactories = 3, LaunchPads = 2, Cargos = 4, MaxDocks = 2, Habitats = 1, FleetPop = 6, FrigateShare = 0.5, Counters = false, Platforms = 0, FirstAttackMinute = 12,
        AttackValue = 700, AttackAdvantage = 0, RetreatRatio = 0,
    };

    public static readonly OrbitProfile Normal = new()
    {
        Nanofactories = 3, LaunchPads = 2, Cargos = 5, MaxDocks = 2, Habitats = 2, FleetPop = 20, FrigateShare = 0.6, Counters = true, Platforms = 1, FirstAttackMinute = 8,
        AttackValue = 1400, AttackAdvantage = 1.1, RetreatRatio = 0.5,
    };

    public static readonly OrbitProfile Hard = new()
    {
        Nanofactories = 4, LaunchPads = 3, Cargos = 8, MaxDocks = 3, Habitats = 3, FleetPop = 36, FrigateShare = 0.7, Counters = true, Platforms = 2, FirstAttackMinute = 5,
        AttackValue = 1700, AttackAdvantage = 1.25, RetreatRatio = 0.7,
    };

    /// <summary>The scripted reference bot: a lean economy, but it strikes as soon as it has a handful of ships.</summary>
    public static readonly OrbitProfile Basic = new()
    {
        Nanofactories = 1, LaunchPads = 1, Cargos = 3, MaxDocks = 1, Habitats = 0, FleetPop = 6, FrigateShare = 0.5, Counters = false, Platforms = 0, FirstAttackMinute = 0,
        AttackValue = 900, AttackAdvantage = 0, RetreatRatio = 0,
    };
}
