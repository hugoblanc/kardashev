using System.Collections.Generic;
using Kardashev.Sim.Commands;

namespace Kardashev.Client.Match;

/// <summary>
/// The boundary between the client and whatever decides which commands run on which tick.
/// Solo play uses <see cref="LocalCommandChannel"/>; the lockstep network layer (src/Net)
/// implements the same contract: it delays local commands by a few ticks, exchanges them with
/// the other machines and only releases a tick once every player's commands for it are known.
/// </summary>
public interface ICommandChannel
{
    /// <summary>An order issued on this machine (local human or a bot hosted here).</summary>
    void Submit(Command command);

    /// <summary>
    /// Fills <paramref name="into"/> with the commands to execute at <paramref name="tick"/>,
    /// in the same order on every machine. Returns false when that tick is not ready yet
    /// (waiting for a remote player): the driver then holds the simulation.
    /// </summary>
    bool TryTakeTick(int tick, List<Command> into);

    /// <summary>Called once the simulation ran the tick <see cref="TryTakeTick"/> gave (the lockstep shares its state hash here).</summary>
    void TickDone(Kardashev.Sim.Simulation sim) { }

    /// <summary>Ticks to run on top of real time because this machine lags behind the others (lockstep), else 0.</summary>
    int CatchUpTicks => 0;
}
