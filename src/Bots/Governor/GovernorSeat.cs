using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Bots.Governor;

/// <summary>
/// A seat played by one map's governor alone, for the headless runs (--governor) and the tests: it thinks every
/// <see cref="MapGovernor.ThinkTicks"/>, with the fog simulated by the sight of the seat's own units.
/// </summary>
public sealed class GovernorSeat : IBot
{
    public int Player => Governor.Player;
    public MapGovernor Governor { get; }
    public ExploredTiles Explored { get; }

    public GovernorSeat(int player, int theatre)
    {
        Governor = new MapGovernor(player, theatre);
        Explored = new ExploredTiles(player, theatre);
    }

    public IReadOnlyList<Command> Think(Simulation sim)
    {
        if (sim.Tick % MapGovernor.ThinkTicks != 0) return [];
        Explored.Update(sim);
        return Governor.Think(sim, Explored.IsExplored);
    }
}
