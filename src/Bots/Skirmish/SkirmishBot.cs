using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Core;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Skirmish computer opponent with three difficulty levels. Each think rebuilds a
/// <see cref="BotContext"/> from the simulation, updates its Planetary plan, then runs five short
/// modules in order: construction (reserves resources for its next building), systems (decrees,
/// research, genius, Planetary project; before the army so that units do not eat its budget),
/// economy (workers), army (production) and tactics (orders to the army).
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
    private readonly DefenseModule _defense = new();
    private readonly DetRandom _rng;
    /// <summary>First tick the army may be looked at again (see <see cref="DifficultyProfile.TacticsInterval"/>).</summary>
    private int _nextTactics;

    public SkirmishBot(int player, BotDifficulty difficulty, ulong seed = 1, BotProfile stance = BotProfile.Balanced)
    {
        Player = player;
        Profile = DifficultyProfile.For(difficulty);
        Stance = stance;
        _rng = new DetRandom(seed * 7919 + (ulong)player);
    }

    /// <summary>Number of attacks launched so far, for match summaries.</summary>
    public int Attacks => _tactics.Attacks;
    /// <summary>Strikes launched on an enemy Dock in orbit.</summary>
    public int OrbitAttacks => _orbit.Attacks;
    /// <summary>Strikes launched on an enemy Forge in the solar system.</summary>
    public int SolarAttacks => _solar.Attacks;
    public string Phase => _tactics.PhaseName;
    /// <summary>The bot has decided to race for the Planetary project (spectator panel, match summaries).</summary>
    public bool PlanetaryCommitted => _systems.Plan.Committed;
    /// <summary>Launch time (seconds) and population of each attack wave.</summary>
    public IReadOnlyList<(int Second, int Pop)> Waves => _tactics.Waves;
    /// <summary>Planetary plan, for match summaries: committed, and the last estimates in minutes.</summary>
    public string PlanetaryStatus =>
        $"{(_systems.Plan.Committed ? "engagé" : "-")} ETA projet {_systems.Plan.EtaPlanetary:0.0} conquête {_systems.Plan.EtaConquest:0.0}";

    public IReadOnlyList<Command> Think(Simulation sim)
    {
        _out.Clear();
        // Players think at evenly spread ticks, so no bot always reacts right after another.
        int offset = Player * Profile.ThinkInterval / sim.Players.Count;
        if (sim.Players[Player].Defeated || (sim.Tick + offset) % Profile.ThinkInterval != 0) return _out;
        _ctx.Profile = Profile;
        _ctx.Stance = Stance;
        _ctx.ForbiddenTechs = ForbiddenTechs;
        _ctx.Rng = _rng;
        _ctx.Refresh(sim, Player, _out);
        // Without the Earth, the bot still plays the orbit and the system, from where the ways back bring it home. Left with
        // only the galaxy, it waits: no module plays that map before lot 7b of plan-technique-age4.md.
        if (_ctx.Hq == null)
        {
            SolarModule.SaveForSolar(_ctx);
            _orbit.Think(_ctx, Profile.Orbit);
            _solar.Think(_ctx, Profile.Solar);
            return _out;
        }
        _systems.Plan.Update(_ctx);
        // First: workers running for shelter are kept out of the builders and gatherers below.
        _defense.Think(_ctx);
        _construction.Think(_ctx, _economy);
        SolarModule.SaveForSolar(_ctx);
        _systems.Think(_ctx);
        _economy.Think(_ctx, _army.InfantryShare);
        // Before the Earth army, so that a way back or the fleet is not starved by land units. The system after the orbit:
        // first, its Segments took the Advanced materials of the orbit's Docks and fleet (headless, lot 7b), and once the
        // orbit's fleet is full they still rise as fast.
        _petal.Think(_ctx);
        _orbit.Think(_ctx, Profile.Orbit);
        _solar.Think(_ctx, Profile.Solar);
        _army.Think(_ctx);
        if (!Peaceful && sim.Tick >= _nextTactics)
        {
            _nextTactics = sim.Tick + Profile.TacticsInterval;
            _tactics.Think(_ctx);
        }
        return _out;
    }
}
