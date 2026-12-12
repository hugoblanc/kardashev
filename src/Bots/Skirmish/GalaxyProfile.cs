namespace Kardashev.Bots.Skirmish;

/// <summary>
/// What separates the levels in the galaxy (plan-technique-age4.md, lot 7b; design-age4-galactique.md, section 10). The
/// economy is the same at every level (Hugo's feedback 10): Replicators, Collectors on the home stars, a Raffinerie, Habitats
/// and Condensers. The levels differ by the army, by when they reach beyond their start zone and aim at a construction
/// victory (Easy only after <see cref="ExpandFromMinute"/> in the galaxy, as <c>PlanetaryCommitMinute</c> holds it back at
/// age 1, decision 12), and by the moves of a good player: disputing an enemy's stars, Portals, raids on the ruins, the Siphon.
/// </summary>
public sealed record GalaxyProfile
{
    /// <summary>Replicators kept at work: they mine the Exotic matter, raise everything and work the ruins.</summary>
    public required int Replicators { get; init; }
    /// <summary>Collectors wanted at each star of the bot's start zone, and at each star it took beyond.</summary>
    public required int HomeCollectors { get; init; }
    public required int OutpostCollectors { get; init; }
    /// <summary>Collector sites rising at once.</summary>
    public required int CollectorSites { get; init; }
    /// <summary>Stars held beyond the bot's share of the Type III threshold: a margin against a raid that takes one.</summary>
    public required int SpareStars { get; init; }
    /// <summary>Minutes in the galaxy before the bot takes stars beyond its start zone and lays its Cerveau en couches.</summary>
    public required int ExpandFromMinute { get; init; }
    /// <summary>Raffineries exotiques: one by the nearest deposits, a second where the next ones lie far from both.</summary>
    public required int Refineries { get; init; }
    /// <summary>Condensers raised while Flux piles up (two at most in the content).</summary>
    public required int Condensers { get; init; }
    /// <summary>Habitats galactiques raised at most, each when the population runs short.</summary>
    public required int Habitats { get; init; }
    /// <summary>Chantiers galactiques: the second and later ones once Exotic matter piles up (<see cref="GalaxyModule"/>).</summary>
    public required int Yards { get; init; }
    /// <summary>Ships queued at once in each yard.</summary>
    public required int ShipQueue { get; init; }
    /// <summary>Fleet population the bot stops producing at, while every enemy still holds another map.</summary>
    public required int FleetPop { get; init; }
    /// <summary>Minute in the galaxy from which the fleet may strike the enemy.</summary>
    public required int FirstAttackMinute { get; init; }
    /// <summary>Fleet value (sum of costs) needed to strike.</summary>
    public required int AttackValue { get; init; }
    /// <summary>Required ratio of own to enemy fleet strength before striking (0 = ignore the enemy fleet).</summary>
    public required double AttackAdvantage { get; init; }
    /// <summary>A strike falls back when its local strength drops below this share of the enemy's (0 = never).</summary>
    public required double RetreatRatio { get; init; }
    /// <summary>Lanceurs relativistes kept at most beside the line, against Citadels, Bastions and the enemy's Cerveau.</summary>
    public required int Launchers { get; init; }
    /// <summary>Replicators run back to a Citadel when enemy ships come near them.</summary>
    public required bool ReplicatorsFlee { get; init; }
    /// <summary>Lays a Collector in a star of an enemy close to its Type III, so that the star no longer counts for it.</summary>
    public required bool Dispute { get; init; }
    /// <summary>Portals: one at home, the others at the front (0 = none).</summary>
    public required int Portals { get; init; }
    /// <summary>Bastions beside the bot's Cerveau en couches.</summary>
    public required int Bastions { get; init; }
    /// <summary>Plunders the ruins an enemy studies, unless the bot is virtuous (design, section 10: Hard and above).</summary>
    public required bool RaidRuins { get; init; }
    /// <summary>A predator siphons its weakest star (design, section 4.2), up to this many stars (0 = never).</summary>
    public required int Siphons { get; init; }

    /// <summary>
    /// Very easy: the economy of every level, a small fleet that strikes late, its own start zone only for a long time; beaten
    /// by a beginner who expands and defends.
    /// </summary>
    public static readonly GalaxyProfile VeryEasy = new()
    {
        Replicators = 10, HomeCollectors = 2, OutpostCollectors = 1, CollectorSites = 1, SpareStars = 0, ExpandFromMinute = 26,
        Refineries = 1, Condensers = 1, Habitats = 4, Yards = 1, ShipQueue = 1, FleetPop = 12, FirstAttackMinute = 26, AttackValue = 1500,
        AttackAdvantage = 0, RetreatRatio = 0, Launchers = 1, ReplicatorsFlee = false, Dispute = false, Portals = 0, Bastions = 0,
        RaidRuins = false, Siphons = 0,
    };

    /// <summary>Easy: the same economy, a capped fleet and late attacks (plan, lot 7b), beyond its zone after 18 minutes.</summary>
    public static readonly GalaxyProfile Easy = VeryEasy with
    {
        CollectorSites = 2, ExpandFromMinute = 18, FleetPop = 20, FirstAttackMinute = 18, AttackValue = 2000, RetreatRatio = 0.3,
    };

    public static readonly GalaxyProfile Normal = new()
    {
        Replicators = 12, HomeCollectors = 2, OutpostCollectors = 1, CollectorSites = 2, SpareStars = 1, ExpandFromMinute = 0,
        Refineries = 1, Condensers = 2, Habitats = 6, Yards = 2, ShipQueue = 2, FleetPop = 50, FirstAttackMinute = 8, AttackValue = 3000,
        AttackAdvantage = 1.1, RetreatRatio = 0.5, Launchers = 3, ReplicatorsFlee = true, Dispute = true, Portals = 2, Bastions = 1,
        RaidRuins = false, Siphons = 0,
    };

    public static readonly GalaxyProfile Hard = Normal with
    {
        Replicators = 14, HomeCollectors = 3, CollectorSites = 3, SpareStars = 2, Refineries = 2, Habitats = 8, Yards = 3,
        FleetPop = 80, FirstAttackMinute = 5, AttackValue = 4000, AttackAdvantage = 1.25, RetreatRatio = 0.7, Launchers = 4,
        Portals = 3, Bastions = 2, RaidRuins = true, Siphons = 2,
    };
}
