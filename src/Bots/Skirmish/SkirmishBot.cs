using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Core;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Skirmish computer opponent with three difficulty levels. Each think rebuilds a
/// <see cref="BotContext"/> from the simulation and from what the bot sees (<see cref="Intel"/>), sends its scout
/// (<see cref="ScoutModule"/>), updates its Planetary plan, then runs five short
/// modules in order: construction (reserves resources for its next building), systems (decrees,
/// research, genius, Planetary project; before the army so that units do not eat its budget),
/// repairs of the machines back home (<see cref="RepairModule"/>), economy (workers), army (production) and tactics (orders to the army, on the calendar of the strategy drawn at
/// the start: <see cref="StrategyPlan"/>).
/// Reproducible: same seed and same match give the same commands (seeded RNG, entity-order loops).
/// </summary>
public sealed class SkirmishBot : IBot
{
    public int Player { get; }
    public DifficultyProfile Profile { get; }
    public BotProfile Stance { get; }
    /// <summary>Technology keys this bot never researches, to measure what one technology is worth (headless experiments).</summary>
    public string[] ForbiddenTechs { get; init; } = [];
    /// <summary>Never attacks (headless experiments): long matches to measure an economy once the map runs dry.</summary>
    public bool Peaceful { get; init; }
    /// <summary>Never trades at the market (headless experiments): what the market is worth to a bot.</summary>
    public bool NoMarket { get; init; }

    private readonly List<Command> _out = new();
    private readonly BotContext _ctx = new();
    private readonly ConstructionModule _construction = new();
    private readonly EconomyModule _economy = new();
    private readonly ArmyModule _army = new();
    private readonly TacticsModule _tactics = new();
    private readonly SystemsModule _systems = new();
    private readonly OrbitModule _orbit = new();
    private readonly PetalModule _petal = new();
    private readonly SolarModule _solar = new();
    private readonly GalaxyModule _galaxy = new();
    private readonly DisasterModule _disasters = new();
    private readonly ScoutModule _scout = new();
    private StrategyPlan? _plan;
    private readonly ulong _seed;
    private readonly DefenseModule _defense = new();
    private readonly MarketModule _market = new();
    private readonly ArmyTierModule _tiers = new();
    private readonly ObjectivesModule _objectives = new();
    private readonly RepairModule _repair = new();
    private readonly AiModule _ai = new();
    private readonly WallModule _walls = new();
    private readonly DetRandom _rng;
    /// <summary>First tick the army may be looked at again (see <see cref="DifficultyProfile.TacticsInterval"/>).</summary>
    private int _nextTactics;

    public SkirmishBot(int player, BotDifficulty difficulty, ulong seed = 1, BotProfile stance = BotProfile.Balanced)
    {
        Player = player;
        Profile = DifficultyProfile.For(difficulty);
        Stance = stance;
        _rng = new DetRandom(seed * 7919 + (ulong)player);
        _seed = seed;
    }

    /// <summary>
    /// Drawn at the first look at the match, where the nation (and its weights, NationAi) is known; before it, a plan
    /// without them, for the screens that ask before the first tick.
    /// </summary>
    private StrategyPlan _strategy => _plan ?? new StrategyPlan(_seed, Player, Profile.Level);

    /// <summary>Lots bought and sold at the market so far, for match summaries.</summary>
    public (int Bought, int Sold) MarketLots => (_market.Bought, _market.Sold);
    /// <summary>Neutral objectives taken by the bot's squad, and the squad's trips out, for match summaries.</summary>
    public (int Captures, int Sorties) ObjectiveTrips => (_objectives.Captures, _objectives.Sorties);
    /// <summary>Number of attacks launched so far, for match summaries.</summary>
    public int Attacks => _tactics.Attacks;
    /// <summary>Workers sent to repair a machine back home (<see cref="RepairModule"/>).</summary>
    public int Repairs => _repair.Sent;
    /// <summary>Strikes launched on an enemy Dock in orbit.</summary>
    public int OrbitAttacks => _orbit.Attacks;
    /// <summary>Strikes launched on an enemy Forge in the solar system.</summary>
    public int SolarAttacks => _solar.Attacks;
    /// <summary>Strikes launched in the galaxy (on enemy stars, a Cerveau en couches or a Citadel).</summary>
    public int GalaxyAttacks => _galaxy.Attacks;
    public string Phase => _tactics.PhaseName;
    /// <summary>The strategy drawn at the start, and the one played now (it changes with what the bot sees).</summary>
    public StrategyKind DrawnStrategy => _strategy.Drawn;
    public StrategyKind Strategy => _strategy.Current;
    /// <summary>Each change of plan: second and why.</summary>
    public IReadOnlyList<(int Second, string What)> StrategyChanges => _strategy.Changes;
    /// <summary>Scouting trips on the Earth.</summary>
    public int ScoutTrips => _scout.Trips;
    /// <summary>Strategy drawn at the start of the match, for match summaries.</summary>
    public string StrategyName => StrategyPlan.Name(_strategy.Drawn);
    /// <summary>The bot has decided to race for the Planetary project (spectator panel, match summaries).</summary>
    public bool PlanetaryCommitted => _systems.Plan.Committed;
    /// <summary>Launch time (seconds) and population of each attack wave.</summary>
    public IReadOnlyList<(int Second, int Pop)> Waves => _tactics.Waves;
    /// <summary>Enemy army population the bot believed in when each wave left, in the order of <see cref="Waves"/>.</summary>
    public IReadOnlyList<int> EstimatedAtLaunch => _tactics.EstimatedAtLaunch;
    /// <summary>Planetary plan, for match summaries: committed, and the last estimates in minutes.</summary>
    public string PlanetaryStatus =>
        $"{(_systems.Plan.Committed ? "engagé" : "-")} ETA projet {_systems.Plan.EtaPlanetary:0.0} conquête {_systems.Plan.EtaConquest:0.0}";

    public IReadOnlyList<Command> Think(Simulation sim)
    {
        _out.Clear();
        // Players think at evenly spread ticks, so no bot always reacts right after another.
        int offset = Player * Profile.ThinkInterval / sim.Players.Count;
        if (sim.Players[Player].Defeated || (sim.Tick + offset) % Profile.ThinkInterval != 0) return _out;
        _plan ??= new StrategyPlan(_seed, Player, Profile.Level, BotContext.NationAiOf(sim, Player));
        _ctx.Profile = Profile;
        _ctx.Stance = Stance;
        _ctx.ForbiddenTechs = ForbiddenTechs;
        _ctx.Rng = _rng;
        _ctx.Strategy = _strategy;
        _ctx.Refresh(sim, Player, _out, _scout.Ids);
        // Without the Earth, the bot still plays the orbit, the system and the galaxy, from where the ways back bring it home.
        if (_ctx.Hq == null)
        {
            SolarModule.SaveForSolar(_ctx);
            GalaxyModule.SaveForGalaxy(_ctx);
            _orbit.Think(_ctx, Profile.Orbit);
            _galaxy.Think(_ctx, Profile.Galaxy);
            _solar.Think(_ctx, Profile.Solar);
            return _out;
        }
        if (!Peaceful) _scout.Think(_ctx);
        _systems.Plan.Update(_ctx);
        // First: workers running for shelter are kept out of the builders and gatherers below.
        _defense.Think(_ctx);
        _construction.Think(_ctx, _economy);
        _walls.Think(_ctx);
        _disasters.Think(_ctx);
        SolarModule.SaveForSolar(_ctx);
        GalaxyModule.SaveForGalaxy(_ctx);
        _systems.Think(_ctx);
        _ai.Think(_ctx);
        // Before the economy: the workers it sends to repair are not re-tasked to gather.
        _repair.Think(_ctx);
        _economy.Think(_ctx, _army.InfantryShare);
        // After the modules that reserve, before the ones that spend on units.
        if (!NoMarket) _market.Think(_ctx);
        // After the market's trades, before the units: a tier takes what the modules that reserve left, with a margin.
        _tiers.Think(_ctx);
        // Before the Earth army, so that a way back or the fleet is not starved by land units. The system after the orbit:
        // first, its Segments took the Advanced materials of the orbit's Docks and fleet (headless, lot 7b), and once the
        // orbit's fleet is full they still rise as fast.
        _petal.Think(_ctx);
        _orbit.Think(_ctx, Profile.Orbit);
        // The galaxy before the system: at age 4 its stars and its Cerveau decide the match, and both spend the same Flux.
        _galaxy.Think(_ctx, Profile.Galaxy);
        _solar.Think(_ctx, Profile.Solar);
        _army.Think(_ctx);
        // Before the tactics, which leave its squad alone (BotContext.Detached).
        if (!Peaceful) _objectives.Think(_ctx, _tactics.Attacking, _tactics.Defending, _tactics.Holds);
        if (!Peaceful && sim.Tick >= _nextTactics)
        {
            _nextTactics = sim.Tick + Profile.TacticsInterval;
            _tactics.Think(_ctx);
        }
        return _out;
    }
}
