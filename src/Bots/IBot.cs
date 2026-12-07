using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Bots;

/// <summary>
/// A computer player. It reads the simulation and returns commands, exactly like a human client.
/// Bots run on one machine only (the host) and their commands travel through lockstep like any
/// player's, so a bot does not need to be deterministic across platforms. It is still seeded
/// for reproducible headless runs.
/// </summary>
public interface IBot
{
    int Player { get; }
    /// <summary>Called once per simulation tick, before Step. Return the commands to issue.</summary>
    IReadOnlyList<Command> Think(Simulation sim);
}
